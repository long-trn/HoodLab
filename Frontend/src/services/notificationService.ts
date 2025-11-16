import api from './api';

export interface Notification {
  id: number;
  title: string;
  message: string;
  type: 'Info' | 'Success' | 'Warning' | 'Error';
  isRead: boolean;
  orderId?: number;
  createdAt: string;
}

export interface PaginatedNotificationsResponse {
  data: Notification[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}

export interface GetNotificationsParams {
  page?: number;
  pageSize?: number;
  unreadOnly?: boolean;
}

export const notificationService = {
  getNotifications: async (params?: GetNotificationsParams): Promise<PaginatedNotificationsResponse> => {
    const queryParams = new URLSearchParams();
    if (params?.page) queryParams.append('page', params.page.toString());
    if (params?.pageSize) queryParams.append('pageSize', params.pageSize.toString());
    if (params?.unreadOnly !== undefined) queryParams.append('unreadOnly', params.unreadOnly.toString());

    const response = await api.get<PaginatedNotificationsResponse>(`/notifications?${queryParams.toString()}`);
    return response.data;
  },

  getUnreadCount: async (): Promise<number> => {
    const response = await api.get<number>('/notifications/unread-count');
    return response.data;
  },

  markAsRead: async (id: number): Promise<void> => {
    await api.put(`/notifications/${id}/read`);
  },

  markAllAsRead: async (): Promise<{ count: number }> => {
    const response = await api.put<{ count: number }>('/notifications/mark-all-read');
    return response.data;
  },
};

