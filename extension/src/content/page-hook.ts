// Page-world instrumentation injected by content script (respects CORS & MV3 boundaries)
(function () {
  if ((window as any).__reproduceHookInstalled) return;
  (window as any).__reproduceHookInstalled = true;

  const post = (kind: string, payload: unknown) => {
    window.postMessage({ source: 'reproduce-page-hook', kind, payload }, '*');
  };

  // Console error, warn & unhandled rejection capture
  const origConsoleError = console.error;
  console.error = function (...args: unknown[]) {
    try {
      post('console', {
        level: 'error',
        message: args.map(a => (typeof a === 'string' ? a : JSON.stringify(a))).join(' '),
        timestamp: new Date().toISOString()
      });
    } catch { /* ignore serialization failure */ }
    return origConsoleError.apply(console, args);
  };

  const origConsoleWarn = console.warn;
  console.warn = function (...args: unknown[]) {
    try {
      post('console', {
        level: 'warn',
        message: args.map(a => (typeof a === 'string' ? a : JSON.stringify(a))).join(' '),
        timestamp: new Date().toISOString()
      });
    } catch { /* ignore serialization failure */ }
    return origConsoleWarn.apply(console, args);
  };

  window.addEventListener('error', ev => {
    post('console', {
      level: 'error',
      message: ev.message || 'Uncaught script error',
      sourceUrl: ev.filename,
      lineNumber: ev.lineno,
      columnNumber: ev.colno,
      stackTrace: ev.error?.stack,
      timestamp: new Date().toISOString()
    });
  });

  window.addEventListener('unhandledrejection', ev => {
    post('console', {
      level: 'unhandledrejection',
      message: String(ev.reason?.message || ev.reason || 'Unhandled Promise rejection'),
      stackTrace: ev.reason?.stack,
      timestamp: new Date().toISOString()
    });
  });

  // Fetch instrumentation
  const origFetch = window.fetch;
  window.fetch = async function (input: RequestInfo | URL, init?: RequestInit): Promise<Response> {
    const start = performance.now();
    const url = typeof input === 'string' ? input : input instanceof URL ? input.href : input.url;
    const method = (init?.method || (typeof input !== 'string' && !(input instanceof URL) ? input.method : 'GET') || 'GET').toUpperCase();

    try {
      const resp = await origFetch.apply(this, [input, init]);
      const durationMs = Math.round(performance.now() - start);
      const isOpaque = resp.type === 'opaque';
      let responseBodySnippet: string | undefined;
      let responseBodyUnavailable = isOpaque;

      if (!isOpaque && resp.status >= 400) {
        try {
          const clone = resp.clone();
          const text = await clone.text();
          responseBodySnippet = text.slice(0, 1024);
        } catch {
          responseBodyUnavailable = true;
        }
      }

      post('network', {
        method,
        url,
        statusCode: resp.status,
        isFailure: resp.status >= 400,
        durationMs,
        responseBodySnippet,
        responseBodyUnavailable,
        timestamp: new Date().toISOString()
      });
      return resp;
    } catch (err: any) {
      post('network', {
        method,
        url,
        statusCode: null,
        isFailure: true,
        failureReason: err?.message || 'Network request failed',
        durationMs: Math.round(performance.now() - start),
        responseBodyUnavailable: true,
        timestamp: new Date().toISOString()
      });
      throw err;
    }
  };

  // XHR instrumentation
  const origOpen = XMLHttpRequest.prototype.open;
  const origSend = XMLHttpRequest.prototype.send;
  XMLHttpRequest.prototype.open = function (method: string, url: string | URL) {
    (this as any).__reproMeta = { method: method.toUpperCase(), url: String(url) };
    return origOpen.apply(this, arguments as any);
  };
  XMLHttpRequest.prototype.send = function () {
    const meta = (this as any).__reproMeta || { method: 'GET', url: '' };
    const start = performance.now();
    this.addEventListener('loadend', () => {
      post('network', {
        method: meta.method,
        url: meta.url,
        statusCode: this.status || null,
        isFailure: this.status === 0 || this.status >= 400,
        failureReason: this.status === 0 ? 'Network/CORS failure' : undefined,
        durationMs: Math.round(performance.now() - start),
        responseBodyUnavailable: this.responseType !== '' && this.responseType !== 'text',
        timestamp: new Date().toISOString()
      });
    });
    return origSend.apply(this, arguments as any);
  };
})();
