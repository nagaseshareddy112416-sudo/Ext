import { Component, Input, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ThemePreference, ThemeService } from '../../core/services/theme.service';

export interface TimelineEntry {
  title: string;
  meta?: string;
  badge?: string;
  tone?: 'accent' | 'teal' | 'success' | 'warning' | 'error' | 'neutral';
}

@Component({
  selector: 'app-timeline',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="ui-timeline">
      <div class="tl-row" *ngFor="let item of items">
        <span class="tl-dot" [ngClass]="item.tone || 'accent'"></span>
        <div class="tl-content">
          <div class="tl-top">
            <span class="tl-title">{{ item.title }}</span>
            <span *ngIf="item.badge" class="badge" [ngClass]="item.tone || 'neutral'">{{ item.badge }}</span>
          </div>
          <div *ngIf="item.meta" class="tl-meta mono">{{ item.meta }}</div>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .ui-timeline { display: flex; flex-direction: column; gap: 10px; }
    .tl-row { display: flex; align-items: flex-start; gap: 10px; padding: 8px 10px; border-radius: var(--radius-xs); background: var(--surface-secondary); }
    .tl-dot { width: 8px; height: 8px; border-radius: 50%; margin-top: 5px; flex-shrink: 0; background: var(--accent-primary); }
    .tl-dot.teal { background: var(--accent-secondary); }
    .tl-dot.success { background: var(--status-success); }
    .tl-dot.warning { background: var(--status-warning); }
    .tl-dot.error { background: var(--status-error); }
    .tl-content { flex: 1; min-width: 0; }
    .tl-top { display: flex; align-items: center; justify-content: space-between; gap: 8px; flex-wrap: wrap; }
    .tl-title { font-size: 12.5px; font-weight: 500; word-break: break-word; }
    .tl-meta { font-size: 11px; color: var(--text-muted); margin-top: 2px; }
  `]
})
export class TimelineComponent {
  @Input() items: TimelineEntry[] = [];
}

@Component({
  selector: 'app-chart-container',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="card ui-chart">
      <div class="chart-head">
        <div>
          <h3 class="section-heading">{{ title }}</h3>
          <p *ngIf="subtitle" class="chart-sub">{{ subtitle }}</p>
        </div>
        <ng-content select="[actions]"></ng-content>
      </div>
      <div class="chart-body">
        <ng-content></ng-content>
      </div>
    </div>
  `,
  styles: [`
    .ui-chart { display: flex; flex-direction: column; gap: 12px; }
    .chart-head { display: flex; align-items: flex-start; justify-content: space-between; gap: 12px; }
    .chart-sub { font-size: 11.5px; color: var(--text-muted); margin: 2px 0 0; }
    .chart-body { width: 100%; overflow: hidden; }
  `]
})
export class ChartContainerComponent {
  @Input() title = '';
  @Input() subtitle = '';
}

@Component({
  selector: 'app-theme-switcher',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="theme-seg" role="group" aria-label="Theme selector">
      <button type="button" *ngFor="let opt of options" class="seg-btn"
              [class.active]="theme.preference() === opt.value"
              (click)="setTheme(opt.value)" [title]="opt.label">
        {{ opt.label }}
      </button>
    </div>
  `,
  styles: [`
    .theme-seg {
      display: inline-flex; padding: 2px; border-radius: var(--radius-sm);
      background: var(--surface-secondary); border: 1px solid var(--border-default);
    }
    .seg-btn {
      border: none; background: transparent; color: var(--text-secondary); font: inherit;
      font-size: 11.5px; font-weight: 600; padding: 4px 9px; border-radius: 6px; cursor: pointer;
      transition: all var(--transition-fast);
      &.active { background: var(--accent-primary); color: #fff; }
      &:hover:not(.active) { color: var(--text-primary); }
    }
  `]
})
export class ThemeSwitcherComponent {
  theme = inject(ThemeService);
  readonly options: { value: ThemePreference; label: string }[] = [
    { value: 'dark', label: 'Dark' },
    { value: 'light', label: 'Light' },
    { value: 'system', label: 'System' }
  ];

  setTheme(pref: ThemePreference) {
    this.theme.setPreference(pref);
  }
}
