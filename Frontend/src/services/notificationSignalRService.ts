import * as signalR from '@microsoft/signalr';
import { Notification } from './notificationService';

const API_BASE_URL = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:5000';

class NotificationSignalRService {
  private connection: signalR.HubConnection | null = null;
  private reconnectAttempts = 0;
  private maxReconnectAttempts = 5;
  private newNotificationHandler: ((notification: Notification) => void) | null = null;

  connect(token: string): Promise<void> {
    if (this.connection?.state === signalR.HubConnectionState.Connected) {
      return Promise.resolve();
    }

    this.connection = new signalR.HubConnectionBuilder()
      .withUrl(`${API_BASE_URL}/hubs/notifications`, {
        accessTokenFactory: () => token,
        skipNegotiation: false,
        transport: signalR.HttpTransportType.WebSockets | signalR.HttpTransportType.LongPolling,
      })
      .withAutomaticReconnect({
        nextRetryDelayInMilliseconds: (retryContext) => {
          if (retryContext.previousRetryCount < this.maxReconnectAttempts) {
            return Math.min(1000 * Math.pow(2, retryContext.previousRetryCount), 30000);
          }
          return null;
        },
      })
      .configureLogging(signalR.LogLevel.Information)
      .build();

    // Event handlers
    this.connection.onclose((error) => {
      console.log('Notification SignalR connection closed', error);
      this.reconnectAttempts++;
    });

    this.connection.onreconnecting((error) => {
      console.log('Notification SignalR reconnecting...', error);
    });

    this.connection.onreconnected((connectionId) => {
      this.reconnectAttempts = 0;
    });

    return this.connection.start();
  }

  disconnect(): Promise<void> {
    if (this.connection) {
      return this.connection.stop();
    }
    return Promise.resolve();
  }

  onNewNotification(callback: (notification: Notification) => void): void {
    if (this.connection) {
      // Remove old handler if exists
      if (this.newNotificationHandler) {
        this.connection.off('NewNotification', this.newNotificationHandler);
      }
      // Store reference to new handler
      this.newNotificationHandler = callback;
      // Register new handler
      this.connection.on('NewNotification', callback);
    }
  }

  offNewNotification(): void {
    if (this.connection && this.newNotificationHandler) {
      this.connection.off('NewNotification', this.newNotificationHandler);
      this.newNotificationHandler = null;
    }
  }

  getConnectionState(): signalR.HubConnectionState | null {
    return this.connection?.state ?? null;
  }
}

export const notificationSignalRService = new NotificationSignalRService();

