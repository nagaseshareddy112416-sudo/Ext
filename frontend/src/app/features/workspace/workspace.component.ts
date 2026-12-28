import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { Router, RouterModule } from '@angular/router';
import { environment } from '../../../environments/environment';
import { AuthService, ApiResponse } from '../../core/services/auth.service';
import { WorkspaceContextService } from '../../core/services/workspace-context.service';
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
      <div class="card proj-card clickable" *ngFor="let p of projects()" (click)="openDetails(p)">
        <div class="proj-top">
          <span class="badge accent mono">{{ p.key }}</span>
          <span class="mono muted">{{ p.openBugCount }} open</span>
        </div>
        <h3 class="section-heading" style="margin:8px 0 4px;">{{ p.name }}</h3>
        <div class="mono url-txt">{{ p.baseUrl }}</div>
        <div class="proj-stats">
          <span class="badge warning">Open Bugs: {{ p.openBugCount }}</span>
          <span class="badge teal">Sessions: {{ p.sessionCount }}</span>
          <button *ngIf="auth.isAdmin()" type="button" class="btn btn-secondary btn-sm" style="margin-left:auto;" (click)="$event.stopPropagation(); openTeamModal(p)">Assign Team</button>
        </div>
      </div>
    </div>

    <app-modal-dialog [open]="!!detailProject()" [title]="(detailProject()?.name || '') + ' (' + (detailProject()?.key || '') + ')'" (closed)="detailProject.set(null)">
      <div *ngIf="detailProject() as dp">
        <div class="detail-meta">
          <div><span class="muted">Base URL:</span> <span class="mono">{{ dp.baseUrl }}</span></div>
          <div *ngIf="dp.description"><span class="muted">Description:</span> {{ dp.description }}</div>
          <div class="proj-stats" style="margin-top:8px;">
            <span class="badge warning">Open Bugs: {{ dp.openBugCount }}</span>
            <span class="badge teal">Sessions: {{ dp.sessionCount }}</span>
            <span class="badge accent" *ngIf="dp.createdAt">Created {{ dp.createdAt | date:'mediumDate' }}</span>
          </div>
        </div>

        <div class="lbl" style="font-weight:700; margin-top:14px;">Environments ({{ detailEnvs().length }})</div>
        <div *ngIf="loadingDetails()" class="muted">Loading details...</div>
        <div class="pm-list" *ngIf="!loadingDetails() && detailEnvs().length > 0">
          <div class="pm-row" *ngFor="let e of detailEnvs()">
            <div>
              <strong>{{ e.name }}</strong>
              <div class="mono muted">{{ e.baseUrl }}</div>
            </div>
            <span class="badge teal">{{ e.allowBreakerTesting ? 'Testing Enabled' : 'Restricted' }}</span>
          </div>
        </div>

        <div class="lbl" style="font-weight:700; margin-top:14px;">Assigned Team ({{ detailMembers().length }})</div>
        <div *ngIf="!loadingDetails() && detailMembers().length === 0" class="muted">No members assigned yet.</div>
        <div class="pm-list" *ngIf="!loadingDetails() && detailMembers().length > 0">
          <div class="pm-row" *ngFor="let m of detailMembers()">
            <div>
              <strong>{{ m.fullName }}</strong>
              <div class="muted">{{ m.email }}</div>
            </div>
            <span class="badge accent">{{ roleLabel(m.assignedRole) }}</span>
          </div>
        </div>

        <div class="modal-actions" style="flex-wrap:wrap; margin-top:16px;">
          <button type="button" class="btn btn-secondary btn-sm" (click)="openProjectRoute(dp, '/dashboard')">Overview</button>
          <button type="button" class="btn btn-secondary btn-sm" (click)="openProjectRoute(dp, '/bugs')">Issues</button>
          <button type="button" class="btn btn-secondary btn-sm" (click)="openProjectRoute(dp, '/sessions')">Recordings</button>
          <button type="button" class="btn btn-secondary btn-sm" (click)="openProjectRoute(dp, '/testing')">Input Tester</button>
          <button *ngIf="auth.isAdmin()" type="button" class="btn btn-primary btn-sm" (click)="detailProject.set(null); openTeamModal(dp)">Manage Team</button>
        </div>
      </div>
    </app-modal-dialog>

    <app-modal-dialog [open]="!!teamProject()" [title]="'Assign Team — ' + (teamProject()?.name || '')" (closed)="teamProject.set(null)">
      <label class="lbl">Select Organization Member</label>
      <select class="select" [(ngModel)]="assignUserId">
        <option *ngFor="let m of orgMembers()" [value]="m.userId">{{ m.fullName }} ({{ m.email }})</option>
      </select>
      <label class="lbl">Project Role</label>
      <select class="select" [(ngModel)]="assignRole">
        <option [ngValue]="3">Team Lead</option>
        <option [ngValue]="4">Tester</option>
        <option [ngValue]="5">Developer</option>
        <option [ngValue]="6">Viewer</option>
      </select>
      <div class="modal-actions" style="margin-bottom:12px;">
        <button class="btn btn-primary btn-sm" [disabled]="!assignUserId || savingMember()" (click)="assignMember()">
          {{ savingMember() ? 'Assigning...' : '+ Assign to Project' }}
        </button>
      </div>
      <div class="lbl" style="font-weight:700; margin-top:6px;">Assigned Members ({{ projectMembers().length }})</div>
      <div *ngIf="loadingMembers()" class="muted">Loading members...</div>
      <div *ngIf="!loadingMembers() && projectMembers().length === 0" class="muted">No members assigned to this project yet.</div>
      <div class="pm-list" *ngIf="!loadingMembers() && projectMembers().length > 0">
        <div class="pm-row" *ngFor="let pm of projectMembers()">
          <div>
            <strong>{{ pm.fullName }}</strong>
            <div class="muted">{{ pm.email }}</div>
          </div>
          <div style="display:flex; align-items:center; gap:8px;">
            <span class="badge accent">{{ roleLabel(pm.assignedRole) }}</span>
            <button type="button" class="btn btn-secondary btn-sm" (click)="removeMember(pm.userId)">Remove</button>
          </div>
        </div>
      </div>
    </app-modal-dialog>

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
    .proj-stats { display: flex; gap: 8px; flex-wrap: wrap; align-items: center; }
    .muted { color: var(--text-muted); font-size: 11.5px; }
    .proj-card.clickable { cursor: pointer; transition: border-color .15s, transform .12s; }
    .proj-card.clickable:hover { border-color: var(--accent-primary); transform: translateY(-2px); }
    .detail-meta { padding: 10px 12px; background: var(--bg-elevated); border: 1px solid var(--border-default); border-radius: 8px; font-size: 12px; display: flex; flex-direction: column; gap: 4px; }
    .pm-list { display: flex; flex-direction: column; gap: 8px; max-height: 220px; overflow-y: auto; margin-top: 6px; }
    .pm-row { display: flex; justify-content: space-between; align-items: center; gap: 10px; padding: 8px 10px; background: var(--bg-elevated); border: 1px solid var(--border-default); border-radius: 8px; }
  `]
})
export class ProjectsComponent implements OnInit {
  private http = inject(HttpClient);
  private router = inject(Router);
  private ctx = inject(WorkspaceContextService);
  auth = inject(AuthService);
  private notifs = inject(NotificationService);
  projects = signal<any[]>([]);
  showForm = signal(false);
  loading = signal(false);
  detailProject = signal<any>(null);
  detailEnvs = signal<any[]>([]);
  detailMembers = signal<any[]>([]);
  loadingDetails = signal(false);
  teamProject = signal<any>(null);
  orgMembers = signal<any[]>([]);
  projectMembers = signal<any[]>([]);
  loadingMembers = signal(false);
  savingMember = signal(false);
  assignUserId = '';
  assignRole = 4;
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

  openDetails(p: any) {
    this.detailProject.set(p);
    this.loadingDetails.set(true);
    this.detailEnvs.set([]);
    this.detailMembers.set([]);
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/environments?projectId=${p.id}`).subscribe({
      next: r => this.detailEnvs.set(r.data || [])
    });
    if (this.auth.isAdmin()) {
      this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/projects/${p.id}/members`).subscribe({
        next: r => { this.loadingDetails.set(false); this.detailMembers.set(r.data || []); },
        error: () => this.loadingDetails.set(false)
      });
    } else {
      this.loadingDetails.set(false);
    }
  }

  openProjectRoute(p: any, route: string) {
    this.ctx.selectProject(p.id);
    this.detailProject.set(null);
    this.router.navigate([route]);
  }

  openTeamModal(p: any) {
    this.teamProject.set(p);
    this.loadProjectMembers(p.id);
    const orgId = this.auth.activeOrgId();
    if (orgId && this.orgMembers().length === 0) {
      this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/organizations/${orgId}/members`).subscribe({
        next: r => {
          const list = (r.data || []).filter(m => m.isActive !== false);
          this.orgMembers.set(list);
          if (list.length > 0 && !this.assignUserId) this.assignUserId = list[0].userId;
        }
      });
    }
  }

  loadProjectMembers(projectId: string) {
    this.loadingMembers.set(true);
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/projects/${projectId}/members`).subscribe({
      next: r => { this.loadingMembers.set(false); this.projectMembers.set(r.data || []); },
      error: () => this.loadingMembers.set(false)
    });
  }

  assignMember() {
    const p = this.teamProject();
    if (!p || !this.assignUserId) return;
    this.savingMember.set(true);
    this.http.post(`${environment.apiUrl}/projects/${p.id}/members`, {
      userId: this.assignUserId,
      assignedRole: this.assignRole
    }).subscribe({
      next: () => {
        this.savingMember.set(false);
        this.notifs.pushToast('Member Assigned', `Added to ${p.name}`, 'success');
        this.loadProjectMembers(p.id);
      },
      error: err => {
        this.savingMember.set(false);
        this.notifs.pushToast('Assignment Failed', err?.error?.message || 'Could not assign member.', 'error');
      }
    });
  }

  removeMember(userId: string) {
    const p = this.teamProject();
    if (!p) return;
    this.http.delete(`${environment.apiUrl}/projects/${p.id}/members/${userId}`).subscribe({
      next: () => {
        this.notifs.pushToast('Member Removed', `Removed from ${p.name}`, 'info');
        this.loadProjectMembers(p.id);
      }
    });
  }

  roleLabel(r: number) { return ['', 'Owner', 'Admin', 'Team Lead', 'Tester', 'Developer', 'Viewer'][r] || 'Member'; }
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
        <h3 class="section-heading">Create User for Organization</h3>
        <p class="sub-txt">Add a Team Lead, Employee / Tester, Developer, or Organization Admin and optionally assign them to a project.</p>
        <form (ngSubmit)="addDirect()" class="add-member-fields">
          <div class="form-row-2">
            <div>
              <label class="lbl">Full Name *</label>
              <input class="input" name="new_m_name" autocomplete="off" [(ngModel)]="directName" placeholder="e.g. Rohan Sharma" required>
            </div>
            <div>
              <label class="lbl">Job Title</label>
              <input class="input" name="new_m_title" autocomplete="off" [(ngModel)]="directJobTitle" placeholder="e.g. QA Tester / Developer">
            </div>
          </div>

          <label class="lbl">Work Email *</label>
          <input class="input" type="email" name="new_m_addr" autocomplete="off" [(ngModel)]="directEmail" placeholder="rohan@company.com" required>

          <div class="form-row-2">
            <div>
              <label class="lbl">Role *</label>
              <select class="select" name="new_m_role" [(ngModel)]="inviteRole">
                <option [ngValue]="2">Organization Admin</option>
                <option [ngValue]="3">Team Lead</option>
                <option [ngValue]="4">Employee / Tester</option>
                <option [ngValue]="5">Developer</option>
              </select>
            </div>
            <div>
              <label class="lbl">Assign to Project</label>
              <select class="select" name="new_m_proj" [(ngModel)]="directProjectId">
                <option value="">All / Assign Later</option>
                <option *ngFor="let p of projects()" [value]="p.id">{{ p.name }} ({{ p.key }})</option>
              </select>
            </div>
          </div>

          <label class="lbl">Temporary Password</label>
          <div style="display:flex; gap:8px;">
            <input class="input" [type]="showMemberPwd ? 'text' : 'password'" name="temp_access_code" autocomplete="off" [(ngModel)]="directPassword" placeholder="Default: Reproduce123!">
            <button type="button" class="btn btn-secondary btn-sm" (click)="showMemberPwd = !showMemberPwd">{{ showMemberPwd ? 'Hide' : 'Show' }}</button>
          </div>

          <button type="submit" class="btn btn-primary" style="margin-top:14px; width:100%;" [disabled]="!directEmail.trim() || !directName.trim()">
            Create User
          </button>
        </form>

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
    .grid-2 { display: grid; grid-template-columns: 1.7fr 1.1fr; gap: 16px; align-items: start; }
    .form-row-2 { display: grid; grid-template-columns: 1fr 1fr; gap: 10px; }
    .sub-txt { font-size: 12.5px; color: var(--text-secondary); margin: 4px 0 8px; }
    .lbl { display: block; font-size: 11.5px; color: var(--text-secondary); margin: 8px 0 4px; }
    .masked-pwd { -webkit-text-security: disc; }
    @media (max-width: 960px) { .grid-2, .form-row-2 { grid-template-columns: 1fr; } }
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
  directJobTitle = '';
  directProjectId = '';
  showMemberPwd = true;
  inviteRole = 4;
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
      email: this.directEmail.trim(),
      fullName: this.directName.trim(),
      jobTitle: this.directJobTitle.trim() || undefined,
      role: this.inviteRole,
      password: this.directPassword || undefined,
      projectId: this.directProjectId || undefined
    }).subscribe({
      next: () => {
        this.notifs.pushToast('User Created', `${this.directEmail} added to organization`, 'success');
        this.directName = this.directEmail = this.directPassword = this.directJobTitle = '';
        this.loadMembers();
        if (this.directProjectId) this.loadProjectMembers();
      },
      error: err => {
        this.notifs.pushToast('Failed to Create User', err?.error?.message || 'Permission or validation error', 'error');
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
    .n-item { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: flex-start; gap: 10px; padding: 12px; border-bottom: 1px solid var(--border-default); cursor: pointer; border-radius: var(--radius-xs); }
    .n-item > div:first-child { min-width: 0; flex: 1 1 220px; }
    .n-item:hover { background: var(--bg-hover); }
    .n-item.unread { background: var(--accent-primary-soft); }
    .unread-dot { width: 7px; height: 7px; border-radius: 50%; background: var(--accent-primary); flex-shrink: 0; }
    .n-msg { font-size: 12.5px; color: var(--text-secondary); margin-top: 3px; overflow-wrap: anywhere; }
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
