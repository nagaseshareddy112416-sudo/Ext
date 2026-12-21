import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { environment } from '../../../environments/environment';
import { AuthService, ApiResponse } from '../../core/services/auth.service';
import { NotificationService } from '../../core/services/notification.service';
import {
  DataTableComponent,
  EmptyStateComponent,
  LoadingSkeletonComponent,
  ModalDialogComponent,
  PageHeaderComponent,
  StatusBadgeComponent,
  ThemeSwitcherComponent,
  UserAvatarComponent
} from '../../shared/ui';

@Component({
  selector: 'app-projects',
  standalone: true,
  imports: [CommonModule, FormsModule, PageHeaderComponent, ModalDialogComponent, EmptyStateComponent, LoadingSkeletonComponent],
  template: `
    <app-page-header
      eyebrow="Workspace"
      title="Projects &amp; Environments"
      subtitle="Manage target web applications, authorized domains, and replay environments">
      <button class="btn btn-primary btn-sm" (click)="showForm.set(true)">+ New Project</button>
    </app-page-header>

    <app-modal-dialog [open]="showForm()" title="Create Project" (closed)="showForm.set(false)">
      <label class="lbl">Project Name</label>
      <input class="input" [(ngModel)]="name" placeholder="e.g. Acme HR">
      <label class="lbl">Project Key (max 20 chars)</label>
      <input class="input" [(ngModel)]="key" placeholder="e.g. HR">
      <label class="lbl">Base URL</label>
      <input class="input" [(ngModel)]="baseUrl" placeholder="https://staging.acme.com">
      <div class="modal-actions">
        <button class="btn btn-secondary" (click)="showForm.set(false)">Cancel</button>
        <button class="btn btn-primary" (click)="create()">Create Project</button>
      </div>
    </app-modal-dialog>

    <app-loading-skeleton *ngIf="loading()" [rows]="3" [height]="90"></app-loading-skeleton>

    <div class="grid-cards" *ngIf="!loading() && projects().length > 0">
      <div class="card proj-card" *ngFor="let p of projects()">
        <div class="proj-top">
          <span class="badge accent mono">{{ p.key }}</span>
          <span class="mono muted">{{ p.openBugCount }} open</span>
        </div>
        <h3 class="section-heading" style="margin:8px 0 4px;">{{ p.name }}</h3>
        <div class="mono url-txt">{{ p.baseUrl }}</div>
        <div class="proj-stats">
          <span class="badge warning">Open Bugs: {{ p.openBugCount }}</span>
          <span class="badge teal">Sessions: {{ p.sessionCount }}</span>
        </div>
      </div>
    </div>

    <app-empty-state *ngIf="!loading() && projects().length === 0"
      title="No projects yet"
      description="Create your first project to configure staging environments and start testing.">
      <button class="btn btn-primary btn-sm" (click)="showForm.set(true)">+ New Project</button>
    </app-empty-state>
  `,
  styles: [`
    .lbl { display: block; font-size: 11.5px; color: var(--text-secondary); margin: 10px 0 4px; }
    .modal-actions { display: flex; justify-content: flex-end; gap: 8px; margin-top: 14px; }
    .grid-cards { display: grid; grid-template-columns: repeat(auto-fit, minmax(280px, 1fr)); gap: 16px; }
    .proj-top { display: flex; justify-content: space-between; align-items: center; }
    .url-txt { color: var(--text-muted); font-size: 11.5px; word-break: break-all; margin-bottom: 12px; }
    .proj-stats { display: flex; gap: 8px; flex-wrap: wrap; }
    .muted { color: var(--text-muted); font-size: 11.5px; }
  `]
})
export class ProjectsComponent implements OnInit {
  private http = inject(HttpClient);
  private notifs = inject(NotificationService);
  projects = signal<any[]>([]);
  showForm = signal(false);
  loading = signal(false);
  name = ''; key = ''; baseUrl = '';

