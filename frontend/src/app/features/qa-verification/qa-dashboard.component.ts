import { Component, OnInit, inject, signal, ViewChild, ElementRef } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { Chart, registerables } from 'chart.js';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../../core/services/auth.service';
import { NotificationService } from '../../core/services/notification.service';
import {
  ChartContainerComponent,
  DataTableComponent,
  EmptyStateComponent,
  LoadingSkeletonComponent,
  PageHeaderComponent,
  StatCardComponent,
  StatusBadgeComponent
} from '../../shared/ui';

Chart.register(...registerables);

@Component({
  selector: 'app-qa-dashboard',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    PageHeaderComponent,
    StatCardComponent,
    ChartContainerComponent,
    DataTableComponent,
    StatusBadgeComponent,
    EmptyStateComponent,
    LoadingSkeletonComponent
  ],
  template: `
    <app-page-header
      eyebrow="REPRODUCE SELF-TEST &amp; VERIFICATION ENGINE"
      title="QA Accuracy &amp; Release Gate"
      subtitle="Continuously verify bug detection, severity &amp; priority rules, report accuracy, field boundaries, and statistics">
      <button class="btn btn-secondary btn-sm" (click)="runVerification(false)" [disabled]="running()">
        {{ running() ? 'Verifying...' : 'Run Full QA Verification' }}
      </button>
      <button class="btn btn-primary btn-sm" (click)="runVerification(true)" [disabled]="running()">
        {{ running() ? 'Checking Gate...' : 'Run Release Quality Gate' }}
      </button>
    </app-page-header>

    <app-loading-skeleton *ngIf="loading() && !dashboard()" [rows]="4" [height]="50"></app-loading-skeleton>

    <ng-container *ngIf="dashboard() as d">
      <div *ngIf="d.hasData && d.latestRun as r; else noRunsYet">
        <div class="gate-banner card" [class.pass]="r.releaseGatePassed" [class.fail]="!r.releaseGatePassed">
          <div>
            <strong>Release Quality Gate: {{ r.releaseGatePassed ? 'PASSED' : 'BLOCKED' }}</strong>
            <div class="gate-sub">
              Last successful QA run:
              <span class="mono">{{ d.lastSuccessfulRunAt ? (d.lastSuccessfulRunAt | date:'medium') : 'Not Enough Data' }}</span>
            </div>
          </div>
          <span class="badge" [ngClass]="r.releaseGatePassed ? 'success' : 'error'">
            {{ r.passedChecks }} / {{ r.totalChecks }} Passed
          </span>
        </div>

        <div class="kpi-grid">
          <app-stat-card label="Total Internal Cases" [value]="r.totalChecks" tone="neutral"></app-stat-card>
          <app-stat-card label="Passed Checks" [value]="r.passedChecks" tone="success"></app-stat-card>
          <app-stat-card label="Failed Checks" [value]="r.failedChecks" [tone]="r.failedChecks > 0 ? 'error' : 'success'"></app-stat-card>
          <app-stat-card label="Bug Detection Accuracy" [value]="fmtPct(r.detectionAccuracyPct)" tone="accent"></app-stat-card>
          <app-stat-card label="False-Positive Rate" [value]="fmtPct(r.falsePositiveRatePct)" [tone]="(r.falsePositiveRatePct || 0) > 0 ? 'warning' : 'success'"></app-stat-card>
          <app-stat-card label="False-Negative Rate" [value]="fmtPct(r.falseNegativeRatePct)" [tone]="(r.falseNegativeRatePct || 0) > 0 ? 'error' : 'success'"></app-stat-card>
          <app-stat-card label="Report Accuracy" [value]="fmtPct(r.reportAccuracyPct)" tone="teal"></app-stat-card>
          <app-stat-card label="Severity Accuracy" [value]="fmtPct(r.severityAccuracyPct)" tone="accent"></app-stat-card>
          <app-stat-card label="Calculation Accuracy" [value]="fmtPct(r.calculationAccuracyPct)" tone="teal"></app-stat-card>
          <app-stat-card label="Replay Repro Rate" [value]="fmtPct(r.replayReproRatePct)" hint="Requires executed replays" tone="info"></app-stat-card>
          <app-stat-card label="Duplicate Detection" [value]="fmtPct(r.duplicateAccuracyPct)" tone="success"></app-stat-card>
        </div>

        <app-chart-container title="QA Verification Trend" subtitle="Passed vs Failed checks across recent runs">
          <div class="chart-box"><canvas #qaTrendCanvas></canvas></div>
        </app-chart-container>
      </div>

      <ng-template #noRunsYet>
        <app-empty-state
          title="Not Enough Data — No QA Verification Runs Yet"
          description="Click 'Run Full QA Verification' to execute the REPRODUCE SELF-TEST suite and verify all calculators.">
          <button class="btn btn-primary btn-sm" (click)="runVerification(false)">Run Full QA Verification</button>
        </app-empty-state>
      </ng-template>
    </ng-container>

    <div class="card" style="margin-top:18px;" *ngIf="activeRun() as run">
      <div class="sec-head">
        <div>
          <h3 class="section-heading">Verification Drill-Down ({{ run.passedChecks }}/{{ run.totalChecks }} Passed)</h3>
          <span class="badge" [ngClass]="run.releaseGatePassed ? 'success' : 'error'" style="margin-top:6px;">
            {{ run.isReleaseGate ? 'Release Gate' : 'Full Verification' }} · {{ run.releaseGatePassed ? 'PASSED' : 'FAILED' }}
          </span>
        </div>
        <div style="display:flex; gap:8px; align-items:center;">
          <select class="select" style="width:180px;" [(ngModel)]="categoryFilter">
            <option value="">All Categories</option>
            <option value="BugDetection">Bug Detection</option>
            <option value="SeverityPriority">Severity &amp; Priority</option>
            <option value="ReportAccuracy">Report Accuracy</option>
            <option value="FieldCalculation">Field Calculation</option>
            <option value="Statistics">Statistics</option>
            <option value="DuplicateDetection">Duplicate Detection</option>
          </select>
          <a class="btn btn-secondary btn-sm" [href]="exportUrl(run.id)" target="_blank">Export CSV</a>
        </div>
      </div>

      <app-data-table>
        <thead>
          <tr><th>Key</th><th>Category</th><th>Check</th><th>Expected</th><th>Actual</th><th>Severity / Priority</th><th>Rule</th><th>Status</th></tr>
        </thead>
        <tbody>
          <tr *ngFor="let res of filteredResults(run.results)">
            <td class="mono">{{ res.scenarioKey }}</td>
            <td><span class="badge neutral">{{ res.category }}</span></td>
            <td><strong>{{ res.title }}</strong></td>
            <td class="mono muted">{{ res.expectedOutcome }}</td>
            <td class="mono">{{ res.actualOutcome }}</td>
            <td class="mono">
              <span *ngIf="res.actualSeverity">{{ res.actualSeverity }} / {{ res.calculatedPriority }}</span>
              <span *ngIf="!res.actualSeverity" class="muted">—</span>
            </td>
            <td class="mono muted">{{ res.ruleUsed }}</td>
            <td><app-status-badge [status]="res.status"></app-status-badge></td>
          </tr>
        </tbody>
      </app-data-table>
    </div>

    <div class="card" style="margin-top:18px;" *ngIf="runs().length > 0">
      <h3 class="section-heading" style="margin-bottom:10px;">Verification Run History</h3>
      <app-data-table>
        <thead><tr><th>Started</th><th>Type</th><th>Passed</th><th>Failed</th><th>Detection</th><th>Gate</th><th></th></tr></thead>
        <tbody>
          <tr *ngFor="let r of runs()">
            <td class="mono">{{ r.startedAt | date:'short' }}</td>
            <td><span class="badge" [ngClass]="r.isReleaseGate ? 'accent' : 'neutral'">{{ r.isReleaseGate ? 'Release Gate' : 'Self-Test' }}</span></td>
            <td><span class="badge success">{{ r.passedChecks }}</span></td>
            <td><span class="badge" [ngClass]="r.failedChecks > 0 ? 'error' : 'neutral'">{{ r.failedChecks }}</span></td>
            <td class="mono">{{ fmtPct(r.detectionAccuracyPct) }}</td>
            <td><span class="badge" [ngClass]="r.releaseGatePassed ? 'success' : 'error'">{{ r.releaseGatePassed ? 'PASSED' : 'BLOCKED' }}</span></td>
            <td><button class="btn btn-secondary btn-sm" (click)="loadRun(r.id)">Inspect</button></td>
          </tr>
        </tbody>
      </app-data-table>
    </div>
  `,
  styles: [`
    .gate-banner { display: flex; justify-content: space-between; align-items: center; gap: 12px; margin-bottom: 16px; border-left: 3px solid var(--status-success); }
    .gate-banner.fail { border-left-color: var(--status-error); }
    .gate-sub { font-size: 12px; color: var(--text-secondary); margin-top: 3px; }
    .kpi-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(175px, 1fr)); gap: 12px; margin-bottom: 18px; }
    .chart-box { height: 210px; position: relative; }
    .sec-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 12px; flex-wrap: wrap; margin-bottom: 12px; }
    .muted { color: var(--text-muted); }
  `]
})
export class QaDashboardComponent implements OnInit {
  private http = inject(HttpClient);
  private notifs = inject(NotificationService);

