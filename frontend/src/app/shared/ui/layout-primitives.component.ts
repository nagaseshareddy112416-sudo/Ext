import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';

export interface BreadcrumbItem {
  label: string;
  route?: string | any[];
}

@Component({
  selector: 'app-breadcrumbs',
  standalone: true,
  imports: [CommonModule, RouterModule],
  template: `
    <nav class="ui-breadcrumbs" aria-label="Breadcrumb">
      <ng-container *ngFor="let item of items; let last = last">
        <a *ngIf="item.route && !last" [routerLink]="item.route" class="crumb-link">{{ item.label }}</a>
        <span *ngIf="!item.route || last" class="crumb-current" [class.last]="last">{{ item.label }}</span>
        <span *ngIf="!last" class="crumb-sep">/</span>
      </ng-container>
    </nav>
  `,
  styles: [`
    .ui-breadcrumbs { display: flex; align-items: center; gap: 6px; font-size: 12px; color: var(--text-muted); }
    .crumb-link { color: var(--text-secondary); &:hover { color: var(--text-primary); } }
    .crumb-current.last { color: var(--text-primary); font-weight: 600; }
    .crumb-sep { color: var(--text-muted); }
  `]
})
export class BreadcrumbsComponent {
  @Input() items: BreadcrumbItem[] = [];
}

@Component({
  selector: 'app-page-header',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="ui-page-header">
      <div>
        <div *ngIf="eyebrow" class="eyebrow" style="margin-bottom:4px;">{{ eyebrow }}</div>
        <h1 class="page-title">{{ title }}</h1>
        <p *ngIf="subtitle" class="subtitle">{{ subtitle }}</p>
      </div>
      <div class="header-actions">
        <ng-content></ng-content>
      </div>
    </div>
  `,
  styles: [`
    .ui-page-header {
      display: flex; align-items: flex-end; justify-content: space-between;
      gap: 16px; flex-wrap: wrap; margin-bottom: 20px;
    }
    .subtitle { color: var(--text-secondary); font-size: 13px; margin: 3px 0 0; }
    .header-actions { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
  `]
})
export class PageHeaderComponent {
  @Input() eyebrow = '';
  @Input() title = '';
  @Input() subtitle = '';
}

@Component({
  selector: 'app-stat-card',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="ui-stat-card card" [class.clickable]="clickable">
      <div class="stat-top">
        <span class="stat-label">{{ label }}</span>
        <span *ngIf="badge" class="badge" [ngClass]="tone">{{ badge }}</span>
      </div>
      <div class="stat-value mono" [ngClass]="'tone-' + tone">{{ value }}</div>
      <div *ngIf="hint" class="stat-hint">{{ hint }}</div>
    </div>
  `,
  styles: [`
    .ui-stat-card { padding: 14px 16px; display: flex; flex-direction: column; gap: 6px; }
    .ui-stat-card.clickable:hover { border-color: var(--accent-primary); cursor: pointer; }
    .stat-top { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
    .stat-label { font-size: 11.5px; font-weight: 500; color: var(--text-secondary); }
    .stat-value { font-size: 24px; font-weight: 700; letter-spacing: -0.02em; line-height: 1.15; color: var(--text-primary); }
    .stat-value.tone-accent { color: var(--accent-primary); }
    .stat-value.tone-teal { color: var(--accent-secondary); }
    .stat-value.tone-success { color: var(--status-success); }
    .stat-value.tone-warning { color: var(--status-warning); }
    .stat-value.tone-error { color: var(--status-error); }
    .stat-value.tone-info { color: var(--status-info); }
    .stat-hint { font-size: 11px; color: var(--text-muted); }
  `]
})
export class StatCardComponent {
  @Input() label = '';
  @Input() value: string | number = 0;
  @Input() hint = '';
  @Input() badge = '';
  @Input() tone: 'neutral' | 'accent' | 'teal' | 'success' | 'warning' | 'error' | 'info' = 'neutral';
  @Input() clickable = false;
}
