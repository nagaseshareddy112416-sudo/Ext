import { Component, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';

@Component({
  selector: 'app-forbidden',
  standalone: true,
  imports: [CommonModule, RouterModule],
  template: `
    <div class="card err-card">
      <div class="code">403</div>
      <h1>Access Denied</h1>
      <p>You do not have permission to access this resource or organization workspace.</p>
      <a [routerLink]="auth.isSuperAdmin() ? '/super-admin' : '/dashboard'" class="btn btn-primary btn-sm">
        Return to Workspace
      </a>
    </div>
  `,
  styles: [`
    .err-card { max-width: 480px; margin: 48px auto; padding: 32px; text-align: center; }
    .code { font-size: 40px; font-weight: 800; color: var(--status-error); line-height: 1; margin-bottom: 10px; }
    h1 { margin: 0 0 8px; font-size: 20px; }
    p { color: var(--text-secondary); margin: 0 0 18px; font-size: 13.5px; }
  `]
})
export class ForbiddenComponent {
  auth = inject(AuthService);
}
