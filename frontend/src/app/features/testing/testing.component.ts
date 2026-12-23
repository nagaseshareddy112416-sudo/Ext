import { Component, OnInit, effect, inject, signal, computed } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../../core/services/auth.service';
import { WorkspaceContextService } from '../../core/services/workspace-context.service';
import { NotificationService } from '../../core/services/notification.service';
import {
  DataTableComponent,
  EmptyStateComponent,
  LoadingSkeletonComponent,
  PageHeaderComponent,
  SearchInputComponent
} from '../../shared/ui';

@Component({
  selector: 'app-breaker-testing',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    PageHeaderComponent,
    SearchInputComponent,
    DataTableComponent,
    EmptyStateComponent,
    LoadingSkeletonComponent
  ],
  template: `
    <app-page-header
      eyebrow="Universal Field Discovery &amp; Full App Flow Engine"
      title="Input &amp; App Flow Tester"
      subtitle="Test form fields, every clickable button, navigation transitions, UI behavior, and data sync">
    </app-page-header>

    <div class="studio-tabs">
      <button type="button" class="stab" [class.active]="studioTab === 'fields'" (click)="studioTab = 'fields'">Field &amp; Input Testing</button>
      <button type="button" class="stab" [class.active]="studioTab === 'audit'" (click)="studioTab = 'audit'">Full App &amp; Flow Audit</button>
    </div>

    <div class="card">
      <div class="grid-4">
        <div>
          <label>Project</label>
          <select class="select" [(ngModel)]="projectId" (ngModelChange)="onProjectChange()">
            <option *ngFor="let p of projects()" [value]="p.id">{{ p.name }}</option>
          </select>
        </div>
        <div>
          <label>Environment (Non-Production)</label>
          <select class="select" [(ngModel)]="environmentId">
            <option *ngFor="let e of environments()" [value]="e.id">{{ e.name }} ({{ e.baseUrl }})</option>
          </select>
        </div>
        <div>
          <label>Target Form URL</label>
          <input class="input" [(ngModel)]="targetUrl" placeholder="https://staging.example.com/form">
        </div>
        <div *ngIf="studioTab === 'fields'">
          <label>Execution Mode</label>
          <select class="select" [(ngModel)]="mode">
            <option [ngValue]="1">Quick Scan</option>
            <option [ngValue]="2">Full Field Scan</option>
            <option [ngValue]="3">Boundary Testing</option>
            <option [ngValue]="4">Input Type Compatibility</option>
            <option [ngValue]="5">Length Testing (10 - 1,000)</option>
            <option [ngValue]="6">Validation Testing</option>
            <option [ngValue]="7">Stress Testing (up to 10,000)</option>
          </select>
        </div>
        <div *ngIf="studioTab === 'audit'">
          <label>Max Pages / Clicks</label>
          <div style="display:flex; gap:8px;">
            <input class="input" type="number" min="1" max="12" [(ngModel)]="auditMaxPages" title="Max Pages">
            <input class="input" type="number" min="1" max="25" [(ngModel)]="auditMaxClicks" title="Max Clicks Per Page">
          </div>
        </div>
      </div>

      <div class="prelogin-box" *ngIf="usePreLogin">
        <div class="grid-3">
          <div>
            <label>Login URL (optional — auto-detects redirect if blank)</label>
            <input class="input" [(ngModel)]="preLoginUrl" placeholder="https://huddle.clove.build/login">
          </div>
          <div>
            <label>QA Test User ID / Email</label>
            <input class="input" [(ngModel)]="preLoginUsername" placeholder="qa.tester@example.com">
          </div>
          <div>
            <label>QA Test Password</label>
            <input class="input" type="password" [(ngModel)]="preLoginPassword" placeholder="••••••••">
          </div>
        </div>
        <div class="prelogin-note">In-memory for this Playwright session only — never saved to the database.</div>
      </div>

      <div class="controls-bar">
        <div class="chks">
          <label class="chk">
            <input type="checkbox" [(ngModel)]="confirmAuthorized">
            Authorized non-production target
          </label>
          <label class="chk" *ngIf="studioTab === 'fields'">
            <input type="checkbox" [(ngModel)]="runCombinations">
            Test multi-field combinations
          </label>
          <ng-container *ngIf="studioTab === 'audit'">
            <label class="chk"><input type="checkbox" [(ngModel)]="auditClicks"> Click Actions &amp; Dead Controls</label>
            <label class="chk"><input type="checkbox" [(ngModel)]="auditNav"> Navigation &amp; Back/Forward</label>
            <label class="chk"><input type="checkbox" [(ngModel)]="auditUi"> Responsive &amp; Overflow</label>
            <label class="chk"><input type="checkbox" [(ngModel)]="auditSync"> Data Sync &amp; JS/API Errors</label>
          </ng-container>
          <label class="chk">
            <input type="checkbox" [(ngModel)]="usePreLogin">
            Requires Login (QA Test Account)
          </label>
          <label class="chk" *ngIf="studioTab === 'fields' && mode === 7">
            <input type="checkbox" [(ngModel)]="confirmStressTest">
            Confirm stress payloads (5,000–10,000 chars)
          </label>
        </div>
        <div class="btn-group" *ngIf="studioTab === 'fields'">
          <button class="btn btn-secondary" (click)="discoverFields()" [disabled]="discovering() || !environmentId || !targetUrl">
            {{ discovering() ? 'Scanning Page...' : '1. Discover Fields' }}
          </button>
          <button class="btn btn-primary" (click)="runUniversalTests()" [disabled]="running() || !confirmAuthorized || !environmentId || !targetUrl || (mode === 7 && !confirmStressTest)">
            {{ running() ? 'Testing Fields...' : '2. Run Field Tests' }}
          </button>
        </div>
        <div class="btn-group" *ngIf="studioTab === 'audit'">
          <button class="btn btn-primary" (click)="runAppAudit()" [disabled]="auditing() || !confirmAuthorized || !environmentId || !targetUrl">
            {{ auditing() ? 'Auditing App Flows...' : 'Run Full App & Flow Audit' }}
          </button>
        </div>
      </div>
    </div>

    <ng-container *ngIf="studioTab === 'audit'">
      <div class="card" style="margin-top:16px;" *ngIf="auditing()">
        <div style="font-size:13px; font-weight:600; color:var(--accent-primary); margin-bottom:10px;">
          {{ auditProgress() || 'Starting full app audit...' }}
        </div>
        <app-loading-skeleton variant="cards" [rows]="4"></app-loading-skeleton>
        <app-loading-skeleton variant="table" [rows]="5" [height]="38"></app-loading-skeleton>
      </div>

      <div *ngIf="!auditing() && auditReport() as rep" style="margin-top:16px; display:flex; flex-direction:column; gap:16px;">
        <div class="card">
          <div class="sec-head">
            <h3 class="section-heading">Full App Audit — {{ rep.targetUrl }}</h3>
            <div class="badges-row">
              <span class="badge info">Pages: {{ rep.pagesAudited }}</span>
              <span class="badge accent">Clicks: {{ rep.clicksTested }}</span>
              <span class="badge info">Forms: {{ rep.formsTested || 0 }}</span>
              <span class="badge success">Working: {{ rep.workingActions }}</span>
              <span class="badge" [ngClass]="rep.deadControls > 0 ? 'warning' : 'neutral'">Dead: {{ rep.deadControls }}</span>
              <span class="badge success">Nav Passed: {{ rep.navChecksPassed }}</span>
              <span class="badge" [ngClass]="rep.navChecksFailed > 0 ? 'error' : 'neutral'">Nav Failed: {{ rep.navChecksFailed }}</span>
              <span class="badge" [ngClass]="rep.apiErrorsCount > 0 ? 'error' : 'neutral'">API Errors: {{ rep.apiErrorsCount }}</span>
              <span class="badge" [ngClass]="rep.consoleErrorsCount > 0 ? 'error' : 'neutral'">JS Errors: {{ rep.consoleErrorsCount }}</span>
              <span class="badge" [ngClass]="rep.logoutTested ? 'success' : 'neutral'">Logout: {{ rep.logoutTested ? 'Tested' : 'Skipped' }}</span>
            </div>
          </div>

          <h4 class="card-heading" style="margin:12px 0 8px;">Detected Issues ({{ rep.issues.length }})</h4>
          <app-data-table *ngIf="rep.issues.length > 0">
            <thead><tr><th>Category</th><th>Severity</th><th>Element / Page</th><th>Expected vs Actual</th><th>Reproduction Steps</th></tr></thead>
            <tbody>
              <tr *ngFor="let iss of rep.issues">
                <td><strong>{{ iss.category }}</strong></td>
                <td><span class="badge" [ngClass]="iss.severity === 'High' || iss.severity === 'Critical' ? 'error' : 'warning'">{{ iss.severity }}</span></td>
                <td><div>{{ iss.element }}</div><div class="mono muted">{{ iss.pageUrl }}</div></td>
                <td><div><strong>Expected:</strong> {{ iss.expectedResult }}</div><div class="muted"><strong>Actual:</strong> {{ iss.actualResult }}</div></td>
                <td class="mono muted">{{ iss.reproductionSteps.join(' → ') }}</td>
              </tr>
            </tbody>
          </app-data-table>
          <app-empty-state *ngIf="rep.issues.length === 0" title="No issues detected" description="All tested clicks, routes, responsive checks, and console logs passed cleanly."></app-empty-state>
        </div>

        <div class="card" *ngIf="rep.syncChecks?.length > 0">
          <h4 class="card-heading" style="margin-bottom:10px;">Cross-Page Data Sync Checks ({{ rep.syncChecks.length }})</h4>
          <app-data-table>
            <thead><tr><th>Flow</th><th>Before Snapshot</th><th>After Snapshot</th><th>Details</th><th>Status</th></tr></thead>
            <tbody>
              <tr *ngFor="let s of rep.syncChecks">
                <td><strong>{{ s.actionPerformed }}</strong></td>
                <td class="mono muted">{{ s.beforeSnapshot || '—' }}</td>
                <td class="mono muted">{{ s.afterSnapshot || '—' }}</td>
                <td>{{ s.details }}</td>
                <td><span class="badge" [ngClass]="s.status === 'Passed' ? 'success' : 'warning'">{{ s.status }}</span></td>
              </tr>
            </tbody>
          </app-data-table>
        </div>

        <div class="card" *ngIf="rep.formChecks?.length > 0">
          <h4 class="card-heading" style="margin-bottom:10px;">Forms &amp; Reactions Tested ({{ rep.formChecks.length }})</h4>
          <app-data-table>
            <thead><tr><th>Form / Trigger</th><th>Fields</th><th>Empty Submit Reaction</th><th>Valid Submit Reaction</th><th>HTTP Errors</th><th>Status</th><th>Time</th></tr></thead>
            <tbody>
              <tr *ngFor="let f of rep.formChecks">
                <td><strong>{{ f.formTrigger }}</strong><div class="mono muted">{{ f.pageUrl }}</div></td>
                <td class="mono">{{ f.fieldsDetected }}</td>
                <td>{{ f.emptySubmitReaction }}</td>
                <td>{{ f.validSubmitReaction }}</td>
                <td class="mono">{{ f.httpErrorCount }}</td>
                <td><span class="badge" [ngClass]="f.status === 'Passed' ? 'success' : f.status === 'Warning' ? 'warning' : 'error'">{{ f.status }}</span></td>
                <td class="mono">{{ f.durationMs }}ms</td>
              </tr>
            </tbody>
          </app-data-table>
        </div>

        <div class="card" *ngIf="rep.clickChecks.length > 0">
          <h4 class="card-heading" style="margin-bottom:10px;">Click Actions Tested ({{ rep.clickChecks.length }})</h4>
          <app-data-table>
            <thead><tr><th>Element</th><th>Action</th><th>Outcome</th><th>URL Δ</th><th>DOM Δ</th><th>Net</th><th>Status</th><th>Time</th></tr></thead>
            <tbody>
              <tr *ngFor="let c of rep.clickChecks">
                <td><strong>{{ c.elementText }}</strong><div class="mono muted">{{ c.selector }}</div></td>
                <td>{{ c.actionPerformed }}</td>
                <td>{{ c.outcome }}</td>
                <td>{{ c.urlChanged ? 'Yes' : 'No' }}</td>
                <td>{{ c.domChanged ? 'Yes' : 'No' }}</td>
                <td class="mono">{{ c.networkRequestsTriggered }}</td>
                <td><span class="badge" [ngClass]="c.status === 'Passed' ? 'success' : c.status === 'Warning' ? 'warning' : 'error'">{{ c.status }}</span></td>
                <td class="mono">{{ c.durationMs }}ms</td>
              </tr>
            </tbody>
          </app-data-table>
        </div>

        <div class="card" *ngIf="rep.navChecks.length > 0">
          <h4 class="card-heading" style="margin-bottom:10px;">Navigation &amp; Back/Forward Checks ({{ rep.navChecks.length }})</h4>
          <app-data-table>
            <thead><tr><th>Link</th><th>Target URL</th><th>HTTP</th><th>Back/Forward</th><th>Details</th><th>Status</th></tr></thead>
            <tbody>
              <tr *ngFor="let n of rep.navChecks">
                <td><strong>{{ n.linkText }}</strong></td>
                <td class="mono muted">{{ n.targetUrl }}</td>
                <td class="mono">{{ n.httpStatus }}</td>
                <td>{{ n.backForwardWorks ? 'Works' : 'Issue' }}</td>
                <td>{{ n.details }}</td>
                <td><span class="badge" [ngClass]="n.status === 'Passed' ? 'success' : 'error'">{{ n.status }}</span></td>
              </tr>
            </tbody>
          </app-data-table>
        </div>
      </div>
    </ng-container>

    <ng-container *ngIf="studioTab === 'fields'">

    <div class="studio-grid" [class.report-only]="discoveredFields().length === 0 && activeRun()" *ngIf="discoveredFields().length > 0 || activeRun()">
      <!-- Left Panel: Field Explorer -->
      <div class="card explorer-col" *ngIf="discoveredFields().length > 0">
        <div class="sec-head">
          <h3 class="section-heading">Field Explorer ({{ discoveredFields().length }})</h3>
          <button class="link-btn" (click)="toggleAllFields()">
            {{ selectedSelectors().length === discoveredFields().length ? 'Clear' : 'Select All' }}
          </button>
        </div>

        <app-search-input [(value)]="fieldSearch" placeholder="Filter fields..."></app-search-input>

        <div class="filter-pills">
          <button type="button" class="pill-btn" [class.active]="reqFilter === 'all'" (click)="reqFilter = 'all'">All ({{ discoveredFields().length }})</button>
          <button type="button" class="pill-btn" [class.active]="reqFilter === 'req'" (click)="reqFilter = 'req'">Required ({{ requiredFields().length }})</button>
          <button type="button" class="pill-btn" [class.active]="reqFilter === 'opt'" (click)="reqFilter = 'opt'">Optional ({{ optionalFields().length }})</button>
        </div>

        <div class="field-list">
          <div class="field-item card-secondary" *ngFor="let f of filteredDiscoveredFields()"
               [class.focused]="focusedField()?.selector === f.selector"
               (click)="focusedField.set(f)">
            <input type="checkbox" [checked]="isSelected(f.selector)" (click)="$event.stopPropagation()" (change)="toggleField(f.selector)">
            <div class="field-meta">
              <div class="field-title">
                <span class="type-ic mono">{{ typeIcon(f.semanticType) }}</span>
                <strong>{{ f.label }}</strong>
                <span class="badge teal">{{ f.semanticType }}</span>
                <span class="badge error" *ngIf="f.isRequired">Required</span>
              </div>
              <div class="mono sub">{{ f.selector }} · html={{ f.htmlType }}</div>
            </div>
          </div>
        </div>
      </div>

      <!-- Center Panel: Selected Field Inspector & Test Matrix -->
      <div class="card inspector-col" *ngIf="discoveredFields().length > 0">
        <div class="sec-head">
          <h3 class="section-heading">Field Inspector</h3>
          <span class="badge accent" *ngIf="focusedField() as ff">{{ ff.semanticType }}</span>
        </div>

        <ng-container *ngIf="focusedField() as ff; else selectHint">
          <div class="card-secondary" style="margin-bottom:12px;">
            <div class="card-heading">{{ ff.label }}</div>
            <div class="mono sub">{{ ff.selector }}</div>
            <div class="summary-pills" style="margin-top:8px;">
              <span class="badge" [ngClass]="ff.isRequired ? 'error' : 'neutral'">{{ ff.isRequired ? 'Required' : 'Optional' }}</span>
              <span class="badge info">html={{ ff.htmlType }}</span>
              <span class="badge neutral" *ngIf="ff.minLength">minlen={{ ff.minLength }}</span>
              <span class="badge neutral" *ngIf="ff.maxLength">maxlen={{ ff.maxLength }}</span>
              <span class="badge neutral" *ngIf="ff.pattern">pattern</span>
            </div>
          </div>

          <div class="card-secondary">
            <div class="card-heading" style="margin-bottom:6px;">Active Test Matrix</div>
            <div class="matrix-tags">
              <span class="badge neutral">Input Compatibility</span>
              <span class="badge neutral">Text Length (1–1,000)</span>
              <span class="badge neutral">Boundary Values</span>
              <span class="badge neutral">Unicode &amp; Special Chars</span>
              <span class="badge neutral">Client vs Server Validation</span>
            </div>
          </div>
        </ng-container>
        <ng-template #selectHint>
          <app-empty-state title="Select a field" description="Click any control in Field Explorer to inspect HTML constraints and test coverage."></app-empty-state>
        </ng-template>
      </div>

      <!-- Right Panel: Live Results & Drill-Down -->
      <div id="fieldReportAnchor" class="results-col" *ngIf="activeRun() as run">
        <div class="card">
          <div class="sec-head">
            <div>
              <h3 class="section-heading">Field Testing Report — <span class="mono">{{ run.targetUrl }}</span></h3>
              <div class="summary-pills">
                <span class="badge neutral">Fields: {{ run.discoveredCount }}</span>
                <span class="badge error" *ngIf="discoveredFields().length > 0">Required: {{ requiredFields().length }}</span>
                <span class="badge neutral" *ngIf="discoveredFields().length > 0">Optional: {{ optionalFields().length }}</span>
                <span class="badge success">Passed: {{ run.passedCount }}</span>
                <span class="badge error">Failed: {{ run.failedCount }}</span>
                <span class="badge warning">Validation: {{ run.validationIssueCount }}</span>
                <span class="badge accent">Warnings: {{ run.warningCount }}</span>
              </div>
            </div>
            <a class="btn btn-secondary btn-sm" [href]="exportUrl(run.id)" target="_blank">Export CSV</a>
          </div>

          <div class="card-secondary" style="margin-bottom:12px;" *ngIf="discoveredFields().length > 0">
            <div class="rules-grid">
              <div><span class="r-lbl">Required ({{ requiredFields().length }}):</span> <span class="mono">{{ requiredFieldNames() || 'None' }}</span></div>
              <div><span class="r-lbl">Optional ({{ optionalFields().length }}):</span> <span class="mono">{{ optionalFieldNames() || 'None' }}</span></div>
              <div><span class="r-lbl">By Input Type:</span> <span class="mono">{{ typeBreakdown() }}</span></div>
            </div>
          </div>

          <div class="field-report card-secondary" *ngFor="let fs of run.fields">
            <div class="fr-head" (click)="toggleExpand(fs.fieldName)">
              <div>
                <strong>{{ fs.fieldName }}</strong>
                <span class="badge teal" style="margin-left:8px;">{{ fs.detectedType }}</span>
                <span class="mono sub-inline" *ngIf="fs.maxAcceptedLength !== null">len: {{ fs.minAcceptedLength }}–{{ fs.maxAcceptedLength }}</span>
              </div>
              <div class="fr-stats">
                <span class="badge success">{{ fs.passedCount }} pass</span>
                <span class="badge error" *ngIf="fs.failedCount > 0">{{ fs.failedCount }} fail</span>
                <span class="badge warning" *ngIf="fs.warningCount > 0">{{ fs.warningCount }} warn</span>
                <span class="mono sub-inline">{{ fs.durationMs }}ms</span>
              </div>
            </div>

            <div class="fr-body" *ngIf="expandedField() === fs.fieldName">
              <div class="rules-strip card" style="padding:10px 12px; margin-bottom:10px;">
                <div class="rules-grid">
                  <div>
                    <span class="r-lbl">Detected Rules:</span>
                    <span class="badge neutral" *ngFor="let rule of (fs.detectedValidationRules || [])" style="margin-right:4px;">{{ rule }}</span>
                    <span class="mono sub-inline" *ngIf="!fs.detectedValidationRules?.length">Optional / No HTML constraints</span>
                  </div>
                  <div *ngIf="fs.acceptedValues?.length"><span class="r-lbl">Sample Accepted:</span> <span class="mono" style="color:var(--status-success);">{{ fs.acceptedValues.join(', ') }}</span></div>
                  <div *ngIf="fs.rejectedValues?.length"><span class="r-lbl">Sample Rejected:</span> <span class="mono" style="color:var(--status-error);">{{ fs.rejectedValues.join(', ') }}</span></div>
                </div>
              </div>

              <app-data-table>
                <thead>
                  <tr><th>Test Case</th><th>Input</th><th>Len</th><th>Frontend</th><th>HTTP</th><th>Result</th><th>Details</th></tr>
                </thead>
                <tbody>
                  <tr *ngFor="let c of fs.cases">
                    <td><strong>{{ c.testCaseName }}</strong></td>
                    <td class="mono input-prev">{{ c.inputValuePreview }}</td>
                    <td class="mono">{{ c.inputValuePreview === '(empty)' ? 0 : (c.inputValuePreview?.length || 0) }}</td>
                    <td><span class="badge" [ngClass]="c.frontendValid ? 'success' : 'warning'">{{ c.frontendValid ? 'Valid' : 'Blocked' }}</span></td>
                    <td class="mono">{{ c.httpStatusCode ?? '—' }}</td>
                    <td><span class="badge" [ngClass]="catClass(c.category)">{{ c.classification }}</span></td>
                    <td>
                      <div>{{ c.actualResult }}</div>
                      <div class="diag" *ngIf="c.suggestedDiagnosis">{{ c.suggestedDiagnosis }}</div>
                    </td>
                  </tr>
                </tbody>
              </app-data-table>
            </div>
          </div>

          <div class="combo-box card-secondary" *ngIf="run.combinationResults?.length > 0">
            <h4 class="card-heading" style="margin-bottom:8px;">Cross-Field Combination Results</h4>
            <div *ngFor="let cr of run.combinationResults" class="combo-row">
              <strong>{{ cr.testCaseName }}</strong>
              <span class="badge" [ngClass]="catClass(cr.category)" style="margin-left:8px;">{{ cr.classification }}</span>
              <span class="mono" style="margin-left:8px;">{{ cr.actualResult }}</span>
            </div>
          </div>
        </div>
      </div>
    </div>

    <div class="card" style="margin-top:18px;">
      <h3 class="section-heading" style="margin-bottom:12px;">Recent Field &amp; Breaker Runs</h3>
      <app-loading-skeleton *ngIf="loadingRuns()" [rows]="3" [height]="38"></app-loading-skeleton>
      <app-data-table *ngIf="!loadingRuns() && pastRuns().length > 0">
        <thead><tr><th>Target URL</th><th>Environment</th><th>Cases</th><th>Passed</th><th>Failed</th><th>Validation</th><th></th></tr></thead>
        <tbody>
          <tr *ngFor="let r of pastRuns()">
            <td class="mono">{{ r.targetUrl }}</td>
            <td>{{ r.environmentName }}</td>
            <td class="mono">{{ r.totalCases }}</td>
            <td><span class="badge success">{{ r.passedCount }}</span></td>
            <td><span class="badge" [ngClass]="r.failedCount > 0 ? 'error' : 'neutral'">{{ r.failedCount }}</span></td>
            <td><span class="badge" [ngClass]="r.validationIssueCount > 0 ? 'warning' : 'neutral'">{{ r.validationIssueCount }}</span></td>
            <td><button class="btn btn-secondary btn-sm" (click)="loadRunDetail(r.id)">View</button></td>
          </tr>
        </tbody>
      </app-data-table>
      <app-empty-state *ngIf="!loadingRuns() && pastRuns().length === 0" title="No saved test runs yet" description="Discover fields and run your first boundary matrix above."></app-empty-state>
    </div>
    </ng-container>
  `,
  styles: [`
    .grid-4 { display: grid; grid-template-columns: repeat(auto-fit, minmax(210px, 1fr)); gap: 12px; margin-bottom: 14px; }
    .studio-tabs { display: flex; gap: 8px; margin-bottom: 14px; }
    .stab { background: var(--surface-primary); border: 1px solid var(--border-default); color: var(--text-secondary); padding: 7px 14px; border-radius: var(--radius-xs); font: inherit; font-size: 12.5px; font-weight: 600; cursor: pointer; }
    .stab.active { background: var(--accent-primary-soft); border-color: var(--accent-primary); color: var(--accent-primary); }
    .grid-3 { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 12px; }
    .prelogin-box { padding: 12px; margin-bottom: 12px; border: 1px solid var(--border-default); border-radius: var(--radius-sm); background: var(--accent-primary-soft); }
    .prelogin-note { font-size: 11px; color: var(--text-muted); margin-top: 6px; }
    label { display: block; font-size: 11.5px; color: var(--text-secondary); margin-bottom: 4px; }
    .controls-bar { display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 12px; padding-top: 10px; border-top: 1px solid var(--border-default); }
    .chks { display: flex; gap: 16px; flex-wrap: wrap; }
    .chk { display: flex; align-items: center; gap: 6px; font-size: 12px; color: var(--text-primary); margin: 0; }
    .btn-group { display: flex; gap: 10px; }
    .studio-grid { display: grid; grid-template-columns: 300px 300px 1fr; gap: 16px; margin-top: 18px; align-items: start; }
    .studio-grid.report-only { grid-template-columns: 1fr; }
    .results-col, .explorer-col, .inspector-col { min-width: 0; }
    .sec-head { display: flex; justify-content: space-between; align-items: center; gap: 10px; margin-bottom: 10px; }
    .link-btn { background: none; border: none; color: var(--accent-primary); cursor: pointer; font-size: 12px; font-weight: 600; }
    .filter-pills { display: flex; gap: 6px; margin: 10px 0; flex-wrap: wrap; }
    .pill-btn {
      background: var(--surface-secondary); border: 1px solid var(--border-default); color: var(--text-secondary);
      border-radius: 99px; padding: 3px 10px; font-size: 11px; font-weight: 600; cursor: pointer;
      &.active { background: var(--accent-primary-soft); border-color: var(--accent-primary); color: var(--accent-primary); }
    }
    .field-list { display: flex; flex-direction: column; gap: 8px; max-height: 520px; overflow-y: auto; }
    .field-item { display: flex; gap: 10px; align-items: flex-start; cursor: pointer; margin: 0; &.focused { border-color: var(--accent-primary); } }
    .field-title { display: flex; align-items: center; gap: 6px; flex-wrap: wrap; }
    .type-ic { color: var(--accent-secondary); font-weight: 700; }
    .sub { color: var(--text-muted); font-size: 11px; margin-top: 2px; word-break: break-all; }
    .sub-inline { margin-left: 10px; color: var(--text-muted); }
    .summary-pills { display: flex; gap: 8px; flex-wrap: wrap; margin-top: 8px; }
    .matrix-tags { display: flex; gap: 6px; flex-wrap: wrap; }
    .field-report { margin-top: 10px; }
    .fr-head { display: flex; justify-content: space-between; align-items: center; cursor: pointer; gap: 10px; flex-wrap: wrap; }
    .fr-stats { display: flex; gap: 8px; align-items: center; }
    .fr-body { margin-top: 12px; }
    .rules-grid { display: grid; gap: 6px; font-size: 12px; }
    .r-lbl { font-weight: 600; color: var(--text-secondary); margin-right: 6px; }
    .input-prev { max-width: 150px; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .diag { color: var(--accent-secondary); font-size: 11.5px; margin-top: 3px; }
    .combo-box { margin-top: 14px; }
    @media (max-width: 1240px) { .studio-grid { grid-template-columns: 1fr; } }
  `]
})
export class BreakerTestingComponent implements OnInit {
  private http = inject(HttpClient);
  private notifs = inject(NotificationService);
  private ctx = inject(WorkspaceContextService);

