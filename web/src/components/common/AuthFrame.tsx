import React from "react";
import { TeamOutlined } from "@ant-design/icons";

export const AuthFrame: React.FC<React.PropsWithChildren> = ({ children }) => (
  <div className="auth-page">
    <header className="auth-brand">
      <span className="brand-mark"><TeamOutlined /></span>
      <div className="brand-copy"><strong>HRM</strong><span>Quản lý nhân sự</span></div>
    </header>
    <main className="auth-main">{children}</main>
  </div>
);
