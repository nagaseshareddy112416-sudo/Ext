import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { environment } from '../../../environments/environment';
import { ApiResponse, AuthService } from '../../core/services/auth.service';
import { WorkspaceContextService } from '../../core/services/workspace-context.service';
import { NotificationService } from '../../core/services/notification.service';
import {
  DataTableComponent,
  EmptyStateComponent,
  LoadingSkeletonComponent,
  PageHeaderComponent,
  StatCardComponent,
  StatusBadgeComponent
} from '../../shared/ui';

@Component({
  selector: 'app-project-detail',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    RouterModule,
    PageHeaderComponent,
    StatCardComponent,
    DataTableComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
    LoadingSkeletonComponent
  ],
  template: `
    <app-page-header
      [eyebrow]="'Project · ' + (project()?.key || '')"
      [title]="project()?.name || 'Project Details'"
      [subtitle]="project()?.baseUrl || ''">
      <a routerLink="/projects" class="btn btn-secondary btn-sm">← All Projects</a>
      <button type="button" class="btn btn-primary btn-sm" (click)="openTester()">Open Input Tester</button>
    </app-page-header>

    <app-loading-skeleton *ngIf="loading()" variant="cards" [rows]="4"></app-loading-skeleton>

    <ng-container *ngIf="!loading() && project() as p">
      <div class="kpi-grid">
        <app-stat-card label="Open Bugs" [value]="p.openBugCount ?? bugs().length" tone="warning"></app-stat-card>
        <app-stat-card label="Sessions" [value]="p.sessionCount ?? sessions().length" tone="accent"></app-stat-card>
        <app-stat-card label="Environments" [value]="environments().length" tone="teal"></app-stat-card>
        <app-stat-card label="Team Members" [value]="members().length" tone="success"></app-stat-card>
      </div>

      <div class="tabs-bar">
        <button type="button" class="tab-btn" [class.active]="tab() === 'overview'" (click)="tab.set('overview')">
          Overview &amp; Environments ({{ environments().length }})
        </button>
        <button type="button" class="tab-btn" [class.active]="tab() === 'issues'" (click)="tab.set('issues')">
          Issues ({{ bugs().length }})
        </button>
        <button type="button" class="tab-btn" [class.active]="tab() === 'recordings'" (click)="tab.set('recordings')">
          Recordings ({{ sessions().length }})
        </button>
        <button type="button" class="tab-btn" [class.active]="tab() === 'team'" (click)="tab.set('team')">
          Team ({{ members().length }})
        </button>
      </div>

      <div class="card" *ngIf="tab() === 'overview'">
        <h3 class="section-heading" style="margin-bottom:10px;">Project Configuration</h3>
        <div class="meta-grid">
          <div class="meta-box"><span class="muted">Project Key</span><strong class="mono">{{ p.key }}</strong></div>
          <div class="meta-box"><span class="muted">Base URL</span><strong class="mono">{{ p.baseUrl }}</strong></div>
          <div class="meta-box"><span class="muted">Created</span><strong>{{ p.createdAt | date:'mediumDate' }}</strong></div>
          <div class="meta-box" *ngIf="p.description"><span class="muted">Description</span><strong>{{ p.description }}</strong></div>
        </div>

        <h3 class="section-heading" style="margin:18px 0 10px;">Environments ({{ environments().length }})</h3>
        <app-data-table *ngIf="environments().length > 0">
          <thead><tr><th>Name</th><th>Base URL</th><th>Replay</th><th>Automated Testing</th></tr></thead>
          <tbody>
            <tr *ngFor="let e of environments()">
              <td><strong>{{ e.name }}</strong></td>
              <td class="mono muted">{{ e.baseUrl }}</td>
              <td><span class="badge" [ngClass]="e.allowReplay ? 'success' : 'neutral'">{{ e.allowReplay ? 'Enabled' : 'Disabled' }}</span></td>
              <td><span class="badge" [ngClass]="e.allowBreakerTesting ? 'teal' : 'neutral'">{{ e.allowBreakerTesting ? 'Enabled' : 'Restricted' }}</span></td>
            </tr>
          </tbody>
        </app-data-table>
        <app-empty-state *ngIf="environments().length === 0" title="No environments configured" description="Environments created for this project will appear here."></app-empty-state>
      </div>

      <div class="card" *ngIf="tab() === 'issues'">
        <h3 class="section-heading" style="margin-bottom:10px;">Project Issues ({{ bugs().length }})</h3>
        <app-data-table *ngIf="bugs().length > 0">
          <thead><tr><th>Key</th><th>Title</th><th>Severity</th><th>Status</th><th>Reporter</th><th>Assignee</th></tr></thead>
          <tbody>
            <tr *ngFor="let b of bugs()">
              <td><a [routerLink]="['/bugs', b.id]" class="mono link-strong">{{ b.bugKey }}</a></td>
              <td><a [routerLink]="['/bugs', b.id]">{{ b.title }}</a></td>
              <td><app-status-badge [status]="severityLabel(b.severity)"></app-status-badge></td>
              <td><app-status-badge [status]="statusLabel(b.status)"></app-status-badge></td>
              <td>{{ b.reporterName || '—' }}</td>
              <td>{{ b.assigneeName || 'Unassigned' }}</td>
            </tr>
          </tbody>
        </app-data-table>
        <app-empty-state *ngIf="bugs().length === 0" title="No issues reported" description="Bugs reported for this project will appear here."></app-empty-state>
      </div>

      <div class="card" *ngIf="tab() === 'recordings'">
        <h3 class="section-heading" style="margin-bottom:10px;">Recorded Sessions ({{ sessions().length }})</h3>
        <app-data-table *ngIf="sessions().length > 0">
          <thead><tr><th>Title / URL</th><th>Tester</th><th>Steps</th><th>Requests</th><th>Errors</th><th>Started</th><th>Replay</th></tr></thead>
          <tbody>
            <tr *ngFor="let s of sessions()">
              <td><strong>{{ s.title || s.applicationUrl }}</strong></td>
              <td>{{ s.userName || '—' }}</td>
              <td class="mono">{{ s.stepCount }}</td>
              <td class="mono">{{ s.networkCount }}</td>
              <td><span class="badge" [ngClass]="s.errorCount > 0 ? 'error' : 'success'">{{ s.errorCount }}</span></td>
              <td class="mono muted">{{ s.startedAt | date:'short' }}</td>
              <td><a [routerLink]="['/sessions', s.id]" class="btn btn-secondary btn-sm">Replay Studio</a></td>
            </tr>
          </tbody>
        </app-data-table>
        <app-empty-state *ngIf="sessions().length === 0" title="No recordings yet" description="Sessions recorded for this project will appear here."></app-empty-state>
      </div>

      <div class="card" *ngIf="tab() === 'team'">
        <h3 class="section-heading" style="margin-bottom:10px;">Assigned Team Members ({{ members().length }})</h3>
        <div class="assign-bar" *ngIf="auth.isAdmin()">
          <select class="select" [(ngModel)]="assignUserId">
            <option *ngFor="let m of orgMembers()" [value]="m.userId">{{ m.fullName }} ({{ m.email }})</option>
          </select>
          <select class="select" [(ngModel)]="assignRole" style="max-width:170px;">
            <option [ngValue]="3">Team Lead</option>
            <option [ngValue]="4">Tester</option>
            <option [ngValue]="5">Developer</option>
            <option [ngValue]="6">Viewer</option>
          </select>
          <button type="button" class="btn btn-primary btn-sm" [disabled]="!assignUserId || savingMember()" (click)="assignMember()">
            {{ savingMember() ? 'Assigning...' : '+ Assign to Project' }}
          </button>
        </div>

        <app-data-table *ngIf="members().length > 0">
          <thead><tr><th>Member</th><th>Email</th><th>Project Role</th><th *ngIf="auth.isAdmin()">Action</th></tr></thead>
          <tbody>
            <tr *ngFor="let pm of members()">
              <td><strong>{{ pm.fullName }}</strong></td>
              <td class="muted">{{ pm.email }}</td>
              <td><span class="badge accent">{{ roleLabel(pm.assignedRole) }}</span></td>
              <td *ngIf="auth.isAdmin()">
                <button type="button" class="btn btn-secondary btn-sm" (click)="removeMember(pm.userId)">Remove</button>
              </td>
            </tr>
          </tbody>
        </app-data-table>
        <app-empty-state *ngIf="members().length === 0" title="No team members assigned" description="Assign organization members above to grant them access to this project."></app-empty-state>
      </div>
    </ng-container>
  `,
  styles: [`
    .kpi-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(180px, 1fr)); gap: 12px; margin-bottom: 16px; }
    .tabs-bar { display: flex; gap: 8px; flex-wrap: wrap; margin-bottom: 16px; }
    .tab-btn {
      padding: 8px 14px; border-radius: 9px; border: 1px solid var(--border-default);
      background: var(--bg-surface); color: var(--text-secondary); font: inherit; font-weight: 600;
      font-size: 12.5px; cursor: pointer; transition: all .15s;
    }
    .tab-btn:hover { border-color: var(--accent-primary); color: var(--text-primary); }
    .tab-btn.active { background: var(--accent-primary-soft); color: var(--accent-primary); border-color: var(--accent-primary); }
    .meta-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 12px; }
    .meta-box { padding: 10px 12px; background: var(--bg-elevated); border: 1px solid var(--border-default); border-radius: 8px; display: flex; flex-direction: column; gap: 4px; font-size: 12.5px; }
    .assign-bar { display: flex; gap: 10px; flex-wrap: wrap; align-items: center; margin-bottom: 14px; }
    .assign-bar .select { flex: 1; min-width: 200px; }
    .muted { color: var(--text-muted); font-size: 12px; }
    .link-strong { color: var(--accent-primary); font-weight: 700; text-decoration: none; }
  `]
})
export class ProjectDetailComponent implements OnInit {
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private http = inject(HttpClient);
  private ctx = inject(WorkspaceContextService);
  private notifs = inject(NotificationService);
  auth = inject(AuthService);

