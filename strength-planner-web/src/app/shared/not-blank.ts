import { AbstractControl, ValidationErrors } from '@angular/forms';

/**
 * Obavezno polje koje ne prima samo razmake. `Validators.required` gleda dužinu, pa tri razmaka prolaze, a server ih
 * odbija. Greška je ista (`required`), da važi postojeća poruka uz polje.
 */
export function notBlank(control: AbstractControl): ValidationErrors | null {
  return String(control.value ?? '').trim() ? null : { required: true };
}
