import { Component, ElementRef, EventEmitter, HostListener, Input, Output, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { NotificationService } from '../../core/services/notification.service';

@Component({
  selector: 'app-dropdown-menu',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="ui-dropdown">
      <button type="button" class="btn btn-secondary btn-sm" (click)="open = !open">
        <ng-content select="[trigger]"></ng-content>
      </button>
      <div class="menu card" *ngIf="open" [class.align-right]="align === 'right'" (click)="open = false">
        <ng-content></ng-content>
      </div>
    </div>
  `,
  styles: [`
    .ui-dropdown { position: relative; display: inline-block; }
    .menu {
      position: absolute; top: calc(100% + 6px); left: 0; min-width: 190px; padding: 6px;
      z-index: 60; box-shadow: var(--shadow-md); display: flex; flex-direction: column; gap: 2px;
      animation: popIn 140ms ease;
    }
    .menu.align-right { left: auto; right: 0; }
    @keyframes popIn { from { opacity: 0; transform: translateY(-4px); } to { opacity: 1; transform: translateY(0); } }
  `]
})
export class DropdownMenuComponent {
  private el = inject(ElementRef);
  @Input() align: 'left' | 'right' = 'right';
  open = false;

  @HostListener('document:click', ['$event'])
  onDocClick(ev: Event) {
    if (this.open && !this.el.nativeElement.contains(ev.target)) {
      this.open = false;
    }
  }
}

@Component({
  selector: 'app-modal-dialog',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="ui-backdrop" *ngIf="open" (click)="closed.emit()">
      <div class="ui-modal card" (click)="$event.stopPropagation()">
        <div class="modal-head">
          <h3 class="section-heading">{{ title }}</h3>
          <button type="button" class="btn btn-ghost btn-sm" (click)="closed.emit()">×</button>
        </div>
        <div class="modal-body"><ng-content></ng-content></div>
      </div>
    </div>
  `,
  styles: [`
    .ui-backdrop { position: fixed; inset: 0; background: rgba(6, 7, 11, 0.72); backdrop-filter: blur(4px); z-index: 80; display: grid; place-items: center; padding: 16px; }
    .ui-modal { width: 100%; max-width: 520px; box-shadow: var(--shadow-md); animation: modalIn 160ms ease; }
    .modal-head { display: flex; align-items: center; justify-content: space-between; margin-bottom: 12px; }
    @keyframes modalIn { from { opacity: 0; transform: scale(0.97); } to { opacity: 1; transform: scale(1); } }
  `]
})
export class ModalDialogComponent {
  @Input() open = false;
  @Input() title = '';
  @Output() closed = new EventEmitter<void>();
}

@Component({
  selector: 'app-side-drawer',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="ui-backdrop" *ngIf="open" (click)="closed.emit()">
      <aside class="ui-drawer card" (click)="$event.stopPropagation()">
        <div class="drawer-head">
          <h3 class="section-heading">{{ title }}</h3>
          <button type="button" class="btn btn-ghost btn-sm" (click)="closed.emit()">×</button>
        </div>
        <div class="drawer-body"><ng-content></ng-content></div>
      </aside>
    </div>
  `,
  styles: [`
    .ui-backdrop { position: fixed; inset: 0; background: rgba(6, 7, 11, 0.65); z-index: 80; display: flex; justify-content: flex-end; }
    .ui-drawer { width: min(440px, 100vw); height: 100%; border-radius: 0; border-right: none; overflow-y: auto; display: flex; flex-direction: column; }
    .drawer-head { display: flex; align-items: center; justify-content: space-between; padding-bottom: 12px; border-bottom: 1px solid var(--border-default); margin-bottom: 14px; }
  `]
})
export class SideDrawerComponent {
  @Input() open = false;
  @Input() title = '';
  @Output() closed = new EventEmitter<void>();
}

@Component({
  selector: 'app-confirmation-dialog',
  standalone: true,
  imports: [CommonModule, ModalDialogComponent],
  template: `
    <app-modal-dialog [open]="open" [title]="title" (closed)="cancelled.emit()">
      <p class="body-text" style="color:var(--text-secondary); margin:0 0 16px;">{{ message }}</p>
      <div style="display:flex; justify-content:flex-end; gap:8px;">
        <button type="button" class="btn btn-secondary" (click)="cancelled.emit()">Cancel</button>
        <button type="button" class="btn" [ngClass]="danger ? 'btn-danger' : 'btn-primary'" (click)="confirmed.emit()">
          {{ confirmText }}
        </button>
      </div>
    </app-modal-dialog>
  `
})
export class ConfirmationDialogComponent {
  @Input() open = false;
  @Input() title = 'Confirm Action';
  @Input() message = 'Are you sure you want to proceed?';
  @Input() confirmText = 'Confirm';
  @Input() danger = false;
  @Output() confirmed = new EventEmitter<void>();
  @Output() cancelled = new EventEmitter<void>();
}

@Component({
  selector: 'app-toast-notification',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="toast-stack" aria-live="polite">
      <div class="toast card" *ngFor="let t of notifs.toasts()" [ngClass]="t.variant">
        <div class="toast-title">{{ t.title }}</div>
        <div class="toast-msg">{{ t.message }}</div>
        <button class="toast-close" (click)="notifs.dismissToast(t.id)" aria-label="Dismiss">×</button>
      </div>
    </div>
  `,
  styles: [`
    .toast-stack { position: fixed; right: 20px; bottom: 20px; display: flex; flex-direction: column; gap: 8px; z-index: 90; max-width: 340px; }
    .toast { position: relative; padding: 11px 32px 11px 14px; border-left: 3px solid var(--accent-primary); box-shadow: var(--shadow-md); }
    .toast.success { border-left-color: var(--status-success); }
    .toast.error { border-left-color: var(--status-error); }
    .toast.warning { border-left-color: var(--status-warning); }
    .toast-title { font-weight: 600; font-size: 12.5px; }
    .toast-msg { font-size: 12px; color: var(--text-secondary); margin-top: 2px; }
    .toast-close { position: absolute; right: 8px; top: 6px; background: none; border: none; color: var(--text-muted); cursor: pointer; font-size: 16px; }
  `]
})
export class ToastNotificationComponent {
  notifs = inject(NotificationService);
}
