import { Component, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterModule } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { ThemeSwitcherComponent } from '../../shared/ui';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, RouterModule, ThemeSwitcherComponent],
  template: `
    <div class="auth-page" (mousemove)="onMouseMove($event)" (mouseleave)="resetTilt()">
      <!-- 3D Animated Background Stage -->
      <div class="bg-stage" aria-hidden="true">
        <div class="grid-floor"></div>
        <div class="orb orb-1"></div>
        <div class="orb orb-2"></div>
        <div class="cube-wrap">
          <div class="cube">
            <div class="face front"></div>
            <div class="face back"></div>
            <div class="face right"></div>
            <div class="face left"></div>
            <div class="face top"></div>
            <div class="face bottom"></div>
          </div>
        </div>
        <div class="gyro-rings">
          <div class="ring r1"></div>
          <div class="ring r2"></div>
          <div class="ring r3"></div>
        </div>
      </div>

      <div class="auth-topbar">
        <div class="brand-row">
          <div class="logo-mark">K</div>
          <span class="brand-txt">KINETIXQA</span>
        </div>
        <app-theme-switcher></app-theme-switcher>
      </div>

      <div class="auth-grid">
        <!-- Left 3D Showcase -->
        <div class="hero-col">
          <div class="pill-tag"><span class="pulse-dot"></span> LIVE SESSION &amp; INPUT INTELLIGENCE</div>
          <h2 class="hero-title">Catch every bug before<br><span>your users ever see it.</span></h2>
          <p class="hero-sub">Deterministic browser recording, automated boundary testing, and multi-tenant QA telemetry in one workspace.</p>

          <div class="float-card-3d">
            <div class="fc-head">
              <span class="fc-dot r"></span><span class="fc-dot y"></span><span class="fc-dot g"></span>
              <span class="fc-title">KinetixQA · Live Engine</span>
            </div>
            <div class="fc-rows">
              <div class="fc-row"><span>Field Boundary Matrix</span><span class="fc-ok">100% Passed</span></div>
              <div class="fc-row"><span>Session Replay &amp; Logs</span><span class="fc-teal">Capturing</span></div>
              <div class="fc-row"><span>Release Quality Gate</span><span class="fc-accent">Verified ✓</span></div>
            </div>
          </div>
        </div>

        <!-- Right 3D Tilt Login Card -->
        <div class="card-stage">
          <div class="auth-card" [style.transform]="cardTransform()">
            <div class="card-shimmer"></div>
            <div class="card-spotlight" [style.background]="spotlightBg()"></div>
            <div class="card-glow"></div>
            <div class="auth-head">
              <div class="eyebrow">Developer &amp; QA Intelligence</div>
              <h1>Sign in to KinetixQA</h1>
              <p class="subtitle">Access your organization workspace, recordings, and field tester</p>
            </div>

            <form [formGroup]="form" (ngSubmit)="submit()">
              <label>Work Email</label>
              <input class="input glass-input" type="email" formControlName="email" placeholder="qa@company.com" autocomplete="email">

              <label>Password</label>
              <div class="pwd-wrap">
                <input class="input glass-input" [type]="showPwd() ? 'text' : 'password'" formControlName="password" placeholder="••••••••" autocomplete="current-password">
                <button type="button" class="pwd-toggle" (click)="showPwd.set(!showPwd())">{{ showPwd() ? 'Hide' : 'Show' }}</button>
              </div>

              <div class="err-box" *ngIf="error()">{{ error() }}</div>

              <button class="btn-3d full" type="submit" [disabled]="form.invalid || loading()">
                <span>{{ loading() ? 'Signing in...' : 'Sign in to workspace' }}</span>
                <svg viewBox="0 0 24 24" class="arr-ic"><line x1="5" y1="12" x2="19" y2="12"/><polyline points="12 5 19 12 12 19"/></svg>
              </button>
            </form>

            <p class="foot">New to KinetixQA? <a routerLink="/register">Create workspace</a></p>
          </div>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .auth-page {
      position: relative; overflow: hidden; min-height: 100vh; display: flex; flex-direction: column; padding: 20px 28px;
      background: var(--bg-main); perspective: 1200px;
    }
    .bg-stage { position: absolute; inset: 0; overflow: hidden; pointer-events: none; z-index: 0; }
    .grid-floor {
      position: absolute; inset: -40% -20% -20%; opacity: 0.22;
      background-image: linear-gradient(var(--border-default) 1px, transparent 1px), linear-gradient(90deg, var(--border-default) 1px, transparent 1px);
      background-size: 48px 48px;
      transform: rotateX(62deg) translateY(120px) translateZ(-120px);
      mask-image: radial-gradient(ellipse at 50% 45%, #000 15%, transparent 72%);
      animation: gridDrift 18s linear infinite;
    }
    .orb { position: absolute; border-radius: 50%; filter: blur(80px); opacity: 0.38; animation: floatOrb 10s ease-in-out infinite alternate; }
    .orb-1 { width: 420px; height: 420px; left: -80px; top: -60px; background: #6C5CE7; }
    .orb-2 { width: 380px; height: 380px; right: -60px; bottom: -80px; background: #54D6CE; animation-delay: -5s; }

    .cube-wrap {
      position: absolute; right: 10%; top: 18%; width: 96px; height: 96px;
      perspective: 700px; opacity: 0.28;
    }
    .cube {
      width: 100%; height: 100%; position: relative; transform-style: preserve-3d;
      animation: spinCube 20s linear infinite;
    }
    .face { position: absolute; width: 96px; height: 96px; border: 1.5px solid var(--accent-primary); background: rgba(130, 117, 255, 0.08); }
    .front { transform: translateZ(48px); } .back { transform: rotateY(180deg) translateZ(48px); }
    .right { transform: rotateY(90deg) translateZ(48px); } .left { transform: rotateY(-90deg) translateZ(48px); }
    .top { transform: rotateX(90deg) translateZ(48px); } .bottom { transform: rotateX(-90deg) translateZ(48px); }
    .gyro-rings { position: absolute; left: 8%; bottom: 12%; width: 220px; height: 220px; perspective: 800px; opacity: 0.35; }
    .ring { position: absolute; inset: 0; border-radius: 50%; border: 1.5px dashed var(--accent-secondary); transform-style: preserve-3d; }
    .ring.r1 { animation: spinRing1 14s linear infinite; }
    .ring.r2 { inset: 24px; border-color: var(--accent-primary); border-style: solid; animation: spinRing2 10s linear infinite reverse; }
    .ring.r3 { inset: 50px; border-color: #fff; opacity: 0.35; animation: spinRing1 8s linear infinite; }

    .auth-topbar, .auth-grid { position: relative; z-index: 2; max-width: 1120px; width: 100%; margin: 0 auto; }
    .auth-topbar { display: flex; align-items: center; justify-content: space-between; }
    .brand-row { display: flex; align-items: center; gap: 10px; }
    .logo-mark {
      width: 32px; height: 32px; border-radius: 9px; display: grid; place-items: center;
      font-weight: 800; font-size: 14px; color: #fff;
      background: linear-gradient(135deg, #6C5CE7, #54D6CE);
      box-shadow: 0 6px 18px rgba(108, 92, 231, 0.38);
    }
    .brand-txt { font-weight: 800; font-size: 14px; letter-spacing: 0.06em; }

    .auth-grid { flex: 1; display: grid; grid-template-columns: 1.05fr 0.95fr; gap: 48px; align-items: center; padding: 28px 0; }
    .hero-col { display: flex; flex-direction: column; gap: 16px; animation: fadeSlideUp 550ms ease; }
    .pill-tag { display: inline-flex; align-items: center; gap: 8px; width: fit-content; padding: 5px 12px; border-radius: 99px; font-size: 11px; font-weight: 700; letter-spacing: 0.06em; background: var(--accent-primary-soft); color: var(--accent-primary); border: 1px solid rgba(130, 117, 255, 0.25); }
    .pulse-dot { width: 7px; height: 7px; border-radius: 50%; background: var(--accent-secondary); box-shadow: 0 0 8px var(--accent-secondary); animation: pulse 1.6s infinite; }
    .hero-title { font-size: 36px; font-weight: 800; line-height: 1.15; letter-spacing: -0.03em; margin: 0; }
    .hero-title span { background: linear-gradient(135deg, #8275FF, #54D6CE); -webkit-background-clip: text; -webkit-text-fill-color: transparent; }
    .hero-sub { font-size: 14.5px; line-height: 1.6; color: var(--text-secondary); margin: 0; max-width: 460px; }
    .float-card-3d { margin-top: 8px; max-width: 420px; padding: 16px 18px; border-radius: 14px; background: var(--surface-primary); border: 1px solid var(--border-default); box-shadow: 0 22px 45px rgba(0, 0, 0, 0.22); animation: floatCard 6s ease-in-out infinite alternate; }
    .fc-head { display: flex; align-items: center; gap: 6px; padding-bottom: 10px; margin-bottom: 10px; border-bottom: 1px solid var(--border-default); }
    .fc-dot { width: 9px; height: 9px; border-radius: 50%; }
    .fc-dot.r { background: #EF707C; } .fc-dot.y { background: #F1B94F; } .fc-dot.g { background: #35C98A; }
    .fc-title { margin-left: 6px; font-size: 11.5px; font-weight: 600; color: var(--text-muted); }
    .fc-rows { display: flex; flex-direction: column; gap: 8px; }
    .fc-row { display: flex; justify-content: space-between; font-size: 12.5px; padding: 7px 10px; border-radius: 8px; background: var(--surface-secondary); }
    .fc-ok { color: var(--status-success); font-weight: 600; } .fc-teal { color: var(--accent-secondary); font-weight: 600; } .fc-accent { color: var(--accent-primary); font-weight: 600; }

    .card-stage { perspective: 1000px; display: flex; justify-content: center; }
    .auth-card { position: relative; width: 100%; max-width: 420px; padding: 30px; border-radius: 18px; overflow: hidden; background: var(--surface-primary); border: 1px solid rgba(130, 117, 255, 0.25); box-shadow: 0 25px 60px rgba(0, 0, 0, 0.35); transform-style: preserve-3d; transition: transform 140ms ease-out; animation: fadeSlideUp 500ms ease; }
    .card-shimmer { position: absolute; inset: -150%; pointer-events: none; z-index: 0; background: conic-gradient(from 0deg, transparent 0deg 300deg, rgba(130, 117, 255, 0.25) 330deg, rgba(84, 214, 206, 0.25) 360deg); animation: spinShimmer 8s linear infinite; padding: 1.5px; }
    .card-spotlight { position: absolute; inset: 0; pointer-events: none; z-index: 0; transition: background 80ms linear; }
    .auth-head, form, .foot { position: relative; z-index: 1; }
    .card-glow { position: absolute; inset: -1px; border-radius: 18px; pointer-events: none; z-index: -1; background: linear-gradient(135deg, rgba(130, 117, 255, 0.35), rgba(84, 214, 206, 0.2), transparent 60%); filter: blur(16px); opacity: 0.55; }
    .auth-head { margin-bottom: 18px; }
    h1 { font-size: 22px; font-weight: 700; margin: 6px 0 4px; letter-spacing: -0.02em; }
    .subtitle { color: var(--text-secondary); font-size: 13px; margin: 0; }
    label { display: block; font-size: 11.5px; font-weight: 600; color: var(--text-secondary); margin: 12px 0 5px; }
    .glass-input { padding: 10px 12px; border-radius: 9px; transition: border-color 150ms, box-shadow 150ms; }
    .glass-input:focus { box-shadow: 0 0 0 3px rgba(130, 117, 255, 0.22); }
    .pwd-wrap { position: relative; display: flex; align-items: center; }
    .pwd-wrap .input { padding-right: 58px; }
    .pwd-toggle {
      position: absolute; right: 8px; background: var(--surface-secondary); border: 1px solid var(--border-default);
      color: var(--text-secondary); font-size: 11px; font-weight: 600; padding: 4px 8px; border-radius: 6px; cursor: pointer;
    }
    .btn-3d {
      display: inline-flex; align-items: center; justify-content: center; gap: 8px;
      border: none; border-radius: 10px; color: #fff; font: inherit; font-size: 13.5px; font-weight: 600; cursor: pointer;
      background: linear-gradient(135deg, #6C5CE7 0%, #8275FF 100%);
      box-shadow: 0 8px 20px rgba(108, 92, 231, 0.38), inset 0 1px 0 rgba(255, 255, 255, 0.2);
      transition: transform 140ms ease, box-shadow 140ms ease, filter 140ms ease;
    }
    .btn-3d:hover:not(:disabled) { transform: translateY(-2px); box-shadow: 0 12px 26px rgba(108, 92, 231, 0.48); filter: brightness(1.06); }
    .btn-3d:active:not(:disabled) { transform: translateY(1px); }
    .btn-3d:disabled { opacity: 0.5; cursor: not-allowed; }
    .arr-ic { width: 15px; height: 15px; fill: none; stroke: currentColor; stroke-width: 2.2; stroke-linecap: round; stroke-linejoin: round; }
    .full { width: 100%; margin-top: 20px; padding: 11px 16px; }
    .err-box { margin-top: 12px; padding: 9px 12px; border-radius: 8px; background: var(--status-error-soft); color: var(--status-error); font-size: 12px; border: 1px solid rgba(239, 112, 124, 0.3); }
    .foot { text-align: center; margin: 16px 0 0; font-size: 12.5px; color: var(--text-secondary); }

    @keyframes spinCube { from { transform: rotateX(0deg) rotateY(0deg); } to { transform: rotateX(360deg) rotateY(360deg); } }
    @keyframes spinRing1 { from { transform: rotateX(65deg) rotateZ(0deg); } to { transform: rotateX(65deg) rotateZ(360deg); } }
    @keyframes spinRing2 { from { transform: rotateY(65deg) rotateZ(0deg); } to { transform: rotateY(65deg) rotateZ(360deg); } }
    @keyframes spinShimmer { from { transform: rotate(0deg); } to { transform: rotate(360deg); } }
    @keyframes floatOrb { from { transform: translate(0, 0) scale(1); } to { transform: translate(30px, 24px) scale(1.08); } }
    @keyframes floatCard { from { transform: rotateY(8deg) rotateX(4deg) translateY(0); } to { transform: rotateY(4deg) rotateX(2deg) translateY(-10px); } }
    @keyframes gridDrift { from { background-position: 0 0; } to { background-position: 0 48px; } }
    @keyframes pulse { 0%, 100% { opacity: 1; } 50% { opacity: 0.4; } }
    @keyframes fadeSlideUp { from { opacity: 0; transform: translateY(14px); } to { opacity: 1; transform: translateY(0); } }

    @media (max-width: 900px) {
      .auth-grid { grid-template-columns: 1fr; gap: 24px; }
      .hero-col { display: none; }
    }
    @media (prefers-reduced-motion: reduce) {
      *, *::before, *::after { animation: none !important; transition: none !important; }
    }
  `]
})
export class LoginComponent {
  private fb = inject(FormBuilder);
  private auth = inject(AuthService);
  private router = inject(Router);

