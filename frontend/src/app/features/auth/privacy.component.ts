import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';

@Component({
  selector: 'app-privacy',
  standalone: true,
  imports: [CommonModule, RouterModule],
  template: `
    <div class="priv-wrap">
      <div class="card priv-card">
        <div class="priv-brand">
          <div class="priv-logo">K</div>
          <div>
            <div class="priv-eyebrow">LEGAL &amp; PRIVACY</div>
            <h1>KinetixQA Privacy Policy</h1>
          </div>
        </div>
        <p class="muted">Effective Date: December 28, 2026</p>

        <h3>1. Data We Collect During Active QA Recording</h3>
        <p>
          The <strong>KinetixQA — Live Session &amp; Input Tester</strong> browser extension only captures session data when an authenticated user explicitly clicks <strong>Start Recording</strong> or uses the form-testing tools:
        </p>
        <ul>
          <li>User interaction steps (clicks, navigation URLs, input field selectors, and sanitized values).</li>
          <li>Console errors, uncaught page errors, and HTTP network request metadata (method, URL, status code, timing).</li>
          <li>Screenshots explicitly captured by the tester or automatically triggered on validation/API errors during an active recording.</li>
        </ul>

        <h3>2. Automatic Sensitive Data Redaction</h3>
        <p>
          Passwords, payment card numbers, CVV/PIN fields, and authorization headers are automatically redacted in the browser extension before any telemetry is transmitted to your organization's KinetixQA workspace.
        </p>

        <h3>3. How Data Is Used</h3>
        <p>
          Captured session data is stored strictly within your organization's isolated KinetixQA workspace to reproduce bugs, inspect console/network failures, and verify fixes. KinetixQA does not sell user data or share it with third-party advertisers.
        </p>

        <h3>4. Local Storage &amp; Permissions</h3>
        <p>
          Browser storage (<code>chrome.storage.local</code>) is used solely to persist your authentication session, selected theme preference, and active recording buffer.
        </p>

        <div style="margin-top:20px;">
          <a routerLink="/login" class="btn btn-primary btn-sm">← Back to KinetixQA</a>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .priv-wrap { min-height: 100vh; padding: 36px 16px; display: flex; justify-content: center; align-items: flex-start; background: var(--bg-canvas); }
    .priv-card { max-width: 760px; width: 100%; padding: 28px 32px; line-height: 1.65; }
    .priv-brand { display: flex; align-items: center; gap: 12px; margin-bottom: 10px; }
    .priv-logo { width: 38px; height: 38px; border-radius: 10px; display: grid; place-items: center; font-weight: 800; color: #fff; background: linear-gradient(135deg, #7C6CFF, #2DD4BF); }
    .priv-eyebrow { font-size: 10.5px; font-weight: 700; letter-spacing: 0.08em; color: var(--accent-primary); }
    h1 { margin: 0; font-size: 22px; }
    h3 { margin: 18px 0 6px; font-size: 15px; }
    p, li { font-size: 13.5px; color: var(--text-secondary); }
    ul { padding-left: 20px; margin: 6px 0; }
    .muted { color: var(--text-muted); font-size: 12px; }
  `]
})
export class PrivacyComponent {}
