import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { of, throwError } from 'rxjs';
import { PasskeyCancelled, PasskeyService } from '../../core/auth/passkey.service';
import { PasskeyCard } from './passkey-card';

describe('PasskeyCard', () => {
  const device = { id: 'abc', name: 'Telefon', createdAt: '2026-12-03T10:00:00Z' };
  let passkeys: {
    supported: ReturnType<typeof vi.fn>;
    list: ReturnType<typeof vi.fn>;
    add: ReturnType<typeof vi.fn>;
    remove: ReturnType<typeof vi.fn>;
  };
  let fixture: ComponentFixture<PasskeyCard>;

  const settle = () => new Promise<void>((resolve) => setTimeout(resolve, 0));
  const text = () => {
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');
  };
  const component = () =>
    fixture.componentInstance as unknown as {
      form: { setValue(value: object): void; controls: { currentPassword: { value: string } } };
      add(): Promise<void>;
      remove(d: typeof device): void;
    };

  function open(supported = true): void {
    passkeys = {
      supported: vi.fn(() => supported),
      list: vi.fn(() => of([device])),
      add: vi.fn(async () => device),
      remove: vi.fn(() => of(undefined)),
    };
    TestBed.configureTestingModule({ providers: [{ provide: PasskeyService, useValue: passkeys }] });
    fixture = TestBed.createComponent(PasskeyCard);
  }

  it('lists the devices of the account', () => {
    open();

    expect(text()).toContain('Telefon');
    expect(text()).toContain('3. 12. 2026.');
  });

  it('adds this device with the password, which does not stay in the form', async () => {
    open();
    component().form.setValue({ name: ' Moj telefon ', currentPassword: 'lozinka' });

    await component().add();

    expect(passkeys.add).toHaveBeenCalledWith('lozinka', 'Moj telefon', expect.any(AbortSignal));
    expect(component().form.controls.currentPassword.value).toBe('');
    expect(passkeys.list).toHaveBeenCalledTimes(2);
  });

  it('asks for the password before anything', async () => {
    open();

    await component().add();

    expect(passkeys.add).not.toHaveBeenCalled();
    expect(text()).toContain('Unesi lozinku.');
  });

  it('says calmly that the device did not answer, and says what the server refused', async () => {
    open();
    component().form.setValue({ name: 'x', currentPassword: 'lozinka' });
    passkeys.add.mockRejectedValue(new PasskeyCancelled());
    await component().add();
    expect(text()).toContain('ništa nije dodato');
    expect((fixture.nativeElement as HTMLElement).querySelector('.alert--error')).toBeNull();

    passkeys.add.mockRejectedValue(new HttpErrorResponse({ status: 400, error: { errors: ['Lozinka nije tačna.'] } }));
    await component().add();

    expect(text()).toContain('Lozinka nije tačna.');
  });

  it('removes a device only on the second tap', async () => {
    open();

    component().remove(device);
    expect(passkeys.remove).not.toHaveBeenCalled();
    expect(text()).toContain('Potvrdi brisanje');

    component().remove(device);
    await settle();
    expect(passkeys.remove).toHaveBeenCalledWith('abc');
  });

  it('sends the form and the delete button from the screen itself', async () => {
    open();
    fixture.detectChanges();
    const page = fixture.nativeElement as HTMLElement;
    component().form.setValue({ name: 'x', currentPassword: 'lozinka' });

    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    await settle();
    const remove = page.querySelector<HTMLButtonElement>('.device__remove')!;
    expect(remove.getAttribute('aria-label')).toBe('Obriši uređaj Telefon');
    remove.click();
    fixture.detectChanges();
    remove.click();

    expect(passkeys.add).toHaveBeenCalled();
    expect(passkeys.remove).toHaveBeenCalledWith('abc');
  });

  it('takes a device already removed elsewhere as removed, and reads the list again', () => {
    open();
    passkeys.remove.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 404, error: { title: 'Not Found' } })));

    component().remove(device);
    component().remove(device);

    expect(text()).toContain('Uređaj je već obrisan.');
    expect(passkeys.list).toHaveBeenCalledTimes(2);
  });

  it('gives the prompt up when the screen is left', async () => {
    open();
    let signal: AbortSignal | undefined;
    passkeys.add.mockImplementation((_password: string, _name: string, given: AbortSignal) => {
      signal = given;
      return new Promise(() => undefined);
    });
    component().form.setValue({ name: 'x', currentPassword: 'lozinka' });
    void component().add();

    fixture.destroy();

    expect(signal?.aborted).toBe(true);
  });

  it('says so when the browser cannot use passkeys', () => {
    open(false);

    expect(text()).toContain('Ovaj pregledač ne podržava');
    expect((fixture.nativeElement as HTMLElement).querySelector('form')).toBeNull();
  });
});
