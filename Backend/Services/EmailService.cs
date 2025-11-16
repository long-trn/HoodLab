using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Configuration;

namespace HoodLab.Api.Services;

public class EmailService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<EmailService> _logger;

    public EmailService(IConfiguration configuration, ILogger<EmailService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<bool> SendPasswordResetEmailAsync(string email, string resetToken, string resetLink)
    {
        try
        {
            var smtpHost = _configuration["Email:SmtpHost"];
            var smtpPort = _configuration.GetValue<int>("Email:SmtpPort", 587);
            var smtpUsername = _configuration["Email:SmtpUsername"];
            var smtpPassword = _configuration["Email:SmtpPassword"];
            var fromEmail = _configuration["Email:FromEmail"] ?? "noreply@hoodlab.com";
            var fromName = _configuration["Email:FromName"] ?? "HoodLab";

            // If email is not configured, just log it (for development)
            if (string.IsNullOrEmpty(smtpHost) || string.IsNullOrEmpty(smtpUsername))
            {
                _logger.LogWarning("⚠️ Email không được cấu hình. Token reset password: {Token}", resetToken);
                _logger.LogWarning("⚠️ Link reset password: {Link}", resetLink);
                return false; // Return false to indicate email was not sent
            }

            using var client = new SmtpClient(smtpHost, smtpPort)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(smtpUsername, smtpPassword)
            };

            var message = new MailMessage
            {
                From = new MailAddress(fromEmail, fromName),
                Subject = "Đặt lại mật khẩu - HoodLab",
                Body = $@"
                    <html>
                    <body>
                        <h2>Yêu cầu đặt lại mật khẩu</h2>
                        <p>Xin chào,</p>
                        <p>Bạn đã yêu cầu đặt lại mật khẩu cho tài khoản của mình.</p>
                        <p>Vui lòng click vào link sau để đặt lại mật khẩu:</p>
                        <p><a href=""{resetLink}"" style=""background-color: #4F46E5; color: white; padding: 10px 20px; text-decoration: none; border-radius: 5px;"">Đặt lại mật khẩu</a></p>
                        <p>Hoặc copy link sau vào trình duyệt:</p>
                        <p>{resetLink}</p>
                        <p>Link này sẽ hết hạn sau 1 giờ.</p>
                        <p>Nếu bạn không yêu cầu đặt lại mật khẩu, vui lòng bỏ qua email này.</p>
                        <br>
                        <p>Trân trọng,<br>Đội ngũ HoodLab</p>
                    </body>
                    </html>",
                IsBodyHtml = true
            };

            message.To.Add(email);

            await client.SendMailAsync(message);
            _logger.LogInformation("Email reset password đã được gửi đến {Email}", email);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi gửi email reset password đến {Email}", email);
            // Log the token for development purposes
            _logger.LogWarning("Token reset password (development): {Token}", resetToken);
            _logger.LogWarning("Link reset password (development): {Link}", resetLink);
            return false;
        }
    }

    public async Task<bool> SendOrderStatusUpdateEmailAsync(string email, string customerName, string orderNumber, string orderStatus, string paymentStatus, decimal totalAmount, string? orderLink = null)
    {
        try
        {
            var smtpHost = _configuration["Email:SmtpHost"];
            var smtpPort = _configuration.GetValue<int>("Email:SmtpPort", 587);
            var smtpUsername = _configuration["Email:SmtpUsername"];
            var smtpPassword = _configuration["Email:SmtpPassword"];
            var fromEmail = _configuration["Email:FromEmail"] ?? "noreply@hoodlab.com";
            var fromName = _configuration["Email:FromName"] ?? "HoodLab";
            var frontendUrl = _configuration["Frontend:Url"] ?? "http://localhost:3000";

            // If email is not configured, just log it (for development)
            if (string.IsNullOrEmpty(smtpHost) || string.IsNullOrEmpty(smtpUsername))
            {
                _logger.LogWarning("⚠️ Email không được cấu hình. Thông báo cập nhật đơn hàng {OrderNumber} - Trạng thái: {OrderStatus}", orderNumber, orderStatus);
                return false;
            }

            var statusMessage = GetOrderStatusMessage(orderStatus, paymentStatus);
            var statusColor = GetOrderStatusColor(orderStatus);

            using var client = new SmtpClient(smtpHost, smtpPort)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(smtpUsername, smtpPassword)
            };

            var emailBody = $@"
                <html>
                <body style=""font-family: Arial, sans-serif; line-height: 1.6; color: #333;"">
                    <div style=""max-width: 600px; margin: 0 auto; padding: 20px;"">
                        <h2 style=""color: #4F46E5;"">Cập nhật đơn hàng - HoodLab</h2>
                        <p>Xin chào <strong>{customerName}</strong>,</p>
                        <p>Đơn hàng của bạn đã được cập nhật trạng thái:</p>
                        <div style=""background-color: #f9fafb; padding: 20px; border-radius: 8px; margin: 20px 0;"">
                            <p style=""margin: 5px 0;""><strong>Mã đơn hàng:</strong> {orderNumber}</p>
                            <p style=""margin: 5px 0;""><strong>Trạng thái:</strong> <span style=""color: {statusColor}; font-weight: bold;"">{statusMessage}</span></p>
                            <p style=""margin: 5px 0;""><strong>Tổng tiền:</strong> {totalAmount:N0} VNĐ</p>
                        </div>
                        {(orderLink != null ? $@"
                        <p style=""text-align: center; margin: 30px 0;"">
                            <a href=""{orderLink}"" style=""background-color: #4F46E5; color: white; padding: 12px 24px; text-decoration: none; border-radius: 5px; display: inline-block;"">Xem chi tiết đơn hàng</a>
                        </p>
                        " : "")}
                        <p>Cảm ơn bạn đã sử dụng dịch vụ của chúng tôi!</p>
                        <br>
                        <p>Trân trọng,<br>Đội ngũ HoodLab</p>
                    </div>
                </body>
                </html>";

            var message = new MailMessage
            {
                From = new MailAddress(fromEmail, fromName),
                Subject = $"Cập nhật đơn hàng {orderNumber} - HoodLab",
                Body = emailBody,
                IsBodyHtml = true
            };

            message.To.Add(email);

            await client.SendMailAsync(message);
            _logger.LogInformation("Email cập nhật đơn hàng đã được gửi đến {Email} cho đơn hàng {OrderNumber}", email, orderNumber);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi gửi email cập nhật đơn hàng đến {Email} cho đơn hàng {OrderNumber}", email, orderNumber);
            return false;
        }
    }

    private string GetOrderStatusMessage(string orderStatus, string paymentStatus)
    {
        var messages = new List<string>();

        if (orderStatus == "Confirmed")
        {
            messages.Add("Đã được xác nhận");
        }
        else if (orderStatus == "Pending")
        {
            messages.Add("Đang chờ xử lý");
        }
        else if (orderStatus == "Processing")
        {
            messages.Add("Đang xử lý");
        }
        else if (orderStatus == "Shipped")
        {
            messages.Add("Đang được giao đi");
        }
        else if (orderStatus == "Delivered")
        {
            messages.Add("Đã được giao");
        }
        else if (orderStatus == "Completed")
        {
            messages.Add("Đã hoàn thành");
        }
        else if (orderStatus == "Cancelled")
        {
            messages.Add("Đã hủy");
        }
        
        
        return string.Join(", ", messages);
    }

    private string GetOrderStatusColor(string orderStatus)
    {
        return orderStatus switch
        {
            "Completed" or "Delivered" => "#10b981", // Green
            "Cancelled" => "#ef4444", // Red
            "Shipped" or "Processing" => "#3b82f6", // Blue
            _ => "#6b7280" // Gray
        };
    }

    public async Task<bool> SendReturnApprovalEmailAsync(string email, string customerName, string orderNumber, decimal refundAmount, string returnShopAddress, string? orderLink = null)
    {
        try
        {
            var smtpHost = _configuration["Email:SmtpHost"];
            var smtpPort = _configuration.GetValue<int>("Email:SmtpPort", 587);
            var smtpUsername = _configuration["Email:SmtpUsername"];
            var smtpPassword = _configuration["Email:SmtpPassword"];
            var fromEmail = _configuration["Email:FromEmail"] ?? "noreply@hoodlab.com";
            var fromName = _configuration["Email:FromName"] ?? "HoodLab";
            var frontendUrl = _configuration["Frontend:Url"] ?? "http://localhost:3000";

            // If email is not configured, just log it (for development)
            if (string.IsNullOrEmpty(smtpHost) || string.IsNullOrEmpty(smtpUsername))
            {
                _logger.LogWarning("⚠️ Email không được cấu hình. Email xin lỗi và hướng dẫn hoàn hàng cho đơn hàng {OrderNumber}", orderNumber);
                return false;
            }

            using var client = new SmtpClient(smtpHost, smtpPort)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(smtpUsername, smtpPassword)
            };

            var emailBody = $@"
                <html>
                <body style=""font-family: Arial, sans-serif; line-height: 1.6; color: #333;"">
                    <div style=""max-width: 600px; margin: 0 auto; padding: 20px;"">
                        <h2 style=""color: #4F46E5;"">Yêu cầu hoàn hàng đã được duyệt - HoodLab</h2>
                        <p>Xin chào <strong>{customerName}</strong>,</p>
                        <p>Chúng tôi xin chân thành xin lỗi vì sự bất tiện này. Yêu cầu hoàn hàng của bạn đã được duyệt.</p>
                        
                        <div style=""background-color: #f9fafb; padding: 20px; border-radius: 8px; margin: 20px 0;"">
                            <p style=""margin: 5px 0;""><strong>Mã đơn hàng:</strong> {orderNumber}</p>
                            <p style=""margin: 5px 0;""><strong>Số tiền hoàn:</strong> {refundAmount:N0} VNĐ</p>
                        </div>

                        <div style=""background-color: #fff7ed; border-left: 4px solid #f59e0b; padding: 15px; margin: 20px 0; border-radius: 4px;"">
                            <h3 style=""color: #d97706; margin-top: 0;"">📦 Hướng dẫn gửi lại sản phẩm:</h3>
                            <p style=""margin: 10px 0;""><strong>Vui lòng gửi sản phẩm về địa chỉ sau:</strong></p>
                            <p style=""margin: 10px 0; padding: 10px; background-color: white; border-radius: 4px; font-weight: bold; color: #1f2937;"">
                                {returnShopAddress}
                            </p>
                            <p style=""margin: 10px 0;""><strong>Lưu ý:</strong></p>
                            <ul style=""margin: 10px 0; padding-left: 20px;"">
                                <li>Vui lòng đóng gói sản phẩm cẩn thận, đảm bảo nguyên vẹn như khi nhận hàng</li>
                                <li>Gửi kèm theo đơn hàng gốc (nếu có)</li>
                                <li>Sau khi shop nhận được hàng và kiểm tra, chúng tôi sẽ tiến hành hoàn tiền cho bạn</li>
                                <li>Thời gian xử lý hoàn tiền: 3-5 ngày làm việc sau khi nhận được hàng</li>
                            </ul>
                        </div>

                        {(orderLink != null ? $@"
                        <p style=""text-align: center; margin: 30px 0;"">
                            <a href=""{orderLink}"" style=""background-color: #4F46E5; color: white; padding: 12px 24px; text-decoration: none; border-radius: 5px; display: inline-block;"">Xem chi tiết đơn hàng</a>
                        </p>
                        " : "")}
                        
                        <p>Nếu bạn có bất kỳ thắc mắc nào, vui lòng liên hệ với chúng tôi qua email hoặc hotline.</p>
                        <p>Một lần nữa, chúng tôi xin lỗi vì sự bất tiện này và cảm ơn bạn đã tin tưởng HoodLab.</p>
                        <br>
                        <p>Trân trọng,<br>Đội ngũ HoodLab</p>
                    </div>
                </body>
                </html>";

            var message = new MailMessage
            {
                From = new MailAddress(fromEmail, fromName),
                Subject = $"Yêu cầu hoàn hàng đã được duyệt - Đơn hàng {orderNumber}",
                Body = emailBody,
                IsBodyHtml = true
            };

            message.To.Add(email);

            await client.SendMailAsync(message);
            _logger.LogInformation("Email xin lỗi và hướng dẫn hoàn hàng đã được gửi đến {Email} cho đơn hàng {OrderNumber}", email, orderNumber);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi gửi email xin lỗi và hướng dẫn hoàn hàng đến {Email} cho đơn hàng {OrderNumber}", email, orderNumber);
            return false;
        }
    }

    public async Task<bool> SendReturnRejectionEmailAsync(string email, string customerName, string orderNumber, string rejectionReason, string? orderLink = null)
    {
        try
        {
            var smtpHost = _configuration["Email:SmtpHost"];
            var smtpPort = _configuration.GetValue<int>("Email:SmtpPort", 587);
            var smtpUsername = _configuration["Email:SmtpUsername"];
            var smtpPassword = _configuration["Email:SmtpPassword"];
            var fromEmail = _configuration["Email:FromEmail"] ?? "noreply@hoodlab.com";
            var fromName = _configuration["Email:FromName"] ?? "HoodLab";
            var frontendUrl = _configuration["Frontend:Url"] ?? "http://localhost:3000";

            // If email is not configured, just log it (for development)
            if (string.IsNullOrEmpty(smtpHost) || string.IsNullOrEmpty(smtpUsername))
            {
                _logger.LogWarning("⚠️ Email không được cấu hình. Email từ chối hoàn hàng cho đơn hàng {OrderNumber}", orderNumber);
                return false;
            }

            using var client = new SmtpClient(smtpHost, smtpPort)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(smtpUsername, smtpPassword)
            };

            var emailBody = $@"
                <html>
                <body style=""font-family: Arial, sans-serif; line-height: 1.6; color: #333;"">
                    <div style=""max-width: 600px; margin: 0 auto; padding: 20px;"">
                        <h2 style=""color: #4F46E5;"">Yêu cầu hoàn hàng đã bị từ chối - HoodLab</h2>
                        <p>Xin chào <strong>{customerName}</strong>,</p>
                        <p>Chúng tôi rất tiếc phải thông báo rằng yêu cầu hoàn hàng của bạn đã bị từ chối.</p>
                        
                        <div style=""background-color: #f9fafb; padding: 20px; border-radius: 8px; margin: 20px 0;"">
                            <p style=""margin: 5px 0;""><strong>Mã đơn hàng:</strong> {orderNumber}</p>
                        </div>

                        <div style=""background-color: #fef2f2; border-left: 4px solid #ef4444; padding: 15px; margin: 20px 0; border-radius: 4px;"">
                            <h3 style=""color: #dc2626; margin-top: 0;"">❌ Lý do từ chối:</h3>
                            <p style=""margin: 10px 0; padding: 10px; background-color: white; border-radius: 4px; font-weight: bold; color: #1f2937;"">
                                {rejectionReason}
                            </p>
                        </div>

                        <div style=""background-color: #fffbeb; border-left: 4px solid #f59e0b; padding: 15px; margin: 20px 0; border-radius: 4px;"">
                            <p style=""margin: 10px 0;""><strong>Lưu ý:</strong></p>
                            <ul style=""margin: 10px 0; padding-left: 20px;"">
                                <li>Nếu bạn có bất kỳ thắc mắc nào về quyết định này, vui lòng liên hệ với chúng tôi</li>
                                <li>Chúng tôi luôn sẵn sàng hỗ trợ và giải đáp mọi thắc mắc của bạn</li>
                                <li>Bạn có thể xem lại chi tiết đơn hàng và yêu cầu hoàn hàng trong tài khoản của mình</li>
                            </ul>
                        </div>

                        {(orderLink != null ? $@"
                        <p style=""text-align: center; margin: 30px 0;"">
                            <a href=""{orderLink}"" style=""background-color: #4F46E5; color: white; padding: 12px 24px; text-decoration: none; border-radius: 5px; display: inline-block;"">Xem chi tiết đơn hàng</a>
                        </p>
                        " : "")}
                        
                        <p>Nếu bạn có bất kỳ thắc mắc nào, vui lòng liên hệ với chúng tôi qua email hoặc hotline.</p>
                        <p>Cảm ơn bạn đã tin tưởng HoodLab.</p>
                        <br>
                        <p>Trân trọng,<br>Đội ngũ HoodLab</p>
                    </div>
                </body>
                </html>";

            var message = new MailMessage
            {
                From = new MailAddress(fromEmail, fromName),
                Subject = $"Yêu cầu hoàn hàng đã bị từ chối - Đơn hàng {orderNumber}",
                Body = emailBody,
                IsBodyHtml = true
            };

            message.To.Add(email);

            await client.SendMailAsync(message);
            _logger.LogInformation("Email từ chối hoàn hàng đã được gửi đến {Email} cho đơn hàng {OrderNumber}", email, orderNumber);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi gửi email từ chối hoàn hàng đến {Email} cho đơn hàng {OrderNumber}", email, orderNumber);
            return false;
        }
    }
}

