import { Component, OnInit, effect, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { RouterModule, ActivatedRoute, Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../../core/services/auth.service';
import { WorkspaceContextService } from '../../core/services/workspace-context.service';
import { NotificationService } from '../../core/services/notification.service';
import {
  DataTableComponent,
  EmptyStateComponent,
  LoadingSkeletonComponent,
  PageHeaderComponent,
  StatCardComponent
} from '../../shared/ui';

@Component({
  selector: 'app-sessions-list',
  standalone: true,
  imports: [CommonModule, RouterModule, PageHeaderComponent, DataTableComponent, EmptyStateComponent, LoadingSkeletonComponent],
  template: `
    <app-page-header
      eyebrow="Session Explorer"
      title="Recorded Sessions"
      subtitle="Inspect captured user flows, network requests, console logs, and open Replay Studio">
    </app-page-header>

    <div class="card">
      <app-loading-skeleton *ngIf="loading()" [rows]="5" [height]="40"></app-loading-skeleton>

      <app-data-table *ngIf="!loading() && sessions().length > 0">
        <thead>
          <tr><th>Title</th><th>Project</th><th>Recorded By</th><th>Browser / OS</th><th>Steps</th><th>Requests</th><th>Errors</th><th>Started</th><th></th></tr>
        </thead>
        <tbody>
          <tr *ngFor="let s of sessions()">
            <td><a [routerLink]="['/sessions', s.id]" class="title-link">{{ s.title || s.applicationUrl }}</a></td>
            <td>{{ s.projectName }}</td>
            <td>{{ s.userName || 'Unknown' }}</td>
            <td class="mono muted">{{ s.browserName }} {{ s.browserVersion }} · {{ s.operatingSystem }}</td>
            <td class="mono">{{ s.stepCount }}</td>
            <td class="mono">{{ s.networkRequestCount }}</td>
            <td><span class="badge" [ngClass]="s.errorCount > 0 ? 'error' : 'success'">{{ s.errorCount }}</span></td>
            <td class="mono muted">{{ s.startedAt | date:'short' }}</td>
            <td><a [routerLink]="['/sessions', s.id]" class="btn btn-secondary btn-sm">Replay Studio</a></td>
          </tr>
        </tbody>
      </app-data-table>

      <app-empty-state *ngIf="!loading() && sessions().length === 0"
        title="No recorded sessions yet"
        description="Use the Reproduce Chrome/Edge extension to record a browser session.">
      </app-empty-state>
    </div>
  `,
  styles: [`
    .title-link { color: var(--text-primary); font-weight: 500; &:hover { color: var(--accent-primary); } }
    .muted { color: var(--text-muted); }
  `]
})
export class SessionsListComponent implements OnInit {
  private http = inject(HttpClient);
  private ctx = inject(WorkspaceContextService);
  sessions = signal<any[]>([]);
  loading = signal(false);

  constructor() {
    effect(() => {
      this.ctx.selectedProjectId();
      this.load();
    });
  }

  ngOnInit() {
    this.load();
  }

  load() {
    this.loading.set(true);
    let params = new HttpParams();
    if (this.ctx.selectedProjectId()) params = params.set('projectId', this.ctx.selectedProjectId());
    this.http.get<ApiResponse<any>>(`${environment.apiUrl}/sessions`, { params }).subscribe({
      next: res => {
        this.loading.set(false);
        this.sessions.set(res.data?.items || []);
      },
      error: () => this.loading.set(false)
    });
  }
}

@Component({
  selector: 'app-session-detail',
  standalone: true,
  imports: [CommonModule, RouterModule, PageHeaderComponent, StatCardComponent, LoadingSkeletonComponent, EmptyStateComponent],
  template: `
    <app-loading-skeleton *ngIf="!detail()" [rows]="5" [height]="54"></app-loading-skeleton>

    <div *ngIf="detail() as d">
      <app-page-header
        eyebrow="Replay Studio"
        [title]="d.session.title || 'Recorded Session'"
        [subtitle]="d.session.applicationUrl + ' · ' + d.session.browserName + ' · ' + d.session.viewportWidth + '×' + d.session.viewportHeight">
        <a routerLink="/sessions" class="btn btn-secondary btn-sm">All Sessions</a>
        <button class="btn btn-primary btn-sm" (click)="generateBug()" [disabled]="generating()">
          {{ generating() ? 'Generating...' : 'Auto-Generate Bug Report' }}
        </button>
      </app-page-header>

      <div class="kpi-strip">
        <app-stat-card label="Recorded Steps" [value]="d.steps.length" tone="accent"></app-stat-card>
        <app-stat-card label="Network Requests" [value]="d.networkLogs.length" tone="teal"></app-stat-card>
        <app-stat-card label="Console Logs" [value]="d.consoleLogs.length" [tone]="d.consoleLogs.length > 0 ? 'error' : 'success'"></app-stat-card>
        <app-stat-card label="Screenshots" [value]="(d.screenshots || []).length" tone="neutral"></app-stat-card>
      </div>

      <div class="studio-grid">
        <!-- Left: Session Timeline & Recorded Actions -->
        <div class="card panel">
          <div class="panel-head">
            <h3 class="section-heading">Session Timeline</h3>
            <div class="replay-ctrls">
              <button class="btn btn-secondary btn-sm" (click)="stepPrev()" [disabled]="activeStepIndex() <= 0">Prev</button>
              <button class="btn btn-primary btn-sm" (click)="togglePlay()">{{ playing() ? 'Pause' : 'Play' }}</button>
              <button class="btn btn-secondary btn-sm" (click)="stepNext()" [disabled]="activeStepIndex() >= d.steps.length - 1">Next</button>
            </div>
          </div>

          <div class="step-list">
            <button type="button" class="step-row" *ngFor="let st of d.steps; let i = index"
                    [class.active]="i === activeStepIndex()" (click)="selectStep(i)">
              <span class="mono step-num">#{{ st.stepOrder }}</span>
              <div class="step-meta">
                <div class="step-desc">{{ st.description }}</div>
                <div class="mono sub">{{ st.targetSelector || st.pageUrl }} <span *ngIf="st.isRedacted" class="badge warning">REDACTED</span></div>
              </div>
            </button>
          </div>
        </div>

        <!-- Center: Browser Preview & Active Step Inspector -->
        <div class="card panel">
          <div class="panel-head">
            <h3 class="section-heading">Browser Preview</h3>
            <span class="mono sub" *ngIf="activeStep() as st">Step #{{ st.stepOrder }} · {{ st.elapsedMs || 0 }}ms</span>
          </div>

          <div class="browser-frame" *ngIf="activeStep() as st; else noSteps">
            <div class="browser-bar">
              <span class="dots"><i></i><i></i><i></i></span>
              <span class="mono url-pill">{{ st.pageUrl || d.session.applicationUrl }}</span>
            </div>
            <div class="browser-body">
              <div class="preview-card">
                <div class="eyebrow">Active Action</div>
                <div class="preview-title">{{ st.description }}</div>
                <div class="mono preview-sel" *ngIf="st.targetSelector">Selector: {{ st.targetSelector }}</div>
                <div class="preview-hint">Viewport {{ d.session.viewportWidth }}×{{ d.session.viewportHeight }} · {{ d.session.browserName }}</div>
              </div>
              <div class="shot-strip" *ngIf="d.screenshots?.length > 0">
                <a *ngFor="let a of d.screenshots" [href]="a.url" target="_blank" class="card-secondary shot-pill">
                  {{ a.caption || 'Screenshot' }}
                </a>
              </div>
            </div>
          </div>
          <ng-template #noSteps>
            <app-empty-state title="No steps in session" description="No user interactions were recorded."></app-empty-state>
          </ng-template>
        </div>

        <!-- Right: Network, Console & Screenshots Tabs -->
        <div class="card panel">
          <div class="tab-bar">
            <button type="button" class="tab-btn" [class.active]="evidenceTab === 'network'" (click)="evidenceTab = 'network'">
              Network ({{ d.networkLogs.length }})
            </button>
            <button type="button" class="tab-btn" [class.active]="evidenceTab === 'console'" (click)="evidenceTab = 'console'">
              Console ({{ d.consoleLogs.length }})
            </button>
            <button type="button" class="tab-btn" [class.active]="evidenceTab === 'shots'" (click)="evidenceTab = 'shots'">
              Screenshots ({{ (d.screenshots || []).length }})
            </button>
          </div>

          <div class="evidence-list" *ngIf="evidenceTab === 'network'">
            <div class="card-secondary ev-item" *ngFor="let n of d.networkLogs">
              <div class="mono ev-url">{{ n.method }} {{ n.url }}</div>
              <span class="badge" [ngClass]="n.isFailure || n.statusCode >= 400 ? 'error' : 'success'">
                {{ n.statusCode || 'ERR' }} · {{ n.durationMs }}ms
              </span>
            </div>
            <app-empty-state *ngIf="d.networkLogs.length === 0" title="No network requests"></app-empty-state>
          </div>

          <div class="evidence-list" *ngIf="evidenceTab === 'console'">
            <div class="card-secondary ev-item err-box" *ngFor="let c of d.consoleLogs">
              <div class="mono">[{{ c.level }}] {{ c.message }}</div>
            </div>
            <app-empty-state *ngIf="d.consoleLogs.length === 0" title="No console errors"></app-empty-state>
          </div>

          <div class="evidence-list" *ngIf="evidenceTab === 'shots'">
            <a *ngFor="let a of (d.screenshots || [])" [href]="a.url" target="_blank" class="card-secondary ev-item">
              <img *ngIf="a.url" [src]="a.url" [alt]="a.caption || 'Screenshot'" style="width:100%; border-radius:6px; border:1px solid var(--border-default);" />
              <span>{{ a.caption || 'Captured Screenshot' }}</span>
              <span class="mono sub">{{ a.capturedAt | date:'short' }}</span>
            </a>
            <app-empty-state *ngIf="(d.screenshots || []).length === 0" title="No screenshots captured"></app-empty-state>
          </div>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .kpi-strip { display: grid; grid-template-columns: repeat(auto-fit, minmax(170px, 1fr)); gap: 12px; margin-bottom: 16px; }
    .studio-grid { display: grid; grid-template-columns: 320px 1fr 340px; gap: 16px; align-items: start; }
    .panel { display: flex; flex-direction: column; gap: 12px; min-width: 0; }
    .panel-head { display: flex; justify-content: space-between; align-items: center; gap: 8px; flex-wrap: wrap; }
    .replay-ctrls { display: flex; gap: 6px; }
    .step-list { display: flex; flex-direction: column; gap: 6px; max-height: 520px; overflow-y: auto; }
    .step-row {
      display: flex; align-items: flex-start; gap: 8px; text-align: left; width: 100%;
      padding: 8px 10px; border-radius: var(--radius-xs); background: var(--surface-secondary);
      border: 1px solid var(--border-default); color: var(--text-primary); font: inherit; cursor: pointer;
      &.active { border-color: var(--accent-primary); background: var(--accent-primary-soft); }
    }
    .step-num { color: var(--accent-primary); font-weight: 600; flex-shrink: 0; }
    .step-meta { min-width: 0; }
    .step-desc { font-size: 12.5px; font-weight: 500; }
    .sub { color: var(--text-muted); font-size: 11px; word-break: break-all; margin-top: 2px; }
    .browser-frame { border: 1px solid var(--border-default); border-radius: var(--radius-sm); overflow: hidden; background: var(--bg-main); }
    .browser-bar { display: flex; align-items: center; gap: 10px; padding: 8px 12px; background: var(--surface-secondary); border-bottom: 1px solid var(--border-default); }
    .dots { display: inline-flex; gap: 5px; i { width: 8px; height: 8px; border-radius: 50%; background: var(--border-strong); display: block; } }
    .url-pill { font-size: 11.5px; color: var(--text-secondary); overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .browser-body { padding: 22px; min-height: 260px; display: flex; flex-direction: column; justify-content: center; gap: 14px; }
    .preview-card { padding: 18px; border-radius: var(--radius-sm); background: var(--surface-primary); border: 1px solid var(--border-default); }
    .preview-title { font-size: 15px; font-weight: 600; margin: 6px 0; }
    .preview-sel { color: var(--accent-secondary); margin-bottom: 6px; word-break: break-all; }
    .preview-hint { font-size: 11.5px; color: var(--text-muted); }
    .shot-strip { display: flex; gap: 8px; flex-wrap: wrap; }
    .shot-pill { font-size: 12px; }
    .tab-bar { display: flex; gap: 4px; border-bottom: 1px solid var(--border-default); padding-bottom: 8px; }
    .tab-btn {
      background: transparent; border: none; color: var(--text-secondary); font: inherit; font-size: 12px; font-weight: 600;
      padding: 5px 9px; border-radius: 6px; cursor: pointer;
      &.active { background: var(--accent-primary-soft); color: var(--accent-primary); }
    }
    .evidence-list { display: flex; flex-direction: column; gap: 8px; max-height: 500px; overflow-y: auto; }
    .ev-item { display: flex; flex-direction: column; gap: 5px; align-items: flex-start; }
    .ev-url { font-size: 11.5px; word-break: break-all; }
    .err-box { border-left: 3px solid var(--status-error); color: var(--status-error); }
    @media (max-width: 1180px) { .studio-grid { grid-template-columns: 1fr; } }
  `]
})
export class SessionDetailComponent implements OnInit {
  private http = inject(HttpClient);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private notifs = inject(NotificationService);

  detail = signal<any>(null);
  generating = signal(false);
  activeStepIndex = signal(0);
  playing = signal(false);
  evidenceTab: 'network' | 'console' | 'shots' = 'network';
  private playTimer: any = null;

  ngOnInit() {
    const id = this.route.snapshot.paramMap.get('id')!;
    this.http.get<ApiResponse<any>>(`${environment.apiUrl}/sessions/${id}`).subscribe(res => {
      this.detail.set(res.data);
    });
  }

  activeStep() {
    const steps = this.detail()?.steps || [];
    return steps[this.activeStepIndex()] || null;
  }

  selectStep(i: number) {
    this.activeStepIndex.set(i);
  }

  stepPrev() {
    if (this.activeStepIndex() > 0) this.activeStepIndex.update(i => i - 1);
  }

  stepNext() {
    const len = this.detail()?.steps?.length || 0;
    if (this.activeStepIndex() < len - 1) this.activeStepIndex.update(i => i + 1);
  }

  togglePlay() {
    if (this.playing()) {
      clearInterval(this.playTimer);
      this.playing.set(false);
      return;
    }
    this.playing.set(true);
    this.playTimer = setInterval(() => {
      const len = this.detail()?.steps?.length || 0;
      if (this.activeStepIndex() >= len - 1) {
        clearInterval(this.playTimer);
        this.playing.set(false);
      } else {
        this.activeStepIndex.update(i => i + 1);
      }
    }, 900);
  }

  generateBug() {
    const id = this.route.snapshot.paramMap.get('id')!;
    this.generating.set(true);
    this.http.post<ApiResponse<any>>(`${environment.apiUrl}/sessions/${id}/generate-bug`, {}).subscribe({
      next: res => {
        this.notifs.pushToast('Bug Report Generated', `Created ${res.data.bugKey}`, 'success');
        this.router.navigate(['/bugs', res.data.id]);
      },
      error: () => this.generating.set(false)
    });
  }
}
