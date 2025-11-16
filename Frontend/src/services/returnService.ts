import api from "./api";

export interface ReturnRequest {
  id: number;
  orderId: number;
  orderNumber: string;
  userId: number;
  userName: string;
  returnStatus: string;
  reason: string;
  reasonDetail?: string;
  refundAmount: number;
  refundStatus?: string;
  refundProofImageUrl?: string; // Ảnh chứng minh chuyển khoản
  adminNotes?: string;
  rejectionReason?: string;
  requestedAt: string;
  reviewedAt?: string;
  refundedAt?: string;
  createdAt: string;
  items?: ReturnRequestItem[];
  imageUrls?: string[];
}

export interface ReturnRequestItem {
  id: number;
  orderItemId: number;
  productName: string;
  colorName: string;
  sizeName: string;
  quantity: number;
  refundAmount: number;
}

export interface CreateReturnRequestRequest {
  orderId: number;
  reason: string;
  reasonDetail?: string;
  items: ReturnRequestItemRequest[];
  imageUrls?: string[];
}

export interface ReturnRequestItemRequest {
  orderItemId: number;
  quantity: number;
}

export interface ReviewReturnRequestRequest {
  action: "approve" | "reject";
  rejectionReason?: string;
  adminNotes?: string;
}

export interface PaginatedReturnRequestsResponse {
  data: ReturnRequest[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}

export const returnService = {
  createReturnRequest: async (data: CreateReturnRequestRequest): Promise<ReturnRequest> => {
    const response = await api.post<ReturnRequest>("/returns/request", data);
    return response.data;
  },

  getMyReturnRequests: async (page: number = 1, pageSize: number = 20): Promise<PaginatedReturnRequestsResponse> => {
    const response = await api.get<PaginatedReturnRequestsResponse>("/returns", {
      params: { page, pageSize },
    });
    return response.data;
  },

  getReturnRequest: async (id: number): Promise<ReturnRequest> => {
    const response = await api.get<ReturnRequest>(`/returns/${id}`);
    return response.data;
  },

  getAllReturnRequests: async (
    page: number = 1,
    pageSize: number = 20,
    status?: string
  ): Promise<PaginatedReturnRequestsResponse> => {
    const response = await api.get<PaginatedReturnRequestsResponse>("/returns/admin", {
      params: { page, pageSize, status },
    });
    return response.data;
  },

  reviewReturnRequest: async (id: number, data: ReviewReturnRequestRequest): Promise<ReturnRequest> => {
    const response = await api.put<ReturnRequest>(`/returns/admin/${id}/review`, data);
    return response.data;
  },

  retryRefund: async (id: number): Promise<ReturnRequest> => {
    const response = await api.post<ReturnRequest>(`/returns/admin/${id}/retry-refund`);
    return response.data;
  },

  startRefund: async (id: number): Promise<ReturnRequest> => {
    const response = await api.post<ReturnRequest>(`/returns/admin/${id}/start-refund`);
    return response.data;
  },

  completeRefund: async (id: number, refundProofImageUrl: string): Promise<ReturnRequest> => {
    const response = await api.post<ReturnRequest>(`/returns/admin/${id}/complete-refund`, {
      refundProofImageUrl,
    });
    return response.data;
  },
};

