import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { authInterceptor } from './auth.interceptor';
import { TOKEN_KEY } from './auth-token-storage';
import { PasskeyAbandoned, PasskeyAlreadyAdded, PasskeyCancelled, PasskeyService } from './passkey.service';
import { base64UrlToBytes, bytesToBase64Url, creationOptionsFromJson, credentialToJson, requestOptionsFromJson } from './webauthn-json';

const bytes = (...values: number[]) => new Uint8Array(values).buffer;

describe('webauthn-json', () => {
  it('converts base64url both ways, without padding or + and /', () => {
    const text = bytesToBase64Url(bytes(251, 255, 191, 0, 1));

    expect(text).not.toMatch(/[+/=]/);
    expect(new Uint8Array(base64UrlToBytes(text))).toEqual(new Uint8Array([251, 255, 191, 0, 1]));
  });

  it('turns the challenge and ids of the server options into bytes, and leaves the rest', () => {
    const request = requestOptionsFromJson('{"challenge":"AQID","rpId":"x","allowCredentials":[{"type":"public-key","id":"BAU"}]}');
    const creation = creationOptionsFromJson('{"challenge":"AQID","rp":{"id":"x"},"user":{"id":"BgcI","name":"a"}}');

    expect(new Uint8Array(request.challenge as ArrayBuffer)).toEqual(new Uint8Array([1, 2, 3]));
    expect(new Uint8Array(request.allowCredentials![0].id as ArrayBuffer)).toEqual(new Uint8Array([4, 5]));
    expect(request.rpId).toBe('x');
    expect(new Uint8Array(creation.user.id as ArrayBuffer)).toEqual(new Uint8Array([6, 7, 8]));
    expect(creation.user.name).toBe('a');
    expect(creation.excludeCredentials).toBeUndefined();
  });

  it('writes a new credential with its attestation and transports', () => {
    const json = JSON.parse(
      credentialToJson({
        id: 'abc',
        rawId: bytes(1),
        type: 'public-key',
        getClientExtensionResults: () => ({}),
        response: { clientDataJSON: bytes(2), attestationObject: bytes(3), getTransports: () => ['internal'] },
      } as unknown as PublicKeyCredential),
    );

    expect(json).toEqual({
      id: 'abc', rawId: 'AQ', type: 'public-key', clientExtensionResults: {},
      response: { clientDataJSON: 'Ag', attestationObject: 'Aw', transports: ['internal'] },
    });
  });

  it('writes a sign-in with its signature and the user handle', () => {
    const json = JSON.parse(
      credentialToJson({
        id: 'abc',
        rawId: bytes(1),
        type: 'public-key',
        getClientExtensionResults: () => ({}),
        response: { clientDataJSON: bytes(2), authenticatorData: bytes(3), signature: bytes(4), userHandle: bytes(5) },
      } as unknown as PublicKeyCredential),
    );

    expect(json.response).toEqual({ clientDataJSON: 'Ag', authenticatorData: 'Aw', signature: 'BA', userHandle: 'BQ' });
  });
});

