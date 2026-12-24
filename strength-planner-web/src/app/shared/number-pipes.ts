import { Pipe, PipeTransform } from '@angular/core';
import { formatKg, numberLabel } from './decimal';

/** `{{ 77.5 | kg }}` je „77,5 kg“. */
@Pipe({ name: 'kg' })
export class KgPipe implements PipeTransform {
  transform(value: number): string {
    return `${formatKg(value)} kg`;
  }
}

/** `{{ 106.25 | decimal }}` je „106,3“; broj decimala je najveći, a ne obavezan. */
@Pipe({ name: 'decimal' })
export class DecimalLabelPipe implements PipeTransform {
  transform(value: number, maxDecimals = 1): string {
    return numberLabel(value, maxDecimals);
  }
}
