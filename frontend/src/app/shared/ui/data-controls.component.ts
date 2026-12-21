import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';

@Component({
  selector: 'app-search-input',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="ui-search">
      <svg viewBox="0 0 24 24" class="ic"><circle cx="11" cy="11" r="8"/><path d="M21 21l-4.35-4.35"/></svg>
      <input class="input search-field" type="search" [placeholder]="placeholder"
             [ngModel]="value" (ngModelChange)="onValue($event)" (keyup.enter)="submitted.emit(value)" />
      <span *ngIf="shortcut" class="kbd shortcut-hint">{{ shortcut }}</span>
    </div>
  `,
  styles: [`
    .ui-search { position: relative; display: flex; align-items: center; width: 100%; }
    .ic { position: absolute; left: 10px; width: 14px; height: 14px; fill: none; stroke: var(--text-muted); stroke-width: 2; pointer-events: none; }
    .search-field { padding-left: 32px; padding-right: 48px; }
    .shortcut-hint { position: absolute; right: 8px; pointer-events: none; }
  `]
})
export class SearchInputComponent {
  @Input() value = '';
  @Input() placeholder = 'Search...';
  @Input() shortcut = '';
  @Output() valueChange = new EventEmitter<string>();
  @Output() submitted = new EventEmitter<string>();

  onValue(v: string) {
    this.value = v;
    this.valueChange.emit(v);
  }
}

@Component({
  selector: 'app-filter-bar',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="ui-filter-bar">
      <ng-content></ng-content>
    </div>
  `,
  styles: [`
    .ui-filter-bar {
      display: flex; align-items: center; gap: 10px; flex-wrap: wrap;
      padding: 10px 14px; background: var(--surface-primary);
      border: 1px solid var(--border-default); border-radius: var(--radius-md);
      margin-bottom: 16px;
    }
  `]
})
export class FilterBarComponent {}

@Component({
  selector: 'app-data-table',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="table-wrap">
      <table class="data-table">
        <ng-content></ng-content>
      </table>
    </div>
  `
})
export class DataTableComponent {}

@Component({
  selector: 'app-loading-skeleton',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="skel-list">
      <div *ngFor="let r of rowArray" class="skeleton" [style.height.px]="height"></div>
    </div>
  `,
  styles: [`.skel-list { display: flex; flex-direction: column; gap: 8px; }`]
})
export class LoadingSkeletonComponent {
  @Input() rows = 4;
  @Input() height = 36;
  get rowArray() { return Array.from({ length: this.rows }); }
}

@Component({
  selector: 'app-empty-state',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="ui-empty">
      <div class="empty-ic">◇</div>
      <div class="empty-title">{{ title }}</div>
      <p *ngIf="description" class="empty-desc">{{ description }}</p>
      <div class="empty-actions"><ng-content></ng-content></div>
    </div>
  `,
  styles: [`
    .ui-empty { text-align: center; padding: 32px 18px; border: 1px dashed var(--border-default); border-radius: var(--radius-md); color: var(--text-secondary); }
    .empty-ic { font-size: 20px; color: var(--accent-primary); margin-bottom: 6px; }
    .empty-title { font-weight: 600; font-size: 13.5px; color: var(--text-primary); }
    .empty-desc { font-size: 12.5px; color: var(--text-muted); margin: 4px auto 0; max-width: 380px; }
    .empty-actions { margin-top: 12px; display: flex; justify-content: center; gap: 8px; }
  `]
})
export class EmptyStateComponent {
  @Input() title = 'No data available';
  @Input() description = '';
}

@Component({
  selector: 'app-error-state',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="ui-error">
      <div>
        <div class="err-title">{{ title }}</div>
        <div *ngIf="message" class="err-msg">{{ message }}</div>
      </div>
      <button *ngIf="retryable" class="btn btn-secondary btn-sm" (click)="retry.emit()">Retry</button>
    </div>
  `,
  styles: [`
    .ui-error {
      display: flex; align-items: center; justify-content: space-between; gap: 12px;
      padding: 12px 14px; border-radius: var(--radius-sm);
      background: var(--status-error-soft); border: 1px solid rgba(239, 112, 124, 0.3);
    }
    .err-title { font-weight: 600; font-size: 13px; color: var(--status-error); }
    .err-msg { font-size: 12px; color: var(--text-secondary); margin-top: 2px; }
  `]
})
export class ErrorStateComponent {
  @Input() title = 'Something went wrong';
  @Input() message = '';
  @Input() retryable = true;
  @Output() retry = new EventEmitter<void>();
}
