import { commitNumber } from './number-field';

const repsUpTo12 = (typed: number) => Math.min(Math.max(Math.round(typed), 1), 12);

function field(value: string): HTMLInputElement {
  const input = document.createElement('input');
  input.type = 'text';
  input.value = value;
  return input;
}

describe('commitNumber', () => {
  it('keeps the current value when the field is emptied, instead of reading it as zero', () => {
    const input = field('');

    expect(commitNumber(input.value, 8, repsUpTo12, input)).toBe(8);
    expect(input.value).toBe('8');
  });

  it('keeps the current value for something that is not a number', () => {
    expect(commitNumber('abc', 8, repsUpTo12)).toBe(8);
    expect(commitNumber('   ', 8, repsUpTo12)).toBe(8);
  });

  it('writes the clamped value back, also when the model already held it', () => {
    const input = field('30');

    expect(commitNumber(input.value, 12, repsUpTo12, input)).toBe(12);
    expect(input.value).toBe('12');
  });

  it('reads a decimal comma', () => {
    expect(commitNumber('77,5', 0, (typed) => typed)).toBe(77.5);
  });

  it('shows the value the way the screen wants it', () => {
    const input = field('0');

    commitNumber(input.value, 5, (typed) => Math.max(typed, 0), input, (value) => (value ? String(value) : ''));

    expect(input.value).toBe('');
  });
});
