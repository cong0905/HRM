import { useState } from "react";
import { useMutation, useQuery } from "@tanstack/react-query";
import { Button, Descriptions, Drawer, Empty, Grid, Input, Pagination, Spin, Table, Typography } from "antd";
import { hrmClient, secureFetch } from "../../api/client";
import { useAuth } from "../../context/AuthContext";
import { Feedback } from "../shared/Feedback";
import { type Schema, unwrap } from "../shared/api";
import { displayDecimal } from "../shared/display";

type Row = Schema<"DesktopPayrollRow">;
const pageSize = 20;

function money(value: string | null) {
  if (value === null) return "—";
  const [integer = "", fraction] = displayDecimal(value).split(".");
  const grouped = integer.replace(/\B(?=(\d{3})+(?!\d))/g, ".");
  return grouped + (fraction ? "," + fraction : "") + " ₫";
}

function period(row: Row) {
  return String(row.month).padStart(2, "0") + "/" + row.year;
}

export function DesktopPayrollArchivePage() {
  const compact = Grid.useBreakpoint().md === false;
  const { hasPermission } = useAuth();
  const canReadAll = hasPermission("payroll.read_all");
  const canExport = !canReadAll || hasPermission("payroll.export");
  const [month, setMonth] = useState("");
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [detail, setDetail] = useState<Row>();
  const [year, monthNumber] = month ? month.split("-").map(Number) : [];
  const archive = useQuery({
    queryKey: ["desktop-payroll-archive", page, year, monthNumber, search],
    queryFn: async ({ signal }) => unwrap(await hrmClient.GET("/api/v1/payroll/desktop-archive", {
      params: { query: { page, pageSize, year, month: monthNumber, search: search || undefined } }, signal,
    })),
    retry: false,
  });
  const rows = archive.isError ? [] : archive.data?.items ?? [];
  const total = archive.data?.totalCount ?? 0;
  const exportCsv = useMutation({
    mutationFn: async () => {
      const app = (window as Window & { ReactNativeWebView?: { postMessage(message: string): void } }).ReactNativeWebView;
      if (app) {
        app.postMessage(JSON.stringify({ type: "exportDesktopPayroll", year, month: monthNumber, search: search || undefined }));
        return;
      }
      const filter = new URLSearchParams();
      if (year && monthNumber) { filter.set("year", String(year)); filter.set("month", String(monthNumber)); }
      if (search) filter.set("search", search);
      const response = await secureFetch("/api/v1/payroll/desktop-archive/export?" + filter, { method: "GET" });
      if (!response.ok) {
        const problem = await response.json().catch(() => null);
        throw new Error(problem?.detail || "Không thể xuất lịch sử lương.");
      }
      const url = URL.createObjectURL(await response.blob());
      const link = document.createElement("a");
      link.href = url;
      link.download = `lich-su-luong-windows${month ? "-" + month : ""}.csv`;
      document.body.appendChild(link);
      link.click();
      link.remove();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
    },
  });
  const empty = <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="Chưa có bản ghi lương phù hợp" />;
  return <section className="business-page">
    <Typography.Title level={2}>Lịch sử lương Windows</Typography.Title>
    <p>Tra cứu số liệu đã lưu trên WinForms theo kỳ lương.</p>
    <div className="business-filters desktop-payroll-filters">
      <label>Kỳ lương <Input type="month" aria-label="Kỳ lương" min="2000-01" max="2100-12" value={month}
        onChange={event => { setMonth(event.target.value); setPage(1); }} /></label>
      {month && <Button onClick={() => { setMonth(""); setPage(1); }}>Tất cả các kỳ</Button>}
      {canReadAll && <Input.Search aria-label="Tìm nhân viên" placeholder="Tên hoặc mã nhân viên" allowClear
        enterButton="Tìm" onSearch={value => { setSearch(value.trim()); setPage(1); }} />}
      {canExport && <Button disabled={!total || archive.isFetching} loading={exportCsv.isPending} onClick={() => exportCsv.mutate()}>Xuất CSV</Button>}
    </div>
    <Feedback error={archive.error} retry={() => void archive.refetch()} />
    <Feedback error={exportCsv.error} />
    {compact ? <section className="records-compact" aria-label="Các bản ghi lương" aria-busy={archive.isFetching}>
      <Spin spinning={archive.isFetching}>
        {rows.length > 0 ? <ul className="records-cards" role="list">
          {rows.map(row => <li className="records-card" key={row.id}>
            <h3>{row.employeeName}</h3>
            <dl>
              <div><dt>Mã nhân viên</dt><dd>{row.employeeCode}</dd></div>
              <div><dt>Kỳ lương</dt><dd>{period(row)}</dd></div>
              <div><dt>Thực nhận</dt><dd><strong>{money(row.net)}</strong></dd></div>
              <div><dt>Trạng thái</dt><dd>{row.status}</dd></div>
            </dl>
            <Button onClick={() => setDetail(row)}>Xem chi tiết</Button>
          </li>)}
        </ul> : !archive.isFetching && !archive.isError && empty}
      </Spin>
      {total > pageSize && <Pagination simple current={page} pageSize={pageSize} total={total} onChange={setPage} />}
    </section> : <div className="business-table" role="region" aria-label="Lịch sử lương Windows" tabIndex={0}>
      <Table<Row> rowKey="id" dataSource={rows} loading={archive.isFetching} scroll={{ x: 780 }}
        pagination={{ current: page, pageSize, total, showSizeChanger: false, onChange: setPage }}
        locale={{ emptyText: empty }} columns={[
          { title: "Mã nhân viên", dataIndex: "employeeCode" },
          { title: "Nhân viên", dataIndex: "employeeName" },
          { title: "Kỳ lương", render: (_, row) => period(row) },
          { title: "Thu nhập", align: "right", dataIndex: "gross", render: money },
          { title: "Khấu trừ", align: "right", dataIndex: "deductions", render: money },
          { title: "Thực nhận", align: "right", dataIndex: "net", render: money },
          { title: "Trạng thái", dataIndex: "status" },
          { title: "Chi tiết", render: (_, row) => <Button onClick={() => setDetail(row)}>Xem chi tiết</Button> },
        ]} />
    </div>}
    <Drawer title="Chi tiết lịch sử lương" aria-label="Chi tiết lịch sử lương" open={!!detail}
      onClose={() => setDetail(undefined)} width={compact ? "100%" : 560}>
      {detail && <Descriptions layout="vertical" column={compact ? 1 : 2} bordered items={[
        { key: "employee", label: "Nhân viên", children: detail.employeeName + " · " + detail.employeeCode },
        { key: "period", label: "Kỳ lương", children: period(detail) },
        { key: "status", label: "Trạng thái", children: detail.status },
        { key: "calculated", label: "Ngày tính", children: detail.calculatedAt.slice(0, 10).split("-").reverse().join("/") },
        { key: "base", label: "Lương cơ bản", children: money(detail.baseSalary) },
        { key: "days", label: "Ngày làm việc", children: detail.workDays },
        { key: "overtimeHours", label: "Giờ làm thêm", children: displayDecimal(detail.overtimeHours) },
        { key: "overtime", label: "Tiền làm thêm", children: money(detail.overtimePay) },
        { key: "allowance", label: "Phụ cấp", children: money(detail.allowances) },
        { key: "bonus", label: "Thưởng", children: money(detail.bonus) },
        { key: "penalty", label: "Phạt", children: money(detail.penalty) },
        { key: "social", label: "BHXH", children: money(detail.socialInsurance) },
        { key: "health", label: "BHYT", children: money(detail.healthInsurance) },
        { key: "unemployment", label: "BHTN", children: money(detail.unemploymentInsurance) },
        { key: "tax", label: "Thuế TNCN", children: money(detail.incomeTax) },
        { key: "gross", label: "Tổng thu nhập", children: money(detail.gross) },
        { key: "deductions", label: "Tổng khấu trừ", children: money(detail.deductions) },
        { key: "net", label: "Thực nhận", children: <strong>{money(detail.net)}</strong> },
      ]} />}
    </Drawer>
  </section>;
}
