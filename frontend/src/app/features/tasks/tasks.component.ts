import { Component, OnInit, effect, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { environment } from '../../../environments/environment';
import { ApiResponse, AuthService } from '../../core/services/auth.service';
import { WorkspaceContextService } from '../../core/services/workspace-context.service';
import { NotificationService } from '../../core/services/notification.service';
import { DataTableComponent, EmptyStateComponent, LoadingSkeletonComponent, PageHeaderComponent } from '../../shared/ui';

@Component({
  selector: 'app-tasks',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, PageHeaderComponent, DataTableComponent, LoadingSkeletonComponent, EmptyStateComponent],
  template: `
    <app-page-header
      [eyebrow]="auth.isTeamLead() || auth.isAdmin() ? 'Task Management' : 'My Assignments'"
      [title]="auth.isTeamLead() || auth.isAdmin() ? 'Testing Tasks' : 'My Tasks'"
      [subtitle]="auth.isTeamLead() || auth.isAdmin() ? 'Assign and monitor project testing tasks' : 'View assigned testing tasks and update progress'">
      <button *ngIf="auth.hasPermission('task.assign')" type="button" class="btn btn-primary btn-sm" (click)="showForm.set(!showForm())">
        {{ showForm() ? 'Close' : '+ Assign Task' }}
      </button>
    </app-page-header>

    <div class="card form-card" *ngIf="showForm() && auth.hasPermission('task.assign')">
      <h3 class="section-heading">Assign Testing Task</h3>
      <div class="grid-3">
        <div>
          <label class="lbl">Project</label>
          <select class="select" [(ngModel)]="newTask.projectId">
            <option *ngFor="let p of ctx.projects()" [value]="p.id">{{ p.name }}</option>
          </select>
        </div>
        <div>
          <label class="lbl">Assign To</label>
          <select class="select" [(ngModel)]="newTask.assignedToUserId">
            <option *ngFor="let m of members()" [value]="m.userId">{{ m.fullName }} ({{ m.email }})</option>
          </select>
        </div>
        <div>
          <label class="lbl">Priority</label>
          <select class="select" [(ngModel)]="newTask.priority">
            <option [ngValue]="1">Urgent</option>
            <option [ngValue]="2">High</option>
            <option [ngValue]="3">Normal</option>
            <option [ngValue]="4">Low</option>
          </select>
        </div>
      </div>
      <label class="lbl">Attach Recorded Session (optional)</label>
      <select class="select" [(ngModel)]="newTask.sessionId">
        <option [ngValue]="null">No recording attached</option>
        <option *ngFor="let s of sessions()" [value]="s.id">{{ s.title || s.applicationUrl }} ({{ s.stepCount }} steps)</option>
      </select>
      <label class="lbl">Task Title</label>
      <input class="input" [(ngModel)]="newTask.title" placeholder="Verify checkout form boundary validation">
      <label class="lbl">Description</label>
      <textarea class="input" rows="2" [(ngModel)]="newTask.description" placeholder="Steps or focus areas..."></textarea>
      <button type="button" class="btn btn-primary btn-sm" style="margin-top:12px;" (click)="createTask()">Create Task</button>
    </div>

    <div class="card">
      <app-loading-skeleton *ngIf="loading()" [rows]="4" [height]="40"></app-loading-skeleton>

      <app-data-table *ngIf="!loading() && tasks().length > 0">
        <thead>
          <tr>
            <th>Task</th>
            <th>Project</th>
            <th>Assignee</th>
            <th>Recording</th>
            <th>Status</th>
            <th>Update</th>
          </tr>
        </thead>
        <tbody>
          <tr *ngFor="let t of tasks()">
            <td>
              <strong>{{ t.title }}</strong>
              <div class="muted" *ngIf="t.description">{{ t.description }}</div>
            </td>
            <td>{{ t.projectName }}</td>
            <td>{{ t.assignedToName }}</td>
            <td>
              <a *ngIf="t.sessionId" [routerLink]="['/sessions', t.sessionId]" class="btn btn-secondary btn-sm">▶ Play Recording</a>
              <span *ngIf="!t.sessionId" class="muted">—</span>
            </td>
            <td><span class="badge accent">{{ statusLabel(t.status) }}</span></td>
            <td>
              <select class="select" style="max-width:150px;" [ngModel]="t.status" (ngModelChange)="updateStatus(t, $event)">
                <option [ngValue]="1">Pending</option>
                <option [ngValue]="2">In Progress</option>
                <option [ngValue]="3">Under Review</option>
                <option [ngValue]="4">Completed</option>
              </select>
            </td>
          </tr>
        </tbody>
      </app-data-table>

      <app-empty-state *ngIf="!loading() && tasks().length === 0 && assignedBugs().length === 0"
        title="No testing tasks yet"
        description="Assigned testing tasks and assigned bugs for the selected project will appear here.">
      </app-empty-state>
    </div>

    <div class="card" *ngIf="!loading() && assignedBugs().length > 0" style="margin-top:16px;">
      <h3 class="section-heading">Assigned Bugs ({{ assignedBugs().length }})</h3>
      <app-data-table>
        <thead>
          <tr>
            <th>Key</th>
            <th>Bug Title</th>
            <th>Project</th>
            <th>Reported By</th>
            <th>Recording</th>
            <th>Details</th>
          </tr>
        </thead>
        <tbody>
          <tr *ngFor="let b of assignedBugs()">
            <td><strong>{{ b.bugKey }}</strong></td>
            <td>{{ b.title }}</td>
            <td>{{ b.projectName }}</td>
            <td>{{ b.reporterName || '—' }}</td>
            <td>
              <a *ngIf="b.sessionId" [routerLink]="['/sessions', b.sessionId]" class="btn btn-secondary btn-sm">▶ Play Recording</a>
              <span *ngIf="!b.sessionId" class="muted">—</span>
            </td>
            <td>
              <a [routerLink]="['/bugs', b.id]" class="btn btn-primary btn-sm">Open Issue</a>
            </td>
          </tr>
        </tbody>
      </app-data-table>
    </div>
  `,
  styles: [`
    .form-card { margin-bottom: 16px; }
    .grid-3 { display: grid; grid-template-columns: repeat(auto-fit, minmax(180px, 1fr)); gap: 12px; }
    .lbl { display: block; font-size: 11.5px; color: var(--text-secondary); margin: 10px 0 4px; }
    .muted { font-size: 11.5px; color: var(--text-muted); }
  `]
})
export class TasksComponent implements OnInit {
  private http = inject(HttpClient);
  auth = inject(AuthService);
  ctx = inject(WorkspaceContextService);
  private notifs = inject(NotificationService);

