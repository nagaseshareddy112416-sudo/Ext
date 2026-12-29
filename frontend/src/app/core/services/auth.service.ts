import { Injectable, signal, computed, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { tap } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface ApiResponse<T> {
  success: boolean;
  data: T;
  message?: string;
  errors?: string[];
}

export interface OrganizationSummary {
  id: string;
  name: string;
  slug: string;
  role: number;
  planTier: string;
  status?: number;
  rejectionReason?: string | null;
}

export interface UserProfile {
  id: string;
  email: string;
  fullName: string;
  jobTitle?: string;
  avatarUrl?: string;
  emailVerified: boolean;
  theme: string;
  defaultOrganizationId?: string;
  defaultProjectId?: string;
  isSuperAdmin?: boolean;
}

export interface AuthResponse {
  accessToken: string;
  refreshToken: string;
  expiresAt: string;
  user: UserProfile;
  organizations: OrganizationSummary[];
  permissions?: string[];
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private http = inject(HttpClient);
  private router = inject(Router);

  readonly user = signal<UserProfile | null>(this.loadStoredUser());
  readonly organizations = signal<OrganizationSummary[]>(this.loadStoredOrgs());
  readonly permissions = signal<string[]>(this.loadStoredPerms());
  private readonly storedOrgId = signal<string | null>(localStorage.getItem('reproduce_org_id'));
  readonly isAuthenticated = computed(() => !!this.user() && !!this.getAccessToken());
  readonly activeOrg = computed(() => {
    const id = this.storedOrgId();
    const orgs = this.organizations();
    return orgs.find(o => o.id === id) ?? orgs[0] ?? null;
  });
  readonly activeOrgId = computed(() => this.activeOrg()?.id ?? null);
  readonly userRole = computed(() => this.activeOrg()?.role ?? 6);
  readonly isSuperAdmin = computed(() => !!this.user()?.isSuperAdmin);
  readonly isOrgAdmin = computed(() => !this.isSuperAdmin() && this.userRole() <= 2);
  readonly isAdmin = computed(() => this.isSuperAdmin() || this.userRole() <= 2);
  readonly isTeamLead = computed(() => this.userRole() === 3);
  readonly isQa = computed(() => this.userRole() === 3 || this.userRole() === 4);
  readonly isDeveloper = computed(() => this.userRole() === 5);
  readonly orgStatus = computed(() => this.activeOrg()?.status ?? 2);
  readonly isOrgActive = computed(() => this.isSuperAdmin() || this.orgStatus() === 2);
  readonly roleLabel = computed(() => this.isSuperAdmin()
    ? 'Super Admin'
    : (['', 'Org Owner', 'Org Admin', 'Team Lead', 'Tester', 'Developer', 'Viewer'][this.userRole()] || 'Member'));

  hasPermission(perm: string): boolean {
    if (this.isSuperAdmin()) return true;
    const perms = this.permissions();
    if (perms.length > 0) return perms.includes(perm);

    // Fallback when token/session was issued before permissions array was added
    if (this.userRole() <= 2) return !perm.startsWith('organization.approve') && !perm.startsWith('organization.reject') && !perm.startsWith('organization.suspend') && !perm.startsWith('organization.manage') && !perm.startsWith('analytics.platform') && !perm.startsWith('settings.platform');
    if (this.userRole() === 3) return ['project.view', 'user.view', 'testing.execute', 'testing.view', 'testing.manage', 'bug.create', 'bug.view', 'bug.update', 'bug.review', 'bug.assign', 'bug.resolve', 'recording.create', 'recording.view', 'analytics.project', 'analytics.personal', 'settings.profile', 'task.view', 'task.assign', 'task.update'].includes(perm);
    return ['project.view', 'testing.execute', 'testing.view', 'bug.create', 'bug.view', 'bug.update', 'recording.create', 'recording.view', 'analytics.personal', 'settings.profile', 'task.view', 'task.update'].includes(perm);
  }

  getAccessToken(): string | null {
    return localStorage.getItem('reproduce_access_token');
  }

  getRefreshToken(): string | null {
    return localStorage.getItem('reproduce_refresh_token');
  }

  setActiveOrganization(orgId: string) {
    this.storedOrgId.set(orgId);
    localStorage.setItem('reproduce_org_id', orgId);
  }

  login(email: string, password: string) {
    return this.http.post<ApiResponse<AuthResponse>>(`${environment.apiUrl}/auth/login`, { email, password }).pipe(
      tap(res => this.persistAuth(res.data))
    );
  }

  register(email: string, password: string, fullName: string, organizationName?: string, dateOfBirth?: string, location?: string) {
    return this.http.post<ApiResponse<AuthResponse>>(`${environment.apiUrl}/auth/register`, {
      email, password, fullName, organizationName, dateOfBirth: dateOfBirth || null, location: location || null
    }).pipe(tap(res => this.persistAuth(res.data)));
  }

  refreshMe() {
    return this.http.get<ApiResponse<{ user: UserProfile; organizations: OrganizationSummary[]; permissions?: string[] }>>(`${environment.apiUrl}/auth/me`).pipe(
      tap(res => {
        this.user.set(res.data.user);
        this.organizations.set(res.data.organizations);
        if (res.data.permissions) {
          this.permissions.set(res.data.permissions);
          localStorage.setItem('reproduce_permissions', JSON.stringify(res.data.permissions));
        }
        localStorage.setItem('reproduce_user', JSON.stringify(res.data.user));
        localStorage.setItem('reproduce_orgs', JSON.stringify(res.data.organizations));
        if (!this.activeOrgId() && res.data.organizations.length > 0) {
          this.setActiveOrganization(res.data.organizations[0].id);
        }
      })
    );
  }

  logout() {
    const rt = this.getRefreshToken();
    if (this.getAccessToken()) {
      this.http.post(`${environment.apiUrl}/auth/logout`, { refreshToken: rt }).subscribe({ error: () => {} });
    }
    localStorage.removeItem('reproduce_access_token');
    localStorage.removeItem('reproduce_refresh_token');
    localStorage.removeItem('reproduce_user');
    localStorage.removeItem('reproduce_orgs');
    localStorage.removeItem('reproduce_org_id');
    localStorage.removeItem('reproduce_permissions');
    this.user.set(null);
    this.organizations.set([]);
    this.permissions.set([]);
    this.storedOrgId.set(null);
    this.router.navigate(['/login']);
  }

  private persistAuth(data: AuthResponse) {
    localStorage.setItem('reproduce_access_token', data.accessToken);
    localStorage.setItem('reproduce_refresh_token', data.refreshToken);
    localStorage.setItem('reproduce_user', JSON.stringify(data.user));
    localStorage.setItem('reproduce_orgs', JSON.stringify(data.organizations));
    localStorage.setItem('reproduce_permissions', JSON.stringify(data.permissions || []));
    this.user.set(data.user);
    this.organizations.set(data.organizations);
    this.permissions.set(data.permissions || []);
    const defaultOrg = data.user.defaultOrganizationId ?? data.organizations[0]?.id ?? null;
    if (defaultOrg) this.setActiveOrganization(defaultOrg);
  }

  private loadStoredPerms(): string[] {
    try {
      const raw = localStorage.getItem('reproduce_permissions');
      return raw ? JSON.parse(raw) : [];
    } catch { return []; }
  }

  private loadStoredUser(): UserProfile | null {
    try {
      const raw = localStorage.getItem('reproduce_user');
      return raw ? JSON.parse(raw) : null;
    } catch { return null; }
  }

  private loadStoredOrgs(): OrganizationSummary[] {
    try {
      const raw = localStorage.getItem('reproduce_orgs');
      return raw ? JSON.parse(raw) : [];
    } catch { return []; }
  }
}
