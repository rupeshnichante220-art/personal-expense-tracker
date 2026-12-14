import { describe, expect, it } from 'vitest';
import { validateConfirmPassword, validateEmail, validateFullName, validatePassword } from './auth-rules';

describe('validateFullName', () => {
  it('requires a value', () => expect(validateFullName('   ')).toBe('Full name is required.'));
  it('accepts 100 characters', () => expect(validateFullName('a'.repeat(100))).toBeNull());
  it('rejects 101 characters', () => expect(validateFullName('a'.repeat(101))).toContain('at most 100'));
  it('rejects control characters', () => expect(validateFullName('Ann\u0007')).toContain('invalid'));
  it('accepts unicode names', () => expect(validateFullName('Zoë Müller')).toBeNull());
});

describe('validateEmail', () => {
  it('requires a value', () => expect(validateEmail('')).toBe('Email is required.'));
  it.each(['plain', 'a@b', 'a@@b.com', 'a b@c.com', '@c.com', 'a@c..com'])('rejects %s', (v) =>
    expect(validateEmail(v)).toBe('Enter a valid email address.'));
  it.each(['a@b.co', 'first.last+tag@example.com'])('accepts %s', (v) => expect(validateEmail(v)).toBeNull());
  it('rejects over 254 characters', () => expect(validateEmail('a'.repeat(250) + '@b.co')).toContain('at most 254'));
  it('trims surrounding spaces', () => expect(validateEmail('  a@b.co  ')).toBeNull());
});

describe('validatePassword', () => {
  it('requires a value', () => expect(validatePassword('')).toBe('Password is required.'));
  it('rejects 7 characters', () => expect(validatePassword('abcde1!')).toContain('at least 8'));
  it('accepts 8 characters', () => expect(validatePassword('abcdefg1')).toBeNull());
  it('accepts 128 and rejects 129', () => {
    expect(validatePassword('a1' + 'x'.repeat(126))).toBeNull();
    expect(validatePassword('a1' + 'x'.repeat(127))).toContain('at most 128');
  });
  it('needs a letter', () => expect(validatePassword('12345678')).toBe('Password must include at least one letter.'));
  it('needs a number', () => expect(validatePassword('abcdefgh')).toBe('Password must include at least one number.'));
  it('allows spaces and symbols and does not trim', () => expect(validatePassword('  a1 !  ')).toBeNull());
});

describe('validateConfirmPassword', () => {
  it('requires a value', () => expect(validateConfirmPassword('', 'abc12345')).toBe('Confirm password is required.'));
  it('must match', () => expect(validateConfirmPassword('abc12346', 'abc12345')).toBe('Passwords do not match.'));
  it('passes when equal', () => expect(validateConfirmPassword('abc12345', 'abc12345')).toBeNull());
});
