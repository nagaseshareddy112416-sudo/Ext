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
        <a routerLink="/dashboard" class="brand-link" (click)="mobileClose.emit()">
          <div class="logo-mark">K</div>
          <span class="brand-name" *ngIf="!collapsed">KINETIXQA</span>
        </a>
        <button type="button" class="collapse-btn" (click)="toggleCollapse.emit()" [title]="collapsed ? 'Expand sidebar' : 'Collapse sidebar'">
          {{ collapsed ? '»' : '«' }}
        </button>
      </div>

      <div class="sb-switchers" *ngIf="!collapsed && (auth.isSuperAdmin() || ctx.projects().length > 0)">
        <div class="sw-group" *ngIf="auth.isSuperAdmin() && auth.organizations().length > 0">
          <label class="sw-label">Organization (Super Admin)</label>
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
          <div class="sw-static">{{ ctx.projects()[0].name }} ({{ ctx.projects()[0].key }})</div>
        </div>
      </div>

      <nav class="sb-nav">
        <div class="nav-group" *ngIf="auth.isSuperAdmin()">
          <div class="nav-label" *ngIf="!collapsed">Super Admin</div>
          <a routerLink="/super-admin" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">★</span>
            <span class="nav-txt" *ngIf="!collapsed">Organizations</span>
          </a>
          <a routerLink="/dashboard" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">◈</span>
            <span class="nav-txt" *ngIf="!collapsed">Org Dashboard</span>
          </a>
          <a routerLink="/projects" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">◫</span>
            <span class="nav-txt" *ngIf="!collapsed">Org Projects</span>
          </a>
        </div>

        <ng-container *ngIf="!auth.isSuperAdmin()">
        <div class="nav-group">
          <div class="nav-label" *ngIf="!collapsed">Core</div>
          <a routerLink="/dashboard" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">◈</span>
            <span class="nav-txt" *ngIf="!collapsed">Overview</span>
          </a>
          <a *ngIf="!auth.isAdmin() && !auth.isTeamLead()" routerLink="/tasks" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">☑</span>
            <span class="nav-txt" *ngIf="!collapsed">My Tasks</span>
          </a>
          <a routerLink="/bugs" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">⌖</span>
            <span class="nav-txt" *ngIf="!collapsed">Issues</span>
          </a>
          <a *ngIf="!auth.isDeveloper()" routerLink="/sessions" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">▶</span>
            <span class="nav-txt" *ngIf="!collapsed">Recordings</span>
          </a>
          <a *ngIf="!auth.isAdmin() && !auth.isTeamLead() && !auth.isDeveloper()" routerLink="/bugs" [queryParams]="{ reportedByMe: true }" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">⚑</span>
            <span class="nav-txt" *ngIf="!collapsed">My Reports</span>
          </a>
        </div>

        <div class="nav-group" *ngIf="!auth.isDeveloper()">
          <div class="nav-label" *ngIf="!collapsed">Testing &amp; BI</div>
          <a routerLink="/testing" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">⚡</span>
            <span class="nav-txt" *ngIf="!collapsed">Input Tester</span>
          </a>
          <a *ngIf="auth.hasPermission('analytics.project')" routerLink="/analytics" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">◔</span>
            <span class="nav-txt" *ngIf="!collapsed">Insights</span>
          </a>
          <a *ngIf="auth.isTeamLead()" routerLink="/tasks" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">☑</span>
            <span class="nav-txt" *ngIf="!collapsed">Tasks</span>
          </a>
        </div>

        <div class="nav-group" *ngIf="auth.isOrgAdmin() || auth.isTeamLead()">
          <div class="nav-label" *ngIf="!collapsed">Workspace</div>
          <a *ngIf="auth.isOrgAdmin()" routerLink="/projects" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">◫</span>
            <span class="nav-txt" *ngIf="!collapsed">Projects</span>
          </a>
          <a *ngIf="auth.hasPermission('user.view')" routerLink="/teams" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">◎</span>
            <span class="nav-txt" *ngIf="!collapsed">{{ auth.isOrgAdmin() ? 'Team Management' : 'Team' }}</span>
          </a>
        </div>

        <div class="nav-group">
          <div class="nav-label" *ngIf="!collapsed">System</div>
          <a routerLink="/notifications" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">🔔</span>
            <span class="nav-txt" *ngIf="!collapsed">Notifications</span>
            <span class="nav-badge" *ngIf="!collapsed && notifs.unreadCount() > 0">{{ notifs.unreadCount() }}</span>
          </a>
          <a routerLink="/settings" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">⚙</span>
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
      width: 248px; height: 100vh; position: sticky; top: 0; flex-shrink: 0;
      background: var(--bg-sidebar); border-right: 1px solid var(--border-default);
      display: flex; flex-direction: column; padding: 14px 12px; gap: 14px;
      transition: width var(--transition-fast), transform var(--transition-fast);
      z-index: 45;
    }
    .sidebar.collapsed { width: 68px; align-items: center; padding: 14px 8px; }
    .sb-brand { display: flex; align-items: center; justify-content: space-between; width: 100%; gap: 8px; }
    .brand-link { display: flex; align-items: center; gap: 9px; color: var(--text-primary); }
    .logo-mark {
      width: 28px; height: 28px; border-radius: 7px; display: grid; place-items: center; flex-shrink: 0;
      font-weight: 800; font-size: 13px; color: #fff;
      background: linear-gradient(135deg, var(--accent-primary), var(--accent-secondary));
    }
    .brand-name { font-weight: 700; font-size: 13.5px; letter-spacing: 0.04em; }
    .collapse-btn {
      background: var(--surface-secondary); border: 1px solid var(--border-default); color: var(--text-secondary);
      width: 24px; height: 24px; border-radius: 6px; cursor: pointer; display: grid; place-items: center; font-size: 12px;
      &:hover { color: var(--text-primary); border-color: var(--border-strong); }
    }
    .sb-switchers { display: flex; flex-direction: column; gap: 8px; padding-bottom: 10px; border-bottom: 1px solid var(--border-default); }
    .sw-label { display: block; font-size: 10px; text-transform: uppercase; letter-spacing: 0.06em; color: var(--text-muted); margin-bottom: 3px; }
    .sw-select { padding: 5px 8px; font-size: 12px; font-weight: 500; }
    .sw-static { padding: 6px 9px; font-size: 12px; font-weight: 600; color: var(--text-primary); background: var(--surface-secondary); border: 1px solid var(--border-default); border-radius: var(--radius-xs); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .sb-nav { flex: 1; overflow-y: auto; display: flex; flex-direction: column; gap: 14px; width: 100%; }
    .nav-group { display: flex; flex-direction: column; gap: 2px; }
    .nav-label { font-size: 10px; font-weight: 600; text-transform: uppercase; letter-spacing: 0.07em; color: var(--text-muted); padding: 0 8px 4px; }
    .nav-item {
      position: relative; display: flex; align-items: center; gap: 10px; padding: 7px 10px; border-radius: var(--radius-xs);
      color: var(--text-secondary); font-size: 13px; font-weight: 500; transition: all var(--transition-fast);
      &:hover { color: var(--text-primary); background: var(--surface-secondary); }
      &.active {
        color: var(--text-primary); background: var(--accent-primary-soft); font-weight: 600;
        &::before {
          content: ""; position: absolute; left: 0; top: 5px; bottom: 5px; width: 3px;
          border-radius: 99px; background: var(--accent-primary);
        }
      }
    }
    .sidebar.collapsed .nav-item { justify-content: center; padding: 9px; }
    .nav-ic { font-size: 13px; width: 18px; text-align: center; flex-shrink: 0; }
    .nav-txt { flex: 1; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .nav-badge { background: var(--accent-primary); color: #fff; font-size: 10px; font-weight: 700; padding: 1px 6px; border-radius: 99px; }
    .sb-footer {
      display: flex; align-items: center; gap: 10px; padding-top: 10px;
      border-top: 1px solid var(--border-default); width: 100%;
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
