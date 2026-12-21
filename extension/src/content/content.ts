import { shouldRedactInput } from '../privacy/redactor';

if (!(window as any).__reproduceContentLoaded) {
(window as any).__reproduceContentLoaded = true;

let isRecording = false;
let stepCounter = 0;
let startTime = Date.now();

function safeSendMessage(message: unknown) {
  try {
    if (!chrome.runtime?.id) {
      isRecording = false;
      return;
    }
    chrome.runtime.sendMessage(message).catch(() => {});
  } catch {
    isRecording = false;
  }
}

// Inject page-world hook only when recording starts (keeps idle pages clean)
function injectPageHook() {
  if (!chrome.runtime?.id) return;
  if (document.getElementById('reproduce-page-hook-script')) return;
  try {
    const s = document.createElement('script');
    s.id = 'reproduce-page-hook-script';
    s.src = chrome.runtime.getURL('page-hook.js');
    (document.head || document.documentElement).appendChild(s);
  } catch {
    isRecording = false;
  }
}

function getSelectors(el: HTMLElement): {
  dataTestId?: string;
  accessibleLabel?: string;
  targetSelector: string;
  fallbackSelectors: string[];
} {
  const dataTestId = el.getAttribute('data-testid') || el.getAttribute('data-test-id') || undefined;
  const ariaLabel = el.getAttribute('aria-label') || undefined;
  let labelText = ariaLabel;
  if (!labelText && el.id) {
    const lbl = document.querySelector(`label[for="${CSS.escape(el.id)}"]`);
    if (lbl?.textContent) labelText = lbl.textContent.trim();
  }

  const fallbacks: string[] = [];
  if (el.id) fallbacks.push(`#${CSS.escape(el.id)}`);
  const name = el.getAttribute('name');
  if (name) fallbacks.push(`${el.tagName.toLowerCase()}[name="${CSS.escape(name)}"]`);
  if (dataTestId) fallbacks.unshift(`[data-testid="${CSS.escape(dataTestId)}"]`);

  const targetSelector = fallbacks[0] || buildCssPath(el);
  return { dataTestId, accessibleLabel: labelText, targetSelector, fallbackSelectors: fallbacks.slice(1) };
}

function buildCssPath(el: HTMLElement): string {
  const parts: string[] = [];
  let cur: HTMLElement | null = el;
  while (cur && cur.nodeType === Node.ELEMENT_NODE && parts.length < 4) {
    let sel = cur.tagName.toLowerCase();
    if (cur.id) {
      parts.unshift(`#${CSS.escape(cur.id)}`);
      break;
    }
    const parent = cur.parentElement;
    if (parent) {
      const siblings = Array.from(parent.children).filter(c => c.tagName === cur!.tagName);
      if (siblings.length > 1) sel += `:nth-of-type(${siblings.indexOf(cur) + 1})`;
    }
    parts.unshift(sel);
    cur = parent;
  }
  return parts.join(' > ');
}

function emitStep(actionType: number, description: string, el?: HTMLElement, rawValue?: string) {
  if (!isRecording) return;
  stepCounter++;
  const sel = el ? getSelectors(el) : { targetSelector: '' };
  const redacted = el instanceof HTMLInputElement || el instanceof HTMLTextAreaElement
    ? shouldRedactInput({
        inputType: (el as HTMLInputElement).type,
        name: el.name,
        id: el.id,
        autocomplete: el.getAttribute('autocomplete') || undefined
      })
    : false;

  safeSendMessage({
    type: 'REPRO_EVENT',
    kind: 'step',
    payload: {
      stepOrder: stepCounter,
      actionType,
      description,
      pageUrl: location.href,
      targetSelector: sel.targetSelector,
      dataTestId: sel.dataTestId,
      accessibleLabel: sel.accessibleLabel,
      fallbackSelectors: (sel as any).fallbackSelectors || [],
      elementTag: el?.tagName.toLowerCase(),
      inputValue: redacted ? '[REDACTED]' : rawValue,
      isRedacted: redacted,
      recordedAt: new Date().toISOString(),
      elapsedMs: Date.now() - startTime
    }
  });
}

// Listen for page-world network & console events
window.addEventListener('message', ev => {
  if (ev.source !== window || ev.data?.source !== 'reproduce-page-hook') return;
  if (!isRecording) return;
  safeSendMessage({
    type: 'REPRO_EVENT',
    kind: ev.data.kind,
    payload: ev.data.payload
  });
});

// DOM Listeners (lightweight, non-blocking)
document.addEventListener('click', ev => {
  if (!isRecording) return;
  const target = (ev.target as HTMLElement)?.closest('button, a, input, select, [role="button"]') as HTMLElement | null;
  if (!target) return;
  const label = target.getAttribute('aria-label') || target.textContent?.trim().slice(0, 40) || target.tagName.toLowerCase();
  emitStep(2, `Click "${label}"`, target);
}, true);

document.addEventListener('change', ev => {
  if (!isRecording) return;
  const el = ev.target as HTMLElement;
  if (el instanceof HTMLInputElement || el instanceof HTMLTextAreaElement) {
    const label = el.name || el.id || el.placeholder || 'input';
    emitStep(3, `Enter value in ${label}`, el, el.value);
  } else if (el instanceof HTMLSelectElement) {
    emitStep(4, `Select "${el.value}" in ${el.name || el.id || 'dropdown'}`, el, el.value);
  }
}, true);

document.addEventListener('submit', ev => {
  if (!isRecording) return;
  const form = ev.target as HTMLFormElement;
  emitStep(5, `Submit form ${form.id || form.action || ''}`.trim(), form);
}, true);

// Sync recording state and handle Fill Tools / Manual Form Helpers from side panel
chrome.runtime.onMessage.addListener((msg, _sender, sendResponse) => {
  if (msg.type === 'REPRO_STATE_SYNC') {
    isRecording = msg.state === 'recording';
    if (isRecording) injectPageHook();
    if (msg.stepCounter !== undefined) stepCounter = msg.stepCounter;
    if (msg.startTime) startTime = msg.startTime;
    sendResponse({ ok: true });
    return;
  }

  if (msg.type === 'REPRO_FILL_FORM') {
    const mode = msg.mode as 'realistic' | 'tricky';
    const filled = fillPageFormInputs(mode);
    sendResponse({ ok: true, filled });
    return;
  }
});

function setNativeValue(el: HTMLInputElement | HTMLTextAreaElement, value: string) {
  const proto = el instanceof HTMLTextAreaElement ? HTMLTextAreaElement.prototype : HTMLInputElement.prototype;
  const setter = Object.getOwnPropertyDescriptor(proto, 'value')?.set;
  if (setter) setter.call(el, value);
  else el.value = value;
  el.dispatchEvent(new Event('input', { bubbles: true }));
  el.dispatchEvent(new Event('change', { bubbles: true }));
}

function fillPageFormInputs(mode: 'realistic' | 'tricky'): number {
  const realisticNames = ['Aarav Mehta', 'Sneha Kulkarni', 'Rohan Patil', 'Priya Nair'];
  const pick = realisticNames[Math.floor(Math.random() * realisticNames.length)];
  const inputs = Array.from(document.querySelectorAll<HTMLInputElement | HTMLTextAreaElement>('input, textarea'))
    .filter(el => !el.disabled && !el.readOnly && el.type !== 'hidden' && el.type !== 'password' && el.type !== 'submit' && el.type !== 'button' && el.offsetParent !== null);

  let count = 0;
  for (const el of inputs) {
    const hint = `${el.name} ${el.id} ${el.placeholder} ${el.type}`.toLowerCase();
    let val = '';
    if (mode === 'realistic') {
      if (hint.includes('email')) val = `${pick.split(' ')[0].toLowerCase()}@acme.example`;
      else if (hint.includes('phone') || hint.includes('tel') || hint.includes('mobile')) val = `98${Math.floor(10000000 + Math.random() * 89999999)}`;
      else if (el.type === 'number') val = '42';
      else if (el.type === 'date') val = '2026-11-27';
      else val = pick;
    } else {
      if (hint.includes('email')) val = 'invalid-email@@example';
      else if (hint.includes('phone') || hint.includes('tel') || hint.includes('mobile')) val = '-999abc';
      else if (el.type === 'number') val = '-999';
      else if (el.type === 'date') val = '2026-02-30';
      else val = "Sinéad O'Brien <script>/*probe*/</script>";
    }
    setNativeValue(el, val);
    count++;
  }
  return count;
}

try {
  if (chrome.runtime?.id) {
    chrome.runtime.sendMessage({ type: 'REPRO_GET_STATE' }).then(res => {
      if (res) {
        isRecording = res.state === 'recording';
        if (isRecording) injectPageHook();
        stepCounter = res.stepCount || 0;
        startTime = res.startedAtMs || Date.now();
      }
    }).catch(() => {});
  }
} catch { /* extension context invalidated */ }
}
