namespace HoodLab.Api.Models;

public class ReturnRequest
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int UserId { get; set; }
    public string ReturnStatus { get; set; } = "ReturnRequested"; // ReturnRequested, ReturnApproved, ReturnRejected, RefundProcessing, RefundCompleted, RefundFailed
    public string Reason { get; set; } = string.Empty; // Sản phẩm không đúng mô tả, Sản phẩm bị lỗi, v.v.
    public string? ReasonDetail { get; set; } // Chi tiết lý do
    public decimal RefundAmount { get; set; } = 0;
    public string? RefundStatus { get; set; } // RefundProcessing, RefundCompleted, RefundFailed
    public string? RefundProofImageUrl { get; set; } // Ảnh chứng minh chuyển khoản
    public string? AdminNotes { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; set; }
    public DateTime? RefundedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    
    public Order? Order { get; set; }
    public User? User { get; set; }
    public List<ReturnRequestItem>? Items { get; set; }
    public List<ReturnRequestImage>? Images { get; set; }
}

public class ReturnRequestItem
{
    public int Id { get; set; }
    public int ReturnRequestId { get; set; }
    public int OrderItemId { get; set; }
    public int Quantity { get; set; }
    public decimal RefundAmount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    public ReturnRequest? ReturnRequest { get; set; }
    public OrderItem? OrderItem { get; set; }
}

public class ReturnRequestImage
{
    public int Id { get; set; }
    public int ReturnRequestId { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    public ReturnRequest? ReturnRequest { get; set; }
}

public class ReturnRequestDto
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public int UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string ReturnStatus { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string? ReasonDetail { get; set; }
    public decimal RefundAmount { get; set; }
    public string? RefundStatus { get; set; }
    public string? RefundProofImageUrl { get; set; } // Ảnh chứng minh chuyển khoản
    public string? AdminNotes { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime RequestedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime? RefundedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<ReturnRequestItemDto>? Items { get; set; }
    public List<string>? ImageUrls { get; set; }
}

public class ReturnRequestItemDto
{
    public int Id { get; set; }
    public int OrderItemId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ColorName { get; set; } = string.Empty;
    public string SizeName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal RefundAmount { get; set; }
}

public class CreateReturnRequestRequest
{
    public int OrderId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? ReasonDetail { get; set; }
    public List<ReturnRequestItemRequest> Items { get; set; } = new();
    public List<string>? ImageUrls { get; set; }
}

public class ReturnRequestItemRequest
{
    public int OrderItemId { get; set; }
    public int Quantity { get; set; }
}

public class ReviewReturnRequestRequest
{
    public string Action { get; set; } = string.Empty; // "approve" hoặc "reject"
    public string? RejectionReason { get; set; }
    public string? AdminNotes { get; set; }
}

public class CompleteRefundRequest
{
    public string RefundProofImageUrl { get; set; } = string.Empty; // Ảnh chứng minh chuyển khoản (bắt buộc)
}

