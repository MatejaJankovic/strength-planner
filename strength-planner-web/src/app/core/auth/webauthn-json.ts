/**
 * Between the JSON the server speaks and the objects the browser's WebAuthn takes and returns. Written here rather
 * than relying on `parseCreationOptionsFromJSON` and `toJSON`, which older phones lack and some password managers
 * break.
 */

export function base64UrlToBytes(text: string): ArrayBuffer {
  const base64 = text.replace(/-/g, '+').replace(/_/g, '/');
  const binary = atob(base64.padEnd(Math.ceil(base64.length / 4) * 4, '='));
  return Uint8Array.from(binary, (character) => character.charCodeAt(0)).buffer;
}

export function bytesToBase64Url(bytes: ArrayBuffer): string {
  let binary = '';
  for (const byte of new Uint8Array(bytes)) {
    binary += String.fromCharCode(byte);
  }

  return btoa(binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
}

interface DescriptorJson {
  id: string;
}

export function requestOptionsFromJson(json: string): PublicKeyCredentialRequestOptions {
  const options = JSON.parse(json) as Record<string, unknown> & {
    challenge: string;
    allowCredentials?: DescriptorJson[];
  };

  return {
    ...options,
    challenge: base64UrlToBytes(options.challenge),
    allowCredentials: descriptors(options.allowCredentials),
  } as unknown as PublicKeyCredentialRequestOptions;
}

export function creationOptionsFromJson(json: string): PublicKeyCredentialCreationOptions {
  const options = JSON.parse(json) as Record<string, unknown> & {
    challenge: string;
    user: { id: string };
    excludeCredentials?: DescriptorJson[];
  };

  return {
    ...options,
    challenge: base64UrlToBytes(options.challenge),
    user: { ...options.user, id: base64UrlToBytes(options.user.id) },
    excludeCredentials: descriptors(options.excludeCredentials),
  } as unknown as PublicKeyCredentialCreationOptions;
}

function descriptors(list: DescriptorJson[] | undefined): unknown[] | undefined {
  return list?.map((descriptor) => ({ ...descriptor, id: base64UrlToBytes(descriptor.id) }));
}

/** The credential the browser returned, as the JSON the server reads. */
export function credentialToJson(credential: PublicKeyCredential): string {
  const response = credential.response as AuthenticatorAttestationResponse & AuthenticatorAssertionResponse;
  const answer: Record<string, unknown> = {
    clientDataJSON: bytesToBase64Url(response.clientDataJSON),
  };

  if (response.attestationObject) {
    answer['attestationObject'] = bytesToBase64Url(response.attestationObject);
    answer['transports'] = response.getTransports?.() ?? [];
  } else {
    answer['authenticatorData'] = bytesToBase64Url(response.authenticatorData);
    answer['signature'] = bytesToBase64Url(response.signature);
    answer['userHandle'] = response.userHandle ? bytesToBase64Url(response.userHandle) : null;
  }

  return JSON.stringify({
    id: credential.id,
    rawId: bytesToBase64Url(credential.rawId),
    type: credential.type,
    authenticatorAttachment: credential.authenticatorAttachment ?? undefined,
    clientExtensionResults: credential.getClientExtensionResults(),
    response: answer,
  });
}
