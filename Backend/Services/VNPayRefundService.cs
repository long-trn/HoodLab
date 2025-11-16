using System.Net;
using System.Text;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HoodLab.Api.Services;

public class VNPayRefundService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<VNPayRefundService> _logger;
    private readonly string _apiUrl;
    private readonly string _hashSecret;
    private readonly string _tmnCode;

    public VNPayRefundService(IConfiguration configuration, ILogger<VNPayRefundService> logger)
    {
        _configuration = configuration;
        _logger = logger;
        _apiUrl = configuration["VNPay:ApiUrl"] ?? "https://sandbox.vnpayment.vn/merchant_webapi/api/transaction";
        _hashSecret = configuration["VNPay:HashSecret"] ?? "";
        _tmnCode = configuration["VNPay:TmnCode"] ?? "";
    }

    public async Task<VNPayRefundResponse> RefundAsync(VNPayRefundRequest request)
    {
        // Tạo RequestId duy nhất
        var vnp_RequestId = DateTime.Now.Ticks.ToString();
        var vnp_Version = "2.1.0";
        var vnp_Command = "refund";
        var vnp_TransactionType = request.TransactionType; // "02" hoặc "03"
        var vnp_TxnRef = request.OrderId; // Mã đơn hàng gốc
        var vnp_Amount = (long)(request.Amount * 100); // Chuyển VNĐ sang xu
        var vnp_TransactionNo = request.TransactionNo ?? "";
        var vnp_TransactionDate = request.TransactionDate.ToString("yyyyMMddHHmmss");
        var vnp_CreateBy = request.CreateBy;
        var vnp_CreateDate = DateTime.Now.ToString("yyyyMMddHHmmss");
        var vnp_IpAddr = GetIpAddress();
        var vnp_OrderInfo = $"Hoan tien giao dich: {request.OrderId}";

        // Tạo chuỗi ký theo format: vnp_RequestId|vnp_Version|vnp_Command|vnp_TmnCode|vnp_TransactionType|vnp_TxnRef|vnp_Amount|vnp_TransactionNo|vnp_TransactionDate|vnp_CreateBy|vnp_CreateDate|vnp_IpAddr|vnp_OrderInfo
        var signData = $"{vnp_RequestId}|{vnp_Version}|{vnp_Command}|{_tmnCode}|{vnp_TransactionType}|{vnp_TxnRef}|{vnp_Amount}|{vnp_TransactionNo}|{vnp_TransactionDate}|{vnp_CreateBy}|{vnp_CreateDate}|{vnp_IpAddr}|{vnp_OrderInfo}";
        
        // Tạo chữ ký
        var vnp_SecureHash = HmacSHA512(_hashSecret, signData);

        // Tạo request body
        var refundData = new
        {
            vnp_RequestId = vnp_RequestId,
            vnp_Version = vnp_Version,
            vnp_Command = vnp_Command,
            vnp_TmnCode = _tmnCode,
            vnp_TransactionType = vnp_TransactionType,
            vnp_TxnRef = vnp_TxnRef,
            vnp_Amount = vnp_Amount,
            vnp_OrderInfo = vnp_OrderInfo,
            vnp_TransactionNo = vnp_TransactionNo,
            vnp_TransactionDate = vnp_TransactionDate,
            vnp_CreateBy = vnp_CreateBy,
            vnp_CreateDate = vnp_CreateDate,
            vnp_IpAddr = vnp_IpAddr,
            vnp_SecureHash = vnp_SecureHash
        };

        var jsonData = JsonSerializer.Serialize(refundData);

        try
        {
            _logger.LogInformation("VNPay Refund Request: {Request}", jsonData);

            // Gửi request đến VNPay API
            var httpWebRequest = (HttpWebRequest)WebRequest.Create(_apiUrl);
            httpWebRequest.ContentType = "application/json";
            httpWebRequest.Method = "POST";

            using (var streamWriter = new StreamWriter(httpWebRequest.GetRequestStream()))
            {
                await streamWriter.WriteAsync(jsonData);
            }

            var httpResponse = (HttpWebResponse)await httpWebRequest.GetResponseAsync();
            string responseData;
            using (var streamReader = new StreamReader(httpResponse.GetResponseStream()))
            {
                responseData = await streamReader.ReadToEndAsync();
            }

            _logger.LogInformation("VNPay Refund Response: {Response}", responseData);

            // Parse response
            var response = JsonSerializer.Deserialize<VNPayRefundResponse>(responseData, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            return response ?? new VNPayRefundResponse
            {
                vnp_ResponseCode = "99",
                vnp_Message = "Không thể parse response từ VNPay"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling VNPay Refund API");
            return new VNPayRefundResponse
            {
                vnp_ResponseCode = "99",
                vnp_Message = $"Lỗi khi gọi API VNPay: {ex.Message}"
            };
        }
    }

    private string HmacSHA512(string key, string inputData)
    {
        var hash = new StringBuilder();
        byte[] keyBytes = Encoding.UTF8.GetBytes(key);
        byte[] inputBytes = Encoding.UTF8.GetBytes(inputData);

        using (var hmac = new HMACSHA512(keyBytes))
        {
            byte[] hashValue = hmac.ComputeHash(inputBytes);
            foreach (var theByte in hashValue)
            {
                hash.Append(theByte.ToString("x2"));
            }
        }

        return hash.ToString();
    }

    private string GetIpAddress()
    {
        try
        {
            // Trong môi trường production, có thể lấy từ HttpContext
            return "127.0.0.1"; // Tạm thời return localhost
        }
        catch
        {
            return "127.0.0.1";
        }
    }
}

public class VNPayRefundRequest
{
    public string OrderId { get; set; } = string.Empty; // Mã đơn hàng gốc (vnp_TxnRef)
    public decimal Amount { get; set; } // Số tiền hoàn (VNĐ)
    public string TransactionType { get; set; } = "02"; // "02" (toàn phần) hoặc "03" (một phần)
    public DateTime TransactionDate { get; set; } // Ngày giao dịch gốc
    public string CreateBy { get; set; } = string.Empty; // User tạo yêu cầu
    public string? TransactionNo { get; set; } // Mã giao dịch VNPay (nếu có)
}

public class VNPayRefundResponse
{
    public string? vnp_ResponseId { get; set; }
    public string? vnp_Command { get; set; }
    public string? vnp_ResponseCode { get; set; } // "00" = thành công
    public string? vnp_Message { get; set; }
    public string? vnp_TxnRef { get; set; }
    public string? vnp_Amount { get; set; }
    public string? vnp_TransactionNo { get; set; }
    public string? vnp_TransactionDate { get; set; }
    public string? vnp_TransactionType { get; set; }
    public string? vnp_SecureHash { get; set; }
}

