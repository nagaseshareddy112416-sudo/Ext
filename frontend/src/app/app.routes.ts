import { Routes } from '@angular/router';
import { authGuard } from './core/guards/auth.guard';
import { permissionGuard, superAdminGuard } from './core/guards/role.guard';
import { AppShellComponent } from './layout/app-shell.component';

export const routes: Routes = [
  { path: 'login', loadComponent: () => import('./features/auth/login.component').then(m => m.LoginComponent) },
  { path: 'register', loadComponent: () => import('./features/auth/register.component').then(m => m.RegisterComponent) },
  { path: 'privacy', loadComponent: () => import('./features/auth/privacy.component').then(m => m.PrivacyComponent) },
  {
    path: '',
    component: AppShellComponent,
    canActivate: [authGuard],
    children: [
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' },
      { path: 'dashboard', loadComponent: () => import('./features/dashboard/dashboard.component').then(m => m.DashboardComponent) },
      { path: 'bugs', loadComponent: () => import('./features/bugs/bugs.component').then(m => m.BugsListComponent), canActivate: [permissionGuard('bug.view')] },
      { path: 'bugs/:id', loadComponent: () => import('./features/bugs/bugs.component').then(m => m.BugDetailComponent), canActivate: [permissionGuard('bug.view')] },
      { path: 'sessions', loadComponent: () => import('./features/sessions/sessions.component').then(m => m.SessionsListComponent), canActivate: [permissionGuard('recording.view')] },
      { path: 'sessions/:id', loadComponent: () => import('./features/sessions/sessions.component').then(m => m.SessionDetailComponent), canActivate: [permissionGuard('recording.view')] },
      { path: 'testing', loadComponent: () => import('./features/testing/testing.component').then(m => m.BreakerTestingComponent), canActivate: [permissionGuard('testing.view')] },
      { path: 'tasks', loadComponent: () => import('./features/tasks/tasks.component').then(m => m.TasksComponent), canActivate: [permissionGuard('task.view')] },
      { path: 'qa-verification', loadComponent: () => import('./features/qa-verification/qa-dashboard.component').then(m => m.QaDashboardComponent), canActivate: [permissionGuard('testing.manage')] },
      { path: 'analytics', loadComponent: () => import('./features/analytics/analytics.component').then(m => m.AnalyticsComponent), canActivate: [permissionGuard('analytics.project')] },
      { path: 'projects', loadComponent: () => import('./features/workspace/workspace.component').then(m => m.ProjectsComponent), canActivate: [permissionGuard('project.view')] },
      { path: 'projects/:id', loadComponent: () => import('./features/workspace/project-detail.component').then(m => m.ProjectDetailComponent), canActivate: [permissionGuard('project.view')] },
      { path: 'teams', loadComponent: () => import('./features/workspace/workspace.component').then(m => m.TeamsComponent), canActivate: [permissionGuard('user.view')] },
      { path: 'notifications', loadComponent: () => import('./features/workspace/workspace.component').then(m => m.NotificationsPageComponent) },
      { path: 'settings', loadComponent: () => import('./features/workspace/workspace.component').then(m => m.SettingsComponent) },
      { path: 'super-admin', loadComponent: () => import('./features/super-admin/super-admin.component').then(m => m.SuperAdminComponent), canActivate: [superAdminGuard] },
      { path: 'forbidden', loadComponent: () => import('./features/auth/forbidden.component').then(m => m.ForbiddenComponent) }
    ]
  },
  { path: '**', redirectTo: 'dashboard' }
];