  projectId = '';
  loading = signal(true);
  tab = signal<'overview' | 'issues' | 'recordings' | 'team'>('overview');
  project = signal<any>(null);
  environments = signal<any[]>([]);
  bugs = signal<any[]>([]);
  sessions = signal<any[]>([]);
  members = signal<any[]>([]);
  orgMembers = signal<any[]>([]);
  savingMember = signal(false);
  assignUserId = '';
  assignRole = 4;

  ngOnInit() {
    this.route.paramMap.subscribe(params => {
      const id = params.get('id') || '';
      if (!id) return;
      this.projectId = id;
      this.ctx.selectProject(id);
      this.loadAll();
    });
  }

  loadAll() {
    this.loading.set(true);
    const pid = this.projectId;
    const pParams = new HttpParams().set('projectId', pid);

    this.http.get<ApiResponse<any>>(`${environment.apiUrl}/projects/${pid}`).subscribe({
      next: r => { this.project.set(r.data); this.loading.set(false); },
      error: () => { this.loading.set(false); this.router.navigate(['/projects']); }
    });
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/environments`, { params: pParams }).subscribe({
      next: r => this.environments.set(r.data || [])
    });
    this.http.get<ApiResponse<{ items: any[] }>>(`${environment.apiUrl}/bugs`, { params: pParams }).subscribe({
      next: r => this.bugs.set(r.data?.items || [])
    });
    this.http.get<ApiResponse<{ items: any[] }>>(`${environment.apiUrl}/sessions`, { params: pParams }).subscribe({
      next: r => this.sessions.set(r.data?.items || [])
    });
    this.loadMembers();
  }

  loadMembers() {
    if (!this.auth.isAdmin()) return;
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/projects/${this.projectId}/members`).subscribe({
      next: r => this.members.set(r.data || [])
    });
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