  loading = signal(false);
  error = signal<string | null>(null);
  showPwd = signal(false);
  cardTransform = signal('rotateX(0deg) rotateY(0deg)');
  spotlightBg = signal('radial-gradient(320px circle at 50% 50%, rgba(130,117,255,0.12), transparent 65%)');

  form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required]
  });

  onMouseMove(e: MouseEvent) {
    const rx = ((e.clientY / window.innerHeight) - 0.5) * -10;
    const ry = ((e.clientX / window.innerWidth) - 0.5) * 12;
    this.cardTransform.set(`rotateX(${rx.toFixed(2)}deg) rotateY(${ry.toFixed(2)}deg)`);
    const px = Math.round((e.clientX / window.innerWidth) * 100);
    const py = Math.round((e.clientY / window.innerHeight) * 100);
    this.spotlightBg.set(`radial-gradient(360px circle at ${px}% ${py}%, rgba(130,117,255,0.16), transparent 65%)`);
  }

  resetTilt() {
    this.cardTransform.set('rotateX(0deg) rotateY(0deg)');
  }

  submit() {
    if (this.form.invalid) return;
    this.loading.set(true);
    this.error.set(null);
    const { email, password } = this.form.getRawValue();
    this.auth.login(email, password).subscribe({
      next: res => this.router.navigate([res.data.user.isSuperAdmin ? '/super-admin' : '/dashboard']),
      error: err => {
        this.error.set(err?.error?.message || 'Sign in failed. Check your credentials.');
        this.loading.set(false);
      }
    });
  }
}
