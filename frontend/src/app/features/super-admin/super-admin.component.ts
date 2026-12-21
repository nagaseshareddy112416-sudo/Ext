import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { ApiResponse, AuthService } from '../../core/services/auth.service';
import { WorkspaceContextService } from '../../core/services/workspace-context.service';
import { NotificationService } from '../../core/services/notification.service';
import { DataTableComponent, PageHeaderComponent, StatCardComponent } from '../../shared/ui';

@Component({
  selector: 'app-super-admin',
  standalone: true,
  imports: [CommonModule, FormsModule, PageHeaderComponent, StatCardComponent, DataTableComponent],
  template: `
    <app-page-header
      eyebrow="Platform Control · Super Admin"
      title="Super Admin Portal"
      subtitle="Approve organization registrations, manage tenants, and monitor all projects and users across KinetixQA">
      <button type="button" class="btn btn-secondary btn-sm" (click)="loadAll()">Refresh</button>
    </app-page-header>

    <div class="kpi-grid" *ngIf="dashboard() as d">
      <app-stat-card label="Total Organizations" [value]="d.totalOrganizations" tone="accent"></app-stat-card>
      <app-stat-card label="Active Organizations" [value]="d.activeOrganizations" tone="teal"></app-stat-card>
      <app-stat-card label="Pending Approvals" [value]="d.pendingApprovals" [tone]="d.pendingApprovals > 0 ? 'warning' : 'success'"></app-stat-card>
      <app-stat-card label="Suspended Organizations" [value]="d.suspendedOrganizations" [tone]="d.suspendedOrganizations > 0 ? 'error' : 'neutral'"></app-stat-card>
      <app-stat-card label="Total Projects" [value]="d.totalProjects" tone="info"></app-stat-card>
      <app-stat-card label="Total Users" [value]="d.totalUsers" tone="neutral"></app-stat-card>
      <app-stat-card label="Testing Sessions" [value]="d.totalSessions" tone="info"></app-stat-card>
      <app-stat-card label="Total Bugs" [value]="d.totalBugs" tone="error"></app-stat-card>
    </div>

    <div class="tabs">
      <button type="button" class="tab-btn" [class.active]="tab === 'orgs'" (click)="tab = 'orgs'">
        Organizations ({{ orgs().length }})
      </button>
      <button type="button" class="tab-btn" [class.active]="tab === 'requests'" (click)="tab = 'requests'">
        Organization Requests ({{ requests().length }})
      </button>
      <button type="button" class="tab-btn" [class.active]="tab === 'projects'" (click)="tab = 'projects'">
        All Projects ({{ projects().length }})
      </button>
      <button type="button" class="tab-btn" [class.active]="tab === 'users'" (click)="tab = 'users'">
        Users ({{ users().length }})
      </button>
      <button type="button" class="tab-btn" [class.active]="tab === 'audit'" (click)="tab = 'audit'">
        Audit Logs ({{ auditLogs().length }})
      </button>
    </div>

    <div class="card" *ngIf="tab === 'orgs'">
      <div style="display:flex; gap:10px; margin-bottom:12px; flex-wrap:wrap;">
        <input class="input" style="max-width:280px;" [(ngModel)]="orgSearch" placeholder="Search organizations or admin email...">
        <select class="select" style="max-width:190px;" [(ngModel)]="orgStatusFilter">
          <option value="">All Statuses</option>
          <option value="1">Pending Approval</option>
          <option value="5">Under Review</option>
          <option value="2">Active / Approved</option>
          <option value="3">Suspended</option>
          <option value="4">Rejected</option>
        </select>
      </div>
      <app-data-table>
        <thead>
          <tr>
            <th>Organization</th>
            <th>Org Admin</th>
            <th>Projects Under Org</th>
            <th>Status</th>
            <th>Actions</th>
          </tr>
        </thead>
        <tbody>
          <tr *ngFor="let o of filteredOrgs()">
            <td>
              <strong>{{ o.name }}</strong>
              <div class="muted mono">{{ o.slug }} · {{ o.createdAt | date:'mediumDate' }}</div>
            </td>
            <td>
              <div>{{ o.admin?.fullName || 'N/A' }}</div>
              <div class="muted">{{ o.admin?.email || '' }}</div>
            </td>
            <td>
              <div *ngIf="orgProjects(o.id).length > 0; else noProjs" class="proj-pills">
                <span *ngFor="let p of orgProjects(o.id)" class="badge accent">{{ p.name }} ({{ p.key }})</span>
              </div>
              <ng-template #noProjs><span class="muted">No projects</span></ng-template>
            </td>
            <td>
              <span class="badge"
                [class.warn]="o.status === 1"
                [class.ok]="o.status === 2"
                [class.bad]="o.status === 3 || o.status === 4">
                {{ statusLabel(o.status) }}
              </span>
            </td>
            <td>
              <div class="act-row">
                <button *ngIf="o.status === 1 || o.status === 5 || o.status === 4" type="button" class="btn btn-primary btn-xs" (click)="approve(o)">Approve</button>
                <button *ngIf="o.status === 1" type="button" class="btn btn-secondary btn-xs" (click)="review(o)">Review</button>
                <button *ngIf="o.status === 1 || o.status === 5" type="button" class="btn btn-danger btn-xs" (click)="reject(o)">Reject</button>
                <button *ngIf="o.status === 2" type="button" class="btn btn-secondary btn-xs" (click)="setStatus(o, 3)">Suspend</button>
                <button *ngIf="o.status === 3" type="button" class="btn btn-primary btn-xs" (click)="setStatus(o, 2)">Restore</button>
                <button type="button" class="btn btn-secondary btn-xs" (click)="switchToOrg(o.id)">Org Dashboard</button>
              </div>
            </td>
          </tr>
        </tbody>
      </app-data-table>
    </div>

    <div class="card" *ngIf="tab === 'requests'">
      <app-data-table>
        <thead>
          <tr><th>Organization</th><th>Admin</th><th>Submitted</th><th>Status</th><th>Reviewer Notes</th></tr>
        </thead>
        <tbody>
          <tr *ngFor="let r of requests()">
            <td><strong>{{ r.organizationName }}</strong></td>
            <td>{{ r.adminName }} <span class="muted">({{ r.adminEmail }})</span></td>
            <td class="muted">{{ r.createdAt | date:'medium' }}</td>
            <td><span class="badge" [class.warn]="r.status === 1 || r.status === 5" [class.ok]="r.status === 2" [class.bad]="r.status === 3 || r.status === 4">{{ statusLabel(r.status) }}</span></td>
            <td class="muted">{{ r.reviewerNotes || '—' }}</td>
          </tr>
        </tbody>
      </app-data-table>
    </div>

    <div class="card" *ngIf="tab === 'audit'">
      <app-data-table>
        <thead>
          <tr><th>Action</th><th>Entity</th><th>Organization ID</th><th>Timestamp</th></tr>
        </thead>
        <tbody>
          <tr *ngFor="let l of auditLogs()">
            <td><strong>{{ l.action }}</strong></td>
            <td>{{ l.entityType }}</td>
            <td class="mono muted">{{ l.organizationId }}</td>
            <td class="muted">{{ l.createdAt | date:'medium' }}</td>
          </tr>
        </tbody>
      </app-data-table>
    </div>

    <div class="card" *ngIf="tab === 'projects'">
      <app-data-table>
        <thead>
          <tr>
            <th>Project</th>
            <th>Key</th>
            <th>Organization</th>
            <th>Base URL</th>
            <th>Bugs / Sessions</th>
          </tr>
        </thead>
        <tbody>
          <tr *ngFor="let p of projects()">
            <td><strong>{{ p.name }}</strong></td>
            <td class="mono">{{ p.key }}</td>
            <td>{{ p.organizationName }}</td>
            <td class="muted">{{ p.baseUrl }}</td>
            <td>{{ p.openBugCount }} open · {{ p.sessionCount }} sessions</td>
          </tr>
        </tbody>
      </app-data-table>
    </div>

    <div class="card" *ngIf="tab === 'users'">
      <app-data-table>
        <thead>
          <tr>
            <th>User</th>
            <th>Organization</th>
            <th>Role</th>
            <th>Status</th>
            <th>Joined</th>
          </tr>
        </thead>
        <tbody>
          <tr *ngFor="let u of users()">
            <td>
              <strong>{{ u.fullName }}</strong>
              <span *ngIf="u.isSuperAdmin" class="badge accent" style="margin-left:6px;">Super Admin</span>
              <div class="muted">{{ u.email }}</div>
            </td>
            <td>{{ u.organizationName }}</td>
            <td>{{ roleLabel(u.role) }}</td>
            <td><span class="badge" [class.ok]="u.isActive" [class.bad]="!u.isActive">{{ u.isActive ? 'Active' : 'Inactive' }}</span></td>
            <td class="muted">{{ u.joinedAt | date:'mediumDate' }}</td>
          </tr>
        </tbody>
      </app-data-table>
    </div>
  `,
  styles: [`
    .kpi-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(160px, 1fr)); gap: 12px; margin-bottom: 18px; }
    .tabs { display: flex; gap: 8px; margin-bottom: 14px; flex-wrap: wrap; }
    .tab-btn {
      background: var(--surface-primary); border: 1px solid var(--border-default); color: var(--text-secondary);
      padding: 7px 14px; border-radius: var(--radius-xs); font: inherit; font-size: 12.5px; font-weight: 600; cursor: pointer;
      &.active { background: var(--accent-primary-soft); border-color: var(--accent-primary); color: var(--accent-primary); }
    }
    .muted { font-size: 11.5px; color: var(--text-muted); }
    .act-row { display: flex; gap: 6px; flex-wrap: wrap; }
    .proj-pills { display: flex; gap: 6px; flex-wrap: wrap; }
    .btn-xs { padding: 4px 9px; font-size: 11.5px; border-radius: 6px; }
    .badge.ok { background: rgba(53,201,138,0.16); color: var(--status-success); }
    .badge.warn { background: rgba(241,185,79,0.16); color: var(--status-warning); }
    .badge.bad { background: rgba(239,112,124,0.16); color: var(--status-error); }
  `]
})
export class SuperAdminComponent implements OnInit {
  private http = inject(HttpClient);
  private auth = inject(AuthService);
  private ctx = inject(WorkspaceContextService);
  private notifs = inject(NotificationService);
  private router = inject(Router);

