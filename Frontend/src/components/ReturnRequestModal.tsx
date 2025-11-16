"use client";

import { useState, useEffect } from "react";
import { FiX, FiImage, FiUpload } from "react-icons/fi";
import { returnService, CreateReturnRequestRequest, ReturnRequestItemRequest } from "../services/returnService";
import { imageService } from "../services/imageService";
import { toast } from "react-toastify";
import { OrderItem } from "../redux/types/orderTypes";

interface ReturnRequestModalProps {
  isOpen: boolean;
  onClose: () => void;
  orderId: number;
  orderItems: OrderItem[];
  onSuccess: () => void;
}

const RETURN_REASONS = [
  "Sản phẩm không đúng mô tả",
  "Sản phẩm bị lỗi/hư hỏng",
  "Sản phẩm không vừa (size/color)",
  "Giao nhầm sản phẩm",
  "Lý do khác",
];

export default function ReturnRequestModal({
  isOpen,
  onClose,
  orderId,
  orderItems,
  onSuccess,
}: ReturnRequestModalProps) {
  const [reason, setReason] = useState("");
  const [reasonDetail, setReasonDetail] = useState("");
  const [selectedItems, setSelectedItems] = useState<{ [key: number]: number }>({});
  const [images, setImages] = useState<File[]>([]);
  const [imagePreviews, setImagePreviews] = useState<string[]>([]);
  const [uploadingImages, setUploadingImages] = useState(false);
  const [submitting, setSubmitting] = useState(false);

  useEffect(() => {
    if (!isOpen) {
      // Reset form when modal closes
      setReason("");
      setReasonDetail("");
      setSelectedItems({});
      setImages([]);
      setImagePreviews([]);
    }
  }, [isOpen]);

  const handleImageSelect = (e: React.ChangeEvent<HTMLInputElement>) => {
    const files = Array.from(e.target.files || []);
    if (files.length === 0) return;

    const remainingSlots = 5 - images.length;
    if (files.length > remainingSlots) {
      toast.warning(`Chỉ có thể thêm tối đa 5 ảnh. Bạn đã chọn ${files.length} ảnh nhưng chỉ còn ${remainingSlots} chỗ trống.`);
      return;
    }

    const validFiles = files.filter((file) => {
      const validTypes = ["image/jpeg", "image/jpg", "image/png", "image/gif", "image/webp"];
      if (!validTypes.includes(file.type)) {
        toast.error(`File ${file.name} không phải là ảnh hợp lệ`);
        return false;
      }
      if (file.size > 5 * 1024 * 1024) {
        toast.error(`File ${file.name} vượt quá 5MB`);
        return false;
      }
      return true;
    });

    setImages((prev) => [...prev, ...validFiles]);

    validFiles.forEach((file) => {
      const reader = new FileReader();
      reader.onloadend = () => {
        setImagePreviews((prev) => [...prev, reader.result as string]);
      };
      reader.readAsDataURL(file);
    });
  };

  const handleRemoveImage = (index: number) => {
    setImages((prev) => prev.filter((_, i) => i !== index));
    setImagePreviews((prev) => prev.filter((_, i) => i !== index));
  };

  const handleItemQuantityChange = (orderItemId: number, maxQuantity: number, value: number) => {
    const quantity = Math.max(0, Math.min(maxQuantity, value));
    if (quantity === 0) {
      const newSelected = { ...selectedItems };
      delete newSelected[orderItemId];
      setSelectedItems(newSelected);
    } else {
      setSelectedItems({ ...selectedItems, [orderItemId]: quantity });
    }
  };

  const handleSubmit = async () => {
    if (!reason) {
      toast.error("Vui lòng chọn lý do hoàn hàng");
      return;
    }

    if (reason === "Lý do khác" && !reasonDetail.trim()) {
      toast.error("Vui lòng nhập chi tiết lý do");
      return;
    }

    const selectedItemsList = Object.entries(selectedItems)
      .filter(([_, quantity]) => quantity > 0)
      .map(([orderItemId, quantity]) => ({
        orderItemId: parseInt(orderItemId),
        quantity,
      }));

    if (selectedItemsList.length === 0) {
      toast.error("Vui lòng chọn ít nhất một sản phẩm để hoàn");
      return;
    }

    setSubmitting(true);

    try {
      // Upload images first
      let imageUrls: string[] = [];
      if (images.length > 0) {
        setUploadingImages(true);
        try {
          const uploadPromises = images.map((file) => imageService.uploadImage(file));
          imageUrls = await Promise.all(uploadPromises);
        } catch (error: any) {
          toast.error("Lỗi khi upload ảnh: " + (error.message || "Vui lòng thử lại"));
          setSubmitting(false);
          setUploadingImages(false);
          return;
        }
        setUploadingImages(false);
      }

      // Create return request
      const request: CreateReturnRequestRequest = {
        orderId,
        reason,
        reasonDetail: reason === "Lý do khác" ? reasonDetail : undefined,
        items: selectedItemsList,
        imageUrls: imageUrls.length > 0 ? imageUrls : undefined,
      };

      await returnService.createReturnRequest(request);
      toast.success("Yêu cầu hoàn hàng đã được gửi thành công!");
      onSuccess();
      onClose();
    } catch (error: any) {
      const errorMessage =
        error.response?.data?.message || error.message || "Lỗi khi tạo yêu cầu hoàn hàng";
      toast.error(errorMessage);
    } finally {
      setSubmitting(false);
    }
  };

  if (!isOpen) return null;

  return (
    <div className="fixed inset-0 bg-black/50 flex items-center justify-center z-50 p-4">
      <div className="bg-white rounded-xl shadow-2xl max-w-3xl w-full max-h-[90vh] overflow-y-auto">
        {/* Header */}
        <div className="sticky top-0 bg-white border-b border-gray-200 px-6 py-4 flex items-center justify-between">
          <h3 className="text-xl font-bold text-gray-900">Yêu cầu hoàn hàng</h3>
          <button
            onClick={onClose}
            className="text-gray-400 hover:text-gray-600 transition-colors"
          >
            <FiX className="w-6 h-6" />
          </button>
        </div>

        {/* Content */}
        <div className="p-6 space-y-6">
          {/* Reason */}
          <div>
            <label className="block text-sm font-medium text-gray-700 mb-2">
              Lý do hoàn hàng <span className="text-red-500">*</span>
            </label>
            <select
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              className="w-full px-4 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-indigo-500 focus:border-indigo-500"
            >
              <option value="">-- Chọn lý do --</option>
              {RETURN_REASONS.map((r) => (
                <option key={r} value={r}>
                  {r}
                </option>
              ))}
            </select>
          </div>

          {/* Reason Detail */}
          {reason === "Lý do khác" && (
            <div>
              <label className="block text-sm font-medium text-gray-700 mb-2">
                Chi tiết lý do <span className="text-red-500">*</span>
              </label>
              <textarea
                value={reasonDetail}
                onChange={(e) => setReasonDetail(e.target.value)}
                rows={4}
                className="w-full px-4 py-2 border border-gray-300 rounded-lg focus:ring-2 focus:ring-indigo-500 focus:border-indigo-500"
                placeholder="Vui lòng mô tả chi tiết lý do hoàn hàng..."
              />
            </div>
          )}

          {/* Items Selection */}
          <div>
            <label className="block text-sm font-medium text-gray-700 mb-3">
              Sản phẩm muốn hoàn <span className="text-red-500">*</span>
            </label>
            <div className="space-y-3 border border-gray-200 rounded-lg p-4 max-h-64 overflow-y-auto">
              {orderItems.map((item) => {
                const selectedQuantity = selectedItems[item.id] || 0;
                return (
                  <div
                    key={item.id}
                    className="flex items-center justify-between p-3 bg-gray-50 rounded-lg"
                  >
                    <div className="flex-1">
                      <p className="font-medium text-gray-900">{item.productName}</p>
                      <p className="text-sm text-gray-600">
                        {item.colorName} - {item.sizeName} (Đã mua: {item.quantity})
                      </p>
                    </div>
                    <div className="flex items-center gap-2 ml-4">
                      <button
                        type="button"
                        onClick={() =>
                          handleItemQuantityChange(item.id, item.quantity, selectedQuantity - 1)
                        }
                        disabled={selectedQuantity === 0}
                        className="w-8 h-8 flex items-center justify-center border border-gray-300 rounded hover:bg-gray-100 disabled:opacity-50 disabled:cursor-not-allowed"
                      >
                        -
                      </button>
                      <input
                        type="number"
                        min="0"
                        max={item.quantity}
                        value={selectedQuantity}
                        onChange={(e) =>
                          handleItemQuantityChange(
                            item.id,
                            item.quantity,
                            parseInt(e.target.value) || 0
                          )
                        }
                        className="w-16 px-2 py-1 text-center border border-gray-300 rounded"
                      />
                      <button
                        type="button"
                        onClick={() =>
                          handleItemQuantityChange(item.id, item.quantity, selectedQuantity + 1)
                        }
                        disabled={selectedQuantity >= item.quantity}
                        className="w-8 h-8 flex items-center justify-center border border-gray-300 rounded hover:bg-gray-100 disabled:opacity-50 disabled:cursor-not-allowed"
                      >
                        +
                      </button>
                    </div>
                  </div>
                );
              })}
            </div>
          </div>

          {/* Image Upload */}
          <div>
            <label className="block text-sm font-medium text-gray-700 mb-2">
              Hình ảnh minh chứng (tùy chọn, tối đa 5 ảnh)
            </label>
            <div className="space-y-3">
              {imagePreviews.length > 0 && (
                <div className="grid grid-cols-3 gap-3">
                  {imagePreviews.map((preview, index) => (
                    <div key={index} className="relative group">
                      <img
                        src={preview}
                        alt={`Preview ${index + 1}`}
                        className="w-full h-24 object-cover rounded-lg border border-gray-300"
                      />
                      <button
                        type="button"
                        onClick={() => handleRemoveImage(index)}
                        className="absolute top-1 right-1 bg-red-500 text-white rounded-full p-1 opacity-0 group-hover:opacity-100 transition-opacity"
                      >
                        <FiX className="w-4 h-4" />
                      </button>
                    </div>
                  ))}
                </div>
              )}
              {images.length < 5 && (
                <label className="flex items-center justify-center w-full h-24 border-2 border-dashed border-gray-300 rounded-lg cursor-pointer hover:border-indigo-500 transition-colors">
                  <input
                    type="file"
                    accept="image/*"
                    multiple
                    onChange={handleImageSelect}
                    className="hidden"
                  />
                  <div className="flex flex-col items-center">
                    <FiUpload className="w-6 h-6 text-gray-400 mb-1" />
                    <span className="text-sm text-gray-600">Thêm ảnh</span>
                  </div>
                </label>
              )}
            </div>
          </div>

          {/* Actions */}
          <div className="flex gap-3 pt-4 border-t border-gray-200">
            <button
              onClick={onClose}
              disabled={submitting}
              className="flex-1 px-6 py-3 border border-gray-300 text-gray-700 rounded-lg hover:bg-gray-50 transition-colors disabled:opacity-50"
            >
              Hủy
            </button>
            <button
              onClick={handleSubmit}
              disabled={submitting || uploadingImages}
              className="flex-1 px-6 py-3 bg-indigo-600 text-white rounded-lg hover:bg-indigo-700 transition-colors disabled:opacity-50 disabled:cursor-not-allowed"
            >
              {submitting || uploadingImages
                ? "Đang xử lý..."
                : "Gửi yêu cầu hoàn hàng"}
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}