  ngOnInit() { this.load(); }
  load() {
    this.loading.set(true);
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/projects`).subscribe({
      next: r => { this.loading.set(false); this.projects.set(r.data || []); },
      error: () => this.loading.set(false)
    });
  }
  create() {
    this.http.post(`${environment.apiUrl}/projects`, { name: this.name, key: this.key, baseUrl: this.baseUrl }).subscribe({
      next: () => {
        this.notifs.pushToast('Project Created', `${this.name} added`, 'success');
        this.showForm.set(false);
        this.name = this.key = this.baseUrl = '';
        this.load();
      },
      error: err => {
        this.notifs.pushToast('Project Creation Failed', err?.error?.message || 'Check Name, Key (max 20 chars), and URL.', 'error');
      }
    });
  }
}

@Component({
  selector: 'app-teams',
  standalone: true,
  imports: [CommonModule, FormsModule, PageHeaderComponent, DataTableComponent, UserAvatarComponent, StatusBadgeComponent, LoadingSkeletonComponent],
  template: `
    <app-page-header
      eyebrow="Organization"
      title="Teams &amp; Members"
      subtitle="Manage organization roles, direct member onboarding, and QA/developer access">
    </app-page-header>

    <div class="grid-2">
      <div class="card">
        <h3 class="section-heading" style="margin-bottom:10px;">Organization Members ({{ members().length }})</h3>
        <app-loading-skeleton *ngIf="loading()" [rows]="4" [height]="38"></app-loading-skeleton>
        <app-data-table *ngIf="!loading()">
          <thead><tr><th>Member</th><th>Email</th><th>Role</th><th>Status</th></tr></thead>
          <tbody>
            <tr *ngFor="let m of members()">
              <td>
                <div style="display:flex; align-items:center; gap:8px;">
                  <app-user-avatar [name]="m.fullName" [size]="24"></app-user-avatar>
                  <span>{{ m.fullName }}</span>
                </div>
              </td>
              <td class="mono">{{ m.email }}</td>
              <td><span class="badge accent">{{ roleLabel(m.role) }}</span></td>
              <td><app-status-badge [status]="m.isActive ? 'Active' : 'Inactive'"></app-status-badge></td>
            </tr>
          </tbody>
        </app-data-table>
      </div>

      <div class="card">
        <h3 class="section-heading">Add Member Directly</h3>
        <p class="sub-txt">Creates or links a developer or QA account immediately for bug assignment.</p>
        <div class="add-member-fields">
          <label class="lbl">Full Name</label>
          <input class="input" name="new_m_name" autocomplete="one-time-code" [(ngModel)]="directName" placeholder="e.g. Rohan Dev">
          <label class="lbl">Work Email</label>
          <input class="input" type="text" name="new_m_addr" autocomplete="one-time-code" [(ngModel)]="directEmail" placeholder="developer@company.com">
          <label class="lbl">Temporary Password</label>
          <input class="input" type="text" name="new_m_code" autocomplete="one-time-code" [(ngModel)]="directPassword" placeholder="Default: Reproduce123!">
          <label class="lbl">Role</label>
          <select class="select" name="new_m_role" [(ngModel)]="inviteRole">
            <option [ngValue]="2">Administrator</option>
            <option [ngValue]="3">QA Lead</option>
            <option [ngValue]="4">Tester</option>
            <option [ngValue]="5">Developer</option>
            <option [ngValue]="6">Viewer</option>
          </select>
          <button type="button" class="btn btn-primary" style="margin-top:14px; width:100%;" (click)="addDirect()">Add Member</button>
        </div>

        <div class="card" style="margin-top:16px;" *ngIf="projects().length > 0 && members().length > 0">
          <h3 class="section-heading">Project Assignments</h3>
          <p class="sub-txt">Restrict Team Leads, Testers, and Developers to specific projects.</p>
          <label class="lbl">Project</label>
          <select class="select" [(ngModel)]="assignProjectId" (ngModelChange)="loadProjectMembers()">
            <option *ngFor="let p of projects()" [value]="p.id">{{ p.name }} ({{ p.key }})</option>
          </select>
          <label class="lbl">Member</label>
          <select class="select" [(ngModel)]="assignUserId">
            <option *ngFor="let m of members()" [value]="m.userId">{{ m.fullName }} ({{ m.email }})</option>
          </select>
          <button type="button" class="btn btn-secondary" style="margin-top:12px; width:100%;" (click)="assignToProject()">Assign to Project</button>
          <div *ngIf="projectMembers().length > 0" style="margin-top:12px; display:flex; flex-direction:column; gap:6px;">
            <div *ngFor="let pm of projectMembers()" style="display:flex; justify-content:space-between; align-items:center; font-size:12px; padding:6px 8px; background:var(--surface-secondary); border-radius:6px;">
              <span>{{ pm.fullName }} ({{ pm.email }})</span>
              <button type="button" class="btn btn-secondary btn-sm" (click)="removeFromProject(pm.userId)">Remove</button>
            </div>
          </div>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .grid-2 { display: grid; grid-template-columns: 2fr 1fr; gap: 16px; align-items: start; }
    .sub-txt { font-size: 12.5px; color: var(--text-secondary); margin: 4px 0 8px; }
    .lbl { display: block; font-size: 11.5px; color: var(--text-secondary); margin: 8px 0 4px; }
    .masked-pwd { -webkit-text-security: disc; }
    @media (max-width: 960px) { .grid-2 { grid-template-columns: 1fr; } }
  `]
})
export class TeamsComponent implements OnInit {
  private http = inject(HttpClient);
  private auth = inject(AuthService);
  private notifs = inject(NotificationService);
  members = signal<any[]>([]);
  projects = signal<any[]>([]);
  projectMembers = signal<any[]>([]);
  loading = signal(false);
  assignProjectId = '';
  assignUserId = '';
  directName = '';
  directEmail = '';
  directPassword = '';
  inviteRole = 5;
  lockAutofill = true;
  lockAutofillPwd = true;

  ngOnInit() {
    this.loadMembers();
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/projects`).subscribe(r => {
      this.projects.set(r.data || []);
      if (r.data?.length) {
        this.assignProjectId = r.data[0].id;
        this.loadProjectMembers();
      }
    });
  }

  loadProjectMembers() {
    if (!this.assignProjectId) return;
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/projects/${this.assignProjectId}/members`).subscribe({
      next: r => this.projectMembers.set(r.data || [])
    });
  }

  assignToProject() {
    if (!this.assignProjectId || !this.assignUserId) return;
    this.http.post(`${environment.apiUrl}/projects/${this.assignProjectId}/members`, {
      userId: this.assignUserId,
      assignedRole: 4
    }).subscribe(() => {
      this.notifs.pushToast('Assigned', 'Member assigned to project.', 'success');
      this.loadProjectMembers();
    });
  }

  removeFromProject(userId: string) {
    if (!this.assignProjectId) return;
    this.http.delete(`${environment.apiUrl}/projects/${this.assignProjectId}/members/${userId}`).subscribe(() => {
      this.notifs.pushToast('Removed', 'Project assignment removed.', 'info');
      this.loadProjectMembers();
    });
  }

  loadMembers() {
    const orgId = this.auth.activeOrgId();
    if (orgId) {
      this.loading.set(true);
      this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/organizations/${orgId}/members`).subscribe({
        next: r => { this.loading.set(false); this.members.set(r.data || []); },
        error: () => this.loading.set(false)
      });
    }
  }

  addDirect() {
    const orgId = this.auth.activeOrgId();
    if (!orgId || !this.directEmail) return;
    this.http.post(`${environment.apiUrl}/organizations/${orgId}/members/direct`, {
      email: this.directEmail,
      fullName: this.directName,
      role: this.inviteRole,
      password: this.directPassword || undefined
    }).subscribe({
      next: () => {
        this.notifs.pushToast('Member Added', `${this.directEmail} added to organization`, 'success');
        this.directName = this.directEmail = this.directPassword = '';
        this.loadMembers();
      },
      error: err => {
        this.notifs.pushToast('Failed to Add Member', err?.error?.message || 'Permission or validation error', 'error');
      }
    });
  }

  roleLabel(r: number) { return ['', 'Owner', 'Administrator', 'QA Lead', 'Tester', 'Developer', 'Viewer'][r] || 'Tester'; }
}

