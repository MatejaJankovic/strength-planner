import { tonnageLabel } from './tonnage';

describe('tonnageLabel', () => {
  it('zaokružuje na kilogram i odvaja hiljade tačkom', () => {
    expect(tonnageLabel(950)).toBe('950 kg');
    expect(tonnageLabel(4380.4)).toBe('4.380 kg');
    expect(tonnageLabel(1234567)).toBe('1.234.567 kg');
  });
});
