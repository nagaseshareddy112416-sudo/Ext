import { Component, ElementRef, EventEmitter, HostListener, Output, ViewChild, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterModule, NavigationEnd } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { filter } from 'rxjs';
import { AuthService } from '../core/services/auth.service';
import { NotificationService } from '../core/services/notification.service';
import {
  BreadcrumbItem,
  BreadcrumbsComponent,
  DropdownMenuComponent,
  ThemeSwitcherComponent,
  UserAvatarComponent
} from '../shared/ui';

@Component({
  selector: 'app-header',
  standalone: true,
  imports: [
    CommonModule,
    RouterModule,
    FormsModule,
    BreadcrumbsComponent,
    ThemeSwitcherComponent,
    DropdownMenuComponent,
    UserAvatarComponent
  ],
  template: `
    <header class="top-header">
      <div class="header-left">
        <button type="button" class="btn btn-ghost btn-sm mobile-menu-btn" (click)="openMobileMenu.emit()" aria-label="Open menu">☰</button>
        <app-breadcrumbs [items]="breadcrumbs"></app-breadcrumbs>
      </div>

      <div class="header-search">
        <svg viewBox="0 0 24 24" class="search-ic"><circle cx="11" cy="11" r="8"/><path d="M21 21l-4.35-4.35"/></svg>
        <input #searchBox class="input search-input" type="search"
               placeholder="Search bugs, keys (APP-1), or sessions..."
               [(ngModel)]="globalSearch" (keyup.enter)="goSearch()">
        <span class="kbd shortcut-tag">Ctrl K</span>
      </div>

      <div class="header-right">
        <a *ngIf="!auth.isDeveloper()" routerLink="/testing" class="btn btn-primary btn-sm">+ New Field Test</a>
        <a *ngIf="auth.isDeveloper()" routerLink="/bugs" [queryParams]="{ assignedToMe: true }" class="btn btn-primary btn-sm">My Queue</a>

        <a routerLink="/notifications" class="btn btn-secondary btn-sm inbox-btn" title="Notifications">
          Inbox <span class="badge accent" *ngIf="notifs.unreadCount() > 0">{{ notifs.unreadCount() }}</span>
        </a>

        <app-theme-switcher></app-theme-switcher>

        <app-dropdown-menu align="right">
          <span trigger style="display:inline-flex; align-items:center; gap:6px;">
            <app-user-avatar [name]="auth.user()?.fullName || 'User'" [avatarUrl]="auth.user()?.avatarUrl" [size]="20"></app-user-avatar>
            <span class="hide-sm">{{ auth.user()?.fullName }}</span>
          </span>
          <a routerLink="/settings" class="menu-item">Profile &amp; Settings</a>
          <a routerLink="/notifications" class="menu-item">Notifications</a>
          <button type="button" class="menu-item danger" (click)="auth.logout()">Sign out</button>
        </app-dropdown-menu>
      </div>
    </header>
  `,
  styles: [`
    .top-header {
      position: sticky; top: 0; z-index: 30; height: 54px; padding: 0 22px;
      background: var(--bg-glass); backdrop-filter: blur(14px);
      border-bottom: 1px solid var(--border-default);
      display: flex; align-items: center; justify-content: space-between; gap: 14px;
    }
    .header-left { display: flex; align-items: center; gap: 10px; min-width: 0; flex-shrink: 1; }
    .mobile-menu-btn { display: none; font-size: 16px; }
    .header-search { position: relative; flex: 1; min-width: 140px; max-width: 340px; }
    .search-ic { position: absolute; left: 10px; top: 50%; transform: translateY(-50%); width: 14px; height: 14px; fill: none; stroke: var(--text-muted); stroke-width: 2; pointer-events: none; }
    .search-input { padding: 6px 56px 6px 32px; font-size: 12.5px; }
    .shortcut-tag { position: absolute; right: 8px; top: 50%; transform: translateY(-50%); pointer-events: none; }
    .header-right { display: flex; align-items: center; gap: 8px; flex-shrink: 0; }
    .menu-item {
      display: block; width: 100%; text-align: left; padding: 7px 10px; border-radius: 6px;
      border: none; background: transparent; color: var(--text-primary); font: inherit; font-size: 12.5px; cursor: pointer;
      &:hover { background: var(--surface-secondary); }
      &.danger { color: var(--status-error); }
    }
    @media (max-width: 960px) {
      .mobile-menu-btn { display: inline-flex; }
      .header-search { display: none; }
      .hide-sm { display: none; }
    }
  `]
})
export class AppHeaderComponent {
  auth = inject(AuthService);
  notifs = inject(NotificationService);
  private router = inject(Router);

  @Output() openMobileMenu = new EventEmitter<void>();
  @ViewChild('searchBox') searchBox?: ElementRef<HTMLInputElement>;

  globalSearch = '';
  breadcrumbs: BreadcrumbItem[] = [{ label: 'KinetixQA', route: '/dashboard' }, { label: 'Overview' }];

  constructor() {
    this.updateBreadcrumbs(this.router.url);
    this.router.events.pipe(filter(e => e instanceof NavigationEnd)).subscribe((e: any) => {
      this.updateBreadcrumbs(e.urlAfterRedirects || e.url);
    });
  }

  @HostListener('window:keydown', ['$event'])
  onShortcut(e: KeyboardEvent) {
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
      e.preventDefault();
      this.searchBox?.nativeElement.focus();
    }
  }

  goSearch() {
    if (this.globalSearch.trim()) {
      this.router.navigate(['/bugs'], { queryParams: { search: this.globalSearch.trim() } });
    }
  }

  private updateBreadcrumbs(url: string) {
    const clean = url.split('?')[0];
    const parts = clean.split('/').filter(Boolean);
    const map: Record<string, string> = {
      dashboard: 'Overview',
      bugs: 'Issues',
      sessions: 'Recordings',
      testing: 'Input Tester',
      'qa-verification': 'Self-Test QA',
      analytics: 'Insights',
      projects: 'Projects',
      teams: 'Team',
      notifications: 'Alerts',
      settings: 'Settings',
      tasks: 'Tasks',
      forbidden: 'Access Denied',
      'super-admin': 'Platform Portal'
    };
    const items: BreadcrumbItem[] = [{ label: 'KinetixQA', route: '/dashboard' }];
    if (parts.length > 0) {
      items.push({ label: map[parts[0]] || parts[0], route: '/' + parts[0] });
    }
    if (parts.length > 1) {
      items.push({ label: 'Details' });
    }
    this.breadcrumbs = items;
  }
}