@Component({
  selector: 'app-notifications-page',
  standalone: true,
  imports: [CommonModule, RouterModule, PageHeaderComponent, EmptyStateComponent],
  template: `
    <app-page-header
      eyebrow="Inbox"
      title="Notification Center"
      subtitle="Real-time bug submissions, replay completions, and mentions">
      <button class="btn btn-secondary btn-sm" (click)="notifs.markAllRead()">Mark All Read</button>
    </app-page-header>

    <div class="card">
      <div class="n-item" *ngFor="let n of notifs.notifications()" [class.unread]="!n.isRead" (click)="notifs.markRead(n.id)">
        <div>
          <div style="display:flex; align-items:center; gap:8px;">
            <span class="unread-dot" *ngIf="!n.isRead"></span>
            <strong>{{ n.title }}</strong>
          </div>
          <div class="n-msg">{{ n.message }}</div>
        </div>
        <div class="mono n-time">{{ n.createdAt | date:'short' }}</div>
      </div>

      <app-empty-state *ngIf="notifs.notifications().length === 0"
        title="You're all caught up"
        description="New bug assignments, replay results, and test run updates will appear here.">
      </app-empty-state>
    </div>
  `,
  styles: [`
    .n-item { display: flex; justify-content: space-between; align-items: flex-start; gap: 12px; padding: 12px; border-bottom: 1px solid var(--border-default); cursor: pointer; border-radius: var(--radius-xs); }
    .n-item:hover { background: var(--bg-hover); }
    .n-item.unread { background: var(--accent-primary-soft); }
    .unread-dot { width: 7px; height: 7px; border-radius: 50%; background: var(--accent-primary); }
    .n-msg { font-size: 12.5px; color: var(--text-secondary); margin-top: 3px; }
    .n-time { color: var(--text-muted); font-size: 11px; white-space: nowrap; }
  `]
})
export class NotificationsPageComponent {
  notifs = inject(NotificationService);
}

