import { Component, EventEmitter, Input, OnInit, Output, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterModule } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AuthService } from '../core/services/auth.service';
import { WorkspaceContextService } from '../core/services/workspace-context.service';
import { NotificationService } from '../core/services/notification.service';
import { UserAvatarComponent } from '../shared/ui';

@Component({
  selector: 'app-sidebar',
  standalone: true,
  imports: [CommonModule, RouterModule, FormsModule, UserAvatarComponent],
  template: `
    <aside class="sidebar" [class.collapsed]="collapsed" [class.mobile-open]="mobileOpen">
      <div class="sb-brand">
        <a [routerLink]="auth.isSuperAdmin() ? '/super-admin' : '/dashboard'" class="brand-link" (click)="mobileClose.emit()">
          <div class="logo-mark">K</div>
          <span class="brand-name" *ngIf="!collapsed">KINETIXQA</span>
        </a>
        <button type="button" class="collapse-btn" (click)="toggleCollapse.emit()" [title]="collapsed ? 'Expand sidebar' : 'Collapse sidebar'">
          <svg viewBox="0 0 24 24" class="ic-xs" *ngIf="!collapsed"><polyline points="15 18 9 12 15 6"/></svg>
          <svg viewBox="0 0 24 24" class="ic-xs" *ngIf="collapsed"><polyline points="9 18 15 12 9 6"/></svg>
        </button>
      </div>

      <div class="sb-switchers" *ngIf="!collapsed && (auth.isSuperAdmin() || ctx.projects().length > 0)">
        <div class="sw-group" *ngIf="auth.isSuperAdmin() && auth.organizations().length > 0">
          <label class="sw-label">Organization</label>
          <select class="select sw-select" data-repro-ignore="true"
                  [ngModel]="auth.activeOrgId()" (ngModelChange)="onOrgChange($event)">
            <option *ngFor="let o of auth.organizations()" [value]="o.id">{{ o.name }}</option>
          </select>
        </div>

        <div class="sw-group" *ngIf="ctx.projects().length > 1">
          <label class="sw-label">Active Project</label>
          <select class="select sw-select" data-repro-ignore="true"
                  [ngModel]="ctx.selectedProjectId()" (ngModelChange)="onProjectChange($event)">
            <option *ngIf="auth.isAdmin()" value="">All Organization Projects</option>
            <option *ngFor="let p of ctx.projects()" [value]="p.id">{{ p.name }} ({{ p.key }})</option>
          </select>
        </div>

        <div class="sw-group" *ngIf="ctx.projects().length === 1">
          <label class="sw-label">Active Project</label>
          <div class="sw-static">
            <span class="proj-dot"></span>
            <span class="proj-title">{{ ctx.projects()[0].name }}</span>
            <span class="proj-key">{{ ctx.projects()[0].key }}</span>
          </div>
        </div>
      </div>

      <nav class="sb-nav">
        <div class="nav-group" *ngIf="auth.isSuperAdmin()">
          <div class="nav-label" *ngIf="!collapsed">Super Admin</div>
          <a routerLink="/super-admin" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <svg viewBox="0 0 24 24" class="nav-svg"><path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/></svg>
            <span class="nav-txt" *ngIf="!collapsed">Organizations</span>
          </a>
          <a routerLink="/dashboard" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <svg viewBox="0 0 24 24" class="nav-svg"><rect x="3" y="3" width="7" height="7" rx="1.5"/><rect x="14" y="3" width="7" height="7" rx="1.5"/><rect x="3" y="14" width="7" height="7" rx="1.5"/><rect x="14" y="14" width="7" height="7" rx="1.5"/></svg>
            <span class="nav-txt" *ngIf="!collapsed">Org Dashboard</span>
          </a>
          <a routerLink="/projects" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <svg viewBox="0 0 24 24" class="nav-svg"><path d="M22 19a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h5l2 3h9a2 2 0 0 1 2 2z"/></svg>
            <span class="nav-txt" *ngIf="!collapsed">Org Projects</span>
          </a>
        </div>

        <ng-container *ngIf="!auth.isSuperAdmin()">
        <div class="nav-group">
          <div class="nav-label" *ngIf="!collapsed">Core</div>
          <a routerLink="/dashboard" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <svg viewBox="0 0 24 24" class="nav-svg"><rect x="3" y="3" width="7" height="7" rx="1.5"/><rect x="14" y="3" width="7" height="7" rx="1.5"/><rect x="3" y="14" width="7" height="7" rx="1.5"/><rect x="14" y="14" width="7" height="7" rx="1.5"/></svg>
            <span class="nav-txt" *ngIf="!collapsed">Overview</span>
          </a>
          <a *ngIf="!auth.isAdmin() && !auth.isTeamLead()" routerLink="/tasks" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <svg viewBox="0 0 24 24" class="nav-svg"><polyline points="9 11 12 14 22 4"/><path d="M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11"/></svg>
            <span class="nav-txt" *ngIf="!collapsed">My Tasks</span>
          </a>
          <a routerLink="/bugs" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }" class="nav-item" (click)="mobileClose.emit()">
            <svg viewBox="0 0 24 24" class="nav-svg"><circle cx="12" cy="12" r="9"/><line x1="12" y1="8" x2="12" y2="12"/><line x1="12" y1="16" x2="12.01" y2="16"/></svg>
            <span class="nav-txt" *ngIf="!collapsed">Issues</span>
          </a>
          <a *ngIf="!auth.isDeveloper()" routerLink="/sessions" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <svg viewBox="0 0 24 24" class="nav-svg"><circle cx="12" cy="12" r="10"/><polygon points="10 8 16 12 10 16 10 8"/></svg>
            <span class="nav-txt" *ngIf="!collapsed">Recordings</span>
          </a>
          <a *ngIf="!auth.isAdmin() && !auth.isTeamLead() && !auth.isDeveloper()" routerLink="/bugs" [queryParams]="{ reportedByMe: true }" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <svg viewBox="0 0 24 24" class="nav-svg"><path d="M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z"/><line x1="4" y1="22" x2="4" y2="15"/></svg>
            <span class="nav-txt" *ngIf="!collapsed">My Reports</span>
          </a>
        </div>

        <div class="nav-group" *ngIf="!auth.isDeveloper()">
          <div class="nav-label" *ngIf="!collapsed">Testing &amp; BI</div>
          <a routerLink="/testing" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <svg viewBox="0 0 24 24" class="nav-svg"><polygon points="13 2 3 14 12 14 11 22 21 10 12 10 13 2"/></svg>
            <span class="nav-txt" *ngIf="!collapsed">Input Tester</span>
          </a>
          <a *ngIf="auth.hasPermission('analytics.project')" routerLink="/analytics" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <svg viewBox="0 0 24 24" class="nav-svg"><line x1="18" y1="20" x2="18" y2="10"/><line x1="12" y1="20" x2="12" y2="4"/><line x1="6" y1="20" x2="6" y2="14"/></svg>
            <span class="nav-txt" *ngIf="!collapsed">Insights</span>
          </a>
          <a *ngIf="auth.isTeamLead()" routerLink="/tasks" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <svg viewBox="0 0 24 24" class="nav-svg"><polyline points="9 11 12 14 22 4"/><path d="M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11"/></svg>
            <span class="nav-txt" *ngIf="!collapsed">Tasks</span>
          </a>
        </div>

        <div class="nav-group" *ngIf="auth.isOrgAdmin() || auth.isTeamLead()">
          <div class="nav-label" *ngIf="!collapsed">Workspace</div>
          <a *ngIf="auth.isOrgAdmin()" routerLink="/projects" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <svg viewBox="0 0 24 24" class="nav-svg"><path d="M22 19a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h5l2 3h9a2 2 0 0 1 2 2z"/></svg>
            <span class="nav-txt" *ngIf="!collapsed">Projects</span>
          </a>
          <a *ngIf="auth.hasPermission('user.view')" routerLink="/teams" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <svg viewBox="0 0 24 24" class="nav-svg"><path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M23 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/></svg>
            <span class="nav-txt" *ngIf="!collapsed">{{ auth.isOrgAdmin() ? 'Team Management' : 'Team' }}</span>
          </a>
        </div>

        <div class="nav-group">
          <div class="nav-label" *ngIf="!collapsed">System</div>
          <a routerLink="/notifications" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <svg viewBox="0 0 24 24" class="nav-svg"><path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h18s-3-2-3-9"/><path d="M13.73 21a2 2 0 0 1-3.46 0"/></svg>
            <span class="nav-txt" *ngIf="!collapsed">Notifications</span>
            <span class="nav-badge" *ngIf="!collapsed && notifs.unreadCount() > 0">{{ notifs.unreadCount() }}</span>
          </a>
          <a routerLink="/settings" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <svg viewBox="0 0 24 24" class="nav-svg"><circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 0 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 0 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 0 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 0 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 0 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 0 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 0 1 2.83 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 0 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z"/></svg>
            <span class="nav-txt" *ngIf="!collapsed">{{ auth.isOrgAdmin() ? 'Organization Settings' : 'Profile' }}</span>
          </a>
        </div>
        </ng-container>
      </nav>

      <div class="sb-footer">
        <app-user-avatar [name]="auth.user()?.fullName || 'User'" [avatarUrl]="auth.user()?.avatarUrl" [size]="30"></app-user-avatar>
        <div class="user-meta" *ngIf="!collapsed">
          <div class="u-name">{{ auth.user()?.fullName }}</div>
          <div class="u-role">{{ auth.roleLabel() }}</div>
        </div>
      </div>
    </aside>
  `,
  styles: [`
    .sidebar {
      width: 252px; height: 100vh; position: sticky; top: 0; flex-shrink: 0;
      background: linear-gradient(180deg, var(--bg-sidebar) 0%, var(--surface-secondary) 100%);
      border-right: 1px solid var(--border-default);
      display: flex; flex-direction: column; padding: 14px 12px; gap: 12px;
      transition: width var(--transition-fast), transform var(--transition-fast);
      z-index: 45;
    }
    .sidebar.collapsed { width: 70px; align-items: center; padding: 14px 8px; }
    .sb-brand { display: flex; align-items: center; justify-content: space-between; width: 100%; gap: 8px; padding: 2px 4px; }
    .brand-link { display: flex; align-items: center; gap: 10px; color: var(--text-primary); }
    .logo-mark {
      width: 30px; height: 30px; border-radius: 9px; display: grid; place-items: center; flex-shrink: 0;
      font-weight: 800; font-size: 14px; color: #fff;
      background: linear-gradient(135deg, #6C5CE7 0%, #54D6CE 100%);
      box-shadow: 0 4px 12px rgba(108, 92, 231, 0.35);
    }
    .brand-name { font-weight: 800; font-size: 14px; letter-spacing: 0.06em; }
    .collapse-btn {
      background: var(--surface-primary); border: 1px solid var(--border-default); color: var(--text-secondary);
      width: 26px; height: 26px; border-radius: 7px; cursor: pointer; display: grid; place-items: center;
      transition: all var(--transition-fast);
      &:hover { color: var(--accent-primary); border-color: var(--accent-primary); }
    }
    .ic-xs { width: 13px; height: 13px; fill: none; stroke: currentColor; stroke-width: 2.2; stroke-linecap: round; stroke-linejoin: round; }
    .sb-switchers { display: flex; flex-direction: column; gap: 8px; padding-bottom: 10px; border-bottom: 1px solid var(--border-default); }
    .sw-label { display: block; font-size: 10px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.07em; color: var(--text-muted); margin-bottom: 4px; padding-left: 2px; }
    .sw-select { padding: 7px 10px; font-size: 12.5px; font-weight: 600; border-radius: 9px; background: var(--surface-primary); }
    .sw-static {
      display: flex; align-items: center; gap: 8px; padding: 8px 10px;
      background: var(--surface-primary); border: 1px solid var(--border-default);
      border-radius: 9px; font-size: 12.5px; font-weight: 600; color: var(--text-primary);
      box-shadow: 0 1px 3px rgba(0, 0, 0, 0.04);
    }
    .proj-dot { width: 8px; height: 8px; border-radius: 50%; background: var(--accent-secondary); box-shadow: 0 0 0 3px rgba(84, 214, 206, 0.22); flex-shrink: 0; }
    .proj-title { flex: 1; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .proj-key { font-size: 10px; font-weight: 700; padding: 2px 7px; border-radius: 6px; background: var(--accent-primary-soft); color: var(--accent-primary); }
    .sb-nav { flex: 1; min-height: 0; overflow-y: auto; display: flex; flex-direction: column; gap: 12px; width: 100%; padding-right: 2px; }
    .nav-group { display: flex; flex-direction: column; gap: 3px; }
    .nav-label { font-size: 10px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.08em; color: var(--text-muted); padding: 2px 8px 3px; }
    .nav-item {
      position: relative; display: flex; align-items: center; gap: 10px; padding: 7px 9px; border-radius: 9px;
      color: var(--text-secondary); font-size: 13px; font-weight: 500; transition: all var(--transition-fast);
      &:hover {
        color: var(--text-primary); background: var(--surface-primary);
        .nav-svg { background: var(--accent-primary-soft); color: var(--accent-primary); }
      }
      &.active {
        color: #fff; font-weight: 600;
        background: linear-gradient(135deg, #6C5CE7 0%, #8275FF 100%);
        box-shadow: 0 4px 12px rgba(108, 92, 231, 0.28);
        .nav-svg { background: rgba(255, 255, 255, 0.18); color: #fff; stroke: #fff; }
        .nav-badge { background: #fff; color: #6C5CE7; }
      }
    }
    .sidebar.collapsed .nav-item { justify-content: center; padding: 8px; }
    .nav-svg {
      width: 26px; height: 26px; padding: 5px; border-radius: 7px; flex-shrink: 0;
      background: rgba(130, 117, 255, 0.09); color: var(--accent-primary);
      fill: none; stroke: currentColor; stroke-width: 1.9; stroke-linecap: round; stroke-linejoin: round;
      transition: all var(--transition-fast);
    }
    .nav-txt { flex: 1; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .nav-badge { background: var(--accent-primary); color: #fff; font-size: 10px; font-weight: 700; padding: 2px 7px; border-radius: 99px; }
    .sb-footer {
      display: flex; align-items: center; gap: 10px; padding: 9px 10px; border-radius: 10px;
      background: var(--surface-primary); border: 1px solid var(--border-default); width: 100%; flex-shrink: 0;
    }
    .sidebar.collapsed .sb-footer { justify-content: center; }
    .user-meta { min-width: 0; }
    .u-name { font-size: 12.5px; font-weight: 600; color: var(--text-primary); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .u-role { font-size: 11px; color: var(--text-muted); }

    @media (max-width: 960px) {
      .sidebar { position: fixed; left: 0; top: 0; transform: translateX(-100%); box-shadow: var(--shadow-md); }
      .sidebar.mobile-open { transform: translateX(0); }
    }
  `]
})
export class AppSidebarComponent implements OnInit {
  auth = inject(AuthService);
  ctx = inject(WorkspaceContextService);
  notifs = inject(NotificationService);
  private router = inject(Router);

  @Input() collapsed = false;
  @Input() mobileOpen = false;
  @Output() toggleCollapse = new EventEmitter<void>();
  @Output() mobileClose = new EventEmitter<void>();

  ngOnInit() {
    this.ctx.loadProjects();
  }

  onOrgChange(orgId: string) {
    if (orgId === this.auth.activeOrgId()) return;
    this.auth.setActiveOrganization(orgId);
    this.ctx.loadProjects();
    window.location.reload();
  }

  onProjectChange(projectId: string) {
    this.ctx.selectProject(projectId);
  }
}
