import { Routes } from '@angular/router';
import { authGuard } from './core/guards/auth.guard';
import { AppShellComponent } from './layout/app-shell.component';

export const routes: Routes = [
  { path: 'login', loadComponent: () => import('./features/auth/login.component').then(m => m.LoginComponent) },
  { path: 'register', loadComponent: () => import('./features/auth/register.component').then(m => m.RegisterComponent) },
  {
    path: '',
    component: AppShellComponent,
    canActivate: [authGuard],
    children: [
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' },
      { path: 'dashboard', loadComponent: () => import('./features/dashboard/dashboard.component').then(m => m.DashboardComponent) },
      { path: 'bugs', loadComponent: () => import('./features/bugs/bugs.component').then(m => m.BugsListComponent) },
      { path: 'bugs/:id', loadComponent: () => import('./features/bugs/bugs.component').then(m => m.BugDetailComponent) },
      { path: 'sessions', loadComponent: () => import('./features/sessions/sessions.component').then(m => m.SessionsListComponent) },
      { path: 'sessions/:id', loadComponent: () => import('./features/sessions/sessions.component').then(m => m.SessionDetailComponent) },
      { path: 'testing', loadComponent: () => import('./features/testing/testing.component').then(m => m.BreakerTestingComponent) },
      { path: 'qa-verification', loadComponent: () => import('./features/qa-verification/qa-dashboard.component').then(m => m.QaDashboardComponent) },
      { path: 'analytics', loadComponent: () => import('./features/analytics/analytics.component').then(m => m.AnalyticsComponent) },
      { path: 'projects', loadComponent: () => import('./features/workspace/workspace.component').then(m => m.ProjectsComponent) },
      { path: 'teams', loadComponent: () => import('./features/workspace/workspace.component').then(m => m.TeamsComponent) },
      { path: 'notifications', loadComponent: () => import('./features/workspace/workspace.component').then(m => m.NotificationsPageComponent) },
      { path: 'settings', loadComponent: () => import('./features/workspace/workspace.component').then(m => m.SettingsComponent) },
      { path: 'super-admin', loadComponent: () => import('./features/super-admin/super-admin.component').then(m => m.SuperAdminComponent) }
    ]
  },
  { path: '**', redirectTo: 'dashboard' }
];
