import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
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
          <router-outlet></router-outlet>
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
    @media (max-width: 960px) {
      .content { padding: 16px 14px 44px; }
      .mobile-backdrop { display: block; position: fixed; inset: 0; background: rgba(6, 7, 11, 0.6); z-index: 40; }
    }
  `]
})
export class AppShellComponent implements OnInit, OnDestroy {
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
