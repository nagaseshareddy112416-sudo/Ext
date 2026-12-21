const SENSITIVE_FIELD_PATTERNS = [
  /pass(word|wd|phrase)?/i,
  /secret/i,
  /token/i,
  /auth/i,
  /credit|card|cc[-_]?num|cvv|cvc|expir/i,
  /ssn|social[-_]?sec/i,
  /pin/i,
  /api[-_]?key/i
];

const SENSITIVE_HEADER_KEYS = new Set([
  'authorization',
  'cookie',
  'set-cookie',
  'x-api-key',
  'x-auth-token',
  'proxy-authorization'
]);

export interface ElementRedactionContext {
  inputType?: string;
  name?: string;
  id?: string;
  autocomplete?: string;
  customRules?: string[];
}

export function shouldRedactInput(ctx: ElementRedactionContext): boolean {
  if (ctx.inputType?.toLowerCase() === 'password') return true;
  if (ctx.autocomplete && /cc-|new-password|current-password/i.test(ctx.autocomplete)) return true;

  const combined = `${ctx.name || ''} ${ctx.id || ''}`;
  if (SENSITIVE_FIELD_PATTERNS.some(rx => rx.test(combined))) return true;

  if (ctx.customRules && ctx.customRules.length > 0) {
    return ctx.customRules.some(rule => {
      const clean = rule.trim().toLowerCase();
      return clean.length > 0 && combined.toLowerCase().includes(clean);
    });
  }
  return false;
}

export function redactHeaders(headers: Record<string, string> | undefined): Record<string, string> | undefined {
  if (!headers) return undefined;
  const out: Record<string, string> = {};
  for (const [k, v] of Object.entries(headers)) {
    out[k] = SENSITIVE_HEADER_KEYS.has(k.toLowerCase()) ? '[REDACTED]' : v;
  }
  return out;
}

export function redactJsonString(raw: string | undefined, maxLen = 1024): string | undefined {
  if (!raw) return undefined;
  let scrubbed = raw.replace(
    /("(?:password|token|secret|accessToken|refreshToken|authorization|apiKey|creditCard|cvv)"\s*:\s*)"[^"]*"/gi,
    '$1"[REDACTED]"'
  );
  if (scrubbed.length > maxLen) {
    scrubbed = scrubbed.slice(0, maxLen) + '... (truncated)';
  }
  return scrubbed;
}
