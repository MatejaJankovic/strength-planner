import { decimalLabel, formatKg } from './decimal';
import { DecimalLabelPipe, KgPipe } from './number-pipes';

describe('decimalLabel', () => {
  it('piše najviše jednu decimalu, sa zarezom, a ceo broj bez nje', () => {
    expect([100, 106.25, 99.96, 0.04, -5.5].map(decimalLabel)).toEqual(['100', '106,3', '100', '0', '-5,5']);
  });
});

describe('formatKg', () => {
  it('čuva obe decimale težine, a hiljade odvaja tačkom', () => {
    expect([77.5, 81.25, 80, 1000, 7628.5, 1234567.891, -2.5].map(formatKg)).toEqual([
      '77,5',
      '81,25',
      '80',
      '1.000',
      '7.628,5',
      '1.234.567,89',
      '-2,5',
    ]);
  });
});

describe('oznake u šablonu', () => {
  it('kg dodaje jedinicu, a decimal prima broj decimala', () => {
    expect(new KgPipe().transform(1.25)).toBe('1,25 kg');
    expect(new DecimalLabelPipe().transform(0.426)).toBe('0,4');
    expect(new DecimalLabelPipe().transform(0.426, 2)).toBe('0,43');
  });
});
