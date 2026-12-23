import { decimalLabel } from './decimal';

describe('decimalLabel', () => {
  it('piše najviše jednu decimalu, sa zarezom, a ceo broj bez nje', () => {
    expect([100, 106.25, 99.96, 0.04, -5.5].map(decimalLabel)).toEqual(['100', '106,3', '100', '0', '-5,5']);
  });
});
