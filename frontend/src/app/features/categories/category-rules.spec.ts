import { describe, expect, it } from 'vitest';
import { validateCategoryName } from './category-rules';

describe('validateCategoryName', () => {
  it.each(['', '   ', '\t'])('requires a name (%j)', (v) => expect(validateCategoryName(v)).toBe('Category name is required.'));
  it('accepts 1 and 50 characters, rejects 51', () => {
    expect(validateCategoryName('a')).toBeNull();
    expect(validateCategoryName('a'.repeat(50))).toBeNull();
    expect(validateCategoryName('a'.repeat(51))).toContain('at most 50');
  });
  it('trims before counting', () => expect(validateCategoryName('  ' + 'a'.repeat(50) + '  ')).toBeNull());
  it('counts emoji as one character each', () => {
    expect(validateCategoryName('😀'.repeat(50))).toBeNull();
    expect(validateCategoryName('😀'.repeat(51))).not.toBeNull();
  });
  it('rejects control characters', () => expect(validateCategoryName('a\u0007b')).toContain('invalid'));
  it('allows other scripts, punctuation, markup text', () => {
    for (const v of ['食べ物', 'Food & Drink', '<b>x</b>']) expect(validateCategoryName(v)).toBeNull();
  });
});
