using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using HoodLab.Api.Data;
using HoodLab.Api.Models;
using HoodLab.Api.Hubs;
using HoodLab.Api.Services;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace HoodLab.Api.Controllers;

[ApiController]
[Route("api/returns")]
[Authorize]
public class ReturnsController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly IHubContext<NotificationsHub> _notificationsHub;
    private readonly EmailService _emailService;
    private readonly VNPayRefundService _vnPayRefundService;
    private readonly ReturnCalculationService _returnCalculationService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ReturnsController> _logger;

    public ReturnsController(
        ApplicationDbContext context,
        IHubContext<NotificationsHub> notificationsHub,
        EmailService emailService,
        VNPayRefundService vnPayRefundService,
        ReturnCalculationService returnCalculationService,
        IConfiguration configuration,
        ILogger<ReturnsController> logger)
    {
        _context = context;
        _notificationsHub = notificationsHub;
        _emailService = emailService;
        _vnPayRefundService = vnPayRefundService;
        _returnCalculationService = returnCalculationService;
        _configuration = configuration;
        _logger = logger;
    }

    // Customer: Tạo yêu cầu hoàn hàng
    [HttpPost("request")]
    public async Task<ActionResult<ReturnRequestDto>> CreateReturnRequest([FromBody] CreateReturnRequestRequest request)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        // Kiểm tra đơn hàng
        var order = await _context.Orders
            .Include(o => o.User)
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId && o.UserId == userId);

        if (order == null)
        {
            return NotFound(new { message = "Đơn hàng không tồn tại" });
        }

        // Kiểm tra điều kiện hoàn hàng
        var canReturn = await _returnCalculationService.CanReturnOrderAsync(order.Id);
        if (!canReturn)
        {
            return BadRequest(new { message = "Đơn hàng không đáp ứng điều kiện hoàn hàng. Vui lòng kiểm tra: đơn hàng đã được giao, đã thanh toán, và trong vòng 7 ngày kể từ ngày giao hàng." });
        }

        // Tính toán số tiền hoàn
        decimal refundAmount;
        try
        {
            refundAmount = await _returnCalculationService.CalculateRefundAmountAsync(order.Id, request.Items);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }

        // Tạo ReturnRequest
        var returnRequest = new ReturnRequest
        {
            OrderId = order.Id,
            UserId = userId,
            ReturnStatus = "ReturnRequested",
            Reason = request.Reason,
            ReasonDetail = request.ReasonDetail,
            RefundAmount = refundAmount,
            RequestedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };

        _context.ReturnRequests.Add(returnRequest);
        await _context.SaveChangesAsync();

        // Tạo ReturnRequestItems
        foreach (var item in request.Items)
        {
            var orderItem = order.Items?.FirstOrDefault(oi => oi.Id == item.OrderItemId);
            if (orderItem != null)
            {
                var returnRequestItem = new ReturnRequestItem
                {
                    ReturnRequestId = returnRequest.Id,
                    OrderItemId = item.OrderItemId,
                    Quantity = item.Quantity,
                    RefundAmount = orderItem.Price * item.Quantity,
                    CreatedAt = DateTime.UtcNow
                };
                _context.ReturnRequestItems.Add(returnRequestItem);
            }
        }

        // Tạo ReturnRequestImages
        if (request.ImageUrls != null && request.ImageUrls.Any())
        {
            foreach (var imageUrl in request.ImageUrls)
            {
                var returnRequestImage = new ReturnRequestImage
                {
                    ReturnRequestId = returnRequest.Id,
                    ImageUrl = imageUrl,
                    CreatedAt = DateTime.UtcNow
                };
                _context.ReturnRequestImages.Add(returnRequestImage);
            }
        }

        await _context.SaveChangesAsync();

        // Gửi thông báo đến Admin/Staff
        var adminUsers = await _context.Users
            .Where(u => (u.Role == "Admin" || u.Role == "Staff") && u.IsActive)
            .ToListAsync();

        foreach (var admin in adminUsers)
        {
            var notification = new Notification
            {
                UserId = admin.Id,
                Title = "Yêu cầu hoàn hàng mới",
                Message = $"Đơn hàng {order.OrderNumber} - {order.User?.FullName} - {refundAmount:N0} VNĐ",
                Type = "Info",
                OrderId = order.Id,
                CreatedAt = DateTime.UtcNow
            };
            _context.Notifications.Add(notification);

            var notificationDto = new NotificationDto
            {
                Id = notification.Id,
                Title = notification.Title,
                Message = notification.Message,
                Type = notification.Type,
                IsRead = notification.IsRead,
                OrderId = notification.OrderId,
                CreatedAt = notification.CreatedAt
            };

            await _notificationsHub.Clients.Group($"User_{admin.Id}").SendAsync("NewNotification", notificationDto);
        }

        await _context.SaveChangesAsync();

        // Gửi email thông báo đến Admin/Staff (background)
        _ = Task.Run(async () =>
        {
            try
            {
                foreach (var admin in adminUsers)
                {
                    if (!string.IsNullOrEmpty(admin.Email))
                    {
                        await _emailService.SendOrderStatusUpdateEmailAsync(
                            admin.Email,
                            admin.FullName,
                            order.OrderNumber,
                            "Yêu cầu hoàn hàng",
                            order.PaymentStatus,
                            refundAmount,
                            null
                        );
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending email to admins");
            }
        });

        // Gửi email xác nhận đến Customer
        if (order.User != null && !string.IsNullOrEmpty(order.User.Email))
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await _emailService.SendOrderStatusUpdateEmailAsync(
                        order.User.Email,
                        order.User.FullName,
                        order.OrderNumber,
                        "Yêu cầu hoàn hàng đã được gửi",
                        order.PaymentStatus,
                        refundAmount,
                        null
                    );
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error sending email to customer");
                }
            });
        }

        var returnRequestDto = await GetReturnRequestDto(returnRequest.Id);
        return Ok(returnRequestDto);
    }

    // Customer: Lấy danh sách yêu cầu hoàn hàng của mình
    [HttpGet]
    public async Task<ActionResult<PaginatedResponse<ReturnRequestDto>>> GetMyReturnRequests(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        var query = _context.ReturnRequests
            .Include(r => r.Order)
            .Include(r => r.User)
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAt);

        var totalCount = await query.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

        var returnRequests = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var returnRequestDtos = new List<ReturnRequestDto>();
        foreach (var rr in returnRequests)
        {
            returnRequestDtos.Add(await GetReturnRequestDto(rr.Id));
        }

        return Ok(new PaginatedResponse<ReturnRequestDto>
        {
            Data = returnRequestDtos,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalPages
        });
    }

    // Customer: Lấy chi tiết yêu cầu hoàn hàng
    [HttpGet("{id}")]
    public async Task<ActionResult<ReturnRequestDto>> GetReturnRequest(int id)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var role = User.FindFirstValue(ClaimTypes.Role);

        var returnRequest = await _context.ReturnRequests
            .FirstOrDefaultAsync(r => r.Id == id && (r.UserId == userId || role == "Admin" || role == "Staff"));

        if (returnRequest == null)
        {
            return NotFound();
        }

        var returnRequestDto = await GetReturnRequestDto(id);
        return Ok(returnRequestDto);
    }

    // Admin/Staff: Lấy danh sách tất cả yêu cầu hoàn hàng
    [HttpGet("admin")]
    [Authorize(Roles = "Admin,Staff")]
    public async Task<ActionResult<PaginatedResponse<ReturnRequestDto>>> GetAllReturnRequests(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null)
    {
        try
        {
            var query = _context.ReturnRequests
                .Include(r => r.Order)
                .Include(r => r.User)
                .AsQueryable();

            if (!string.IsNullOrEmpty(status))
            {
                query = query.Where(r => r.ReturnStatus == status);
            }

            query = query.OrderByDescending(r => r.CreatedAt);

            var totalCount = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

            var returnRequests = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var returnRequestDtos = new List<ReturnRequestDto>();
            foreach (var rr in returnRequests)
            {
                try
                {
                    returnRequestDtos.Add(await GetReturnRequestDto(rr.Id));
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error getting return request DTO for ID {ReturnRequestId}", rr.Id);
                    // Continue with other items
                }
            }

            return Ok(new PaginatedResponse<ReturnRequestDto>
            {
                Data = returnRequestDtos,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = totalPages
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all return requests");
            return StatusCode(500, new { message = "Lỗi khi lấy danh sách yêu cầu hoàn hàng: " + ex.Message });
        }
    }

    // Admin/Staff: Duyệt hoặc từ chối yêu cầu hoàn hàng
    [HttpPut("admin/{id}/review")]
    [Authorize(Roles = "Admin,Staff")]
    public async Task<ActionResult<ReturnRequestDto>> ReviewReturnRequest(int id, [FromBody] ReviewReturnRequestRequest request)
    {
        var returnRequest = await _context.ReturnRequests
            .Include(r => r.Order)
                .ThenInclude(o => o.User)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (returnRequest == null)
        {
            return NotFound();
        }

        if (returnRequest.Order == null)
        {
            return BadRequest(new { message = "Đơn hàng không tồn tại" });
        }

        if (returnRequest.ReturnStatus != "ReturnRequested")
        {
            return BadRequest(new { message = "Yêu cầu này đã được xử lý rồi" });
        }

        if (request.Action == "approve")
        {
            if (string.IsNullOrWhiteSpace(request.AdminNotes))
            {
                return BadRequest(new { message = "Vui lòng nhập địa chỉ shop để khách hàng gửi lại sản phẩm trong phần Ghi chú" });
            }

            returnRequest.ReturnStatus = "ReturnApproved";
            returnRequest.ReviewedAt = DateTime.UtcNow;
            returnRequest.AdminNotes = request.AdminNotes;
            await _context.SaveChangesAsync();

            // Gửi email xin lỗi và hướng dẫn gửi lại hàng
            if (returnRequest.Order.User != null && !string.IsNullOrEmpty(returnRequest.Order.User.Email))
            {
                var frontendUrl = _configuration["Frontend:Url"] ?? "http://localhost:3000";
                var orderLink = $"{frontendUrl}/orders/{EncodeOrderId(returnRequest.OrderId)}";

                _ = Task.Run(async () =>
                {
                    try
                    {
                        await _emailService.SendReturnApprovalEmailAsync(
                            returnRequest.Order.User!.Email,
                            returnRequest.Order.User.FullName ?? "Khách hàng",
                            returnRequest.Order.OrderNumber,
                            returnRequest.RefundAmount,
                            request.AdminNotes, // Địa chỉ shop
                            orderLink
                        );
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Lỗi khi gửi email xin lỗi và hướng dẫn hoàn hàng đến {Email}", returnRequest.Order.User.Email);
                    }
                });
            }
        }
        else if (request.Action == "reject")
        {
            if (string.IsNullOrWhiteSpace(request.RejectionReason))
            {
                return BadRequest(new { message = "Vui lòng nhập lý do từ chối" });
            }

            returnRequest.ReturnStatus = "ReturnRejected";
            returnRequest.ReviewedAt = DateTime.UtcNow;
            returnRequest.RejectionReason = request.RejectionReason;
            returnRequest.AdminNotes = request.AdminNotes;
            await _context.SaveChangesAsync();

            // Gửi email từ chối với lý do
            if (returnRequest.Order.User != null && !string.IsNullOrEmpty(returnRequest.Order.User.Email))
            {
                var frontendUrl = _configuration["Frontend:Url"] ?? "http://localhost:3000";
                var orderLink = $"{frontendUrl}/orders/{EncodeOrderId(returnRequest.OrderId)}";

                _ = Task.Run(async () =>
                {
                    try
                    {
                        await _emailService.SendReturnRejectionEmailAsync(
                            returnRequest.Order.User!.Email,
                            returnRequest.Order.User.FullName ?? "Khách hàng",
                            returnRequest.Order.OrderNumber,
                            request.RejectionReason,
                            orderLink
                        );
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Lỗi khi gửi email từ chối hoàn hàng đến {Email}", returnRequest.Order.User.Email);
                    }
                });
            }
        }
        else
        {
            return BadRequest(new { message = "Action phải là 'approve' hoặc 'reject'" });
        }

        // Gửi thông báo đến customer
        var customerNotification = new Notification
        {
            UserId = returnRequest.UserId,
            Title = request.Action == "approve" ? "Yêu cầu hoàn hàng đã được duyệt" : "Yêu cầu hoàn hàng đã bị từ chối",
            Message = request.Action == "approve"
                ? $"Yêu cầu hoàn hàng cho đơn hàng {returnRequest.Order.OrderNumber} đã được duyệt"
                : $"Yêu cầu hoàn hàng cho đơn hàng {returnRequest.Order.OrderNumber} đã bị từ chối. Lý do: {request.RejectionReason}",
            Type = request.Action == "approve" ? "Success" : "Error",
            OrderId = returnRequest.OrderId,
            CreatedAt = DateTime.UtcNow
        };
        _context.Notifications.Add(customerNotification);
        await _context.SaveChangesAsync();

        var customerNotificationDto = new NotificationDto
        {
            Id = customerNotification.Id,
            Title = customerNotification.Title,
            Message = customerNotification.Message,
            Type = customerNotification.Type,
            IsRead = customerNotification.IsRead,
            OrderId = customerNotification.OrderId,
            CreatedAt = customerNotification.CreatedAt
        };

        await _notificationsHub.Clients.Group($"User_{returnRequest.UserId}").SendAsync("NewNotification", customerNotificationDto);

        var returnRequestDto = await GetReturnRequestDto(id);
        return Ok(returnRequestDto);
    }

    // Admin/Staff: Bắt đầu hoàn tiền (chuyển từ ReturnApproved → RefundProcessing)
    [HttpPost("admin/{id}/start-refund")]
    [Authorize(Roles = "Admin,Staff")]
    public async Task<ActionResult<ReturnRequestDto>> StartRefund(int id)
    {
        var returnRequest = await _context.ReturnRequests
            .Include(r => r.Order)
                .ThenInclude(o => o.User)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (returnRequest == null)
        {
            return NotFound();
        }

        if (returnRequest.Order == null)
        {
            return BadRequest(new { message = "Đơn hàng không tồn tại" });
        }

        if (returnRequest.ReturnStatus != "ReturnApproved")
        {
            return BadRequest(new { message = "Chỉ có thể bắt đầu hoàn tiền khi trạng thái là 'Đã duyệt'" });
        }

        // Chuyển sang trạng thái đang xử lý hoàn tiền
        returnRequest.ReturnStatus = "RefundProcessing";
        returnRequest.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        // Nếu là VNPay, tự động xử lý hoàn tiền trong background
        if (returnRequest.Order.PaymentMethod == "VNPay" && !string.IsNullOrEmpty(returnRequest.Order.VNPayTransactionNo))
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    var refundRequest = new VNPayRefundRequest
                    {
                        OrderId = returnRequest.Order!.OrderNumber,
                        Amount = returnRequest.RefundAmount,
                        TransactionType = returnRequest.RefundAmount == returnRequest.Order.TotalAmount ? "02" : "03",
                        TransactionDate = returnRequest.Order.VNPayTransactionDate ?? returnRequest.Order.CreatedAt,
                        CreateBy = User.FindFirstValue(ClaimTypes.Email) ?? "admin",
                        TransactionNo = returnRequest.Order.VNPayTransactionNo ?? string.Empty
                    };

                    var refundResponse = await _vnPayRefundService.RefundAsync(refundRequest);

                    if (refundResponse.vnp_ResponseCode == "00")
                    {
                        // VNPay hoàn tiền thành công, nhưng vẫn giữ ở RefundProcessing
                        // Admin sẽ xác nhận sau khi nhận được hàng
                        returnRequest.RefundStatus = "Success";
                    }
                    else
                    {
                        returnRequest.ReturnStatus = "RefundFailed";
                        returnRequest.RefundStatus = "Failed";
                    }

                    await _context.SaveChangesAsync();

                    // Gửi thông báo
                    var notification = new Notification
                    {
                        UserId = returnRequest.UserId,
                        Title = refundResponse.vnp_ResponseCode == "00" ? "Đã bắt đầu hoàn tiền" : "Hoàn tiền thất bại",
                        Message = refundResponse.vnp_ResponseCode == "00"
                            ? $"Đơn hàng {returnRequest.Order.OrderNumber} đang được xử lý hoàn tiền: {returnRequest.RefundAmount:N0} VNĐ"
                            : $"Hoàn tiền đơn hàng {returnRequest.Order.OrderNumber} thất bại: {refundResponse.vnp_Message}",
                        Type = refundResponse.vnp_ResponseCode == "00" ? "Info" : "Error",
                        OrderId = returnRequest.OrderId,
                        CreatedAt = DateTime.UtcNow
                    };
                    _context.Notifications.Add(notification);
                    await _context.SaveChangesAsync();

                    var notificationDto = new NotificationDto
                    {
                        Id = notification.Id,
                        Title = notification.Title,
                        Message = notification.Message,
                        Type = notification.Type,
                        IsRead = notification.IsRead,
                        OrderId = notification.OrderId,
                        CreatedAt = notification.CreatedAt
                    };

                    await _notificationsHub.Clients.Group($"User_{returnRequest.UserId}").SendAsync("NewNotification", notificationDto);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing refund for return request {ReturnRequestId}", returnRequest.Id);
                    returnRequest.ReturnStatus = "RefundFailed";
                    returnRequest.RefundStatus = "Failed";
                    await _context.SaveChangesAsync();
                }
            });
        }

        var returnRequestDto = await GetReturnRequestDto(id);
        return Ok(returnRequestDto);
    }

    // Admin/Staff: Xác nhận đã hoàn tiền (chuyển từ RefundProcessing → RefundCompleted)
    [HttpPost("admin/{id}/complete-refund")]
    [Authorize(Roles = "Admin,Staff")]
    public async Task<ActionResult<ReturnRequestDto>> CompleteRefund(int id, [FromBody] CompleteRefundRequest request)
    {
        var returnRequest = await _context.ReturnRequests
            .Include(r => r.Order)
                .ThenInclude(o => o.User)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (returnRequest == null)
        {
            return NotFound();
        }

        if (returnRequest.Order == null)
        {
            return BadRequest(new { message = "Đơn hàng không tồn tại" });
        }

        if (returnRequest.ReturnStatus != "RefundProcessing")
        {
            return BadRequest(new { message = "Chỉ có thể xác nhận hoàn tiền khi trạng thái là 'Đang hoàn tiền'" });
        }

        if (string.IsNullOrWhiteSpace(request.RefundProofImageUrl))
        {
            return BadRequest(new { message = "Vui lòng upload ảnh chứng minh chuyển khoản" });
        }

        // Chuyển sang trạng thái đã hoàn tiền
        returnRequest.ReturnStatus = "RefundCompleted";
        returnRequest.RefundStatus = "Success";
        returnRequest.RefundProofImageUrl = request.RefundProofImageUrl;
        returnRequest.RefundedAt = DateTime.UtcNow;
        returnRequest.UpdatedAt = DateTime.UtcNow;

        // Cập nhật tồn kho
        await _returnCalculationService.UpdateStockAfterRefundAsync(returnRequest.Id);

        // Cập nhật trạng thái đơn hàng
        if (returnRequest.RefundAmount == returnRequest.Order.TotalAmount)
        {
            returnRequest.Order.OrderStatus = "Returned";
        }

        await _context.SaveChangesAsync();

        // Gửi thông báo đến customer
        var notification = new Notification
        {
            UserId = returnRequest.UserId,
            Title = "Hoàn tiền thành công",
            Message = $"Đơn hàng {returnRequest.Order.OrderNumber} đã được hoàn tiền: {returnRequest.RefundAmount:N0} VNĐ",
            Type = "Success",
            OrderId = returnRequest.OrderId,
            CreatedAt = DateTime.UtcNow
        };
        _context.Notifications.Add(notification);
        await _context.SaveChangesAsync();

        var notificationDto = new NotificationDto
        {
            Id = notification.Id,
            Title = notification.Title,
            Message = notification.Message,
            Type = notification.Type,
            IsRead = notification.IsRead,
            OrderId = notification.OrderId,
            CreatedAt = notification.CreatedAt
        };

        await _notificationsHub.Clients.Group($"User_{returnRequest.UserId}").SendAsync("NewNotification", notificationDto);

        // Gửi email
        if (returnRequest.Order.User != null && !string.IsNullOrEmpty(returnRequest.Order.User.Email))
        {
            var frontendUrl = _configuration["Frontend:Url"] ?? "http://localhost:3000";
            var orderLink = $"{frontendUrl}/orders/{EncodeOrderId(returnRequest.OrderId)}";

            _ = Task.Run(async () =>
            {
                try
                {
                    await _emailService.SendOrderStatusUpdateEmailAsync(
                        returnRequest.Order.User!.Email,
                        returnRequest.Order.User.FullName ?? "Khách hàng",
                        returnRequest.Order.OrderNumber,
                        "Hoàn tiền thành công",
                        returnRequest.Order.PaymentStatus,
                        returnRequest.RefundAmount,
                        orderLink
                    );
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error sending email");
                }
            });
        }

        var returnRequestDto = await GetReturnRequestDto(id);
        return Ok(returnRequestDto);
    }

    // Admin/Staff: Retry hoàn tiền khi thất bại
    [HttpPost("admin/{id}/retry-refund")]
    [Authorize(Roles = "Admin,Staff")]
    public async Task<ActionResult<ReturnRequestDto>> RetryRefund(int id)
    {
        var returnRequest = await _context.ReturnRequests
            .Include(r => r.Order)
                .ThenInclude(o => o.User)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (returnRequest == null)
        {
            return NotFound();
        }

        if (returnRequest.Order == null)
        {
            return BadRequest(new { message = "Đơn hàng không tồn tại" });
        }

        if (returnRequest.ReturnStatus != "RefundFailed")
        {
            return BadRequest(new { message = "Chỉ có thể thử lại hoàn tiền khi trạng thái là 'Hoàn tiền thất bại'" });
        }

        if (returnRequest.Order.PaymentMethod != "VNPay" || string.IsNullOrEmpty(returnRequest.Order.VNPayTransactionNo))
        {
            return BadRequest(new { message = "Chỉ hỗ trợ retry hoàn tiền cho thanh toán VNPay" });
        }

        // Cập nhật trạng thái về đang xử lý
        returnRequest.ReturnStatus = "RefundProcessing";
        returnRequest.RefundStatus = "RefundProcessing";
        await _context.SaveChangesAsync();

        // Xử lý hoàn tiền trong background
        _ = Task.Run(async () =>
        {
            try
            {
                var refundRequest = new VNPayRefundRequest
                {
                    OrderId = returnRequest.Order!.OrderNumber,
                    Amount = returnRequest.RefundAmount,
                    TransactionType = returnRequest.RefundAmount == returnRequest.Order.TotalAmount ? "02" : "03",
                    TransactionDate = returnRequest.Order.VNPayTransactionDate ?? returnRequest.Order.CreatedAt,
                    CreateBy = User.FindFirstValue(ClaimTypes.Email) ?? "admin",
                    TransactionNo = returnRequest.Order.VNPayTransactionNo ?? string.Empty
                };

                var refundResponse = await _vnPayRefundService.RefundAsync(refundRequest);

                if (refundResponse.vnp_ResponseCode == "00")
                {
                    returnRequest.ReturnStatus = "RefundCompleted";
                    returnRequest.RefundedAt = DateTime.UtcNow;
                    returnRequest.RefundStatus = "RefundCompleted";

                    // Cập nhật tồn kho
                    await _returnCalculationService.UpdateStockAfterRefundAsync(returnRequest.Id);

                    // Cập nhật trạng thái đơn hàng
                    if (returnRequest.RefundAmount == returnRequest.Order.TotalAmount)
                    {
                        returnRequest.Order.OrderStatus = "Returned";
                    }
                }
                else
                {
                    returnRequest.ReturnStatus = "RefundFailed";
                    returnRequest.RefundStatus = "RefundFailed";
                }

                await _context.SaveChangesAsync();

                // Gửi thông báo đến customer
                var notification = new Notification
                {
                    UserId = returnRequest.UserId,
                    Title = refundResponse.vnp_ResponseCode == "00" ? "Hoàn tiền thành công" : "Hoàn tiền thất bại",
                    Message = refundResponse.vnp_ResponseCode == "00"
                        ? $"Đơn hàng {returnRequest.Order.OrderNumber} đã được hoàn tiền: {returnRequest.RefundAmount:N0} VNĐ"
                        : $"Hoàn tiền đơn hàng {returnRequest.Order.OrderNumber} thất bại: {refundResponse.vnp_Message}",
                    Type = refundResponse.vnp_ResponseCode == "00" ? "Success" : "Error",
                    OrderId = returnRequest.OrderId,
                    CreatedAt = DateTime.UtcNow
                };
                _context.Notifications.Add(notification);
                await _context.SaveChangesAsync();

                var notificationDto = new NotificationDto
                {
                    Id = notification.Id,
                    Title = notification.Title,
                    Message = notification.Message,
                    Type = notification.Type,
                    IsRead = notification.IsRead,
                    OrderId = notification.OrderId,
                    CreatedAt = notification.CreatedAt
                };

                await _notificationsHub.Clients.Group($"User_{returnRequest.UserId}").SendAsync("NewNotification", notificationDto);

                // Gửi email
                if (returnRequest.Order.User != null && !string.IsNullOrEmpty(returnRequest.Order.User.Email))
                {
                    var frontendUrl = _configuration["Frontend:Url"] ?? "http://localhost:3000";
                    var orderLink = $"{frontendUrl}/orders/{EncodeOrderId(returnRequest.OrderId)}";

                    await _emailService.SendOrderStatusUpdateEmailAsync(
                        returnRequest.Order.User.Email,
                        returnRequest.Order.User.FullName ?? "Khách hàng",
                        returnRequest.Order.OrderNumber,
                        refundResponse.vnp_ResponseCode == "00" ? "Hoàn tiền thành công" : "Hoàn tiền thất bại",
                        returnRequest.Order.PaymentStatus,
                        returnRequest.RefundAmount,
                        orderLink
                    );
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrying refund for return request {ReturnRequestId}", returnRequest.Id);
                returnRequest.ReturnStatus = "RefundFailed";
                returnRequest.RefundStatus = "RefundFailed";
                await _context.SaveChangesAsync();
            }
        });

        var returnRequestDto = await GetReturnRequestDto(id);
        return Ok(returnRequestDto);
    }

    // Helper: Lấy ReturnRequestDto
    private async Task<ReturnRequestDto> GetReturnRequestDto(int returnRequestId)
    {
        var returnRequest = await _context.ReturnRequests
            .Include(r => r.Order)
                .ThenInclude(o => o.User)
            .Include(r => r.User)
            .Include(r => r.Items!)
                .ThenInclude(ri => ri.OrderItem)
            .Include(r => r.Images)
            .FirstOrDefaultAsync(r => r.Id == returnRequestId);

        if (returnRequest == null)
        {
            throw new Exception("ReturnRequest not found");
        }

        var vietnamTimeZone = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");

        var items = new List<ReturnRequestItemDto>();
        if (returnRequest.Items != null)
        {
            foreach (var item in returnRequest.Items)
            {
                if (item.OrderItem != null)
                {
                    items.Add(new ReturnRequestItemDto
                    {
                        Id = item.Id,
                        OrderItemId = item.OrderItemId,
                        ProductName = item.OrderItem.ProductName,
                        ColorName = item.OrderItem.ColorName,
                        SizeName = item.OrderItem.SizeName,
                        Quantity = item.Quantity,
                        RefundAmount = item.RefundAmount
                    });
                }
            }
        }

        var imageUrls = returnRequest.Images?.Select(img => img.ImageUrl).ToList() ?? new List<string>();

        return new ReturnRequestDto
        {
            Id = returnRequest.Id,
            OrderId = returnRequest.OrderId,
            OrderNumber = returnRequest.Order?.OrderNumber ?? "",
            UserId = returnRequest.UserId,
            UserName = returnRequest.User?.FullName ?? "",
            ReturnStatus = returnRequest.ReturnStatus,
            Reason = returnRequest.Reason,
            ReasonDetail = returnRequest.ReasonDetail,
            RefundAmount = returnRequest.RefundAmount,
            RefundStatus = returnRequest.RefundStatus,
            RefundProofImageUrl = returnRequest.RefundProofImageUrl,
            AdminNotes = returnRequest.AdminNotes,
            RejectionReason = returnRequest.RejectionReason,
            RequestedAt = TimeZoneInfo.ConvertTimeFromUtc(returnRequest.RequestedAt, vietnamTimeZone),
            ReviewedAt = returnRequest.ReviewedAt.HasValue
                ? TimeZoneInfo.ConvertTimeFromUtc(returnRequest.ReviewedAt.Value, vietnamTimeZone)
                : null,
            RefundedAt = returnRequest.RefundedAt.HasValue
                ? TimeZoneInfo.ConvertTimeFromUtc(returnRequest.RefundedAt.Value, vietnamTimeZone)
                : null,
            CreatedAt = TimeZoneInfo.ConvertTimeFromUtc(returnRequest.CreatedAt, vietnamTimeZone),
            Items = items,
            ImageUrls = imageUrls
        };
    }

    private string EncodeOrderId(int id)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
        var last6Digits = timestamp.Length >= 6 ? timestamp.Substring(timestamp.Length - 6) : timestamp;
        var salted = $"ord_{id}_{last6Digits}";
        var bytes = Encoding.UTF8.GetBytes(salted);
        var base64 = Convert.ToBase64String(bytes)
            .Replace("+", "-")
            .Replace("/", "_")
            .Replace("=", "");
        return base64;
    }
}

