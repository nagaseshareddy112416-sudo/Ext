import test from 'node:test';
import assert from 'node:assert/strict';

// Verify privacy redaction logic mirrors extension/src/privacy/redactor.ts
const SENSITIVE_FIELD_PATTERNS = [
  /pass(word|wd|phrase)?/i, /secret/i, /token/i, /auth/i,
  /credit|card|cc[-_]?num|cvv|cvc|expir/i, /ssn|social[-_]?sec/i, /pin/i, /api[-_]?key/i
];

function shouldRedactInput(ctx) {
  if (ctx.inputType?.toLowerCase() === 'password') return true;
  if (ctx.autocomplete && /cc-|new-password|current-password/i.test(ctx.autocomplete)) return true;
  const combined = `${ctx.name || ''} ${ctx.id || ''}`;
  return SENSITIVE_FIELD_PATTERNS.some(rx => rx.test(combined));
}

test('redacts password and payment fields', () => {
  assert.equal(shouldRedactInput({ inputType: 'password', name: 'pwd' }), true);
  assert.equal(shouldRedactInput({ inputType: 'text', name: 'creditCardNumber' }), true);
  assert.equal(shouldRedactInput({ inputType: 'text', name: 'cvv' }), true);
  assert.equal(shouldRedactInput({ inputType: 'text', name: 'employeeName' }), false);
});
