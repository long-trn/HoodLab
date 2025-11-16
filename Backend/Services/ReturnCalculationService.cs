using Microsoft.EntityFrameworkCore;
using HoodLab.Api.Data;
using HoodLab.Api.Models;

namespace HoodLab.Api.Services;

public class ReturnCalculationService
{
    private readonly ApplicationDbContext _context;

    public ReturnCalculationService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<decimal> CalculateRefundAmountAsync(int orderId, List<ReturnRequestItemRequest> returnItems)
    {
        var order = await _context.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order == null)
        {
            throw new Exception("Order not found");
        }

        decimal totalRefundAmount = 0;

        foreach (var returnItem in returnItems)
        {
            var orderItem = order.Items?.FirstOrDefault(oi => oi.Id == returnItem.OrderItemId);
            if (orderItem == null)
            {
                continue;
            }

            // Kiểm tra số lượng hoàn không vượt quá số lượng đã mua
            if (returnItem.Quantity > orderItem.Quantity)
            {
                throw new Exception($"Số lượng hoàn ({returnItem.Quantity}) vượt quá số lượng đã mua ({orderItem.Quantity}) cho sản phẩm {orderItem.ProductName}");
            }

            // Tính số tiền hoàn cho item này
            var itemRefundAmount = (orderItem.Price * returnItem.Quantity);
            totalRefundAmount += itemRefundAmount;
        }

        // Chính sách: Chỉ hoàn phí ship khi hoàn toàn bộ đơn hàng
        // Nếu hoàn một phần thì không hoàn phí ship
        // (Có thể điều chỉnh chính sách này sau)

        return totalRefundAmount;
    }

    public async Task<bool> CanReturnOrderAsync(int orderId)
    {
        var order = await _context.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order == null)
        {
            return false;
        }

        // Kiểm tra điều kiện hoàn hàng
        // 1. Đơn hàng phải đã được giao (Delivered hoặc Completed)
        if (order.OrderStatus != "Delivered" && order.OrderStatus != "Completed")
        {
            return false;
        }

        // 2. Đơn hàng phải đã được thanh toán
        if (order.PaymentStatus != "Paid")
        {
            return false;
        }

        // 3. Kiểm tra thời gian: trong vòng 7 ngày kể từ ngày giao hàng
        // Tạm thời kiểm tra từ CreatedAt (sẽ cần thêm field DeliveredAt sau)
        var daysSinceOrder = (DateTime.UtcNow - order.CreatedAt).TotalDays;
        if (daysSinceOrder > 7)
        {
            return false;
        }

        // 4. Kiểm tra xem đã có yêu cầu hoàn hàng nào đang chờ xử lý chưa
        var pendingReturn = await _context.ReturnRequests
            .AnyAsync(r => r.OrderId == orderId && 
                          (r.ReturnStatus == "ReturnRequested" || r.ReturnStatus == "ReturnApproved" || r.ReturnStatus == "RefundProcessing"));

        if (pendingReturn)
        {
            return false;
        }

        return true;
    }

    public async Task UpdateStockAfterRefundAsync(int returnRequestId)
    {
        var returnRequest = await _context.ReturnRequests
            .Include(r => r.Items!)
                .ThenInclude(ri => ri.OrderItem)
            .FirstOrDefaultAsync(r => r.Id == returnRequestId);

        if (returnRequest == null || returnRequest.Items == null)
        {
            return;
        }

        foreach (var returnItem in returnRequest.Items)
        {
            if (returnItem.OrderItem == null)
            {
                continue;
            }

            // Tìm ProductVariantSize tương ứng
            var variantSize = await _context.ProductVariantSizes
                .FirstOrDefaultAsync(vs => vs.ProductVariantId == returnItem.OrderItem.ProductVariantId &&
                                           vs.SizeId == returnItem.OrderItem.SizeId);

            if (variantSize != null)
            {
                // Cộng lại số lượng vào tồn kho
                variantSize.Stock += returnItem.Quantity;
                await _context.SaveChangesAsync();
            }
        }
    }
}

