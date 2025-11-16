import * as signalR from '@microsoft/signalr';
import { Order } from './orderService';

const API_BASE_URL = process.env.NEXT_PUBLIC_API_URL || 'http://localhost:5000';

class SignalRService {
  private connection: signalR.HubConnection | null = null;
  private reconnectAttempts = 0;
  private maxReconnectAttempts = 5;
  private newOrderHandler: ((order: any) => void) | null = null;

  connect(token: string): Promise<void> {
    if (this.connection?.state === signalR.HubConnectionState.Connected) {
      return Promise.resolve();
    }

    this.connection = new signalR.HubConnectionBuilder()
      .withUrl(`${API_BASE_URL}/hubs/orders`, {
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
      console.log('SignalR connection closed', error);
      this.reconnectAttempts++;
    });

    this.connection.onreconnecting((error) => {
      console.log('SignalR reconnecting...', error);
    });

    this.connection.onreconnected((connectionId) => {
      console.log('SignalR reconnected', connectionId);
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

  onNewOrder(callback: (order: Order) => void): void {
    if (this.connection) {
      // Remove old handler if exists
      if (this.newOrderHandler) {
        this.connection.off('NewOrder', this.newOrderHandler);
      }
      // Store reference to new handler
      this.newOrderHandler = callback;
      // Register new handler
      this.connection.on('NewOrder', callback);
    }
  }

  offNewOrder(): void {
    if (this.connection && this.newOrderHandler) {
      this.connection.off('NewOrder', this.newOrderHandler);
      this.newOrderHandler = null;
    }
  }

  getConnectionState(): signalR.HubConnectionState | null {
    return this.connection?.state ?? null;
  }
}

export const signalRService = new SignalRService();

