import { Component, OnInit, effect, inject, signal, ViewChild, ElementRef } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Chart, registerables } from 'chart.js';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../../core/services/auth.service';
import { WorkspaceContextService } from '../../core/services/workspace-context.service';
import { ChartContainerComponent, LoadingSkeletonComponent, PageHeaderComponent, StatCardComponent } from '../../shared/ui';

Chart.register(...registerables);

@Component({
  selector: 'app-analytics',
  standalone: true,
  imports: [CommonModule, PageHeaderComponent, StatCardComponent, ChartContainerComponent, LoadingSkeletonComponent],
  template: `
    <app-page-header
      eyebrow="Quality Intelligence"
      title="Analytics BI"
      subtitle="Click any severity segment to cross-filter KPIs and breakdowns in place">
      <button class="btn btn-secondary btn-sm" *ngIf="activeFilterLabel()" (click)="clearCrossFilter()">
        Clear Filter: {{ activeFilterLabel() }} ×
      </button>
      <a class="btn btn-primary btn-sm" [href]="csvUrl" target="_blank">Export CSV</a>
    </app-page-header>

    <ng-container *ngIf="loading()">
      <app-loading-skeleton variant="cards" [rows]="5"></app-loading-skeleton>
      <app-loading-skeleton variant="charts" [rows]="4"></app-loading-skeleton>
    </ng-container>

    <div class="kpi-grid" *ngIf="!loading() && data() as d">
      <app-stat-card label="Total Bugs" [value]="d.kpis.totalBugs" tone="neutral"></app-stat-card>
      <app-stat-card label="Avg Resolution (hrs)" [value]="d.kpis.avgResolutionHours" tone="info"></app-stat-card>
      <app-stat-card label="Replay Repro Rate" [value]="d.kpis.reproductionSuccessRate + '%'" tone="accent"></app-stat-card>
      <app-stat-card label="Breaker Pass Rate" [value]="d.kpis.testPassRate + '%'" tone="teal"></app-stat-card>
      <app-stat-card label="Reopened Bugs" [value]="d.kpis.reopenedBugs" tone="error"></app-stat-card>
    </div>

    <div class="charts-grid">
      <app-chart-container title="Bugs by Severity" subtitle="Click segment to cross-filter">
        <div class="chart-box"><canvas #sevChart></canvas></div>
      </app-chart-container>
      <app-chart-container title="Bugs by Project" subtitle="Volume per project">
        <div class="chart-box"><canvas #projChart></canvas></div>
      </app-chart-container>
      <app-chart-container title="Bugs by Browser" subtitle="Captured runtime browsers">
        <div class="chart-box"><canvas #browserChart></canvas></div>
      </app-chart-container>
      <app-chart-container title="Bugs by Environment" subtitle="Staging vs QA vs Dev">
        <div class="chart-box"><canvas #envChart></canvas></div>
      </app-chart-container>
    </div>
  `,
  styles: [`
    .kpi-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(175px, 1fr)); gap: 14px; margin-bottom: 18px; }
    .charts-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(360px, 1fr)); gap: 16px; }
    .chart-box { height: 240px; position: relative; }
    @media (max-width: 640px) { .charts-grid { grid-template-columns: 1fr; } }
  `]
})
export class AnalyticsComponent implements OnInit {
  private http = inject(HttpClient);
  private ctx = inject(WorkspaceContextService);

  @ViewChild('sevChart') sevCanvas!: ElementRef<HTMLCanvasElement>;
  @ViewChild('projChart') projCanvas!: ElementRef<HTMLCanvasElement>;
  @ViewChild('browserChart') browserCanvas!: ElementRef<HTMLCanvasElement>;
  @ViewChild('envChart') envCanvas!: ElementRef<HTMLCanvasElement>;

  data = signal<any>(null);
  loading = signal(false);
  severityFilter = signal<number | null>(null);
  activeFilterLabel = signal<string | null>(null);
  csvUrl = `${environment.apiUrl}/analytics/export-csv`;

  private charts: Chart[] = [];

  constructor() {
    effect(() => {
      this.ctx.selectedProjectId();
      this.load();
    });
  }

  ngOnInit() {}

  clearCrossFilter() {
    this.severityFilter.set(null);
    this.activeFilterLabel.set(null);
    this.load();
  }

  load() {
    this.loading.set(true);
    let params = new HttpParams().set('days', 90);
    if (this.ctx.selectedProjectId()) params = params.set('projectId', this.ctx.selectedProjectId());
    if (this.severityFilter()) params = params.set('severity', this.severityFilter()!);

    this.http.get<ApiResponse<any>>(`${environment.apiUrl}/analytics/dashboard`, { params }).subscribe({
      next: res => {
        this.loading.set(false);
        this.data.set(res.data);
        setTimeout(() => this.renderCharts(res.data), 0);
      },
      error: () => this.loading.set(false)
    });
  }

  private renderCharts(d: any) {
    this.charts.forEach(c => c.destroy());
    this.charts = [];

    if (this.sevCanvas?.nativeElement) {
      this.charts.push(new Chart(this.sevCanvas.nativeElement, {
        type: 'doughnut',
        data: {
          labels: d.bySeverity.map((x: any) => x.severity),
          datasets: [{ data: d.bySeverity.map((x: any) => x.count), backgroundColor: ['#EF707C', '#F1B94F', '#8275FF', '#54D6CE'], borderWidth: 0 }]
        },
        options: {
          responsive: true, maintainAspectRatio: false, cutout: '66%',
          onClick: (_, elements) => {
            if (elements.length > 0) {
              const idx = elements[0].index;
              this.severityFilter.set(idx + 1);
              this.activeFilterLabel.set(d.bySeverity[idx].severity);
              this.load();
            }
          }
        }
      }));
    }

    if (this.projCanvas?.nativeElement) {
      this.charts.push(new Chart(this.projCanvas.nativeElement, {
        type: 'bar',
        data: {
          labels: d.byProject.map((x: any) => x.project),
          datasets: [{ label: 'Bugs', data: d.byProject.map((x: any) => x.count), backgroundColor: '#8275FF', borderRadius: 6 }]
        },
        options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { display: false } } }
      }));
    }

    if (this.browserCanvas?.nativeElement) {
      this.charts.push(new Chart(this.browserCanvas.nativeElement, {
        type: 'bar',
        data: {
          labels: d.byBrowser.map((x: any) => x.browser),
          datasets: [{ label: 'Bugs', data: d.byBrowser.map((x: any) => x.count), backgroundColor: '#54D6CE', borderRadius: 6 }]
        },
        options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { display: false } } }
      }));
    }

    if (this.envCanvas?.nativeElement) {
      this.charts.push(new Chart(this.envCanvas.nativeElement, {
        type: 'doughnut',
        data: {
          labels: d.byEnvironment.map((x: any) => x.environment),
          datasets: [{ data: d.byEnvironment.map((x: any) => x.count), backgroundColor: ['#35C98A', '#F1B94F', '#8275FF', '#68A8FF'], borderWidth: 0 }]
        },
        options: { responsive: true, maintainAspectRatio: false, cutout: '66%' }
      }));
    }
  }
}
