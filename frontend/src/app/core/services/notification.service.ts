import { Injectable, signal, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import * as signalR from '@microsoft/signalr';
import { environment } from '../../../environments/environment';
import { AuthService, ApiResponse } from './auth.service';

export interface NotificationItem {
  id: string;
  type: number;
  title: string;
  message: string;
  entityType?: string;
  entityId?: string;
  actionUrl?: string;
  isRead: boolean;
  createdAt: string;
}

export interface ToastMessage {
  id: number;
  title: string;
  message: string;
  variant: 'info' | 'success' | 'warning' | 'error';
}

@Injectable({ providedIn: 'root' })
export class NotificationService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);
  private hub?: signalR.HubConnection;
  private pollTimer?: any;

  readonly notifications = signal<NotificationItem[]>([]);
  readonly unreadCount = signal(0);
  readonly toasts = signal<ToastMessage[]>([]);

  load() {
    this.http.get<ApiResponse<{ unreadCount: number; items: NotificationItem[] }>>(`${environment.apiUrl}/notifications`).subscribe({
      next: res => {
        this.notifications.set(res.data.items);
        this.unreadCount.set(res.data.unreadCount);
      }
    });
  }

  connect() {
    const token = this.auth.getAccessToken();
    const orgId = this.auth.activeOrgId();
    if (!token || this.hub) return;

    this.hub = new signalR.HubConnectionBuilder()
      .withUrl(environment.hubUrl, { accessTokenFactory: () => this.auth.getAccessToken() ?? '' })
      .configureLogging(signalR.LogLevel.None)
      .withAutomaticReconnect()
      .build();

    this.hub.on('NotificationReceived', (item: NotificationItem) => {
      this.notifications.update(list => [item, ...list]);
      this.unreadCount.update(c => c + 1);
      this.pushToast(item.title, item.message, 'info');
    });

    this.hub.on('BugSubmitted', (bug: any) => {
      this.pushToast(`New Bug ${bug.bugKey}`, bug.title, 'warning');
    });

    this.hub.start().then(() => {
      if (orgId) this.hub?.invoke('JoinOrganization', orgId).catch(() => {});
    }).catch(() => {});

    if (!this.pollTimer) {
      this.pollTimer = setInterval(() => {
        if (this.auth.isAuthenticated()) this.load();
      }, 20000);
    }
  }

  disconnect() {
    this.hub?.stop();
    this.hub = undefined;
    if (this.pollTimer) {
      clearInterval(this.pollTimer);
      this.pollTimer = undefined;
    }
  }

  markRead(id: string) {
    this.http.put(`${environment.apiUrl}/notifications/${id}/read`, {}).subscribe(() => {
      this.notifications.update(list => list.map(n => n.id === id ? { ...n, isRead: true } : n));
      this.unreadCount.update(c => Math.max(0, c - 1));
    });
  }

  markAllRead() {
    this.http.put(`${environment.apiUrl}/notifications/read-all`, {}).subscribe(() => {
      this.notifications.update(list => list.map(n => ({ ...n, isRead: true })));
      this.unreadCount.set(0);
    });
  }

  pushToast(title: string, message: string, variant: ToastMessage['variant'] = 'info') {
    const id = Date.now() + Math.random();
    this.toasts.update(t => [...t, { id, title, message, variant }]);
    setTimeout(() => this.dismissToast(id), 5000);
  }

  dismissToast(id: number) {
    this.toasts.update(t => t.filter(x => x.id !== id));
  }
}
