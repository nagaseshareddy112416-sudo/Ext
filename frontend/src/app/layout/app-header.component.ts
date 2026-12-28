import { Component, ElementRef, EventEmitter, HostListener, Output, ViewChild, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterModule, NavigationEnd } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { filter } from 'rxjs';
import { AuthService } from '../core/services/auth.service';
import { NotificationService } from '../core/services/notification.service';
import { ThemeService } from '../core/services/theme.service';
import {
  BreadcrumbItem,
  BreadcrumbsComponent,
  DropdownMenuComponent,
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
        <a routerLink="/notifications" class="icon-btn" title="Notifications" aria-label="Notifications">
          <svg viewBox="0 0 24 24" class="hdr-ic"><path d="M18 8a6 6 0 0 0-12 0c0 7-3 9-3 9h18s-3-2-3-9"/><path d="M13.73 21a2 2 0 0 1-3.46 0"/></svg>
          <span class="notif-badge" *ngIf="notifs.unreadCount() > 0">{{ notifs.unreadCount() > 9 ? '9+' : notifs.unreadCount() }}</span>
        </a>

        <button type="button" class="icon-btn" (click)="toggleTheme()"
                [title]="theme.theme() === 'dark' ? 'Switch to Light Mode' : 'Switch to Dark Mode'"
                aria-label="Toggle theme">
          <svg *ngIf="theme.theme() === 'dark'" viewBox="0 0 24 24" class="hdr-ic"><circle cx="12" cy="12" r="5"/><path d="M12 1v2M12 21v2M4.22 4.22l1.42 1.42M18.36 18.36l1.42 1.42M1 12h2M21 12h2M4.22 19.78l1.42-1.42M18.36 5.64l1.42-1.42"/></svg>
          <svg *ngIf="theme.theme() === 'light'" viewBox="0 0 24 24" class="hdr-ic"><path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z"/></svg>
        </button>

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
    .icon-btn {
      position: relative; width: 34px; height: 34px; border-radius: 9px;
      display: inline-grid; place-items: center;
      background: var(--bg-surface); border: 1px solid var(--border-default);
      color: var(--text-secondary); cursor: pointer; text-decoration: none;
      transition: border-color .15s, color .15s, background .15s;
    }
    .icon-btn:hover { border-color: var(--accent-primary); color: var(--text-primary); background: var(--bg-hover); }
    .hdr-ic { width: 16px; height: 16px; fill: none; stroke: currentColor; stroke-width: 2; stroke-linecap: round; stroke-linejoin: round; }
    .notif-badge {
      position: absolute; top: -4px; right: -4px; min-width: 16px; height: 16px; padding: 0 4px;
      border-radius: 99px; background: var(--accent-primary); color: #fff;
      font-size: 9.5px; font-weight: 700; display: grid; place-items: center; line-height: 1;
    }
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
  theme = inject(ThemeService);
  private router = inject(Router);

  toggleTheme() {
    this.theme.setPreference(this.theme.theme() === 'dark' ? 'light' : 'dark');
  }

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
