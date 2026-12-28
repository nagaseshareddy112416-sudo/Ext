import { Component, OnInit, effect, inject, signal, ViewChild, ElementRef } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { Chart, registerables } from 'chart.js';
import { environment } from '../../../environments/environment';
import { AuthService, ApiResponse } from '../../core/services/auth.service';
import { WorkspaceContextService } from '../../core/services/workspace-context.service';
import {
  ChartContainerComponent,
  DataTableComponent,
  EmptyStateComponent,
  ErrorStateComponent,
  FilterBarComponent,
  LoadingSkeletonComponent,
  PageHeaderComponent,
  SeverityBadgeComponent,
  StatCardComponent,
  StatusBadgeComponent,
  TimelineComponent,
  TimelineEntry
} from '../../shared/ui';

Chart.register(...registerables);

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    RouterModule,
    PageHeaderComponent,
    FilterBarComponent,
    StatCardComponent,
    ChartContainerComponent,
    DataTableComponent,
    SeverityBadgeComponent,
    StatusBadgeComponent,
    TimelineComponent,
    LoadingSkeletonComponent,
    EmptyStateComponent,
    ErrorStateComponent
  ],
  template: `
    <app-page-header
      [eyebrow]="(auth.activeOrg().name || 'Workspace') + ' · ' + auth.roleLabel()"
      [title]="'Welcome back, ' + (auth.user()?.fullName || 'Engineer')"
      [subtitle]="auth.isDeveloper()
        ? 'Focus on assigned bugs, replay tester sessions, and ship verified fixes'
        : auth.isQa()
        ? 'Record sessions, triage defects, and run automated field boundary suites'
        : 'Organization-wide QA telemetry, active sessions, and release quality'">
      <a *ngIf="!auth.isDeveloper()" routerLink="/sessions" class="btn btn-secondary btn-sm">Explore Sessions</a>
      <a *ngIf="!auth.isDeveloper()" routerLink="/testing" class="btn btn-primary btn-sm">Field Testing Studio</a>
      <a *ngIf="auth.isDeveloper()" routerLink="/bugs" [queryParams]="{ assignedToMe: true }" class="btn btn-primary btn-sm">My Assigned Bugs</a>
    </app-page-header>

    <app-filter-bar>
      <div class="fg">
        <span class="label-text">Project</span>
        <select class="select f-ctrl" [(ngModel)]="selectedProjectId" (ngModelChange)="onProjectFilterChange($event)">
          <option value="">All Projects</option>
          <option *ngFor="let p of projects()" [value]="p.id">{{ p.name }} ({{ p.key }})</option>
        </select>
      </div>
      <div class="fg">
        <span class="label-text">Severity</span>
        <select class="select f-ctrl" [(ngModel)]="selectedSeverity" (ngModelChange)="loadDashboard()">
          <option value="">All Severities</option>
          <option value="1">Critical</option>
          <option value="2">High</option>
          <option value="3">Medium</option>
          <option value="4">Low</option>
        </select>
      </div>
      <div class="fg">
        <span class="label-text">Window</span>
        <select class="select f-ctrl" [(ngModel)]="selectedDays" (ngModelChange)="loadDashboard()">
          <option [ngValue]="7">Last 7 days</option>
          <option [ngValue]="30">Last 30 days</option>
          <option [ngValue]="90">Last 90 days</option>
        </select>
      </div>
    </app-filter-bar>

    <app-error-state *ngIf="error()" title="Could not load dashboard metrics" [message]="error()!" (retry)="loadDashboard()"></app-error-state>
    <ng-container *ngIf="loading()">
      <app-loading-skeleton variant="cards" [rows]="6"></app-loading-skeleton>
      <app-loading-skeleton variant="charts" [rows]="2"></app-loading-skeleton>
    </ng-container>

    <ng-container *ngIf="!loading() && roleDash() as rd">
      <div class="kpi-grid" *ngIf="rd.roleKey === 'org_admin'">
        <a routerLink="/projects" class="kpi-link"><app-stat-card label="Total Projects" [value]="rd.totalProjects" tone="accent"></app-stat-card></a>
        <a routerLink="/projects" class="kpi-link"><app-stat-card label="Active Projects" [value]="rd.activeProjects" tone="teal"></app-stat-card></a>
        <a routerLink="/teams" class="kpi-link"><app-stat-card label="Team Members" [value]="rd.totalTeamMembers" tone="info"></app-stat-card></a>
        <a routerLink="/bugs" class="kpi-link"><app-stat-card label="Total Bugs" [value]="rd.totalBugs" tone="neutral"></app-stat-card></a>
        <a routerLink="/bugs" class="kpi-link"><app-stat-card label="Open Bugs" [value]="rd.openBugs" tone="warning"></app-stat-card></a>
        <a routerLink="/bugs" class="kpi-link"><app-stat-card label="Resolved Bugs" [value]="rd.resolvedBugs" tone="success"></app-stat-card></a>
        <a routerLink="/sessions" class="kpi-link"><app-stat-card label="Testing Sessions" [value]="rd.testingSessions" tone="info"></app-stat-card></a>
        <a routerLink="/analytics" class="kpi-link"><app-stat-card label="Testing Progress" [value]="rd.overallTestingProgressPct + '%'" tone="teal"></app-stat-card></a>
      </div>

      <div class="kpi-grid" *ngIf="rd.roleKey === 'team_lead'">
        <a routerLink="/projects" class="kpi-link"><app-stat-card label="Assigned Projects" [value]="rd.assignedProjects" tone="accent"></app-stat-card></a>
        <a routerLink="/teams" class="kpi-link"><app-stat-card label="Assigned Members" [value]="rd.assignedTeamMembers" tone="info"></app-stat-card></a>
        <a routerLink="/tasks" class="kpi-link"><app-stat-card label="Total Test Cases" [value]="rd.totalTestCases" tone="neutral"></app-stat-card></a>
        <a routerLink="/tasks" class="kpi-link"><app-stat-card label="Completed Tests" [value]="rd.completedTests" tone="teal"></app-stat-card></a>
        <a routerLink="/tasks" class="kpi-link"><app-stat-card label="Pending Tasks" [value]="rd.pendingTests" tone="warning"></app-stat-card></a>
        <a routerLink="/bugs" class="kpi-link"><app-stat-card label="Open Bugs" [value]="rd.openBugs" tone="error"></app-stat-card></a>
        <a routerLink="/bugs" class="kpi-link"><app-stat-card label="Under Review" [value]="rd.bugsUnderReview" tone="accent"></app-stat-card></a>
        <a routerLink="/bugs" class="kpi-link"><app-stat-card label="Resolved Bugs" [value]="rd.resolvedBugs" tone="success"></app-stat-card></a>
      </div>

      <div class="kpi-grid" *ngIf="rd.roleKey === 'tester'">
        <a routerLink="/tasks" class="kpi-link"><app-stat-card label="My Assigned Tasks" [value]="rd.myAssignedTasks" tone="accent"></app-stat-card></a>
        <a routerLink="/tasks" class="kpi-link"><app-stat-card label="Completed Tasks" [value]="rd.completedTasks" tone="success"></app-stat-card></a>
        <a routerLink="/tasks" class="kpi-link"><app-stat-card label="Pending Tasks" [value]="rd.pendingTasks" tone="warning"></app-stat-card></a>
        <a routerLink="/bugs" class="kpi-link"><app-stat-card label="My Bug Reports" [value]="rd.myBugReports" tone="info"></app-stat-card></a>
        <a routerLink="/bugs" class="kpi-link"><app-stat-card label="Under Review" [value]="rd.bugsUnderReview" tone="accent"></app-stat-card></a>
        <a routerLink="/bugs" class="kpi-link"><app-stat-card label="Approved Bugs" [value]="rd.approvedBugs" tone="teal"></app-stat-card></a>
        <a [routerLink]="auth.hasPermission('recording.view') ? '/sessions' : '/bugs'" class="kpi-link"><app-stat-card label="My Sessions" [value]="rd.myTestingSessions" tone="neutral"></app-stat-card></a>
      </div>
    </ng-container>

    <ng-container *ngIf="!loading() && data() as d">
      <div class="kpi-grid" *ngIf="!roleDash()">
        <a routerLink="/bugs" class="kpi-link"><app-stat-card label="Total Bugs" [value]="d.kpis.totalBugs ?? (d.kpis.openBugs + d.kpis.fixedBugs)" hint="In selected window" tone="neutral"></app-stat-card></a>
        <a routerLink="/bugs" class="kpi-link"><app-stat-card label="Open Bugs" [value]="d.kpis.openBugs" hint="Active triage queue" tone="warning"></app-stat-card></a>
        <a routerLink="/bugs" class="kpi-link"><app-stat-card label="Critical Bugs" [value]="d.kpis.criticalBugs" hint="Immediate attention" tone="error"></app-stat-card></a>
        <a routerLink="/bugs" class="kpi-link"><app-stat-card label="Reproduced" [value]="d.kpis.reproducedBugs" hint="Confirmed via Replay" tone="accent"></app-stat-card></a>
        <a routerLink="/testing" class="kpi-link"><app-stat-card label="Breaker Pass Rate" [value]="d.kpis.testPassRate + '%'" [hint]="recentRuns().length + ' recent test runs'" tone="teal"></app-stat-card></a>
      </div>

      <div class="charts-grid">
        <app-chart-container title="Bug Activity Trend" subtitle="Daily reported defects">
          <span actions class="badge neutral">Daily</span>
          <div class="chart-box"><canvas #trendCanvas></canvas></div>
        </app-chart-container>

        <app-chart-container title="Severity Breakdown" subtitle="Distribution across window">
          <span actions class="badge accent">Live</span>
          <div class="chart-box"><canvas #sevCanvas></canvas></div>
        </app-chart-container>
      </div>

      <div class="mid-grid">
        <div class="card">
          <div class="sec-head">
            <h3 class="section-heading">Recent Bug Reports</h3>
            <a routerLink="/bugs" class="btn btn-secondary btn-sm">All Bugs</a>
          </div>
          <app-data-table *ngIf="d.recentBugs?.length > 0; else emptyBugs">
            <thead>
              <tr><th>Key</th><th>Title</th><th>Severity</th><th>Status</th><th>Created</th></tr>
            </thead>
            <tbody>
              <tr *ngFor="let b of d.recentBugs">
                <td class="mono"><a [routerLink]="['/bugs', b.id]">{{ b.bugKey }}</a></td>
                <td><a [routerLink]="['/bugs', b.id]" class="title-link">{{ b.title }}</a></td>
                <td><app-severity-badge [severity]="b.severity"></app-severity-badge></td>
                <td><app-status-badge [status]="statusLabel(b.status)"></app-status-badge></td>
                <td class="mono muted">{{ b.createdAt | date:'short' }}</td>
              </tr>
            </tbody>
          </app-data-table>
          <ng-template #emptyBugs>
            <app-empty-state title="No bug reports yet" description="Record a session with the Reproduce extension or run Field Tests to capture issues."></app-empty-state>
          </ng-template>
        </div>

        <div class="card">
          <div class="sec-head">
            <h3 class="section-heading">Recent Activity</h3>
            <span class="mono muted">{{ activityItems().length }} events</span>
          </div>
          <app-timeline *ngIf="activityItems().length > 0; else emptyAct" [items]="activityItems()"></app-timeline>
          <ng-template #emptyAct>
            <app-empty-state title="No recent activity" description="Sessions, bug updates, and test runs will appear here."></app-empty-state>
          </ng-template>
        </div>
      </div>

      <div class="bottom-grid">
        <div class="card">
          <div class="sec-head">
            <h3 class="section-heading">Recent Recording Sessions</h3>
            <a routerLink="/sessions" class="btn btn-secondary btn-sm">Explorer</a>
          </div>
          <app-data-table *ngIf="recentSessions().length > 0; else emptySess">
            <thead><tr><th>Session</th><th>Steps</th><th>Errors</th><th>Started</th></tr></thead>
            <tbody>
              <tr *ngFor="let s of recentSessions()">
                <td><a [routerLink]="['/sessions', s.id]">{{ s.title || s.startUrl }}</a></td>
                <td class="mono">{{ s.stepCount }}</td>
                <td><span class="badge" [ngClass]="s.errorCount > 0 ? 'error' : 'success'">{{ s.errorCount }}</span></td>
                <td class="mono muted">{{ s.startedAt | date:'short' }}</td>
              </tr>
            </tbody>
          </app-data-table>
          <ng-template #emptySess>
            <app-empty-state title="No sessions recorded" description="Start a recording from the Reproduce Chrome extension."></app-empty-state>
          </ng-template>
        </div>

        <div class="card">
          <div class="sec-head">
            <h3 class="section-heading">Recent Field Test Runs</h3>
            <a routerLink="/testing" class="btn btn-secondary btn-sm">Open Studio</a>
          </div>
          <app-data-table *ngIf="recentRuns().length > 0; else emptyRuns">
            <thead><tr><th>Target URL</th><th>Passed</th><th>Failed</th><th>Validation</th></tr></thead>
            <tbody>
              <tr *ngFor="let r of recentRuns().slice(0, 5)">
                <td class="mono url-cell">{{ r.targetUrl }}</td>
                <td><span class="badge success">{{ r.passedCount }}</span></td>
                <td><span class="badge" [ngClass]="r.failedCount > 0 ? 'error' : 'neutral'">{{ r.failedCount }}</span></td>
                <td><span class="badge" [ngClass]="r.validationIssueCount > 0 ? 'warning' : 'neutral'">{{ r.validationIssueCount }}</span></td>
              </tr>
            </tbody>
          </app-data-table>
          <ng-template #emptyRuns>
            <app-empty-state title="No field test runs yet" description="Run Field Discovery & Input Testing in Breaker Studio."></app-empty-state>
          </ng-template>
        </div>
      </div>
    </ng-container>
  `,
  styles: [`
    .fg { display: flex; align-items: center; gap: 8px; }
    .f-ctrl { width: 175px; }
    .kpi-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(185px, 1fr)); gap: 14px; margin-bottom: 18px; }
    .kpi-link { display: block; text-decoration: none; color: inherit; cursor: pointer; transition: transform .12s ease; }
    .kpi-link:hover { transform: translateY(-2px); }
    .charts-grid { display: grid; grid-template-columns: 2fr 1fr; gap: 16px; margin-bottom: 18px; }
    .chart-box { height: 230px; position: relative; }
    .mid-grid { display: grid; grid-template-columns: 1.55fr 1fr; gap: 16px; margin-bottom: 18px; }
    .bottom-grid { display: grid; grid-template-columns: 1fr 1fr; gap: 16px; }
    .sec-head { display: flex; justify-content: space-between; align-items: center; margin-bottom: 12px; gap: 10px; }
    .title-link { color: var(--text-primary); font-weight: 500; &:hover { color: var(--accent-primary); } }
    .muted { color: var(--text-muted); }
    .url-cell { max-width: 240px; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    @media (max-width: 1024px) {
      .charts-grid, .mid-grid, .bottom-grid { grid-template-columns: 1fr; }
    }
  `]
})
export class DashboardComponent implements OnInit {
  private http = inject(HttpClient);
  auth = inject(AuthService);
  private ctx = inject(WorkspaceContextService);

