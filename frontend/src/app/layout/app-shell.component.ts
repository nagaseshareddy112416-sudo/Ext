import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { NavigationCancel, NavigationEnd, NavigationError, NavigationStart, Router, RouterModule } from '@angular/router';
import { Subscription } from 'rxjs';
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
        <div class="nav-progress" *ngIf="navigating()"></div>
        <app-header (openMobileMenu)="mobileOpen.set(true)"></app-header>
        <main class="content">
          <div class="card gate-card" *ngIf="!auth.isOrgActive(); else activeWorkspace">
            <div class="gate-badge" [class.bad]="auth.orgStatus() === 3 || auth.orgStatus() === 4">
              {{ auth.orgStatus() === 1 ? 'Pending Approval' : auth.orgStatus() === 3 ? 'Organization Suspended' : 'Registration Rejected' }}
            </div>
            <h2>{{ auth.activeOrg().name || 'Your Organization' }}</h2>
            <p *ngIf="auth.orgStatus() === 1">
              Your organization registration has been submitted and is waiting for Super Admin approval. Once approved, you will have full access to your workspace.
            </p>
            <p *ngIf="auth.orgStatus() === 3">
              This organization has been suspended by a Super Admin. Contact platform support for assistance.
            </p>
            <p *ngIf="auth.orgStatus() === 4">
              {{ auth.activeOrg().rejectionReason || 'Your organization registration was rejected by a Super Admin.' }}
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
    .shell-layout { display: flex; height: 100vh; width: 100%; overflow: hidden; }
    .shell-main { flex: 1; min-width: 0; height: 100vh; overflow-y: auto; overflow-x: hidden; display: flex; flex-direction: column; position: relative; }
    .nav-progress {
      position: fixed; top: 0; left: 0; right: 0; height: 2.5px; z-index: 90;
      background: linear-gradient(90deg, var(--accent-primary), var(--accent-secondary), var(--accent-primary));
      background-size: 200% 100%; animation: navSlide 1s linear infinite;
    }
    @keyframes navSlide { from { background-position: 200% 0; } to { background-position: 0 0; } }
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
  private router = inject(Router);
  private navSub?: Subscription;

  collapsed = signal(localStorage.getItem('reproduce_sidebar_collapsed') === 'true');
  mobileOpen = signal(false);
  navigating = signal(false);

  ngOnInit() {
    this.notifs.load();
    this.notifs.connect();
    this.navSub = this.router.events.subscribe(ev => {
      if (ev instanceof NavigationStart) this.navigating.set(true);
      else if (ev instanceof NavigationEnd || ev instanceof NavigationCancel || ev instanceof NavigationError) this.navigating.set(false);
    });
  }

  ngOnDestroy() {
    this.navSub?.unsubscribe();
    this.notifs.disconnect();
  }

  toggleCollapse() {
    const next = !this.collapsed();
    this.collapsed.set(next);
    localStorage.setItem('reproduce_sidebar_collapsed', String(next));
  }
}
