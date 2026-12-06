import React, { Suspense, useState, useMemo, useEffect } from "react";
import { Layout, Menu, Button, Typography, Tag, Dropdown, Drawer, Modal, Input } from "antd";
import type { MenuProps } from "antd";
import {
  DashboardOutlined,
  TeamOutlined,
  ClockCircleOutlined,
  DollarCircleOutlined,
  SettingOutlined,
  DownOutlined,
  LogoutOutlined,
  KeyOutlined,
  MenuOutlined,
  FundOutlined,
  ProfileOutlined,
  QuestionCircleOutlined,
  SearchOutlined,
  RightOutlined,
} from "@ant-design/icons";
import { useNavigate, useLocation, Outlet, Link } from "react-router-dom";
import { useAuth } from "../../context/AuthContext";
import { parseErrorMessage } from "../../api/client";
import { LoadingSpinner } from "../common/LoadingSpinner";
import { RouteErrorBoundary } from "../common/RouteErrorBoundary";

const { Header, Content, Sider } = Layout;
const { Text } = Typography;
const normalizeSearch = (text: string) => text.normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase().replace(/đ/g, "d");

export const AppLayout: React.FC = () => {
  const { user, logout, hasPermission } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const embedded = navigator.userAgent.split(" ").includes("HRMNativeWorkspace/1");
  const [mobileDrawerOpen, setMobileDrawerOpen] = useState(false);
  const [isLoggingOut, setIsLoggingOut] = useState(false);
  const [finderOpen, setFinderOpen] = useState(false);
  const [search, setSearch] = useState("");

  const { menuItems, commands } = useMemo(() => {
    const commands: { path: string; title: string; icon?: React.ReactNode }[] = [];
    const item = (path: string, title: string, icon?: React.ReactNode) => {
      commands.push({ path, title, icon });
      return { key: path, icon, label: <Link to={path}>{title}</Link> };
    };
    const items: NonNullable<MenuProps["items"]> = [item("/", "Tổng quan", <DashboardOutlined />)];
    if (hasPermission("employees.read")) items.push(item("/personnel", "Nhân viên", <TeamOutlined />));
    if (hasPermission("departments.read")) items.push(item("/organization", "Phòng ban", <TeamOutlined />));
    if (hasPermission("recruitment.manage")) items.push({
      key: "recruitment", icon: <ProfileOutlined />, label: "Tuyển dụng", children: [
        item("/recruitment?tab=jobs", "Tin tuyển dụng"),
        item("/recruitment?tab=candidates", "Ứng viên"),
        item("/recruitment?tab=interviews", "Phỏng vấn"),
      ],
    });
    if (hasPermission("performance.manage")) items.push(item("/performance", "Hiệu suất", <FundOutlined />));
    if (hasPermission("performance.read_own")) items.push(item("/my-performance", "Hiệu suất của tôi", <FundOutlined />));
    if (hasPermission("accounts.manage")) items.push(item("/admin", "Tài khoản", <KeyOutlined />));
    if (hasPermission("attendance.read_all") || hasPermission("attendance.read_own"))
      items.push(item("/attendance", "Chấm công", <ClockCircleOutlined />));
    if (hasPermission("attendance.networks_manage"))
      items.push(item("/attendance/networks", "Mạng chấm công", <SettingOutlined />));
    if (hasPermission("leaves.read_own") || hasPermission("leaves.read_all") || hasPermission("leaves.approve"))
      items.push(item("/leave", "Nghỉ phép", <ProfileOutlined />));
    items.push(item("/help", "Trợ lý AI", <QuestionCircleOutlined />));
    if (hasPermission("payroll.read_all") || hasPermission("payroll.read_own")) items.push({
      key: "payroll", icon: <DollarCircleOutlined />, label: "Lương", children: [
        item("/payroll", "Bảng lương"),
        item("/payroll/desktop-archive", "Lịch sử lương Windows"),
        ...(hasPermission("payroll.read_all") ? [item("/payroll?tab=adjustments", "Thưởng phạt")] : []),
      ],
    });
    items.push(item("/my-profile", "Hồ sơ của tôi", <TeamOutlined />));
    if (hasPermission("calendar.read")) items.push(item("/calendar", "Lịch làm việc", <ClockCircleOutlined />));
    if (hasPermission("audit.read")) items.push(item("/audit", "Nhật ký hệ thống", <SettingOutlined />));
    return { menuItems: items, commands };
  }, [hasPermission]);

  const openFinder = () => { setSearch(""); setFinderOpen(true); };
  useEffect(() => {
    if (embedded) return;
    const handleKey = (event: KeyboardEvent) => {
      if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "k" && !event.repeat) {
        event.preventDefault();
        openFinder();
      }
    };
    window.addEventListener("keydown", handleKey);
    return () => window.removeEventListener("keydown", handleKey);
  }, [embedded]);
  const matchingCommands = commands.filter(command => normalizeSearch(command.title).includes(normalizeSearch(search.trim())));
  const openCommand = (path: string) => {
    setFinderOpen(false);
    setMobileDrawerOpen(false);
    navigate(path);
  };

  const handleLogout = async () => {
    setIsLoggingOut(true);
    try {
      await logout();
      navigate("/login", { replace: true });
    } catch (err) {
      const parsed = parseErrorMessage(err, "Máy chủ không thể hoàn tất việc hủy phiên đăng nhập.");
      Modal.error({
        title: "Đăng xuất chưa hoàn tất",
        content: `Máy chủ gặp sự cố khi hủy phiên làm việc (${parsed.message}). Cookie xác thực có thể vẫn còn hiệu lực. Vui lòng bấm thử lại để đảm bảo an toàn.`,
        okText: "Thử lại",
        cancelText: "Đóng",
        okCancel: true,
        onOk: handleLogout,
      });
    } finally {
      setIsLoggingOut(false);
    }
  };

  const userDropdownItems: MenuProps["items"] = [
    {
      key: "user-info",
      disabled: true,
      label: (
        <div style={{ padding: "4px 0" }}>
          <Text strong>{user?.username || "Người dùng"}</Text>
          <div style={{ marginTop: 4 }}>
            {user?.roles?.map((role) => (
              <Tag color="geekblue" key={role} style={{ fontSize: 11 }}>
                {role}
              </Tag>
            ))}
          </div>
        </div>
      ),
    },
    { type: "divider" },
    {
      key: "change-password",
      icon: <KeyOutlined />,
      label: "Đổi mật khẩu",
      onClick: () => navigate("/change-password"),
    },
    {
      key: "logout",
      icon: <LogoutOutlined />,
      danger: true,
      label: "Đăng xuất",
      onClick: handleLogout,
    },
  ];

  const section = new URLSearchParams(location.search).get("tab");
  const currentKey = location.pathname === "/recruitment"
    ? `/recruitment?tab=${section || "jobs"}`
    : location.pathname === "/payroll" && section === "adjustments" ? "/payroll?tab=adjustments" : location.pathname;
  const desktopArchive = location.pathname === "/payroll/desktop-archive";
  const activeGroup = desktopArchive ? "payroll"
    : ["/recruitment", "/payroll"].includes(location.pathname) ? location.pathname.slice(1) : null;
  const [openKeys, setExpanded] = useState<string[]>(activeGroup ? [activeGroup] : []);
  useEffect(() => {
    if (activeGroup) setExpanded(keys => keys.includes(activeGroup) ? keys : [...keys, activeGroup]);
  }, [activeGroup]);

  const pageName = ({ "/": "Tổng quan", "/personnel": "Nhân viên", "/attendance": "Chấm công", "/attendance/networks": "Mạng chấm công", "/leave": "Nghỉ phép", "/payroll": "Bảng lương", "/admin": "Tài khoản", "/change-password": "Đổi mật khẩu", "/my-profile": "Hồ sơ của tôi", "/calendar": "Lịch làm việc", "/organization": "Phòng ban và chức vụ", "/audit": "Nhật ký hệ thống", "/recruitment": "Tuyển dụng", "/performance": "Hiệu suất", "/help": "Trợ lý AI" } as Record<string, string>)[location.pathname] || "HRM Next";

  return (
    <Layout className={embedded ? "hrm-app hrm-app-embedded" : "hrm-app"}>
      <a href="#main-content" className="skip-link">Đến nội dung chính</a>
      {!embedded && <Sider breakpoint="lg" collapsedWidth="0" trigger={null} width={232} className="desktop-sider">
        <Link to="/" className="app-brand" aria-label="HRM - Trang chủ">
          <span className="brand-mark"><TeamOutlined /></span>
          <span className="brand-copy"><strong>HRM</strong><span>Quản lý nhân sự</span></span>
        </Link>
        <nav aria-label="Điều hướng chính">
          <Menu theme="dark" mode="inline" selectedKeys={[currentKey]} openKeys={openKeys} onOpenChange={setExpanded} items={menuItems} onClick={({ key, domEvent }) => {
            if (!(domEvent.target instanceof Element && domEvent.target.closest("a"))) navigate(key);
          }} />
        </nav>
      </Sider>}
      {!embedded && <Drawer title="Nghiệp vụ HRM" placement="left" onClose={() => setMobileDrawerOpen(false)} open={mobileDrawerOpen} styles={{ body: { padding: "12px 0" } }} width={280}>
        <nav aria-label="Điều hướng trên điện thoại">
          <Menu mode="inline" selectedKeys={[currentKey]} openKeys={openKeys} onOpenChange={setExpanded} items={menuItems} onClick={({ key, domEvent }) => {
            if (!(domEvent.target instanceof Element && domEvent.target.closest("a"))) navigate(key);
            setMobileDrawerOpen(false);
          }} />
        </nav>
      </Drawer>}
      <Layout className="workspace">
        {!embedded && <Header className="app-header">
          <div className="header-location">
            <Button type="text" className="mobile-menu-toggle" icon={<MenuOutlined />} onClick={() => setMobileDrawerOpen(true)} aria-label="Mở menu điều hướng" />
            <span className="header-page">{desktopArchive ? "Lịch sử lương Windows" : pageName}</span>
          </div>
          <div className="header-actions">
          <Button className="finder-trigger" icon={<SearchOutlined />} aria-label="Tìm chức năng" aria-keyshortcuts="Control+K Meta+K" onClick={openFinder}>
            <span className="finder-label">Tìm chức năng</span><kbd aria-hidden="true">Ctrl K</kbd>
          </Button>
          <Dropdown menu={{ items: userDropdownItems }} trigger={["click"]} placement="bottomRight">
            <Button type="text" loading={isLoggingOut} className="account-button" aria-label="Tài khoản cá nhân">
              <span className="account-initial" aria-hidden="true">{user?.username?.slice(0, 2).toUpperCase() || "NV"}</span>
              <span className="account-name">{user?.username || "Tài khoản"}</span><DownOutlined />
            </Button>
          </Dropdown>
          </div>
        </Header>}
        <Content id="main-content" tabIndex={-1} className="app-content">
          <RouteErrorBoundary key={location.pathname}>
            <Suspense fallback={<LoadingSpinner tip="Đang mở nghiệp vụ..." />}>
              <Outlet />
            </Suspense>
          </RouteErrorBoundary>
        </Content>
      </Layout>
      {!embedded && <Modal title="Tìm chức năng" open={finderOpen} footer={null} onCancel={() => setFinderOpen(false)}
        afterOpenChange={open => { if (open) document.getElementById("hrm-module-search")?.focus(); }}>
        <Input id="hrm-module-search" prefix={<SearchOutlined />} value={search} onChange={event => setSearch(event.target.value)}
          placeholder="Nhập tên chức năng" aria-label="Nhập tên chức năng"
          onPressEnter={() => { if (matchingCommands[0]) openCommand(matchingCommands[0].path); }} />
        <div className="finder-results">
          {matchingCommands.map(command => <button key={command.path} className="finder-result" onClick={() => openCommand(command.path)}>
            {command.icon || <ProfileOutlined />}<span>{command.title}</span><RightOutlined />
          </button>)}
          {matchingCommands.length === 0 && <p role="status">Không tìm thấy chức năng phù hợp.</p>}
        </div>
      </Modal>}
    </Layout>
  );
};