  @ViewChild('trendCanvas') trendCanvas!: ElementRef<HTMLCanvasElement>;
  @ViewChild('sevCanvas') sevCanvas!: ElementRef<HTMLCanvasElement>;

  data = signal<any>(null);
  roleDash = signal<any>(null);
  projects = this.ctx.projects;
  recentSessions = signal<any[]>([]);
  recentRuns = signal<any[]>([]);
  activityItems = signal<TimelineEntry[]>([]);
  loading = signal(false);
  error = signal<string | null>(null);

  selectedProjectId = '';
  selectedSeverity = '';
  selectedDays = 30;

  private trendChart?: Chart;
  private sevChart?: Chart;

  constructor() {
    effect(() => {
      const pid = this.ctx.selectedProjectId();
      this.selectedProjectId = pid;
      this.loadProjectFeeds();
      this.loadDashboard();
    });
  }

  ngOnInit() {
    this.selectedProjectId = this.ctx.selectedProjectId();
  }

  onProjectFilterChange(pid: string) {
    this.selectedProjectId = pid;
    this.loadProjectFeeds();
    this.loadDashboard();
  }

  private loadProjectFeeds() {
    let sessParams = new HttpParams().set('pageSize', 5);
    let runParams = new HttpParams();
    if (this.selectedProjectId) {
      sessParams = sessParams.set('projectId', this.selectedProjectId);
      runParams = runParams.set('projectId', this.selectedProjectId);
    }
    this.http.get<ApiResponse<any>>(`${environment.apiUrl}/sessions`, { params: sessParams }).subscribe({
      next: res => {
        this.recentSessions.set(res.data?.items || []);
        this.rebuildActivity();
      }
    });
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/test-runs`, { params: runParams }).subscribe({
      next: res => {
        this.recentRuns.set(res.data || []);
        this.rebuildActivity();
      }
    });
  }

  loadDashboard() {
    this.loading.set(true);
    this.error.set(null);
    let params = new HttpParams().set('days', this.selectedDays);
    if (this.selectedProjectId) params = params.set('projectId', this.selectedProjectId);
    if (this.selectedSeverity) params = params.set('severity', this.selectedSeverity);

    this.http.get<ApiResponse<any>>(`${environment.apiUrl}/analytics/role-dashboard`, { params }).subscribe({
      next: res => this.roleDash.set(res.data)
    });
    this.http.get<ApiResponse<any>>(`${environment.apiUrl}/analytics/dashboard`, { params }).subscribe({
      next: res => {
        this.loading.set(false);
        this.data.set(res.data);
        this.rebuildActivity();
        setTimeout(() => this.renderCharts(res.data), 0);
      },
      error: err => {
        this.loading.set(false);
        this.error.set(err?.error?.message || 'Unable to fetch analytics metrics.');
      }
    });
  }

  private rebuildActivity() {
    const entries: TimelineEntry[] = [];
    for (const b of (this.data()?.recentBugs || []).slice(0, 3)) {
      entries.push({ title: `${b.bugKey} · ${b.title}`, meta: b.projectName, badge: 'Bug', tone: b.severity === 1 ? 'error' : 'accent' });
    }
    for (const s of this.recentSessions().slice(0, 2)) {
      entries.push({ title: s.title || s.startUrl, meta: `${s.stepCount} steps`, badge: 'Session', tone: s.errorCount > 0 ? 'warning' : 'teal' });
    }
    for (const r of this.recentRuns().slice(0, 2)) {
      entries.push({ title: `Field Test: ${r.targetUrl}`, meta: `${r.passedCount} passed · ${r.failedCount} failed`, badge: 'Test Run', tone: r.failedCount > 0 ? 'warning' : 'success' });
    }
    this.activityItems.set(entries.slice(0, 6));
  }

  private renderCharts(d: any) {
    if (this.trendCanvas?.nativeElement) {
      this.trendChart?.destroy();
      this.trendChart = new Chart(this.trendCanvas.nativeElement, {
        type: 'line',
        data: {
          labels: d.trends.map((t: any) => t.date),
          datasets: [{
            label: 'Bugs Reported',
            data: d.trends.map((t: any) => t.count),
            borderColor: '#8275FF',
            backgroundColor: 'rgba(130, 117, 255, 0.16)',
            fill: true,
            tension: 0.35,
            pointRadius: 3
          }]
        },
        options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { display: false } } }
      });
    }

    if (this.sevCanvas?.nativeElement) {
      this.sevChart?.destroy();
      this.sevChart = new Chart(this.sevCanvas.nativeElement, {
        type: 'doughnut',
        data: {
          labels: d.bySeverity.map((s: any) => s.severity),
          datasets: [{
            data: d.bySeverity.map((s: any) => s.count),
            backgroundColor: ['#EF707C', '#F1B94F', '#8275FF', '#54D6CE'],
            borderWidth: 0
          }]
        },
        options: { responsive: true, maintainAspectRatio: false, cutout: '68%' }
      });
    }
  }

  statusLabel(s: number) {
    return ['', 'New', 'Assigned', 'In Progress', 'Reproduced', 'Fixed', 'Ready for Verify', 'Verified', 'Closed', 'Reopened'][s] || 'New';
  }
}
