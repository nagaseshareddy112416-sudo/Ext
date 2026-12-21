import { Component, EventEmitter, Input, OnInit, Output, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { AuthService, ApiResponse } from '../core/services/auth.service';
import { NotificationService } from '../core/services/notification.service';
import { UserAvatarComponent } from '../shared/ui';
import { environment } from '../../environments/environment';

@Component({
  selector: 'app-sidebar',
  standalone: true,
  imports: [CommonModule, RouterModule, FormsModule, UserAvatarComponent],
  template: `
    <aside class="sidebar" [class.collapsed]="collapsed" [class.mobile-open]="mobileOpen">
      <div class="sb-brand">
        <a routerLink="/dashboard" class="brand-link" (click)="mobileClose.emit()">
          <div class="logo-mark">R</div>
          <span class="brand-name" *ngIf="!collapsed">REPRODUCE</span>
        </a>
        <button type="button" class="collapse-btn" (click)="toggleCollapse.emit()" [title]="collapsed ? 'Expand sidebar' : 'Collapse sidebar'">
          {{ collapsed ? '»' : '«' }}
        </button>
      </div>

      <div class="sb-switchers" *ngIf="!collapsed">
        <div class="sw-group" *ngIf="auth.organizations().length > 0">
          <label class="sw-label">Organization</label>
          <select class="select sw-select" data-repro-ignore="true"
                  [ngModel]="auth.activeOrgId()" (ngModelChange)="onOrgChange($event)">
            <option *ngFor="let o of auth.organizations()" [value]="o.id">{{ o.name }}</option>
          </select>
        </div>
        <div class="sw-group" *ngIf="projects().length > 0">
          <label class="sw-label">Active Project</label>
          <select class="select sw-select" data-repro-ignore="true"
                  [ngModel]="selectedProjectId" (ngModelChange)="onProjectChange($event)">
            <option *ngFor="let p of projects()" [value]="p.id">{{ p.name }} ({{ p.key }})</option>
          </select>
        </div>
      </div>

      <nav class="sb-nav">
        <div class="nav-group">
          <div class="nav-label" *ngIf="!collapsed">Core</div>
          <a routerLink="/dashboard" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">◈</span>
            <span class="nav-txt" *ngIf="!collapsed">{{ auth.isDeveloper() ? 'Dev Queue' : 'Command Center' }}</span>
          </a>
          <a routerLink="/bugs" [queryParams]="auth.isDeveloper() ? { assignedToMe: true } : null"
             routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">⌖</span>
            <span class="nav-txt" *ngIf="!collapsed">{{ auth.isDeveloper() ? 'Assigned Bugs' : 'Bug Reports' }}</span>
          </a>
          <a routerLink="/sessions" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">▶</span>
            <span class="nav-txt" *ngIf="!collapsed">Session Explorer</span>
          </a>
        </div>

        <div class="nav-group" *ngIf="!auth.isDeveloper()">
          <div class="nav-label" *ngIf="!collapsed">Testing &amp; BI</div>
          <a routerLink="/testing" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">⚡</span>
            <span class="nav-txt" *ngIf="!collapsed">Field Testing Studio</span>
          </a>
          <a *ngIf="auth.isAdmin() || auth.isQa()" routerLink="/qa-verification" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">✓</span>
            <span class="nav-txt" *ngIf="!collapsed">QA Accuracy</span>
          </a>
          <a *ngIf="auth.isAdmin() || auth.isQa()" routerLink="/analytics" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">◔</span>
            <span class="nav-txt" *ngIf="!collapsed">Analytics BI</span>
          </a>
        </div>

        <div class="nav-group" *ngIf="auth.isAdmin()">
          <div class="nav-label" *ngIf="!collapsed">Workspace</div>
          <a routerLink="/projects" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">◫</span>
            <span class="nav-txt" *ngIf="!collapsed">Projects &amp; Envs</span>
          </a>
          <a routerLink="/teams" routerLinkActive="active" class="nav-item" (click)="mobileClose.emit()">
            <span class="nav-ic">◎</span>
            <span class="nav-txt" *ngIf="!collapsed">Teams &amp; Members</span>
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
            <span class="nav-txt" *ngIf="!collapsed">Settings</span>
          </a>
        </div>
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
  notifs = inject(NotificationService);
  private http = inject(HttpClient);

  @Input() collapsed = false;
  @Input() mobileOpen = false;
  @Output() toggleCollapse = new EventEmitter<void>();
  @Output() mobileClose = new EventEmitter<void>();

  projects = signal<any[]>([]);
  selectedProjectId = localStorage.getItem('reproduce_project_id') || '';

  ngOnInit() {
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/projects`).subscribe({
      next: res => {
        this.projects.set(res.data || []);
        if (res.data?.length && !res.data.some(p => p.id === this.selectedProjectId)) {
          this.selectedProjectId = res.data[0].id;
          localStorage.setItem('reproduce_project_id', this.selectedProjectId);
        }
      },
      error: () => {}
    });
  }

  onOrgChange(orgId: string) {
    if (orgId === this.auth.activeOrgId()) return;
    this.auth.setActiveOrganization(orgId);
    window.location.reload();
  }

  onProjectChange(projectId: string) {
    this.selectedProjectId = projectId;
    localStorage.setItem('reproduce_project_id', projectId);
  }
}
