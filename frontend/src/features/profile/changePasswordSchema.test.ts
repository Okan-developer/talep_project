import { describe, expect, it } from 'vitest';
import { changePasswordSchema, passwordLength } from './changePasswordSchema';

function errorsOf(newPassword: string, confirmation = newPassword, current = 'Eski.Parola1') {
  const result = changePasswordSchema.safeParse({
    currentPassword: current,
    newPassword,
    newPasswordConfirmation: confirmation,
  });
  return result.success
    ? {}
    : Object.fromEntries(result.error.issues.map((issue) => [issue.path.join('.'), issue.message]));
}

describe('changePasswordSchema (spec 0007, R-4 / AC-5)', () => {
  it.each([
    [9, false],
    [10, true],
    [128, true],
    [129, false],
  ])('a new password of %i characters is valid: %s', (length, valid) => {
    expect(Object.keys(errorsOf('a'.repeat(length))).length === 0).toBe(valid);
  });

  it('counts Turkish letters as one, precomposed or decomposed (G2)', () => {
    expect(passwordLength('çşğİıöüÇŞĞ')).toBe(10);
    expect(passwordLength('ç')).toBe(1);
    expect(errorsOf('çşğİıöüÇŞĞ')).toEqual({});
    expect(errorsOf('çşğİıöüÇŞ')).toEqual({ newPassword: 'En az 10 karakter olmalıdır.' });
  });

  it('keeps spaces as characters, refuses a password of only spaces (G2)', () => {
    expect(errorsOf('  abcdef  ')).toEqual({});
    expect(errorsOf(' '.repeat(10))).toEqual({
      newPassword: 'Parola yalnızca boşluktan oluşamaz.',
    });
  });

  it('requires every field and a matching confirmation', () => {
    expect(errorsOf('', '', '')).toEqual({
      currentPassword: 'Bu alan zorunludur.',
      newPassword: 'Bu alan zorunludur.',
      newPasswordConfirmation: 'Bu alan zorunludur.',
    });
    expect(errorsOf('yeni-parola-1', 'yeni-parola-2')).toEqual({
      newPasswordConfirmation: 'Yeni parola ile tekrarı aynı değil.',
    });
    expect(errorsOf('a'.repeat(129))).toEqual({ newPassword: 'En fazla 128 karakter olabilir.' });
  });
});
