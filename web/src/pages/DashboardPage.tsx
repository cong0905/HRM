import React from "react";
import { Empty } from "antd";
import {
  TeamOutlined,
  ClockCircleOutlined,
  DollarCircleOutlined,
  SettingOutlined,
  RightOutlined,
  CalendarOutlined,
  FundOutlined,
  ProfileOutlined,
  QuestionCircleOutlined,
} from "@ant-design/icons";
import { Link } from "react-router-dom";
import { useAuth } from "../context/AuthContext";
import { WorkforceDashboard } from "../features/dashboard/WorkforceDashboard";
import { DashboardMetrics } from "../features/dashboard/DashboardMetrics";

export const DashboardPage: React.FC = () => {
  const { user, hasPermission } = useAuth();
  const date = new Intl.DateTimeFormat("vi-VN", { weekday: "long", day: "numeric", month: "numeric", timeZone: "Asia/Ho_Chi_Minh" }).format(new Date());
  const modules = [
    {
      path: "/personnel",
      name: "Nhân viên",
      detail: "Hồ sơ, phòng ban và chức vụ",
      icon: <TeamOutlined />,
      permissions: ["employees.read", "employees.manage"],
    },
    {
      path: "/attendance",
      name: "Chấm công",
      detail: "Theo dõi công và thời gian làm việc",
      icon: <ClockCircleOutlined />,
      permissions: ["attendance.read_all", "attendance.read_own", "attendance.manage"],
    },
    {
      path: "/payroll",
      name: "Bảng lương",
      detail: "Kỳ lương và phiếu lương",
      icon: <DollarCircleOutlined />,
      permissions: ["payroll.read_all", "payroll.read_own"],
    },
    {
      path: "/leave",
      name: "Nghỉ phép",
      detail: "Quỹ phép và đơn nghỉ",
      icon: <CalendarOutlined />,
      permissions: ["leaves.read_own", "leaves.read_all", "leaves.approve"],
    },
    {
      path: "/recruitment",
      name: "Tuyển dụng",
      detail: "Tin tuyển dụng, ứng viên và phỏng vấn",
      icon: <ProfileOutlined />,
      permissions: ["recruitment.manage"],
    },
    {
      path: "/performance",
      name: "Hiệu suất",
      detail: "Kỳ đánh giá và KPI nhân viên",
      icon: <FundOutlined />,
      permissions: ["performance.manage"],
    },
    {
      path: "/my-performance",
      name: "Hiệu suất của tôi",
      detail: "Điểm và kết quả từ các kỳ đã chốt",
      icon: <FundOutlined />,
      permissions: ["performance.read_own"],
    },
    {
      path: "/admin",
      name: "Quản lý tài khoản",
      detail: "Tài khoản và quyền truy cập",
      icon: <SettingOutlined />,
      permissions: ["accounts.manage", "accounts.assign_roles"],
    },
  ].filter((module) => module.permissions.some(hasPermission));

  return (
    <div className="page-container">
      <div className="page-heading overview-heading">
        <div>
          <p>{date}</p>
          <h1>Tổng quan hệ thống</h1>
          <p>Xin chào, {user?.username || "Người dùng"}</p>
        </div>
      </div>

      <section className="module-section" aria-labelledby="modules-heading">
        <h2 id="modules-heading">Truy cập nhanh</h2>
        {modules.length > 0 ? (
          <div className="module-list">
            {modules.slice(0, 4).map((module) => (
              <Link to={module.path} className="module-row" key={module.path}>
                <span className="module-icon" aria-hidden="true">
                  {module.icon}
                </span>
                <span className="module-copy">
                  <strong>{module.name}</strong>
                  <span>{module.detail}</span>
                </span>
                <RightOutlined aria-hidden="true" />
              </Link>
            ))}
          </div>
        ) : (
          <Empty
            image={Empty.PRESENTED_IMAGE_SIMPLE}
            description="Tài khoản chưa được cấp quyền truy cập phân hệ. Vui lòng liên hệ quản trị viên."
          />
        )}
      </section>
      <WorkforceDashboard />
      <DashboardMetrics />
      <section className="module-section" aria-labelledby="more-modules-heading">
        <h2 id="more-modules-heading">Nghiệp vụ khác</h2>
        <div className="module-list">
        {modules.slice(4).map(module => <Link to={module.path} className="module-row" key={module.path}>
          <span className="module-icon" aria-hidden="true">{module.icon}</span>
          <span className="module-copy"><strong>{module.name}</strong><span>{module.detail}</span></span>
          <RightOutlined aria-hidden="true" />
        </Link>)}
        <Link to="/help" className="module-row">
          <span className="module-icon" aria-hidden="true"><QuestionCircleOutlined /></span>
          <span className="module-copy"><strong>Trợ lý AI</strong><span>Tra cứu hướng dẫn nghiệp vụ</span></span>
          <RightOutlined aria-hidden="true" />
        </Link>
        </div>
      </section>
    </div>
  );
};
