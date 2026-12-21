import { Component, Input } from '@angular/core';
import { CommonModule } from '@angular/common';

@Component({
  selector: 'app-status-badge',
  standalone: true,
  imports: [CommonModule],
  template: `<span class="badge" [ngClass]="variant">{{ label }}</span>`
})
export class StatusBadgeComponent {
  @Input() status: number | string = '';

  get variant(): string {
    const s = String(this.status).toLowerCase();
    if (['4', '5', 'resolved', 'closed', 'completed', 'passed', '1', 'active'].includes(s) && s !== '1' || s === 'resolved' || s === 'closed' || s === 'passed' || s === 'completed') {
      return 'success';
    }
    if (['2', '3', 'inprogress', 'reproduced', 'running', 'warning'].includes(s)) return 'warning';
    if (['failed', 'error', 'rejected'].includes(s)) return 'error';
    if (['open', 'new'].includes(s)) return 'info';
    if (typeof this.status === 'number') {
      return this.status === 1 ? 'info' : this.status === 2 ? 'warning' : this.status >= 4 ? 'success' : 'accent';
    }
    return 'neutral';
  }

  get label(): string {
    if (typeof this.status === 'number') {
      return ['', 'Open', 'Triaged', 'In Progress', 'Resolved', 'Closed'][this.status] || 'Open';
    }
    return this.status || 'Unknown';
  }
}

@Component({
  selector: 'app-severity-badge',
  standalone: true,
  imports: [CommonModule],
  template: `<span class="badge" [ngClass]="variant">{{ label }}</span>`
})
export class SeverityBadgeComponent {
  @Input() severity: number = 2;

  get variant(): string {
    return this.severity === 1 ? 'error' : this.severity === 2 ? 'warning' : this.severity === 3 ? 'info' : 'neutral';
  }

  get label(): string {
    return ['', 'Critical', 'High', 'Medium', 'Low'][this.severity] || 'Medium';
  }
}

@Component({
  selector: 'app-user-avatar',
  standalone: true,
  imports: [CommonModule],
  template: `
    <span class="ui-avatar" [style.width.px]="size" [style.height.px]="size" [style.font-size.px]="size * 0.42" [title]="name">
      <img *ngIf="avatarUrl" [src]="avatarUrl" [alt]="name" />
      <span *ngIf="!avatarUrl">{{ initials }}</span>
    </span>
  `,
  styles: [`
    .ui-avatar {
      display: inline-grid; place-items: center; border-radius: 50%; flex-shrink: 0;
      font-weight: 700; color: var(--accent-primary); background: var(--accent-primary-soft);
      border: 1px solid rgba(130, 117, 255, 0.28); overflow: hidden; text-transform: uppercase;
      img { width: 100%; height: 100%; object-fit: cover; }
    }
  `]
})
export class UserAvatarComponent {
  @Input() name = 'User';
  @Input() avatarUrl?: string | null;
  @Input() size = 28;

  get initials(): string {
    const parts = (this.name || 'U').trim().split(/\s+/);
    return parts.length >= 2 ? (parts[0][0] + parts[1][0]) : (parts[0][0] || 'U');
  }
}
