import React, { lazy, Suspense } from "react";
import { Routes, Route } from "react-router-dom";
import { LoginPage } from "./pages/LoginPage";
import { ForbiddenPage } from "./pages/ForbiddenPage";
import { NotFoundPage } from "./pages/NotFoundPage";
import { LoadingSpinner } from "./components/common/LoadingSpinner";
import { RouteErrorBoundary } from "./components/common/RouteErrorBoundary";
import { ProtectedRoute } from "./components/guard/ProtectedRoute";

const ForgotPasswordPage = lazy(() => import("./pages/ForgotPasswordPage").then(module => ({ default: module.ForgotPasswordPage })));
const ResetPasswordPage = lazy(() => import("./pages/ResetPasswordPage").then(module => ({ default: module.ResetPasswordPage })));
const ChangePasswordPage = lazy(() => import("./pages/ChangePasswordPage").then(module => ({ default: module.ChangePasswordPage })));
const DashboardPage = lazy(() => import("./pages/DashboardPage").then(module => ({ default: module.DashboardPage })));
const AppLayout = lazy(() => import("./components/layout/AppLayout").then(module => ({ default: module.AppLayout })));
const PersonnelPage = lazy(() => import("./features/personnel/PersonnelPage").then(module => ({ default: module.PersonnelPage })));
const MyProfilePage = lazy(() => import("./features/personnel/PersonnelPage").then(module => ({ default: module.MyProfilePage })));
const OrganizationPage = lazy(() => import("./features/personnel/OrganizationPage").then(module => ({ default: module.OrganizationPage })));
const CalendarPage = lazy(() => import("./features/calendar/CalendarPage").then(module => ({ default: module.CalendarPage })));
const AccountsPage = lazy(() => import("./features/personnel/AccountsPage").then(module => ({ default: module.AccountsPage })));
const AuditPage = lazy(() => import("./features/personnel/AuditPage").then(module => ({ default: module.AuditPage })));
const AttendancePage = lazy(() => import("./features/attendance/AttendancePage").then(module => ({ default: module.AttendancePage })));
const AttendanceNetworksPage = lazy(() => import("./features/attendance/AttendanceNetworksPage").then(module => ({ default: module.AttendanceNetworksPage })));
const LeavePage = lazy(() => import("./features/leave/LeavePage").then(module => ({ default: module.LeavePage })));
const PayrollPage = lazy(() => import("./features/payroll/PayrollPage").then(module => ({ default: module.PayrollPage })));
const DesktopPayrollArchivePage = lazy(() => import("./features/payroll/DesktopPayrollArchivePage").then(module => ({ default: module.DesktopPayrollArchivePage })));
const RecruitmentPage = lazy(() => import("./features/personnel/PersonnelRecordsPage").then(module => ({ default: module.RecruitmentPage })));
const PerformancePage = lazy(() => import("./features/personnel/PersonnelRecordsPage").then(module => ({ default: module.PerformancePage })));
const MyPerformancePage = lazy(() => import("./features/personnel/MyPerformancePage").then(module => ({ default: module.MyPerformancePage })));
const HrmHelpPage = lazy(() => import("./features/personnel/HrmHelpPage").then(module => ({ default: module.HrmHelpPage })));

export const App: React.FC = () => {
  return (
    <RouteErrorBoundary>
      <Suspense fallback={<LoadingSpinner fullPage tip="Đang mở HRM..." />}>
        <Routes>
          {/* Public Authentication Routes */}
          <Route path="/login" element={<LoginPage />} />
          <Route path="/forgot-password" element={<ForgotPasswordPage />} />
          <Route path="/reset-password" element={<ResetPasswordPage />} />
          <Route path="/auth/reset-password" element={<ResetPasswordPage />} />
          <Route path="/activate" element={<ResetPasswordPage isActivate />} />
          <Route path="/403" element={<ForbiddenPage />} />

          {/* Protected Private Routes wrapped inside AppLayout */}
          <Route
            path="/"
            element={
              <ProtectedRoute>
                <AppLayout />
              </ProtectedRoute>
            }
          >
            <Route index element={<DashboardPage />} />
            <Route path="change-password" element={<ChangePasswordPage />} />
            <Route path="my-profile" element={<MyProfilePage />} />
            <Route path="help" element={<HrmHelpPage />} />
            <Route path="recruitment" element={<ProtectedRoute requiredPermission="recruitment.manage"><RecruitmentPage /></ProtectedRoute>} />
            <Route path="performance" element={<ProtectedRoute requiredPermission="performance.manage"><PerformancePage /></ProtectedRoute>} />
            <Route path="my-performance" element={<ProtectedRoute requiredPermission="performance.read_own"><MyPerformancePage /></ProtectedRoute>} />
            <Route path="organization" element={<ProtectedRoute requiredPermission="departments.read"><OrganizationPage /></ProtectedRoute>} />
            <Route path="calendar" element={<ProtectedRoute requiredPermission="calendar.read"><CalendarPage /></ProtectedRoute>} />
            <Route path="audit" element={<ProtectedRoute requiredPermission="audit.read"><AuditPage /></ProtectedRoute>} />
            <Route path="payroll/desktop-archive" element={<ProtectedRoute requiredAnyPermission={["payroll.read_all", "payroll.read_own"]}><DesktopPayrollArchivePage /></ProtectedRoute>} />
            <Route path="leave" element={<ProtectedRoute requiredAnyPermission={["leaves.read_own", "leaves.read_all", "leaves.approve"]}><LeavePage /></ProtectedRoute>} />
            <Route path="attendance/networks" element={<ProtectedRoute requiredPermission="attendance.networks_manage"><AttendanceNetworksPage /></ProtectedRoute>} />

            {/* Business modules guarded by real backend permission policies */}
            <Route
              path="personnel"
              element={
                <ProtectedRoute requiredPermission="employees.read">
                  <PersonnelPage />
                </ProtectedRoute>
              }
            />
            <Route
              path="attendance"
              element={
                <ProtectedRoute requiredAnyPermission={["attendance.read_own", "attendance.read_all"]}>
                  <AttendancePage />
                </ProtectedRoute>
              }
            />
            <Route
              path="payroll"
              element={
                <ProtectedRoute requiredAnyPermission={["payroll.read_all", "payroll.read_own"]}>
                  <PayrollPage />
                </ProtectedRoute>
              }
            />
            <Route
              path="admin"
              element={
                <ProtectedRoute requiredPermission="accounts.manage">
                  <AccountsPage />
                </ProtectedRoute>
              }
            />
          </Route>

          {/* 404 Catch-All */}
          <Route path="*" element={<NotFoundPage />} />
        </Routes>
      </Suspense>
    </RouteErrorBoundary>
  );
};
