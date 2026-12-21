import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { AuthService } from '../core/services/auth.service';
import { NotificationService } from '../core/services/notification.service';
import { AppSidebarComponent } from './app-sidebar.component';
import { AppHeaderComponent } from './app-header.component';
import { ToastNotificationComponent } from '../shared/ui';

@Component({
  selector: 'app-shell',
  standalone: true,
  imports: [CommonModule, RouterModule, AppSidebarComponent, AppHeaderComponent, ToastNotificationComponent],
  template: `
    <div class="shell-layout">
      <div class="mobile-backdrop" *ngIf="mobileOpen()" (click)="mobileOpen.set(false)"></div>

      <app-sidebar
        [collapsed]="collapsed()"
        [mobileOpen]="mobileOpen()"
        (toggleCollapse)="toggleCollapse()"
        (mobileClose)="mobileOpen.set(false)">
      </app-sidebar>

      <div class="shell-main">
        <app-header (openMobileMenu)="mobileOpen.set(true)"></app-header>
        <main class="content">
          <div class="card gate-card" *ngIf="!auth.isOrgActive(); else activeWorkspace">
            <div class="gate-badge" [class.bad]="auth.orgStatus() === 3 || auth.orgStatus() === 4">
              {{ auth.orgStatus() === 1 ? 'Pending Approval' : auth.orgStatus() === 3 ? 'Organization Suspended' : 'Registration Rejected' }}
            </div>
            <h2>{{ auth.activeOrg()?.name || 'Your Organization' }}</h2>
            <p *ngIf="auth.orgStatus() === 1">
              Your organization registration has been submitted and is waiting for Super Admin approval. Once approved, you will have full access to your workspace.
            </p>
            <p *ngIf="auth.orgStatus() === 3">
              This organization has been suspended by a Super Admin. Contact platform support for assistance.
            </p>
            <p *ngIf="auth.orgStatus() === 4">
              {{ auth.activeOrg()?.rejectionReason || 'Your organization registration was rejected by a Super Admin.' }}
            </p>
            <div style="display:flex; gap:10px; margin-top:16px;">
              <button type="button" class="btn btn-primary btn-sm" (click)="auth.refreshMe().subscribe()">Check Status</button>
              <button type="button" class="btn btn-secondary btn-sm" (click)="auth.logout()">Sign Out</button>
            </div>
          </div>
          <ng-template #activeWorkspace>
            <router-outlet></router-outlet>
          </ng-template>
        </main>
      </div>

      <app-toast-notification></app-toast-notification>
    </div>
  `,
  styles: [`
    .shell-layout { display: flex; min-height: 100vh; width: 100%; }
    .shell-main { flex: 1; min-width: 0; display: flex; flex-direction: column; }
    .content { padding: 22px 24px 56px; max-width: 1480px; width: 100%; margin: 0 auto; flex: 1; }
    .mobile-backdrop { display: none; }
    .gate-card { max-width: 560px; margin: 40px auto; padding: 28px; }
    .gate-card h2 { margin: 10px 0 8px; }
    .gate-card p { color: var(--text-secondary); margin: 0; line-height: 1.55; }
    .gate-badge { display: inline-block; font-size: 11px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.06em; padding: 4px 10px; border-radius: 99px; background: rgba(241, 185, 79, 0.16); color: var(--status-warning); }
    .gate-badge.bad { background: rgba(239, 112, 124, 0.16); color: var(--status-error); }
    @media (max-width: 960px) {
      .content { padding: 16px 14px 44px; }
      .mobile-backdrop { display: block; position: fixed; inset: 0; background: rgba(6, 7, 11, 0.6); z-index: 40; }
    }
  `]
})
export class AppShellComponent implements OnInit, OnDestroy {
  auth = inject(AuthService);
  private notifs = inject(NotificationService);

  collapsed = signal(localStorage.getItem('reproduce_sidebar_collapsed') === 'true');
  mobileOpen = signal(false);

  ngOnInit() {
    this.notifs.load();
    this.notifs.connect();
  }

  ngOnDestroy() {
    this.notifs.disconnect();
  }

  toggleCollapse() {
    const next = !this.collapsed();
    this.collapsed.set(next);
    localStorage.setItem('reproduce_sidebar_collapsed', String(next));
  }
}
