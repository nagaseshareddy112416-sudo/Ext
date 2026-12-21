import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { ApiResponse, AuthService } from './auth.service';

@Injectable({ providedIn: 'root' })
export class WorkspaceContextService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);

  readonly projects = signal<any[]>([]);
  readonly selectedProjectId = signal<string>('');
  readonly loadingProjects = signal(false);

  readonly selectedProject = computed(() =>
    this.projects().find(p => p.id === this.selectedProjectId()) ?? null
  );

  private storageKey(): string {
    const orgId = this.auth.activeOrgId() || 'default';
    return `reproduce_project_id_${orgId}`;
  }

  loadProjects() {
    if (!this.auth.isAuthenticated() || !this.auth.isOrgActive()) {
      this.projects.set([]);
      this.selectedProjectId.set('');
      return;
    }

    this.loadingProjects.set(true);
    this.http.get<ApiResponse<any[]>>(`${environment.apiUrl}/projects`).subscribe({
      next: res => {
        this.loadingProjects.set(false);
        const list = res.data || [];
        this.projects.set(list);

        const saved = localStorage.getItem(this.storageKey()) || localStorage.getItem('reproduce_project_id') || '';
        if (saved && list.some(p => p.id === saved)) {
          this.selectedProjectId.set(saved);
        } else if (list.length > 0) {
          this.selectProject(list[0].id);
        } else {
          this.selectedProjectId.set('');
        }
      },
      error: () => {
        this.loadingProjects.set(false);
      }
    });
  }

  selectProject(projectId: string) {
    this.selectedProjectId.set(projectId);
    if (projectId) {
      localStorage.setItem(this.storageKey(), projectId);
      localStorage.setItem('reproduce_project_id', projectId);
    } else {
      localStorage.removeItem(this.storageKey());
    }
  }
}