  constructor() {
    effect(() => {
      const pid = this.ctx.selectedProjectId();
      if (pid && pid !== this.projectId) {
        this.projectId = pid;
        this.onProjectChange();
        this.loadRuns();
      }
    });
  }

  projects = signal<any[]>([]);
  environments = signal<any[]>([]);
  discoveredFields = signal<any[]>([]);
  selectedSelectors = signal<string[]>([]);
  focusedField = signal<any>(null);
  pastRuns = signal<any[]>([]);
  activeRun = signal<any>(null);
  expandedField = signal<string | null>(null);
  discovering = signal(false);
  running = signal(false);
  auditing = signal(false);
  auditProgress = signal('');
  auditReport = signal<any>(null);
  private auditPollTimer: any = null;
  loadingRuns = signal(false);

  studioTab: 'fields' | 'audit' = 'fields';
  auditClicks = true;
  auditNav = true;
  auditUi = true;
  auditSync = true;
  auditMaxPages = 6;
  auditMaxClicks = 12;

  projectId = '';
  environmentId = '';
  targetUrl = '';
  mode = 1;
  runCombinations = true;
  confirmAuthorized = false;
  confirmStressTest = false;
  usePreLogin = false;
  preLoginUrl = '';
  preLoginUsername = '';
  preLoginPassword = '';
  fieldSearch = '';
  reqFilter: 'all' | 'req' | 'opt' = 'all';