  tasks = signal<any[]>([]);
  assignedBugs = signal<any[]>([]);
  members = signal<any[]>([]);
  sessions = signal<any[]>([]);
  loading = signal(false);
  showForm = signal(false);
  newTask: { projectId: string; assignedToUserId: string; title: string; description: string; priority: number; sessionId: string | null } = {
    projectId: '', assignedToUserId: '', title: '', description: '', priority: 3, sessionId: null
  };

  constructor() {
    effect(() => {
      const pid = this.ctx.selectedProjectId();
      if (pid) this.newTask.projectId = pid;
      this.load();
    });
  }

  ngOnInit() {
    const orgId = this.auth.activeOrgId();
    if (orgId && this.auth.hasPermission('user.view')) {
      this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/organizations/${orgId}/members`).subscribe({
        next: r => {
          this.members.set(r.data || []);
          if (r.data?.length) this.newTask.assignedToUserId = r.data[0].userId;
        }
      });
    }
    this.load();
  }

  load() {
    this.loading.set(true);
    let params = new HttpParams();
    if (this.ctx.selectedProjectId()) params = params.set('projectId', this.ctx.selectedProjectId());
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/tasks`, { params }).subscribe({
      next: r => { this.loading.set(false); this.tasks.set(r.data || []); },
      error: () => this.loading.set(false)
    });
    const bugParams = params.set('assignedToMe', 'true');
    this.http.get<ApiResponse<{ items: any[] }>>(`${environment.apiUrl}/bugs`, { params: bugParams }).subscribe({
      next: r => this.assignedBugs.set(r.data?.items || [])
    });
    if (this.auth.hasPermission('task.assign')) {
      this.http.get<ApiResponse<any>>(`${environment.apiUrl}/sessions`, { params }).subscribe({
        next: r => this.sessions.set(r.data?.items || [])
      });
    }
  }

  createTask() {
    if (!this.newTask.projectId || !this.newTask.assignedToUserId || !this.newTask.title) return;
    this.http.post(`${environment.apiUrl}/tasks`, this.newTask).subscribe(() => {
      this.notifs.pushToast('Task Assigned', this.newTask.title, 'success');
      this.newTask.title = '';
      this.newTask.description = '';
      this.showForm.set(false);
      this.load();
    });
  }

  updateStatus(t: any, status: number) {
    this.http.patch(`${environment.apiUrl}/tasks/${t.id}/status`, { status }).subscribe(() => {
      this.notifs.pushToast('Status Updated', `${t.title} → ${this.statusLabel(status)}`, 'success');
      this.load();
    });
  }

  statusLabel(s: number) {
    return ['', 'Pending', 'In Progress', 'Under Review', 'Completed'][s] || 'Pending';
  }
}
