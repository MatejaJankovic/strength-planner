import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { of } from 'rxjs';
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
    expect(text()).toContain('3.12.2026.');
  });

  it('adds this device with the password, which does not stay in the form', async () => {
    open();
    component().form.setValue({ name: ' Moj telefon ', currentPassword: 'lozinka' });

    await component().add();

    expect(passkeys.add).toHaveBeenCalledWith('lozinka', 'Moj telefon');
    expect(component().form.controls.currentPassword.value).toBe('');
    expect(passkeys.list).toHaveBeenCalledTimes(2);
  });

  it('asks for the password before anything', async () => {
    open();

    await component().add();

    expect(passkeys.add).not.toHaveBeenCalled();
    expect(text()).toContain('Unesi lozinku.');
  });

  it('says nothing when the lifter closes the prompt, and says what the server refused', async () => {
    open();
    component().form.setValue({ name: 'x', currentPassword: 'lozinka' });
    passkeys.add.mockRejectedValue(new PasskeyCancelled());
    await component().add();
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('.alert')).toBeNull();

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

  it('says so when the browser cannot use passkeys', () => {
    open(false);

    expect(text()).toContain('Ovaj pregledač ne podržava');
    expect((fixture.nativeElement as HTMLElement).querySelector('form')).toBeNull();
  });
});
