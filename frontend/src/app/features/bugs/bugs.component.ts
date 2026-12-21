import { Component, OnInit, effect, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { RouterModule, ActivatedRoute } from '@angular/router';
import { environment } from '../../../environments/environment';
import { AuthService, ApiResponse } from '../../core/services/auth.service';
import { WorkspaceContextService } from '../../core/services/workspace-context.service';
import { NotificationService } from '../../core/services/notification.service';
import {
  DataTableComponent,
  EmptyStateComponent,
  FilterBarComponent,
  LoadingSkeletonComponent,
  ModalDialogComponent,
  PageHeaderComponent,
  SearchInputComponent,
  SeverityBadgeComponent,
  StatusBadgeComponent,
  TimelineComponent,
  TimelineEntry,
  UserAvatarComponent
} from '../../shared/ui';

@Component({
  selector: 'app-bugs-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    RouterModule,
    PageHeaderComponent,
    FilterBarComponent,
    SearchInputComponent,
    DataTableComponent,
    SeverityBadgeComponent,
    StatusBadgeComponent,
    ModalDialogComponent,
    EmptyStateComponent,
    LoadingSkeletonComponent
  ],
  template: `
    <app-page-header
      eyebrow="Defect Triage"
      title="Bug Reports"
      subtitle="Track, replay, verify, and resolve captured defects across all projects">
      <button class="btn btn-primary btn-sm" (click)="showCreate.set(true)">+ Report Bug</button>
    </app-page-header>

    <app-modal-dialog [open]="showCreate()" title="Create Bug Report" (closed)="showCreate.set(false)">
      <div class="grid-2">
        <div>
          <label class="lbl">Project</label>
          <select class="select" [(ngModel)]="newBug.projectId">
            <option *ngFor="let p of projects()" [value]="p.id">{{ p.name }} ({{ p.key }})</option>
          </select>
        </div>
        <div>
          <label class="lbl">Severity</label>
          <select class="select" [(ngModel)]="newBug.severity">
            <option [ngValue]="1">Critical</option>
            <option [ngValue]="2">High</option>
            <option [ngValue]="3">Medium</option>
            <option [ngValue]="4">Low</option>
          </select>
        </div>
      </div>
      <label class="lbl">Application URL</label>
      <input class="input" [(ngModel)]="newBug.applicationUrl" placeholder="https://staging.example.com/form">
      <label class="lbl">Title</label>
      <input class="input" [(ngModel)]="newBug.title" placeholder="Summary of the issue">
      <label class="lbl">Description</label>
      <textarea class="textarea" rows="3" [(ngModel)]="newBug.description" placeholder="Describe expected vs actual behavior..."></textarea>
      <div class="modal-actions">
        <button class="btn btn-secondary" (click)="showCreate.set(false)">Cancel</button>
        <button class="btn btn-primary" (click)="createBug()">Submit Bug</button>
      </div>
    </app-modal-dialog>

    <app-filter-bar>
      <div style="flex:1; min-width:220px;">
        <app-search-input [(value)]="search" (submitted)="load()" placeholder="Search key or title..."></app-search-input>
      </div>
      <select class="select filter-sel" [(ngModel)]="statusFilter" (ngModelChange)="load()">
        <option value="">All Statuses</option>
        <option value="1">New</option>
        <option value="2">Assigned</option>
        <option value="3">In Progress</option>
        <option value="4">Reproduced</option>
        <option value="5">Fixed</option>
        <option value="6">Ready for Verification</option>
        <option value="7">Verified</option>
        <option value="8">Closed</option>
        <option value="9">Reopened</option>
      </select>
      <select class="select filter-sel" [(ngModel)]="severityFilter" (ngModelChange)="load()">
        <option value="">All Severities</option>
        <option value="1">Critical</option>
        <option value="2">High</option>
        <option value="3">Medium</option>
        <option value="4">Low</option>
      </select>
      <button class="btn btn-secondary btn-sm" (click)="load()">Apply</button>
    </app-filter-bar>

    <div class="card">
      <app-loading-skeleton *ngIf="loading()" [rows]="5" [height]="40"></app-loading-skeleton>

      <app-data-table *ngIf="!loading() && bugs().length > 0">
        <thead>
          <tr><th>Key</th><th>Title</th><th>Project</th><th>Severity</th><th>Status</th><th>Reporter</th><th>Assignee</th><th>Created</th></tr>
        </thead>
        <tbody>
          <tr *ngFor="let b of bugs()">
            <td class="mono"><a [routerLink]="['/bugs', b.id]">{{ b.bugKey }}</a></td>
            <td><a [routerLink]="['/bugs', b.id]" class="title-link">{{ b.title }}</a></td>
            <td>{{ b.projectName }}</td>
            <td><app-severity-badge [severity]="b.severity"></app-severity-badge></td>
            <td><app-status-badge [status]="statusLabel(b.status)"></app-status-badge></td>
            <td>{{ b.reporterName }}</td>
            <td>{{ b.assigneeName || 'Unassigned' }}</td>
            <td class="mono muted">{{ b.createdAt | date:'short' }}</td>
          </tr>
        </tbody>
      </app-data-table>

      <app-empty-state *ngIf="!loading() && bugs().length === 0"
        title="No bug reports found"
        description="Adjust your filters or record a session with the Reproduce Chrome extension.">
      </app-empty-state>
    </div>
  `,
  styles: [`
    .grid-2 { display: grid; grid-template-columns: 1fr 1fr; gap: 12px; }
    .lbl { display: block; font-size: 11.5px; color: var(--text-secondary); margin: 10px 0 4px; }
    .modal-actions { display: flex; justify-content: flex-end; gap: 8px; margin-top: 14px; }
    .filter-sel { width: 175px; }
    .title-link { color: var(--text-primary); font-weight: 500; &:hover { color: var(--accent-primary); } }
    .muted { color: var(--text-muted); }
  `]
})
export class BugsListComponent implements OnInit {
  private http = inject(HttpClient);
  private route = inject(ActivatedRoute);
  private notifs = inject(NotificationService);
  private ctx = inject(WorkspaceContextService);

