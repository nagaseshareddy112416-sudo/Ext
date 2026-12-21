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
      <app-stat-card label="Organizations" [value]="d.totalOrganizations" tone="accent"></app-stat-card>
      <app-stat-card label="Pending Approvals" [value]="d.pendingApprovals" [tone]="d.pendingApprovals > 0 ? 'warning' : 'success'"></app-stat-card>
      <app-stat-card label="Active Orgs" [value]="d.activeOrganizations" tone="teal"></app-stat-card>
      <app-stat-card label="Total Projects" [value]="d.totalProjects" tone="info"></app-stat-card>
      <app-stat-card label="Total Users" [value]="d.totalUsers" tone="neutral"></app-stat-card>
      <app-stat-card label="Total Bugs" [value]="d.totalBugs" tone="error"></app-stat-card>
    </div>

    <div class="tabs">
      <button type="button" class="tab-btn" [class.active]="tab === 'orgs'" (click)="tab = 'orgs'">
        Organizations &amp; Approvals ({{ orgs().length }})
      </button>
      <button type="button" class="tab-btn" [class.active]="tab === 'projects'" (click)="tab = 'projects'">
        All Projects ({{ projects().length }})
      </button>
      <button type="button" class="tab-btn" [class.active]="tab === 'users'" (click)="tab = 'users'">
        Platform Users ({{ users().length }})
      </button>
    </div>

    <div class="card" *ngIf="tab === 'orgs'">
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
          <tr *ngFor="let o of orgs()">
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
                <button *ngIf="o.status === 1 || o.status === 4" type="button" class="btn btn-primary btn-xs" (click)="approve(o)">Approve</button>
                <button *ngIf="o.status === 1" type="button" class="btn btn-danger btn-xs" (click)="reject(o)">Reject</button>
                <button *ngIf="o.status === 2" type="button" class="btn btn-secondary btn-xs" (click)="setStatus(o, 3)">Suspend</button>
                <button *ngIf="o.status === 3" type="button" class="btn btn-primary btn-xs" (click)="setStatus(o, 2)">Activate</button>
                <button type="button" class="btn btn-secondary btn-xs" (click)="switchToOrg(o.id)">Org Dashboard</button>
              </div>
            </td>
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

  tab: 'orgs' | 'projects' | 'users' = 'orgs';
  dashboard = signal<any>(null);
  orgs = signal<any[]>([]);
  projects = signal<any[]>([]);
  users = signal<any[]>([]);

  ngOnInit() {
    this.loadAll();
  }

  loadAll() {
    this.http.get<ApiResponse<any>>(`${environment.apiUrl}/super-admin/dashboard`).subscribe({
      next: res => this.dashboard.set(res.data)
    });
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/super-admin/organizations`).subscribe({
      next: res => this.orgs.set(res.data || [])
    });
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/super-admin/projects`).subscribe({
      next: res => this.projects.set(res.data || [])
    });
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/super-admin/users`).subscribe({
      next: res => this.users.set(res.data || [])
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
    return ['', 'Pending Approval', 'Active', 'Suspended', 'Rejected'][s] || 'Unknown';
  }

  roleLabel(r: number) {
    return ['', 'Owner', 'Org Admin', 'Team Lead', 'Tester', 'Developer', 'Viewer'][r] || 'Member';
  }
}
