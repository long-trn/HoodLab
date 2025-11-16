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

namespace HoodLab.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class OrdersController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly IHubContext<OrdersHub> _hubContext;
    private readonly IHubContext<NotificationsHub> _notificationsHub;
    private readonly EmailService _emailService;
    private readonly IConfiguration _configuration;

    public OrdersController(
        ApplicationDbContext context, 
        IHubContext<OrdersHub> hubContext,
        IHubContext<NotificationsHub> notificationsHub,
        EmailService emailService,
        IConfiguration configuration)
    {
        _context = context;
        _hubContext = hubContext;
        _notificationsHub = notificationsHub;
        _emailService = emailService;
        _configuration = configuration;
    }

    [HttpPost]
    public async Task<ActionResult<OrderDto>> CreateOrder([FromBody] CreateOrderRequest request)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _context.Users.FindAsync(userId);

        var orderNumber = $"ORD{DateTime.UtcNow:yyyyMMddHHmmss}{new Random().Next(1000, 9999)}";
        decimal totalAmount = 0;
        var orderItems = new List<OrderItem>();

        foreach (var item in request.Items)
        {
            var variant = await _context.ProductVariants
                .Include(v => v.Product)
                .Include(v => v.Color)
                .Include(v => v.VariantSizes!)
                    .ThenInclude(vs => vs.Size)
                .FirstOrDefaultAsync(v => v.Id == item.ProductVariantId);

            if (variant == null)
            {
                return BadRequest(new { message = $"Sản phẩm không tồn tại" });
            }

            var variantSize = variant.VariantSizes?.FirstOrDefault(vs => vs.SizeId == item.SizeId);
            if (variantSize == null)
            {
                return BadRequest(new { message = $"Size không tồn tại cho variant này" });
            }

            if (variantSize.Stock < item.Quantity)
            {
                return BadRequest(new { message = $"Sản phẩm {variant.Product?.Name ?? ""} không đủ tồn kho" });
            }

            if (variant.Product == null)
            {
                return BadRequest(new { message = $"Không tìm thấy thông tin sản phẩm" });
            }

            // Lấy giá: ưu tiên SalePrice nếu có và > 0, nếu không dùng Price
            decimal price;
            if (variant.Product.SalePrice.HasValue && variant.Product.SalePrice.Value > 0)
            {
                price = variant.Product.SalePrice.Value;
            }
            else
            {
                price = variant.Product.Price;
            }
            
            if (price <= 0)
            {
                return BadRequest(new { message = $"Sản phẩm {variant.Product.Name} có giá không hợp lệ (giá: {price})" });
            }

            var subTotal = price * item.Quantity;
            totalAmount += subTotal;

            var size = variantSize.Size;
            orderItems.Add(new OrderItem
            {
                ProductId = variant.ProductId,
                ProductVariantId = variant.Id,
                SizeId = item.SizeId,
                ProductName = variant.Product.Name,
                ColorName = variant.Color?.Name ?? "",
                SizeName = size?.Name ?? "",
                Price = price,
                Quantity = item.Quantity,
                SubTotal = subTotal
            });

            variantSize.Stock -= item.Quantity;
        }

        var order = new Order
        {
            OrderNumber = orderNumber,
            UserId = userId,
            TotalAmount = totalAmount,
            PaymentMethod = request.PaymentMethod,
            PaymentStatus = "Pending",
            OrderStatus = "Pending",
            ShippingAddress = request.ShippingAddress ?? user?.Address,
            Phone = request.Phone ?? user?.Phone,
            Notes = request.Notes
        };

        _context.Orders.Add(order);
        await _context.SaveChangesAsync();

        foreach (var item in orderItems)
        {
            item.OrderId = order.Id;
            _context.OrderItems.Add(item);
        }

        var productVariantIds = request.Items.Select(i => i.ProductVariantId).ToList();
        var sizeIds = request.Items.Select(i => i.SizeId).ToList();
        
        var itemKeys = request.Items.Select(i => new { i.ProductVariantId, i.SizeId }).ToList();
        
        var cartItems = await _context.Carts
            .Where(c => c.UserId == userId && 
                       productVariantIds.Contains(c.ProductVariantId) && 
                       sizeIds.Contains(c.SizeId))
            .ToListAsync();
        
        cartItems = cartItems
            .Where(c => itemKeys.Any(k => k.ProductVariantId == c.ProductVariantId && k.SizeId == c.SizeId))
            .ToList();

        _context.Carts.RemoveRange(cartItems);

        await _context.SaveChangesAsync();

        var orderDto = await GetOrderDto(order.Id);

        return CreatedAtAction(nameof(GetOrder), new { id = order.Id }, orderDto);
    }

    [HttpGet]
    public async Task<ActionResult<PaginatedResponse<OrderDto>>> GetOrders(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? paymentStatus = null)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var isAdmin = User.IsInRole("Admin") || User.IsInRole("Staff");

        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 10;
        if (pageSize > 100) pageSize = 100;

        var query = _context.Orders
            .Include(o => o.User)
            .Include(o => o.Items)
            .AsQueryable();

        if (!isAdmin)
        {
            query = query.Where(o => o.UserId == userId);
        }

        if (!string.IsNullOrEmpty(paymentStatus))
        {
            query = query.Where(o => o.PaymentStatus == paymentStatus);
        }

        var totalCount = await query.CountAsync();

        var orders = await query
            .OrderByDescending(o => o.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var vietnamTimeZone = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
        
        var orderDtos = orders.Select(o => new OrderDto
        {
            Id = o.Id,
            OrderNumber = o.OrderNumber,
            UserId = o.UserId,
            UserName = o.User?.FullName ?? "",
            TotalAmount = o.TotalAmount,
            PaymentMethod = o.PaymentMethod,
            PaymentStatus = o.PaymentStatus,
            OrderStatus = o.OrderStatus,
            ShippingAddress = o.ShippingAddress,
            Phone = o.Phone,
            Notes = o.Notes,
            CreatedAt = TimeZoneInfo.ConvertTimeFromUtc(o.CreatedAt, vietnamTimeZone),
            Items = o.Items?.Select(i => new OrderItemDto
            {
                Id = i.Id,
                ProductId = i.ProductId,
                ProductName = i.ProductName,
                ColorName = i.ColorName,
                SizeName = i.SizeName,
                Price = i.Price,
                Quantity = i.Quantity,
                SubTotal = i.SubTotal
            }).ToList()
        }).ToList();

        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

        var response = new PaginatedResponse<OrderDto>
        {
            Data = orderDtos,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalPages
        };

        return Ok(response);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<OrderDto>> GetOrder(int id)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var isAdmin = User.IsInRole("Admin") || User.IsInRole("Staff");

        var order = await _context.Orders
            .Include(o => o.User)
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null)
        {
            return NotFound();
        }

        if (!isAdmin && order.UserId != userId)
        {
            return Forbid();
        }

        var orderDto = await GetOrderDto(id);
        return Ok(orderDto);
    }

    [HttpPut("{id}/status")]
    [Authorize(Roles = "Admin,Staff")]
    public async Task<ActionResult<OrderDto>> UpdateOrderStatus(int id, [FromBody] UpdateOrderStatusRequest request)
    {
        var order = await _context.Orders
            .Include(o => o.User)
            .FirstOrDefaultAsync(o => o.Id == id);
        
        if (order == null)
        {
            return NotFound();
        }

        var previousPaymentStatus = order.PaymentStatus;
        var previousOrderStatus = order.OrderStatus;
        
        order.OrderStatus = request.OrderStatus;
        if (!string.IsNullOrEmpty(request.PaymentStatus))
        {
            order.PaymentStatus = request.PaymentStatus;
        }
        order.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        var orderDto = await GetOrderDto(id);
        
        if (previousPaymentStatus != "Paid" && order.PaymentStatus == "Paid")
        {
            await _hubContext.Clients.Group("Admins").SendAsync("NewOrder", orderDto);
            
            // Tạo và lưu notifications cho admin/staff
            await NotifyAdminsNewOrder(orderDto);
        }
        
        // Tạo và gửi notification cho user khi trạng thái đơn hàng thay đổi
        if (order.UserId > 0 && (previousOrderStatus != order.OrderStatus || previousPaymentStatus != order.PaymentStatus))
        {
            var statusMessage = GetStatusMessage(order.OrderStatus, order.PaymentStatus);
            var notification = new Notification
            {
                UserId = order.UserId,
                Title = "Cập nhật đơn hàng",
                Message = $"Đơn hàng {order.OrderNumber} của bạn {statusMessage}",
                Type = GetNotificationType(order.OrderStatus),
                OrderId = order.Id,
                CreatedAt = DateTime.UtcNow
            };
            
            _context.Notifications.Add(notification);
            await _context.SaveChangesAsync();
            
            // Gửi notification real-time đến user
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
            
            await _notificationsHub.Clients.Group($"User_{order.UserId}").SendAsync("NewNotification", notificationDto);
            
            if (order.User != null && !string.IsNullOrEmpty(order.User.Email))
            {
                var frontendUrl = _configuration["Frontend:Url"] ?? "http://localhost:3000";
                var encodedOrderId = EncodeOrderId(order.Id);
                var orderLink = $"{frontendUrl}/orders/{encodedOrderId}";
                
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await _emailService.SendOrderStatusUpdateEmailAsync(
                            order.User.Email,
                            order.User.FullName,
                            order.OrderNumber,
                            order.OrderStatus,
                            order.PaymentStatus,
                            order.TotalAmount,
                            orderLink
                        );
                    }
                    catch (Exception ex)
                    {
                        var logger = HttpContext.RequestServices.GetRequiredService<ILogger<OrdersController>>();
                        logger.LogError(ex, "Lỗi khi gửi email cập nhật đơn hàng đến {Email}", order.User.Email);
                    }
                });
            }
        }
        
        return Ok(orderDto);
    }
    
    private string GetStatusMessage(string orderStatus, string paymentStatus)
    {
        var messages = new List<string>();

        if (orderStatus == "Confirmed")
        {
            messages.Add("đã được xác nhận");
        }
        else if (orderStatus == "Pending")
        {
            messages.Add("đang chờ xử lý");
        }
        else if (orderStatus == "Processing")
        {
            messages.Add("đang xử lý");
        }
        else if (orderStatus == "Shipped")
        {
            messages.Add("đang được giao đi");
        }
        else if (orderStatus == "Delivered")
        {
            messages.Add("đã được giao");
        }
        else if (orderStatus == "Completed")
        {
            messages.Add("đã hoàn thành");
        }
        else if (orderStatus == "Cancelled")
        {
            messages.Add("Đã hủy");
        }
        
        return string.Join(", ", messages);
    }
    
    private string GetNotificationType(string orderStatus)
    {
        return orderStatus switch
        {
            "Completed" or "Delivered" => "Success",
            "Cancelled" => "Error",
            "Shipped" or "Processing" => "Info",
            _ => "Info"
        };
    }

    [HttpPost("{id}/cancel")]
    public async Task<ActionResult<OrderDto>> CancelOrder(int id)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var isAdmin = User.IsInRole("Admin") || User.IsInRole("Staff");

        var order = await _context.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null)
        {
            return NotFound();
        }

        if (!isAdmin && order.UserId != userId)
        {
            return Forbid();
        }

        if (order.OrderStatus == "Cancelled" || order.OrderStatus == "Completed")
        {
            return BadRequest(new { message = "Không thể hủy đơn hàng này" });
        }

        foreach (var item in order.Items!)
        {
            var variant = await _context.ProductVariants
                .Include(v => v.VariantSizes)
                .FirstOrDefaultAsync(v => v.Id == item.ProductVariantId);
            if (variant != null)
            {
                var variantSize = variant.VariantSizes?.FirstOrDefault(vs => vs.SizeId == item.SizeId);
                if (variantSize != null)
                {
                    variantSize.Stock += item.Quantity;
                }
            }
        }

        order.OrderStatus = "Cancelled";
        order.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        var orderDto = await GetOrderDto(id);
        return Ok(orderDto);
    }

    private async Task NotifyAdminsNewOrder(OrderDto orderDto)
    {
        // Lấy danh sách tất cả Admin và Staff
        var adminUsers = await _context.Users
            .Where(u => (u.Role == "Admin" || u.Role == "Staff") && u.IsActive)
            .ToListAsync();

        // Tạo notification cho mỗi admin/staff
        var notifications = new List<Notification>();
        foreach (var admin in adminUsers)
        {
            var notification = new Notification
            {
                UserId = admin.Id,
                Title = "Đơn hàng mới",
                Message = $"Đơn hàng {orderDto.OrderNumber} - {orderDto.UserName} - {orderDto.TotalAmount:N0} VNĐ",
                Type = "Info",
                OrderId = orderDto.Id,
                CreatedAt = DateTime.UtcNow
            };
            notifications.Add(notification);
        }

        if (notifications.Any())
        {
            _context.Notifications.AddRange(notifications);
            await _context.SaveChangesAsync();

            // Gửi SignalR notification cho từng admin/staff
            foreach (var notification in notifications)
            {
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

                await _notificationsHub.Clients.Group($"User_{notification.UserId}").SendAsync("NewNotification", notificationDto);
            }
        }
    }

    private async Task<OrderDto> GetOrderDto(int orderId)
    {
        var order = await _context.Orders
            .Include(o => o.User)
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order == null)
        {
            throw new InvalidOperationException($"Order with id {orderId} not found");
        }

        // Convert UTC to Vietnam timezone (UTC+7)
        var vietnamTimeZone = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
        var vietnamTime = TimeZoneInfo.ConvertTimeFromUtc(order.CreatedAt, vietnamTimeZone);

        return new OrderDto
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            UserId = order.UserId,
            UserName = order.User?.FullName ?? "",
            TotalAmount = order.TotalAmount,
            PaymentMethod = order.PaymentMethod,
            PaymentStatus = order.PaymentStatus,
            OrderStatus = order.OrderStatus,
            ShippingAddress = order.ShippingAddress,
            Phone = order.Phone,
            Notes = order.Notes,
            CreatedAt = vietnamTime,
            Items = order.Items?.Select(i => new OrderItemDto
            {
                Id = i.Id,
                ProductId = i.ProductId,
                ProductName = i.ProductName,
                ColorName = i.ColorName,
                SizeName = i.SizeName,
                Price = i.Price,
                Quantity = i.Quantity,
                SubTotal = i.SubTotal
            }).ToList()
        };
    }

    private string EncodeOrderId(int id)
    {
        // Encode order ID similar to frontend: ord_{id}_{timestamp}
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