  filteredDiscoveredFields = computed(() => {
    const q = this.fieldSearch.trim().toLowerCase();
    return this.discoveredFields().filter(f => {
      if (this.reqFilter === 'req' && !f.isRequired) return false;
      if (this.reqFilter === 'opt' && f.isRequired) return false;
      if (q && !`${f.label} ${f.selector} ${f.semanticType}`.toLowerCase().includes(q)) return false;
      return true;
    });
  });

  private buildPreLogin() {
    if (!this.usePreLogin || !this.preLoginUsername.trim() || !this.preLoginPassword) return null;
    return {
      loginUrl: this.preLoginUrl.trim() || null,
      username: this.preLoginUsername.trim(),
      password: this.preLoginPassword
    };
  }

  ngOnInit() {
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/projects`).subscribe(res => {
      this.projects.set(res.data || []);
      const ctxPid = this.ctx.selectedProjectId();
      if (ctxPid && res.data?.some(p => p.id === ctxPid)) {
        this.projectId = ctxPid;
        this.onProjectChange();
      } else if (res.data?.length > 0) {
        this.projectId = res.data[0].id;
        this.targetUrl = res.data[0].baseUrl;
        this.onProjectChange();
      }
    });
    this.loadRuns();
  }

  onProjectChange() {
    if (!this.projectId) return;
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/environments?projectId=${this.projectId}`).subscribe(res => {
      this.environments.set(res.data || []);
      if (res.data?.length > 0) {
        this.environmentId = res.data[0].id;
        this.targetUrl = res.data[0].baseUrl;
      }
    });
  }

  discoverFields() {
    this.discovering.set(true);
    this.http.post<ApiResponse<any[]>>(`${environment.apiUrl}/field-testing/discover`, {
      projectId: this.projectId,
      environmentId: this.environmentId,
      targetUrl: this.targetUrl,
      preLogin: this.buildPreLogin()
    }).subscribe({
      next: res => {
        this.discovering.set(false);
        this.discoveredFields.set(res.data || []);
        this.selectedSelectors.set((res.data || []).map(f => f.selector));
        this.focusedField.set(res.data?.[0] || null);
        this.notifs.pushToast('Fields Discovered', `Found ${(res.data || []).length} form field(s)`, 'success');
      },
      error: err => {
        this.discovering.set(false);
        this.notifs.pushToast('Discovery Failed', err?.error?.message || 'Could not scan page fields', 'error');
      }
    });
  }

  isSelected(sel: string) { return this.selectedSelectors().includes(sel); }
  toggleField(sel: string) {
    this.selectedSelectors.update(list => list.includes(sel) ? list.filter(x => x !== sel) : [...list, sel]);
  }
  toggleAllFields() {
    if (this.selectedSelectors().length === this.discoveredFields().length) this.selectedSelectors.set([]);
    else this.selectedSelectors.set(this.discoveredFields().map(f => f.selector));
  }
  toggleExpand(name: string) {
    this.expandedField.set(this.expandedField() === name ? null : name);
  }

  runAppAudit() {
    if (this.auditPollTimer) { clearInterval(this.auditPollTimer); this.auditPollTimer = null; }
    this.auditing.set(true);
    this.auditProgress.set('Starting background Playwright audit...');
    this.auditReport.set(null);
    this.http.post<ApiResponse<any>>(`${environment.apiUrl}/field-testing/app-audit`, {
      projectId: this.projectId,
      environmentId: this.environmentId,
      targetUrl: this.targetUrl,
      confirmAuthorized: this.confirmAuthorized,
      testClicks: this.auditClicks,
      testNavigation: this.auditNav,
      testResponsiveAndUi: this.auditUi,
      testDataSync: this.auditSync,
      maxPages: this.auditMaxPages,
      maxClicksPerPage: this.auditMaxClicks,
      preLogin: this.buildPreLogin()
    }).subscribe({
      next: res => {
        const job = res.data;
        if (job?.status === 'Completed' && job.report) {
          this.finishAudit(job.report);
          return;
        }
        this.auditProgress.set(job?.progressMessage || 'Auditing application flows...');
        const jobId = job?.jobId;
        if (!jobId) {
          this.auditing.set(false);
          this.notifs.pushToast('App Audit Failed', 'Missing audit job ID', 'error');
          return;
        }
        this.auditPollTimer = setInterval(() => {
          this.http.get<ApiResponse<any>>(`${environment.apiUrl}/field-testing/app-audit/${jobId}`).subscribe({
            next: pollRes => {
              const j = pollRes.data;
              if (j?.progressMessage) this.auditProgress.set(j.progressMessage);
              if (j?.status === 'Completed' && j.report) {
                clearInterval(this.auditPollTimer);
                this.auditPollTimer = null;
                this.finishAudit(j.report);
              } else if (j?.status === 'Failed') {
                clearInterval(this.auditPollTimer);
                this.auditPollTimer = null;
                this.auditing.set(false);
                this.notifs.pushToast('App Audit Failed', j.errorMessage || 'Audit failed', 'error');
              }
            },
            error: pollErr => {
              clearInterval(this.auditPollTimer);
              this.auditPollTimer = null;
              this.auditing.set(false);
              this.notifs.pushToast('App Audit Failed', pollErr?.error?.message || 'Polling failed', 'error');
            }
          });
        }, 2000);
      },
      error: err => {
        this.auditing.set(false);
        const apiMsg = err?.error?.message || err?.error?.Message;
        const msg = err?.status === 404
          ? 'Backend endpoint not deployed yet (HTTP 404). Trigger Manual Deploy on Render.'
          : (apiMsg || (err?.status ? `HTTP ${err.status} error` : 'Execution error'));
        this.notifs.pushToast('App Audit Failed', msg, 'error');
      }
    });
  }

  private finishAudit(report: any) {
    this.auditing.set(false);
    this.auditProgress.set('');
    this.auditReport.set(report);
    this.notifs.pushToast(
      'App Audit Complete',
      `${report.issues?.length || 0} issue(s) found across ${report.clicksTested} click checks`,
      report.issues?.length ? 'warning' : 'success'
    );
  }

  runUniversalTests() {
    this.running.set(true);
    this.http.post<ApiResponse<any>>(`${environment.apiUrl}/field-testing/run`, {
      projectId: this.projectId,
      environmentId: this.environmentId,
      targetUrl: this.targetUrl,
      mode: this.mode,
      selectedFieldSelectors: this.selectedSelectors().length > 0 ? this.selectedSelectors() : null,
      runCombinations: this.runCombinations,
      confirmAuthorized: this.confirmAuthorized,
      confirmStressTest: this.confirmStressTest,
      preLogin: this.buildPreLogin()
    }).subscribe({
      next: res => {
        this.running.set(false);
        this.activeRun.set(res.data);
        if (res.data.fields?.length > 0) this.expandedField.set(res.data.fields[0].fieldName);
        this.notifs.pushToast('Field Testing Complete', `${res.data.passedCount}/${res.data.totalCases} passed`, 'success');
        this.loadRuns();
      },
      error: err => {
        this.running.set(false);
        this.notifs.pushToast('Field Testing Failed', err?.error?.message || 'Execution error', 'error');
      }
    });
  }

  loadRuns() {
    this.loadingRuns.set(true);
    let params = new HttpParams();
    if (this.projectId) params = params.set('projectId', this.projectId);
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/test-runs`, { params }).subscribe({
      next: res => { this.loadingRuns.set(false); this.pastRuns.set(res.data || []); },
      error: () => this.loadingRuns.set(false)
    });
  }

  loadRunDetail(id: string) {
    this.http.get<ApiResponse<any>>(`${environment.apiUrl}/test-runs/${id}`).subscribe({
      next: res => {
        const d = res.data;
        const results: any[] = d.results || [];
        const grouped = new Map<string, any[]>();
        for (const r of results) {
          const key = r.fieldName || 'Saved Run Results';
          if (!grouped.has(key)) grouped.set(key, []);
          grouped.get(key)!.push(r);
        }

        const fields = Array.from(grouped.entries()).map(([fieldName, items]) => ({
          fieldName,
          detectedType: 'Saved Run',
          passedCount: items.filter(x => x.category === 1).length,
          failedCount: items.filter(x => x.category === 2).length,
          warningCount: items.filter(x => x.category === 4).length,
          minAcceptedLength: null,
          maxAcceptedLength: null,
          durationMs: items.reduce((sum, x) => sum + (x.executionTimeMs || 0), 0),
          cases: items.map((r: any) => ({
            testCaseName: r.testCaseName,
            inputValuePreview: r.inputValuePreview,
            frontendValid: true,
            httpStatusCode: r.httpStatusCode,
            persistenceStatus: 'Not Verified — No Direct DB Access',
            classification: r.categoryKey,
            category: r.category,
            actualResult: r.actualResult,
            suggestedDiagnosis: r.suggestedDiagnosis
          }))
        }));

        this.activeRun.set({
          id: d.id,
          targetUrl: d.targetUrl,
          discoveredCount: fields.length,
          passedCount: d.passedCount,
          failedCount: d.failedCount,
          validationIssueCount: d.validationIssueCount,
          warningCount: d.warningCount,
          fields
        });
        this.expandedField.set(fields.length > 0 ? fields[0].fieldName : null);
        this.notifs.pushToast('Run Loaded', `Loaded ${results.length} test case(s) for ${d.targetUrl}`, 'success');
        setTimeout(() => {
          document.getElementById('fieldReportAnchor')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
        }, 50);
      },
      error: err => {
        this.notifs.pushToast('Failed to Load Run', err?.error?.message || 'Could not load saved test run details', 'error');
      }
    });
  }

  typeIcon(t: string) {
    const map: Record<string, string> = { Email: '@', Password: '••', Number: '#', Dropdown: '▾', Text: 'Aa', Date: '◷', Checkbox: '☑' };
    return map[t] || '◈';
  }
  exportUrl(runId: string) { return `${environment.apiUrl}/test-runs/${runId}/export`; }
  catClass(c: number) { return c === 1 ? 'success' : c === 2 ? 'error' : c === 4 ? 'accent' : 'warning'; }
  requiredFields() { return this.discoveredFields().filter(f => f.isRequired); }
  optionalFields() { return this.discoveredFields().filter(f => !f.isRequired); }
  requiredFieldNames() { return this.requiredFields().map(f => f.label).join(', '); }
  optionalFieldNames() { return this.optionalFields().map(f => f.label).join(', '); }
  typeBreakdown() {
    const counts = new Map<string, number>();
    for (const f of this.discoveredFields()) counts.set(f.semanticType, (counts.get(f.semanticType) || 0) + 1);
    return Array.from(counts.entries()).map(([t, c]) => `${t} (${c})`).join(', ');
  }
}
