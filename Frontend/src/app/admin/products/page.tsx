"use client";

import { useEffect, useState } from "react";
import { useRouter } from "next/navigation";
import { useSelector } from "react-redux";
import { toast } from "react-toastify";
import { RootState } from "../../../redux/store";
import { productService, Product } from "../../../services/productService";
import Link from "next/link";

export default function AdminProductsPage() {
  const router = useRouter();
  const { token, user } = useSelector((state: RootState) => state.auth);
  const [products, setProducts] = useState<Product[]>([]);
  const [loading, setLoading] = useState(true);
  const [deletingProductId, setDeletingProductId] = useState<number | null>(null);
  const [togglingProductId, setTogglingProductId] = useState<number | null>(null);

  useEffect(() => {
    if (!token || user?.role !== "Admin") {
      router.push("/");
      return;
    }

    const loadProducts = async () => {
      try {
        setLoading(true);
        // Admin lấy tất cả sản phẩm (kể cả inactive)
        const data = await productService.getAllProductsForAdmin();
        setProducts(data);
      } catch (error: any) {
        console.error("Error loading products:", error);
        toast.error("Lỗi khi tải danh sách sản phẩm");
      } finally {
        setLoading(false);
      }
    };

    loadProducts();
  }, [token, user, router]);

  const handleDeleteProduct = async (productId: number, productName: string) => {
    if (!confirm(`Bạn có chắc chắn muốn xóa sản phẩm "${productName}"? Hành động này không thể hoàn tác.`)) {
      return;
    }

    try {
      setDeletingProductId(productId);
      await productService.deleteProduct(productId);
      toast.success("Xóa sản phẩm thành công!");
      // Reload products list
      const data = await productService.getAllProductsForAdmin();
      setProducts(data);
    } catch (error: any) {
      const errorMessage =
        error.response?.data?.message || error.message || "Lỗi khi xóa sản phẩm";
      toast.error(errorMessage);
    } finally {
      setDeletingProductId(null);
    }
  };

  const handleToggleActive = async (product: Product) => {
    try {
      setTogglingProductId(product.id);
      // Lấy thông tin đầy đủ của sản phẩm để update
      const fullProduct = await productService.getProduct(product.id);
      
      await productService.updateProduct(product.id, {
        name: fullProduct.name,
        description: fullProduct.description || "",
        price: fullProduct.price,
        salePrice: fullProduct.salePrice,
        categoryId: fullProduct.categoryId,
        brandId: fullProduct.brandId,
        stock: fullProduct.stock,
        imageUrl: fullProduct.imageUrl || "",
        imageUrls: fullProduct.imageUrls || [],
        isActive: !product.isActive, // Toggle trạng thái
        variants: fullProduct.variants?.map(v => ({
          id: v.id,
          colorId: v.colorId,
          sizeIds: v.sizeIds?.map(s => ({
            id: undefined,
            idSize: s.idSize,
            stock: s.stock,
          })) || [],
          imageUrl: v.imageUrl || "",
        })) || [],
      });

      toast.success(product.isActive ? "Đã tắt kích hoạt sản phẩm" : "Đã bật kích hoạt sản phẩm");
      // Reload products list
      const data = await productService.getAllProductsForAdmin();
      setProducts(data);
    } catch (error: any) {
      const errorMessage =
        error.response?.data?.message || error.message || "Lỗi khi cập nhật trạng thái";
      toast.error(errorMessage);
    } finally {
      setTogglingProductId(null);
    }
  };

  const formatPrice = (price: number) => {
    return new Intl.NumberFormat("vi-VN", {
      style: "currency",
      currency: "VND",
    }).format(price);
  };

  if (loading) {
    return (
      <div className="min-h-screen bg-gray-50 py-8 px-4 sm:px-6 lg:px-8">
        <div className="max-w-7xl mx-auto">
          <div className="text-center py-12">
            <p className="text-gray-600">Đang tải sản phẩm...</p>
          </div>
        </div>
      </div>
    );
  }

  return (
    <div className="min-h-screen bg-gray-50 py-8 px-4 sm:px-6 lg:px-8">
      <div className="max-w-7xl mx-auto">
        {/* Header */}
        <div className="mb-8 flex items-center justify-between">
          <div>
            <h1 className="text-3xl font-bold text-gray-900 mb-2">Quản lý sản phẩm</h1>
            <p className="text-gray-600">Quản lý tất cả sản phẩm trong hệ thống</p>
          </div>
          <Link
            href="/admin/products/new"
            className="px-6 py-3 bg-indigo-600 text-white rounded-lg hover:bg-indigo-700 transition-colors font-semibold shadow-md hover:shadow-lg"
          >
            + Thêm sản phẩm
          </Link>
        </div>

        {/* Products Table */}
        <div className="bg-white rounded-xl shadow-lg overflow-hidden">
          <div className="overflow-x-auto">
            <table className="min-w-full divide-y divide-gray-200">
              <thead className="bg-gray-50">
                <tr>
                  <th className="px-6 py-3 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">
                    Sản phẩm
                  </th>
                  <th className="px-6 py-3 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">
                    Danh mục
                  </th>
                  <th className="px-6 py-3 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">
                    Thương hiệu
                  </th>
                  <th className="px-6 py-3 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">
                    Giá
                  </th>
                  <th className="px-6 py-3 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">
                    Tồn kho
                  </th>
                  <th className="px-6 py-3 text-left text-xs font-medium text-gray-500 uppercase tracking-wider">
                    Trạng thái
                  </th>
                  <th className="px-6 py-3 text-right text-xs font-medium text-gray-500 uppercase tracking-wider">
                    Thao tác
                  </th>
                </tr>
              </thead>
              <tbody className="bg-white divide-y divide-gray-200">
                {products.length === 0 ? (
                  <tr>
                    <td colSpan={7} className="px-6 py-12 text-center text-gray-500">
                      Chưa có sản phẩm nào.{" "}
                      <Link href="/admin/products/new" className="text-indigo-600 hover:text-indigo-700">
                        Thêm sản phẩm đầu tiên
                      </Link>
                    </td>
                  </tr>
                ) : (
                  products.map((product) => (
                    <tr 
                      key={product.id} 
                      className={`hover:bg-gray-50 ${!product.isActive ? "opacity-50 bg-gray-50" : ""}`}
                    >
                      <td className="px-6 py-4 whitespace-nowrap">
                        <div className="flex items-center">
                          {product.imageUrl && (
                            <img
                              src={product.imageUrl}
                              alt={product.name}
                              className={`h-12 w-12 rounded-lg object-cover mr-3 ${!product.isActive ? "grayscale" : ""}`}
                            />
                          )}
                          <div>
                            <div className={`text-sm font-medium ${!product.isActive ? "text-gray-500" : "text-gray-900"}`}>
                              {product.name}
                              {!product.isActive && (
                                <span className="ml-2 text-xs text-gray-400">(Đã tắt)</span>
                              )}
                            </div>
                          </div>
                        </div>
                      </td>
                      <td className="px-6 py-4 whitespace-nowrap">
                        <div className={`text-sm ${!product.isActive ? "text-gray-500" : "text-gray-900"}`}>
                          {product.categoryName}
                        </div>
                      </td>
                      <td className="px-6 py-4 whitespace-nowrap">
                        <div className={`text-sm ${!product.isActive ? "text-gray-500" : "text-gray-900"}`}>
                          {product.brandName}
                        </div>
                      </td>
                      <td className="px-6 py-4 whitespace-nowrap">
                        <div className={`text-sm ${!product.isActive ? "text-gray-500" : "text-gray-900"}`}>
                          {product.salePrice ? (
                            <>
                              <span className={`font-semibold ${!product.isActive ? "text-gray-500" : "text-red-600"}`}>
                                {formatPrice(product.salePrice)}
                              </span>
                              <span className="text-gray-500 line-through ml-2">{formatPrice(product.price)}</span>
                            </>
                          ) : (
                            <span>{formatPrice(product.price)}</span>
                          )}
                        </div>
                      </td>
                      <td className="px-6 py-4 whitespace-nowrap">
                        <div className={`text-sm ${!product.isActive ? "text-gray-500" : "text-gray-900"}`}>
                          {product.stock}
                        </div>
                      </td>
                      <td className="px-6 py-4 whitespace-nowrap">
                        <span
                          className={`px-2 py-1 text-xs font-semibold rounded-full ${
                            product.stock > 0
                              ? "bg-green-100 text-green-800"
                              : "bg-red-100 text-red-800"
                          }`}
                        >
                          {product.stock > 0 ? "Còn hàng" : "Hết hàng"}
                        </span>
                      </td>
                      <td className="px-6 py-4 whitespace-nowrap text-right text-sm font-medium">
                        <button
                          onClick={() => handleToggleActive(product)}
                          disabled={togglingProductId === product.id}
                          className={`mr-3 px-3 py-1 text-xs font-semibold rounded-full ${
                            product.isActive
                              ? "bg-green-100 text-green-800 hover:bg-green-200"
                              : "bg-gray-100 text-gray-600 hover:bg-gray-200"
                          } disabled:opacity-50 disabled:cursor-not-allowed`}
                          title={product.isActive ? "Tắt kích hoạt" : "Bật kích hoạt"}
                        >
                          {togglingProductId === product.id
                            ? "..."
                            : product.isActive
                            ? "Đang bật"
                            : "Đã tắt"}
                        </button>
                        <Link
                          href={`/admin/products/${product.id}/edit`}
                          className={`${!product.isActive ? "text-gray-400" : "text-indigo-600 hover:text-indigo-900"} mr-4`}
                        >
                          Sửa
                        </Link>
                        <button
                          onClick={() => handleDeleteProduct(product.id, product.name)}
                          disabled={deletingProductId === product.id}
                          className="text-red-600 hover:text-red-900 disabled:opacity-50 disabled:cursor-not-allowed"
                        >
                          {deletingProductId === product.id ? "Đang xóa..." : "Xóa"}
                        </button>
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      </div>
    </div>
  );
}