  assignMember() {
    if (!this.assignUserId) return;
    this.savingMember.set(true);
    this.http.post(`${environment.apiUrl}/projects/${this.projectId}/members`, {
      userId: this.assignUserId,
      assignedRole: this.assignRole
    }).subscribe({
      next: () => {
        this.savingMember.set(false);
        this.notifs.pushToast('Member Assigned', 'Added to project team', 'success');
        this.loadMembers();
      },
      error: err => {
        this.savingMember.set(false);
        this.notifs.pushToast('Assignment Failed', err?.error?.message || 'Could not assign member.', 'error');
      }
    });
  }

  removeMember(userId: string) {
    this.http.delete(`${environment.apiUrl}/projects/${this.projectId}/members/${userId}`).subscribe({
      next: () => {
        this.notifs.pushToast('Member Removed', 'Removed from project team', 'info');
        this.loadMembers();
      }
    });
  }

  openTester() {
    this.ctx.selectProject(this.projectId);
    this.router.navigate(['/testing']);
  }

  roleLabel(r: number) { return ['', 'Owner', 'Admin', 'Team Lead', 'Tester', 'Developer', 'Viewer'][r] || 'Member'; }
  severityLabel(s: number) { return ['', 'Critical', 'High', 'Medium', 'Low'][s] || 'Medium'; }
  statusLabel(s: number) { return ['', 'New', 'Assigned', 'In Progress', 'Fixed', 'Ready For Verification', 'Verified', 'Closed', 'Reopened'][s] || 'New'; }
}
