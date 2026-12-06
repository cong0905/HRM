import type { ComponentProps } from "react";
import type Ionicons from "@expo/vector-icons/Ionicons";

export type ModuleIcon = ComponentProps<typeof Ionicons>["name"];

type WorkspaceModule = {
  title: string;
  description: string;
  icon: ModuleIcon;
  path: string;
  permission?: string | string[];
};

export const teamLeaveModule = {
  title: "Đơn nghỉ phép",
  description: "Tra cứu và theo dõi đơn nghỉ của nhân viên",
  icon: "calendar-outline",
  path: "/leave",
  permission: ["leaves.read_all", "leaves.approve"],
} satisfies WorkspaceModule;

export const workspaceGroups: { title: string; modules: WorkspaceModule[] }[] = [
  { title: "Nhân sự", modules: [
    { title: "Nhân viên", description: "Tra cứu và cập nhật hồ sơ nhân viên", icon: "people-outline", path: "/personnel", permission: "employees.read" },
    { title: "Phòng ban", description: "Xem phòng ban và chức vụ", icon: "business-outline", path: "/organization", permission: "departments.read" },
    { title: "Hiệu suất", description: "Quản lý đánh giá và kết quả làm việc", icon: "trending-up-outline", path: "/performance", permission: "performance.manage" },
    { title: "Hiệu suất của tôi", description: "Tra cứu kết quả từ các kỳ đánh giá đã chốt", icon: "trending-up-outline", path: "/my-performance", permission: "performance.read_own" },
  ] },
  { title: "Công, phép và lương", modules: [
    { title: "Lịch làm việc", description: "Xem ca làm, ngày nghỉ và lịch áp dụng", icon: "calendar-outline", path: "/calendar", permission: "calendar.read" },
    { title: "Quản lý chấm công", description: "Xem giờ công, thêm công bù và điều chỉnh", icon: "time-outline", path: "/attendance", permission: "attendance.read_all" },
    { title: "Mạng chấm công", description: "Quản lý địa chỉ IPv4 và dải mạng dùng cho WinForms", icon: "wifi-outline", path: "/attendance/networks", permission: "attendance.networks_manage" },
    teamLeaveModule,
    { title: "Bảng lương", description: "Theo dõi và quản lý kỳ lương", icon: "wallet-outline", path: "/payroll", permission: "payroll.read_all" },
    { title: "Lịch sử lương Windows", description: "Tra cứu các kỳ lương đã lưu trên Windows", icon: "archive-outline", path: "/payroll/desktop-archive", permission: ["payroll.read_all", "payroll.read_own"] },
    { title: "Thưởng phạt", description: "Quản lý khoản thưởng và khoản phạt", icon: "receipt-outline", path: "/payroll?tab=adjustments", permission: "payroll.read_all" },
  ] },
  { title: "Tuyển dụng", modules: [
    { title: "Tin tuyển dụng", description: "Quản lý các vị trí đang tuyển", icon: "briefcase-outline", path: "/recruitment?tab=jobs", permission: "recruitment.manage" },
    { title: "Ứng viên", description: "Theo dõi hồ sơ và trạng thái ứng tuyển", icon: "person-add-outline", path: "/recruitment?tab=candidates", permission: "recruitment.manage" },
    { title: "Phỏng vấn", description: "Xem và sắp xếp lịch phỏng vấn", icon: "chatbubbles-outline", path: "/recruitment?tab=interviews", permission: "recruitment.manage" },
  ] },
  { title: "Hệ thống", modules: [
    { title: "Cổng HRM", description: "Mở cổng thông tin và các chức năng theo quyền của bạn", icon: "apps-outline", path: "/" },
    { title: "Quản lý tài khoản", description: "Quản lý tài khoản và quyền truy cập", icon: "shield-checkmark-outline", path: "/admin", permission: "accounts.manage" },
    { title: "Nhật ký hệ thống", description: "Xem lịch sử thao tác trong HRM", icon: "document-text-outline", path: "/audit", permission: "audit.read" },
    { title: "Trợ lý AI", description: "Tìm hướng dẫn về các nghiệp vụ HRM", icon: "help-circle-outline", path: "/help" },
  ] },
];