  tab: 'orgs' | 'requests' | 'projects' | 'users' | 'audit' = 'orgs';
  orgSearch = '';
  orgStatusFilter = '';
  dashboard = signal<any>(null);
  orgs = signal<any[]>([]);
  requests = signal<any[]>([]);
  projects = signal<any[]>([]);
  users = signal<any[]>([]);
  auditLogs = signal<any[]>([]);

  ngOnInit() {
    this.loadAll();
  }

  filteredOrgs() {
    const q = this.orgSearch.trim().toLowerCase();
    return this.orgs().filter(o => {
      if (this.orgStatusFilter && String(o.status) !== this.orgStatusFilter) return false;
      if (q && !`${o.name} ${o.slug} ${o.admin?.email || ''}`.toLowerCase().includes(q)) return false;
      return true;
    });
  }

  loadAll() {
    this.http.get<ApiResponse<any>>(`${environment.apiUrl}/super-admin/dashboard`).subscribe({
      next: res => this.dashboard.set(res.data)
    });
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/super-admin/organizations`).subscribe({
      next: res => this.orgs.set(res.data || [])
    });
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/super-admin/requests`).subscribe({
      next: res => this.requests.set(res.data || [])
    });
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/super-admin/projects`).subscribe({
      next: res => this.projects.set(res.data || [])
    });
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/super-admin/users`).subscribe({
      next: res => this.users.set(res.data || [])
    });
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/super-admin/audit-logs`).subscribe({
      next: res => this.auditLogs.set(res.data || [])
    });
  }

  review(o: any) {
    const notes = prompt(`Review / request info note for ${o.name}:`, 'Please verify domain ownership.') ?? undefined;
    this.http.post(`${environment.apiUrl}/super-admin/organizations/${o.id}/review`, { reviewerNotes: notes }).subscribe(() => {
      this.notifs.pushToast('Under Review', `${o.name} marked under review.`, 'info');
      this.loadAll();
    });
  }

  approve(o: any) {
    this.http.post(`${environment.apiUrl}/super-admin/organizations/${o.id}/approve`, {}).subscribe(() => {
      this.notifs.pushToast('Approved', `${o.name} is now active.`, 'success');
      this.auth.refreshMe().subscribe();
      this.loadAll();
    });
  }

  reject(o: any) {
    const reason = prompt(`Rejection reason for ${o.name}:`, 'Registration requirements not met.') ?? undefined;
    this.http.post(`${environment.apiUrl}/super-admin/organizations/${o.id}/reject`, { reason }).subscribe(() => {
      this.notifs.pushToast('Rejected', `${o.name} was rejected.`, 'warning');
      this.loadAll();
    });
  }

  setStatus(o: any, status: number) {
    this.http.post(`${environment.apiUrl}/super-admin/organizations/${o.id}/status`, { status }).subscribe(() => {
      this.notifs.pushToast('Updated', `${o.name} status updated.`, 'info');
      this.loadAll();
    });
  }

  orgProjects(orgId: string) {
    return this.projects().filter(p => p.organizationId === orgId);
  }

  switchToOrg(orgId: string) {
    this.auth.setActiveOrganization(orgId);
    this.ctx.loadProjects();
    this.router.navigate(['/dashboard']);
  }

  statusLabel(s: number) {
    return ['', 'Pending Approval', 'Approved / Active', 'Suspended', 'Rejected', 'Under Review'][s] || 'Unknown';
  }

  roleLabel(r: number) {
    return ['', 'Owner', 'Org Admin', 'Team Lead', 'Tester', 'Developer', 'Viewer'][r] || 'Member';
  }
}
