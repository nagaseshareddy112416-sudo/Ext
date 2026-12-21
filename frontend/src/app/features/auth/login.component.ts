import { Component, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ReactiveFormsModule, FormBuilder, Validators } from '@angular/forms';
import { Router, RouterModule } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { ThemeSwitcherComponent } from '../../shared/ui';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, RouterModule, ThemeSwitcherComponent],
  template: `
    <div class="auth-page">
      <div class="auth-topbar">
        <div class="brand-row">
          <div class="logo-mark">K</div>
          <span class="brand-txt">KINETIXQA</span>
        </div>
        <app-theme-switcher></app-theme-switcher>
      </div>

      <div class="auth-center">
        <div class="auth-card card">
          <div class="auth-head">
            <div class="eyebrow">Developer &amp; QA Intelligence</div>
            <h1>Sign in to KinetixQA</h1>
            <p class="subtitle">Bug recording, deterministic replay, and field testing studio</p>
          </div>

          <form [formGroup]="form" (ngSubmit)="submit()">
            <label>Work Email</label>
            <input class="input" type="email" formControlName="email" placeholder="qa@company.com" autocomplete="email">

            <label>Password</label>
            <input class="input" type="password" formControlName="password" placeholder="••••••••" autocomplete="current-password">

            <div class="err-box" *ngIf="error()">{{ error() }}</div>

            <button class="btn btn-primary full" type="submit" [disabled]="form.invalid || loading()">
              {{ loading() ? 'Signing in...' : 'Sign in to workspace' }}
            </button>
          </form>

          <p class="foot">New to KinetixQA? <a routerLink="/register">Create workspace</a></p>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .auth-page {
      min-height: 100vh; display: flex; flex-direction: column; padding: 20px 24px;
      background: radial-gradient(800px 360px at 50% -10%, rgba(130, 117, 255, 0.14), transparent 65%), var(--bg-main);
    }
    .auth-topbar { display: flex; align-items: center; justify-content: space-between; max-width: 1120px; width: 100%; margin: 0 auto; }
    .brand-row { display: flex; align-items: center; gap: 9px; }
    .logo-mark {
      width: 28px; height: 28px; border-radius: 7px; display: grid; place-items: center;
      font-weight: 800; font-size: 13px; color: #fff;
      background: linear-gradient(135deg, var(--accent-primary), var(--accent-secondary));
    }
    .brand-txt { font-weight: 700; font-size: 13.5px; letter-spacing: 0.05em; }
    .auth-center { flex: 1; display: grid; place-items: center; padding: 24px 0; }
    .auth-card { width: 100%; max-width: 410px; padding: 28px; }
    .auth-head { margin-bottom: 18px; }
    h1 { font-size: 20px; font-weight: 600; margin: 6px 0 4px; letter-spacing: -0.02em; }
    .subtitle { color: var(--text-secondary); font-size: 13px; margin: 0; }
    label { display: block; font-size: 11.5px; font-weight: 500; color: var(--text-secondary); margin: 12px 0 5px; }
    .full { width: 100%; margin-top: 18px; padding: 9px 14px; }
    .err-box { margin-top: 12px; padding: 9px 12px; border-radius: var(--radius-xs); background: var(--status-error-soft); color: var(--status-error); font-size: 12px; border: 1px solid rgba(239, 112, 124, 0.3); }
    .foot { text-align: center; margin: 16px 0 0; font-size: 12.5px; color: var(--text-secondary); }
  `]
})
export class LoginComponent {
  private fb = inject(FormBuilder);
  private auth = inject(AuthService);
  private router = inject(Router);

  loading = signal(false);
  error = signal<string | null>(null);

  form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required]
  });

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