describe('PasskeyService', () => {
  const credential = {
    id: 'abc',
    rawId: bytes(1),
    type: 'public-key',
    getClientExtensionResults: () => ({}),
    response: { clientDataJSON: bytes(2), authenticatorData: bytes(3), signature: bytes(4), userHandle: null },
  };
  let http: HttpTestingController;
  let passkeys: PasskeyService;
  let get: ReturnType<typeof vi.fn>;
  let create: ReturnType<typeof vi.fn>;

  const settle = () => new Promise<void>((resolve) => setTimeout(resolve, 0));
  const to = (path: string) => http.expectOne((request) => request.url.endsWith(path));

  beforeEach(() => {
    localStorage.clear();
    get = vi.fn(async () => credential);
    create = vi.fn(async () => credential);
    Object.defineProperty(navigator, 'credentials', { configurable: true, value: { get, create } });
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    passkeys = TestBed.inject(PasskeyService);
  });

  afterEach(() => http.verify());

  it('signs in: asks for a challenge, lets the device sign it, and keeps the tokens', async () => {
    // A token left over must not go with either request.
    localStorage.setItem(TOKEN_KEY, 'stale');
    const signing = passkeys.signIn();
    const options = to('/auth/passkeys/login-options');
    expect(options.request.headers.has('Authorization')).toBe(false);
    options.flush({ requestId: 'r1', optionsJson: '{"challenge":"AQID"}' });
    await settle();

    const login = to('/auth/passkeys/login');
    expect(login.request.headers.has('Authorization')).toBe(false);
    expect(login.request.body.requestId).toBe('r1');
    expect(JSON.parse(login.request.body.credentialJson).response.signature).toBe('BA');
    login.flush({ userId: 'u1', email: 'a@b.c', token: 'new', refreshToken: 'r', expiresAt: '' });
    await signing;

    expect(localStorage.getItem(TOKEN_KEY)).toBe('new');
    expect(new Uint8Array(get.mock.calls[0][0].publicKey.challenge)).toEqual(new Uint8Array([1, 2, 3]));
  });

  it('says a closed prompt is a cancellation, and sends nothing more', async () => {
    get.mockRejectedValue(new DOMException('no', 'NotAllowedError'));

    const signing = passkeys.signIn();
    to('/auth/passkeys/login-options').flush({ requestId: 'r1', optionsJson: '{"challenge":"AQID"}' });

    await expect(signing).rejects.toBeInstanceOf(PasskeyCancelled);
  });

  it('adds a device: sends the new credential and the name under the request id', async () => {
    localStorage.setItem(TOKEN_KEY, 'mine');
    create.mockResolvedValue({ ...credential, response: { clientDataJSON: bytes(2), attestationObject: bytes(9) } });

    const adding = passkeys.add('password', 'Telefon');
    to('/auth/passkeys/creation-options').flush({ requestId: 'r3', optionsJson: '{"challenge":"AQID","user":{"id":"AQ"}}' });
    await settle();

    const request = http.expectOne((candidate) => candidate.method === 'POST' && candidate.url.endsWith('/auth/passkeys'));
    expect(request.request.headers.get('Authorization')).toBe('Bearer mine');
    expect(request.request.body).toMatchObject({ requestId: 'r3', name: 'Telefon' });
    expect(JSON.parse(request.request.body.credentialJson).response.attestationObject).toBe('CQ');
    request.flush({ id: 'abc', name: 'Telefon', createdAt: '' });
    await adding;
  });

  it('removes a device by its id', () => {
    passkeys.remove('a_b-c').subscribe();

    http.expectOne((candidate) => candidate.method === 'DELETE' && candidate.url.endsWith('/auth/passkeys/a_b-c')).flush(null);
  });

  it('shows no prompt and sends nothing once the attempt is given up', async () => {
    const attempt = new AbortController();
    const signing = passkeys.signIn(attempt.signal);
    attempt.abort();
    to('/auth/passkeys/login-options').flush({ requestId: 'r1', optionsJson: '{"challenge":"AQID"}' });

    await expect(signing).rejects.toBeInstanceOf(PasskeyAbandoned);
    expect(get).not.toHaveBeenCalled();
  });

  it('adds a device with the account token, and says when the device is already added', async () => {
    localStorage.setItem(TOKEN_KEY, 'mine');
    create.mockRejectedValue(new DOMException('again', 'InvalidStateError'));

    const adding = passkeys.add('password', 'Telefon');
    const options = to('/auth/passkeys/creation-options');
    expect(options.request.headers.get('Authorization')).toBe('Bearer mine');
    options.flush({ requestId: 'r2', optionsJson: '{"challenge":"AQID","user":{"id":"AQ"}}' });

    await expect(adding).rejects.toBeInstanceOf(PasskeyAlreadyAdded);
  });
});
