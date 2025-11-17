import jsPDF from 'jspdf';
import html2canvas from 'html2canvas';
import { Order } from '../services/orderService';

export const generateInvoicePDF = async (order: Order) => {
  // Helper function to format price
  const formatPrice = (price: number) => {
    return new Intl.NumberFormat('vi-VN', {
      style: 'currency',
      currency: 'VND',
    }).format(price);
  };

  // Helper function to format date
  const formatDate = (dateString: string) => {
    const date = new Date(dateString);
    return new Intl.DateTimeFormat('vi-VN', {
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
      hour: '2-digit',
      minute: '2-digit',
      timeZone: 'Asia/Ho_Chi_Minh',
    }).format(date);
  };

  // Create a temporary HTML element for the invoice
  const invoiceDiv = document.createElement('div');
  invoiceDiv.style.width = '210mm';
  invoiceDiv.style.padding = '20mm';
  invoiceDiv.style.fontFamily = 'Arial, sans-serif';
  invoiceDiv.style.backgroundColor = 'white';
  invoiceDiv.style.color = 'black';
  invoiceDiv.style.position = 'absolute';
  invoiceDiv.style.left = '-9999px';
  invoiceDiv.style.top = '0';

  // Build HTML content
  invoiceDiv.innerHTML = `
    <div style="text-align: center; margin-bottom: 30px;">
      <h1 style="color: #4F46E5; font-size: 28px; font-weight: bold; margin: 0 0 10px 0;">HÓA ĐƠN BÁN HÀNG</h1>
      <div style="font-size: 16px; font-weight: bold; margin-bottom: 5px;">HoodLab</div>
      <div style="font-size: 12px; color: #666; margin-bottom: 3px;">Địa chỉ: 123 Đường ABC, Quận XYZ, TP.HCM</div>
      <div style="font-size: 12px; color: #666; margin-bottom: 3px;">Điện thoại: 0123 456 789 | Email: info@hoodlab.com</div>
    </div>

    <hr style="border: none; border-top: 1px solid #ddd; margin: 20px 0;">

    <div style="margin-bottom: 20px;">
      <h2 style="font-size: 14px; font-weight: bold; margin-bottom: 10px; color: #333;">Thông tin đơn hàng</h2>
      <table style="width: 100%; font-size: 11px;">
        <tr>
          <td style="width: 150px; font-weight: bold; padding: 3px 0;">Mã đơn hàng:</td>
          <td style="padding: 3px 0;">${order.orderNumber}</td>
        </tr>
        <tr>
          <td style="font-weight: bold; padding: 3px 0;">Ngày đặt:</td>
          <td style="padding: 3px 0;">${formatDate(order.createdAt)}</td>
        </tr>
        <tr>
          <td style="font-weight: bold; padding: 3px 0;">Phương thức thanh toán:</td>
          <td style="padding: 3px 0;">${order.paymentMethod === 'VNPAY' ? 'VNPay' : 'Thanh toán khi nhận hàng'}</td>
        </tr>
        <tr>
          <td style="font-weight: bold; padding: 3px 0;">Trạng thái:</td>
          <td style="padding: 3px 0;">${order.orderStatus === 'Completed' ? 'Hoàn thành' : order.orderStatus}</td>
        </tr>
      </table>
    </div>

    <hr style="border: none; border-top: 1px solid #ddd; margin: 20px 0;">

    <div style="margin-bottom: 20px;">
      <h2 style="font-size: 14px; font-weight: bold; margin-bottom: 10px; color: #333;">Thông tin khách hàng</h2>
      <table style="width: 100%; font-size: 11px;">
        <tr>
          <td style="width: 150px; font-weight: bold; padding: 3px 0;">Tên khách hàng:</td>
          <td style="padding: 3px 0;">${order.userName || 'N/A'}</td>
        </tr>
        <tr>
          <td style="font-weight: bold; padding: 3px 0;">Số điện thoại:</td>
          <td style="padding: 3px 0;">${order.phone || 'N/A'}</td>
        </tr>
        <tr>
          <td style="font-weight: bold; padding: 3px 0; vertical-align: top;">Địa chỉ giao hàng:</td>
          <td style="padding: 3px 0;">${order.shippingAddress || 'N/A'}</td>
        </tr>
      </table>
    </div>

    <hr style="border: none; border-top: 1px solid #ddd; margin: 20px 0;">

    <div style="margin-bottom: 20px;">
      <h2 style="font-size: 14px; font-weight: bold; margin-bottom: 10px; color: #333;">Chi tiết sản phẩm</h2>
      <table style="width: 100%; border-collapse: collapse; font-size: 11px;">
        <thead>
          <tr style="background-color: #4F46E5; color: white;">
            <th style="padding: 8px; text-align: left; font-weight: bold; width: 40px;">STT</th>
            <th style="padding: 8px; text-align: left; font-weight: bold;">Sản phẩm</th>
            <th style="padding: 8px; text-align: center; font-weight: bold; width: 50px;">SL</th>
            <th style="padding: 8px; text-align: right; font-weight: bold; width: 100px;">Thành tiền</th>
          </tr>
        </thead>
        <tbody>
          ${order.items && order.items.length > 0
            ? order.items
                .map(
                  (item, index) => `
            <tr style="border-bottom: 1px solid #eee;">
              <td style="padding: 8px;">${index + 1}</td>
              <td style="padding: 8px;">${item.productName}${item.colorName ? ` - ${item.colorName}` : ''}${item.sizeName ? ` - Size ${item.sizeName}` : ''}</td>
              <td style="padding: 8px; text-align: center;">${item.quantity}</td>
              <td style="padding: 8px; text-align: right;">${formatPrice(item.subTotal)}</td>
            </tr>
          `
                )
                .join('')
            : '<tr><td colspan="4" style="padding: 8px; text-align: center;">Không có sản phẩm</td></tr>'}
        </tbody>
      </table>
    </div>

    <hr style="border: none; border-top: 1px solid #ddd; margin: 20px 0;">

    <div style="text-align: right; margin-bottom: 20px;">
      <div style="font-size: 13px; font-weight: bold;">Tổng cộng: ${formatPrice(order.totalAmount)}</div>
    </div>

    ${order.notes ? `
    <div style="margin-bottom: 20px;">
      <div style="font-size: 11px; font-style: italic; margin-bottom: 5px;">Ghi chú:</div>
      <div style="font-size: 11px; color: #666;">${order.notes}</div>
    </div>
    ` : ''}

    <div style="text-align: center; margin-top: 40px; font-size: 10px; color: #888; font-style: italic;">
      <div>Cảm ơn quý khách đã sử dụng dịch vụ của chúng tôi!</div>
      <div style="margin-top: 5px;">Hóa đơn được tạo tự động từ hệ thống HoodLab</div>
    </div>
  `;

  // Append to body temporarily
  document.body.appendChild(invoiceDiv);

  try {
    // Convert HTML to canvas
    const canvas = await html2canvas(invoiceDiv, {
      scale: 2,
      useCORS: true,
      logging: false,
      backgroundColor: '#ffffff',
    });

    // Convert canvas to PDF
    const imgData = canvas.toDataURL('image/png');
    const pdf = new jsPDF('p', 'mm', 'a4');
    const imgWidth = 210; // A4 width in mm
    const pageHeight = 297; // A4 height in mm
    const imgHeight = (canvas.height * imgWidth) / canvas.width;
    let heightLeft = imgHeight;

    let position = 0;

    pdf.addImage(imgData, 'PNG', 0, position, imgWidth, imgHeight);
    heightLeft -= pageHeight;

    while (heightLeft >= 0) {
      position = heightLeft - imgHeight;
      pdf.addPage();
      pdf.addImage(imgData, 'PNG', 0, position, imgWidth, imgHeight);
      heightLeft -= pageHeight;
    }

    // Save the PDF
    const fileName = `HoaDon_${order.orderNumber}_${new Date().toISOString().split('T')[0]}.pdf`;
    pdf.save(fileName);
  } finally {
    // Remove temporary element
    document.body.removeChild(invoiceDiv);
  }
};