  constructor() {
    effect(() => {
      const pid = this.ctx.selectedProjectId();
      if (pid) this.newBug.projectId = pid;
      this.load();
    });
  }

  bugs = signal<any[]>([]);
  projects = signal<any[]>([]);
  showCreate = signal(false);
  loading = signal(false);

  search = '';
  statusFilter = '';
  severityFilter = '';
  assignedToMe = false;

  newBug = { projectId: '', applicationUrl: '', title: '', description: '', severity: 2 };

  ngOnInit() {
    this.route.queryParams.subscribe(q => {
      this.search = q['search'] || '';
      this.assignedToMe = q['assignedToMe'] === 'true';
      this.load();
    });
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/projects`).subscribe(res => {
      this.projects.set(res.data || []);
      if (res.data?.length > 0) this.newBug.projectId = res.data[0].id;
    });
  }

  load() {
    this.loading.set(true);
    let params = new HttpParams();
    if (this.ctx.selectedProjectId()) params = params.set('projectId', this.ctx.selectedProjectId());
    if (this.search) params = params.set('search', this.search);
    if (this.statusFilter) params = params.set('status', this.statusFilter);
    if (this.severityFilter) params = params.set('severity', this.severityFilter);
    if (this.assignedToMe) params = params.set('assignedToMe', 'true');

    this.http.get<ApiResponse<any>>(`${environment.apiUrl}/bugs`, { params }).subscribe({
      next: res => {
        this.loading.set(false);
        this.bugs.set(res.data?.items || []);
      },
      error: () => this.loading.set(false)
    });
  }

  createBug() {
    if (!this.newBug.projectId || !this.newBug.title || !this.newBug.applicationUrl) return;
    this.http.post<ApiResponse<any>>(`${environment.apiUrl}/bugs`, this.newBug).subscribe({
      next: res => {
        this.notifs.pushToast('Bug Created', `${res.data.bugKey} submitted`, 'success');
        this.showCreate.set(false);
        this.newBug.title = '';
        this.newBug.description = '';
        this.load();
      }
    });
  }

  statusLabel(s: number) {
    return ['', 'New', 'Assigned', 'In Progress', 'Reproduced', 'Fixed', 'Ready for Verify', 'Verified', 'Closed', 'Reopened'][s] || 'New';
  }
}

@Component({
  selector: 'app-bug-detail',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    RouterModule,
    PageHeaderComponent,
    SeverityBadgeComponent,
    StatusBadgeComponent,
    UserAvatarComponent,
    TimelineComponent,
    LoadingSkeletonComponent
  ],
  template: `
    <app-loading-skeleton *ngIf="!bug()" [rows]="5" [height]="60"></app-loading-skeleton>

    <div *ngIf="bug() as b">
      <app-page-header
        [eyebrow]="b.bugKey + ' · ' + b.projectName"
        [title]="b.title"
        [subtitle]="'Reported by ' + (b.reporter?.fullName || 'Unknown') + ' · ' + (b.browserName || 'Browser') + ' · ' + (b.buildVersion || 'unknown build')">
        <app-severity-badge [severity]="b.severity"></app-severity-badge>
        <app-status-badge [status]="statusLabel(b.status)"></app-status-badge>
        <select class="select ctrl-sel" [ngModel]="b.assignee?.id || ''" (ngModelChange)="assignBug($event)">
          <option value="">Unassigned</option>
          <option *ngFor="let m of members()" [value]="m.userId">{{ m.fullName }}</option>
        </select>
        <select class="select ctrl-sel" [ngModel]="b.status" (ngModelChange)="changeStatus($event)">
          <option [ngValue]="1">New</option>
          <option [ngValue]="2">Assigned</option>
          <option [ngValue]="3">In Progress</option>
          <option [ngValue]="4">Reproduced</option>
          <option [ngValue]="5">Fixed</option>
          <option [ngValue]="6">Ready for Verification</option>
          <option [ngValue]="7">Verified</option>
          <option [ngValue]="8">Closed</option>
          <option [ngValue]="9">Reopened</option>
        </select>
        <a *ngIf="b.sessionId" [routerLink]="['/sessions', b.sessionId]" class="btn btn-secondary btn-sm">Open Replay Studio</a>
      </app-page-header>

      <div class="detail-grid">
        <div class="left-col">
          <div class="card">
            <h3 class="section-heading">Reproduction Details &amp; Technical Evidence</h3>
            <div class="meta-dl">
              <div><span class="dt">URL</span><span class="dd mono">{{ b.applicationUrl }}</span></div>
              <div><span class="dt">Environment</span><span class="dd">{{ b.environmentName || 'Unspecified' }}</span></div>
              <div><span class="dt">Expected</span><span class="dd">{{ b.expectedResult || 'N/A' }}</span></div>
              <div><span class="dt">Actual</span><span class="dd err-txt">{{ b.actualResult || 'N/A' }}</span></div>
            </div>
            <pre class="md-box">{{ b.stepsToReproduceMarkdown || b.description }}</pre>
          </div>

          <div class="card">
            <h3 class="section-heading">Developer Replay Engine (Playwright)</h3>
            <p class="sub-txt">Select a non-production environment to deterministically replay the tester's captured steps.</p>
            <div class="replay-bar">
              <select class="select" [(ngModel)]="replayEnvId" style="max-width:240px;">
                <option *ngFor="let e of environments()" [value]="e.id">{{ e.name }} ({{ e.baseUrl }})</option>
              </select>
              <label class="chk">
                <input type="checkbox" [(ngModel)]="confirmNonProd"> Confirm non-production replay
              </label>
              <button class="btn btn-primary btn-sm" (click)="triggerReplay()" [disabled]="replaying() || !replayEnvId || !confirmNonProd">
                {{ replaying() ? 'Replaying...' : 'Replay Tester Session' }}
              </button>
            </div>

            <div class="replay-runs" *ngIf="b.replayRuns?.length > 0">
              <div class="card-secondary run-row" *ngFor="let r of b.replayRuns">
                <div>
                  <span class="badge" [ngClass]="r.reproducedIssue ? 'error' : 'success'">
                    {{ r.reproducedIssue ? 'Issue Reproduced' : 'Not Reproduced' }}
                  </span>
                  <span class="mono" style="margin-left:10px;">{{ r.passedSteps }}/{{ r.totalSteps }} steps</span>
                  <div class="err-txt" *ngIf="r.failureDiagnosis">{{ r.failureDiagnosis }}</div>
                </div>
                <button class="btn btn-secondary btn-sm" (click)="inspectReplay(r.id)">Inspect Steps</button>
              </div>
            </div>

            <div class="replay-steps" *ngIf="activeReplay() as ar">
              <h4 class="card-heading" style="margin:14px 0 8px;">Replay Step Comparison ({{ ar.environmentName }})</h4>
              <div class="step-item card-secondary" *ngFor="let st of ar.steps">
                <div class="step-head">
                  <strong>#{{ st.stepOrder }} {{ st.description }}</strong>
                  <span class="badge" [ngClass]="st.status === 2 ? 'success' : 'error'">{{ st.status === 2 ? 'Passed' : 'Failed' }} ({{ st.durationMs }}ms)</span>
                </div>
                <div class="mono muted" *ngIf="st.selectorUsed">Selector: {{ st.selectorUsed }}</div>
                <div class="err-txt" *ngIf="st.errorDetails">{{ st.errorDetails }}</div>
              </div>
            </div>
          </div>

          <div class="card">
            <h3 class="section-heading">Comments &amp; Collaboration</h3>
            <div class="comment-list">
              <div class="card-secondary comment-item" *ngFor="let c of b.comments">
                <div class="comment-meta">
                  <app-user-avatar [name]="c.author?.fullName || 'User'" [size]="20"></app-user-avatar>
                  <strong>{{ c.author?.fullName }}</strong>
                  <span class="mono muted">{{ c.createdAt | date:'short' }}</span>
                </div>
                <div class="body-text">{{ c.content }}</div>
              </div>
            </div>
            <textarea class="textarea" rows="2" [(ngModel)]="newComment" placeholder="Add developer notes or @mention a teammate..."></textarea>
            <button class="btn btn-primary btn-sm" style="margin-top:8px;" (click)="postComment()">Post Comment</button>
          </div>
        </div>

        <div class="right-col">
          <div class="card">
            <h3 class="section-heading">Screenshots &amp; Attachments</h3>
            <div *ngIf="b.attachments?.length > 0; else noShots" class="att-list">
              <a *ngFor="let a of b.attachments" [href]="a.url" target="_blank" class="card-secondary att-link">
                <span>{{ a.fileName }}</span>
                <span class="mono muted">{{ (a.fileSizeBytes / 1024) | number:'1.0-1' }} KB</span>
              </a>
            </div>
            <ng-template #noShots><p class="sub-txt">No screenshots attached.</p></ng-template>
          </div>

          <div class="card">
            <h3 class="section-heading" style="margin-bottom:10px;">Activity Timeline</h3>
            <app-timeline [items]="timelineItems()"></app-timeline>
          </div>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .ctrl-sel { width: 170px; padding: 5px 9px; font-size: 12px; }
    .detail-grid { display: grid; grid-template-columns: 2fr 1fr; gap: 16px; align-items: start; }
    .left-col, .right-col { display: flex; flex-direction: column; gap: 16px; min-width: 0; }
    .meta-dl { display: grid; gap: 7px; margin: 12px 0; }
    .dt { display: inline-block; width: 110px; color: var(--text-muted); font-size: 12px; }
    .dd { font-size: 13px; word-break: break-all; }
    .sub-txt { color: var(--text-secondary); font-size: 12.5px; margin: 4px 0 0; }
    .err-txt { color: var(--status-error); font-size: 12px; margin-top: 4px; }
    .muted { color: var(--text-muted); font-size: 11.5px; }
    .md-box {
      background: var(--bg-main); border: 1px solid var(--border-default); border-radius: var(--radius-xs);
      padding: 12px; white-space: pre-wrap; font-size: 12px; font-family: "JetBrains Mono", monospace; margin: 0; overflow-x: auto;
    }
    .replay-bar { display: flex; align-items: center; gap: 10px; flex-wrap: wrap; margin: 12px 0; }
    .chk { display: flex; align-items: center; gap: 6px; font-size: 12px; color: var(--text-secondary); }
    .run-row { display: flex; justify-content: space-between; align-items: center; margin-top: 8px; }
    .step-item { margin-top: 8px; }
    .step-head { display: flex; justify-content: space-between; align-items: center; gap: 8px; }
    .comment-list { display: flex; flex-direction: column; gap: 8px; margin: 10px 0 12px; }
    .comment-meta { display: flex; align-items: center; gap: 8px; font-size: 12px; margin-bottom: 5px; }
    .att-list { display: flex; flex-direction: column; gap: 8px; margin-top: 10px; }
    .att-link { display: flex; justify-content: space-between; align-items: center; font-size: 12.5px; }
    @media (max-width: 960px) { .detail-grid { grid-template-columns: 1fr; } }
  `]
})
export class BugDetailComponent implements OnInit {
  private http = inject(HttpClient);
  private route = inject(ActivatedRoute);
  private auth = inject(AuthService);
  private notifs = inject(NotificationService);

  bug = signal<any>(null);
  environments = signal<any[]>([]);
  members = signal<any[]>([]);
  activeReplay = signal<any>(null);
  replaying = signal(false);
  timelineItems = signal<TimelineEntry[]>([]);

  replayEnvId = '';
  confirmNonProd = false;
  newComment = '';

  ngOnInit() {
    const id = this.route.snapshot.paramMap.get('id')!;
    this.loadBug(id);
    const orgId = this.auth.activeOrgId();
    if (orgId) {
      this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/organizations/${orgId}/members`).subscribe(r => {
        this.members.set(r.data || []);
      });
    }
  }

  assignBug(userId: string) {
    const b = this.bug();
    this.http.put(`${environment.apiUrl}/bugs/${b.id}/assign`, { assigneeId: userId || null }).subscribe(() => {
      this.notifs.pushToast('Assignee Updated', `${b.bugKey} assignment saved`, 'success');
      this.loadBug(b.id);
    });
  }

  loadBug(id: string) {
    this.http.get<ApiResponse<any>>(`${environment.apiUrl}/bugs/${id}`).subscribe(res => {
      this.bug.set(res.data);
      const hist: TimelineEntry[] = (res.data.history || []).map((h: any) => ({
        title: h.newValue ? `${h.action} → ${h.newValue}` : h.action,
        meta: `${h.actorName} · ${new Date(h.createdAt).toLocaleString()}`,
        tone: 'accent' as const
      }));
      this.timelineItems.set(hist);
      this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/environments?projectId=${res.data.projectId}`).subscribe(er => {
        this.environments.set(er.data || []);
        if (er.data?.length > 0 && !this.replayEnvId) this.replayEnvId = er.data[0].id;
      });
    });
  }

  changeStatus(status: number) {
    const b = this.bug();
    this.http.put(`${environment.apiUrl}/bugs/${b.id}/status`, { status }).subscribe(() => {
      this.notifs.pushToast('Status Updated', `${b.bugKey} status updated`, 'success');
      this.loadBug(b.id);
    });
  }

  triggerReplay() {
    const b = this.bug();
    this.replaying.set(true);
    this.http.post<ApiResponse<any>>(`${environment.apiUrl}/bugs/${b.id}/replay`, {
      environmentId: this.replayEnvId,
      playbackSpeed: 1.0,
      confirmNonProduction: this.confirmNonProd
    }).subscribe({
      next: res => {
        this.replaying.set(false);
        this.notifs.pushToast('Replay Complete', res.data.reproducedIssue ? 'Issue reproduced!' : 'Replay finished', res.data.reproducedIssue ? 'warning' : 'success');
        this.loadBug(b.id);
        this.inspectReplay(res.data.id);
      },
      error: err => {
        this.replaying.set(false);
        this.notifs.pushToast('Replay Failed', err?.error?.message || 'Error executing replay', 'error');
      }
    });
  }

  inspectReplay(replayId: string) {
    this.http.get<ApiResponse<any>>(`${environment.apiUrl}/replays/${replayId}`).subscribe(res => {
      this.activeReplay.set(res.data);
    });
  }

  postComment() {
    if (!this.newComment.trim()) return;
    const b = this.bug();
    this.http.post(`${environment.apiUrl}/bugs/${b.id}/comments`, { content: this.newComment }).subscribe(() => {
      this.newComment = '';
      this.loadBug(b.id);
    });
  }

  statusLabel(s: number) {
    return ['', 'New', 'Assigned', 'In Progress', 'Reproduced', 'Fixed', 'Ready for Verify', 'Verified', 'Closed', 'Reopened'][s] || 'New';
  }
}