  @ViewChild('qaTrendCanvas') trendCanvas?: ElementRef<HTMLCanvasElement>;
  private trendChart?: Chart;

  dashboard = signal<any>(null);
  runs = signal<any[]>([]);
  activeRun = signal<any>(null);
  loading = signal(false);
  running = signal(false);
  categoryFilter = '';

  ngOnInit() {
    this.loadAll();
  }

  loadAll() {
    this.loading.set(true);
    this.http.get<ApiResponse<any>>(`${environment.apiUrl}/qa-verification/dashboard`).subscribe({
      next: res => {
        this.loading.set(false);
        this.dashboard.set(res.data);
        if (res.data?.latestRun?.id && !this.activeRun()) {
          this.loadRun(res.data.latestRun.id);
        }
        setTimeout(() => this.renderTrend(res.data?.trends || []), 0);
      },
      error: () => this.loading.set(false)
    });
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/qa-verification/runs`).subscribe(res => {
      this.runs.set(res.data || []);
    });
  }

  runVerification(releaseGate: boolean) {
    this.running.set(true);
    const endpoint = releaseGate ? 'release-gate' : 'run';
    this.http.post<ApiResponse<any>>(`${environment.apiUrl}/qa-verification/${endpoint}`, {}).subscribe({
      next: res => {
        this.running.set(false);
        this.activeRun.set(res.data);
        this.notifs.pushToast(
          releaseGate ? 'Release Gate Complete' : 'QA Verification Complete',
          `${res.data.passedChecks}/${res.data.totalChecks} checks passed`,
          res.data.releaseGatePassed ? 'success' : 'error'
        );
        this.loadAll();
      },
      error: err => {
        this.running.set(false);
        this.notifs.pushToast('QA Verification Failed', err?.error?.message || 'Execution error', 'error');
      }
    });
  }

  loadRun(id: string) {
    this.http.get<ApiResponse<any>>(`${environment.apiUrl}/qa-verification/runs/${id}`).subscribe(res => {
      this.activeRun.set(res.data);
    });
  }

  filteredResults(results: any[]) {
    if (!this.categoryFilter) return results || [];
    return (results || []).filter(r => r.category === this.categoryFilter);
  }

  fmtPct(v: number | null | undefined) {
    return v === null || v === undefined ? 'Not Enough Data' : `${v}%`;
  }

  exportUrl(id: string) {
    return `${environment.apiUrl}/qa-verification/runs/${id}/export`;
  }

  private renderTrend(trends: any[]) {
    if (!this.trendCanvas?.nativeElement || trends.length === 0) return;
    this.trendChart?.destroy();
    this.trendChart = new Chart(this.trendCanvas.nativeElement, {
      type: 'bar',
      data: {
        labels: trends.map(t => t.date),
        datasets: [
          { label: 'Passed', data: trends.map(t => t.passedChecks), backgroundColor: '#35C98A', borderRadius: 4 },
          { label: 'Failed', data: trends.map(t => t.failedChecks), backgroundColor: '#EF707C', borderRadius: 4 }
        ]
      },
      options: { responsive: true, maintainAspectRatio: false }
    });
  }
}
