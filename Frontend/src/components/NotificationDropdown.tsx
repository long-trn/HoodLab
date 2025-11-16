"use client";

import { useEffect, useState, useRef, useCallback } from "react";
import { useRouter } from "next/navigation";
import { FaBell, FaCheck, FaCheckDouble } from "react-icons/fa";
import { useSelector } from "react-redux";
import { RootState } from "../redux/store";
import { notificationService, Notification } from "../services/notificationService";
import { notificationSignalRService } from "../services/notificationSignalRService";
import { toast } from "react-toastify";
import { encodeOrderId } from "../utils/idEncoder";

export default function NotificationDropdown() {
  const router = useRouter();
  const { token, user } = useSelector((state: RootState) => state.auth);
  const [notifications, setNotifications] = useState<Notification[]>([]);
  const [unreadCount, setUnreadCount] = useState(0);
  const [showDropdown, setShowDropdown] = useState(false);
  const [loading, setLoading] = useState(false);
  const [loadingMore, setLoadingMore] = useState(false);
  const [currentPage, setCurrentPage] = useState(1);
  const [hasMore, setHasMore] = useState(true);
  const dropdownRef = useRef<HTMLDivElement>(null);
  const notificationsListRef = useRef<HTMLDivElement>(null);

  // Load notifications
  const loadNotifications = useCallback(async (page: number = 1, append: boolean = false) => {
    if (!token) return;
    
    try {
      if (append) {
        setLoadingMore(true);
      } else {
        setLoading(true);
      }
      
      const response = await notificationService.getNotifications({
        page,
        pageSize: 10,
      });
      
      if (append) {
        // Filter out duplicates when appending
        setNotifications((prev) => {
          const existingIds = new Set(prev.map(n => n.id));
          const newNotifications = response.data.filter(n => !existingIds.has(n.id));
          return [...prev, ...newNotifications];
        });
      } else {
        // Remove duplicates even on first load (in case backend returns duplicates)
        const uniqueNotifications = response.data.filter((n, index, self) => 
          index === self.findIndex((t) => t.id === n.id)
        );
        setNotifications(uniqueNotifications);
      }
      
      setCurrentPage(page);
      setHasMore(response.hasNextPage);
      
      // Load unread count only on first load
      if (!append) {
        const count = await notificationService.getUnreadCount();
        setUnreadCount(count);
      }
    } catch (error) {
      console.error("Failed to load notifications:", error);
    } finally {
      setLoading(false);
      setLoadingMore(false);
    }
  }, [token]);

  // Load notifications on mount and when token changes
  useEffect(() => {
    if (token && user) {
      loadNotifications(1, false);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [token, user]);

  // Infinite scroll handler
  useEffect(() => {
    if (!showDropdown || !hasMore || loadingMore) return;

    const handleScroll = () => {
      const listElement = notificationsListRef.current;
      if (!listElement) return;

      const { scrollTop, scrollHeight, clientHeight } = listElement;
      // Load more when scrolled to bottom (with 50px threshold)
      if (scrollHeight - scrollTop <= clientHeight + 50) {
        loadNotifications(currentPage + 1, true);
      }
    };

    const listElement = notificationsListRef.current;
    if (listElement) {
      listElement.addEventListener("scroll", handleScroll);
      return () => {
        listElement.removeEventListener("scroll", handleScroll);
      };
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [showDropdown, hasMore, loadingMore, currentPage]);

  // Connect to SignalR for real-time notifications
  useEffect(() => {
    if (!token || !user) return;

    const connectSignalR = async () => {
      try {
        await notificationSignalRService.connect(token);
        
        notificationSignalRService.onNewNotification((newNotification: Notification) => {
          // Add new notification to the list (only if not already exists)
          setNotifications((prev) => {
            if (prev.some(n => n.id === newNotification.id)) {
              return prev;
            }
            return [newNotification, ...prev];
          });
          
          // Update unread count
          setUnreadCount((prev) => prev + 1);
          
          // Show toast notification
          toast.info(newNotification.message, {
            position: "top-right",
            autoClose: 5000,
          });
        });
      } catch (error) {
        console.error("Failed to connect to notification SignalR:", error);
      }
    };

    connectSignalR();

    return () => {
      notificationSignalRService.offNewNotification();
    };
  }, [token, user]);

  // Close dropdown when clicking outside
  useEffect(() => {
    const handleClickOutside = (event: MouseEvent) => {
      if (dropdownRef.current && !dropdownRef.current.contains(event.target as Node)) {
        setShowDropdown(false);
      }
    };

    if (showDropdown) {
      document.addEventListener("mousedown", handleClickOutside);
    }

    return () => {
      document.removeEventListener("mousedown", handleClickOutside);
    };
  }, [showDropdown]);

  const handleMarkAsRead = async (id: number) => {
    try {
      await notificationService.markAsRead(id);
      setNotifications((prev) =>
        prev.map((n) => (n.id === id ? { ...n, isRead: true } : n))
      );
      setUnreadCount((prev) => Math.max(0, prev - 1));
    } catch (error) {
      console.error("Failed to mark notification as read:", error);
      toast.error("Không thể đánh dấu đã đọc");
    }
  };

  const handleMarkAllAsRead = async () => {
    try {
      await notificationService.markAllAsRead();
      setNotifications((prev) => prev.map((n) => ({ ...n, isRead: true })));
      setUnreadCount(0);
    } catch (error) {
      console.error("Failed to mark all as read:", error);
      toast.error("Không thể đánh dấu tất cả là đã đọc");
    }
  };

  const handleNotificationClick = (notification: Notification) => {
    if (!notification.isRead) {
      handleMarkAsRead(notification.id);
    }
    
    // Kiểm tra nếu là thông báo về hoàn hàng
    const isReturnRequestNotification = 
      notification.title.includes("hoàn hàng") || 
      notification.title.includes("hoàn tiền") ||
      notification.message.includes("hoàn hàng") ||
      notification.message.includes("hoàn tiền");
    
    if (isReturnRequestNotification) {
      // Chuyển đến trang quản lý hoàn hàng
      router.push("/admin/returns");
    } else if (notification.orderId) {
      // Chuyển đến trang chi tiết đơn hàng
      router.push(`/orders/${encodeOrderId(notification.orderId)}`);
    }
    
    setShowDropdown(false);
  };

  const formatDate = (dateString: string) => {
    const date = new Date(dateString);
    const now = new Date();
    const diffMs = now.getTime() - date.getTime();
    const diffMins = Math.floor(diffMs / 60000);
    const diffHours = Math.floor(diffMs / 3600000);
    const diffDays = Math.floor(diffMs / 86400000);



    const absoluteTime = new Intl.DateTimeFormat("vi-VN", {
      year: "numeric",
      month: "2-digit",
      day: "2-digit",
      hour: "2-digit",
      minute: "2-digit",
      timeZone: "Asia/Ho_Chi_Minh",
    }).format(date);

    return absoluteTime;
  };



  if (!token || !user) {
    return null;
  }

  // Reset to page 1 when opening dropdown (only if we have scrolled)
  const handleToggleDropdown = () => {
    if (!showDropdown && currentPage > 1) {
      // Reset to first page when opening
      setCurrentPage(1);
      setHasMore(true);
      loadNotifications(1, false);
    }
    setShowDropdown(!showDropdown);
  };

  return (
    <div className="relative" ref={dropdownRef}>
      <button
        onClick={handleToggleDropdown}
        className="relative p-4 rounded-full bg-gray-100 hover:bg-gray-200 transition-colors duration-200 focus:outline-none focus:ring-2 focus:ring-indigo-500 focus:ring-offset-2"
      >
        <FaBell className="w-5 h-5 text-gray-700" />
        {unreadCount > 0 && (
          <span className="absolute top-0 right-0 flex items-center justify-center min-w-[20px] h-5 px-1 text-xs font-bold text-white bg-red-600 rounded-full">
            {unreadCount > 99 ? "99+" : unreadCount}
          </span>
        )}
      </button>

      {showDropdown && (
        <div className="absolute right-0 mt-2 w-96 bg-white rounded-lg shadow-xl border border-gray-200 overflow-hidden z-50 max-h-[600px] flex flex-col">
          {/* Header */}
          <div className="px-4 py-3 bg-gray-50 border-b border-gray-200 flex items-center justify-between">
            <h3 className="text-base font-semibold text-gray-900">Thông báo</h3>
            {unreadCount > 0 && (
              <button
                onClick={handleMarkAllAsRead}
                className="text-sm text-indigo-600 hover:text-indigo-700 flex items-center gap-1"
              >
                <FaCheckDouble className="w-3 h-3" />
                Đánh dấu tất cả đã đọc
              </button>
            )}
          </div>

          {/* Notifications List */}
          <div 
            ref={notificationsListRef}
            className="overflow-y-auto flex-1"
          >
            {loading ? (
              <div className="px-4 py-8 text-center text-gray-500">
                Đang tải...
              </div>
            ) : notifications.length === 0 ? (
              <div className="px-4 py-8 text-center text-gray-500">
                Không có thông báo
              </div>
            ) : (
              <>
                <div className="divide-y divide-gray-100">
                  {notifications.map((notification) => (
                    <div
                      key={notification.id}
                      onClick={() => handleNotificationClick(notification)}
                      className={`px-4 py-3 hover:bg-gray-50 cursor-pointer transition-colors duration-150 ${
                        !notification.isRead ? "bg-blue-50" : ""
                      }`}
                    >
                      <div className="flex items-start gap-3">
                        <div className="flex-1 min-w-0">
                          <div className="flex items-start justify-between gap-2">
                            <h4 className="text-sm font-semibold text-gray-900">
                              {notification.title}
                            </h4>
                            {!notification.isRead && (
                              <button
                                onClick={(e) => {
                                  e.stopPropagation();
                                  handleMarkAsRead(notification.id);
                                }}
                                className="shrink-0 p-1 text-gray-400 hover:text-indigo-600 transition-colors"
                                title="Đánh dấu đã đọc"
                              >
                                <FaCheck className="w-3 h-3" />
                              </button>
                            )}
                          </div>
                          <p className="text-sm text-gray-600 mt-1">
                            {notification.message}
                          </p>
                          <p className="text-xs text-gray-400 mt-1">
                            {formatDate(notification.createdAt)}
                          </p>
                        </div>
                      </div>
                    </div>
                  ))}
                </div>
                {loadingMore && (
                  <div className="px-4 py-4 text-center text-gray-500 text-sm">
                    Đang tải thêm...
                  </div>
                )}
                {!hasMore && notifications.length > 0 && (
                  <div className="px-4 py-4 text-center text-gray-400 text-sm">
                    Đã hiển thị tất cả thông báo
                  </div>
                )}
              </>
            )}
          </div>
        </div>
      )}
    </div>
  );
}