@Component({
  selector: 'app-settings',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, PageHeaderComponent, ThemeSwitcherComponent, DataTableComponent],
  template: `
    <app-page-header
      eyebrow="Preferences &amp; Access"
      title="Workspace Settings"
      subtitle="Manage your profile, appearance theme, organization details, and role permissions">
    </app-page-header>

    <div class="settings-tabs">
      <button type="button" class="tab-btn" [class.active]="tab === 'profile'" (click)="tab = 'profile'">Profile</button>
      <button type="button" class="tab-btn" [class.active]="tab === 'org'" (click)="tab = 'org'">Organization</button>
      <button type="button" class="tab-btn" [class.active]="tab === 'perms'" (click)="tab = 'perms'">Permissions</button>
      <button type="button" class="tab-btn" *ngIf="auth.isAdmin() || auth.isQa()" [class.active]="tab === 'selftest'" (click)="tab = 'selftest'">Self-Test QA</button>
    </div>

    <div class="card settings-card" *ngIf="tab === 'profile'">
      <h3 class="section-heading" style="margin-bottom:12px;">Profile &amp; Appearance</h3>
      <label class="lbl">Full Name</label>
      <input class="input" [(ngModel)]="fullName">
      <label class="lbl">Job Title</label>
      <input class="input" [(ngModel)]="jobTitle" placeholder="Senior QA Engineer">
      <label class="lbl">Theme Preference</label>
      <div style="margin-top:4px;"><app-theme-switcher></app-theme-switcher></div>
      <button class="btn btn-primary" style="margin-top:16px;" (click)="save()">Save Profile</button>
    </div>

    <div class="card settings-card" *ngIf="tab === 'org'">
      <h3 class="section-heading" style="margin-bottom:12px;">Organization Details</h3>
      <div class="meta-row"><span class="lbl-inline">Active Organization</span><strong>{{ auth.activeOrg().name || 'N/A' }}</strong></div>
      <div class="meta-row"><span class="lbl-inline">Slug</span><span class="mono">{{ auth.activeOrg().slug || 'N/A' }}</span></div>
      <div class="meta-row"><span class="lbl-inline">Plan Tier</span><span class="badge accent">{{ auth.activeOrg().planTier || 'Standard' }}</span></div>
      <div class="meta-row"><span class="lbl-inline">Your Role</span><span class="badge teal">{{ auth.roleLabel() }}</span></div>
    </div>

    <div class="card" *ngIf="tab === 'perms'">
      <h3 class="section-heading" style="margin-bottom:10px;">Role Permission Matrix</h3>
      <app-data-table>
        <thead><tr><th>Capability</th><th>Owner / Admin</th><th>QA Lead / Tester</th><th>Developer</th><th>Viewer</th></tr></thead>
        <tbody>
          <tr><td>Record Sessions &amp; Submit Bugs</td><td><span class="badge success">Allowed</span></td><td><span class="badge success">Allowed</span></td><td><span class="badge success">Allowed</span></td><td><span class="badge neutral">Read-only</span></td></tr>
          <tr><td>Field Discovery &amp; Breaker Studio</td><td><span class="badge success">Allowed</span></td><td><span class="badge success">Allowed</span></td><td><span class="badge neutral">Hidden</span></td><td><span class="badge neutral">Hidden</span></td></tr>
          <tr><td>Playwright Bug Replay</td><td><span class="badge success">Allowed</span></td><td><span class="badge success">Allowed</span></td><td><span class="badge success">Allowed</span></td><td><span class="badge neutral">Read-only</span></td></tr>
          <tr><td>Projects, Environments &amp; Teams</td><td><span class="badge success">Allowed</span></td><td><span class="badge neutral">Read-only</span></td><td><span class="badge neutral">Hidden</span></td><td><span class="badge neutral">Hidden</span></td></tr>
        </tbody>
      </app-data-table>
    </div>
    <div class="card settings-card" *ngIf="tab === 'selftest' && (auth.isAdmin() || auth.isQa())">
      <h3 class="section-heading" style="margin-bottom:8px;">Self-Test QA &amp; Release Gate</h3>
      <p style="color:var(--text-secondary); font-size:13px; margin:0 0 14px;">
        Verify KinetixQA's internal bug detection, severity/priority rules, report accuracy, field boundaries, and statistics against controlled fixtures.
      </p>
      <a routerLink="/qa-verification" class="btn btn-primary">Open Self-Test QA</a>
    </div>
  `,
  styles: [`
    .settings-tabs { display: flex; gap: 6px; margin-bottom: 14px; }
    .tab-btn {
      background: var(--surface-primary); border: 1px solid var(--border-default); color: var(--text-secondary);
      padding: 6px 14px; border-radius: var(--radius-xs); font: inherit; font-size: 12.5px; font-weight: 600; cursor: pointer;
      &.active { background: var(--accent-primary-soft); border-color: var(--accent-primary); color: var(--accent-primary); }
    }
    .settings-card { max-width: 560px; }
    .lbl { display: block; font-size: 11.5px; color: var(--text-secondary); margin: 10px 0 4px; }
    .meta-row { display: flex; justify-content: space-between; align-items: center; padding: 9px 0; border-bottom: 1px solid var(--border-default); }
    .lbl-inline { color: var(--text-secondary); font-size: 12.5px; }
  `]
})
export class SettingsComponent {
  private http = inject(HttpClient);
  auth = inject(AuthService);
  private notifs = inject(NotificationService);
  tab: 'profile' | 'org' | 'perms' | 'selftest' = 'profile';
  fullName = this.auth.user()?.fullName || '';
  jobTitle = this.auth.user()?.jobTitle || '';

  save() {
    this.http.put(`${environment.apiUrl}/auth/profile`, { fullName: this.fullName, jobTitle: this.jobTitle }).subscribe(() => {
      this.notifs.pushToast('Profile Saved', 'Your profile settings were updated.', 'success');
      this.auth.refreshMe().subscribe();
    });
  }
}
