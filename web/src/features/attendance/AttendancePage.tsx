import { useState } from "react";
import { useMutation, useQuery } from "@tanstack/react-query";
import { Alert, Button, Empty, Form, Grid, Input, Modal, Pagination, Select, Space, Spin, Table, Tabs, Tag, Typography } from "antd";
import { useAuth } from "../../context/AuthContext";
import { ApiClientError } from "../../api/types";
import { calendarApi, personnelApi } from "../shared/api";
import { Feedback } from "../shared/Feedback";
import { EmployeePicker } from "../shared/EmployeePicker";
import { PeriodNotice, usePeriodGuard } from "../shared/PeriodGuard";
import { useCommand } from "../shared/commands";
import { attendanceApi, businessInstant, businessTimeInput, type Attendance } from "./api";
import { useEmployeeLabels } from "../shared/EmployeeLabels";
import { displayDecimal } from "../shared/display";

const labels: Record<string, string> = { MissingCheckout: "Thiếu giờ ra", Corrected: "Đã điều chỉnh", Complete: "Đủ giờ vào/ra", CheckedIn: "Đang trong ca", Incomplete: "Điều chỉnh chưa có giờ ra" };
const time = (value?: string | null) => value ? new Date(value).toLocaleString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh" }) : "—";
const timeOnDay = (day: string, value?: string | null) => {
  const local = businessTimeInput(value);
  return local.startsWith(day + "T") ? local.slice(11, 19) : time(value);
};
type Edit = { checkInUtc: string; checkOutUtc?: string; minutes?: string; reason: string };
type ManualAttendance = { employeeId: string; day: string; checkIn: string; checkOut?: string; reason: string };
type RegisterFilters = { employeeId?: string; from?: string; to?: string; status?: string };

function RecordAttendance({ selfId, onNotice }: { selfId?: string; onNotice: (text: string) => void }) {
  const [open, setOpen] = useState(false);
  const [form] = Form.useForm<ManualAttendance>();
  const day = Form.useWatch("day", form);
  const guard = usePeriodGuard(day);
  const command = useCommand((values: ManualAttendance, key) => attendanceApi.record(values.employeeId, values.day, {
    checkInUtc: businessInstant(`${values.day}T${values.checkIn}:00`),
    checkOutUtc: values.checkOut ? businessInstant(`${values.day}T${values.checkOut}:00`) : null,
    reason: values.reason.trim(),
  }, key), ["attendance", "period-state"], () => {
    setOpen(false);
    onNotice("Đã thêm chấm công bù.");
  });
  return <>
    <Button type="primary" onClick={() => { form.resetFields(); command.reset(); setOpen(true); }}>Thêm chấm công bù</Button>
    <Modal open={open} title="Thêm chấm công bù" footer={null} closable={!command.isPending}
      maskClosable={!command.isPending} onCancel={() => { if (!command.isPending) setOpen(false); }}>
      <Form form={form} layout="vertical" disabled={command.isPending} onFinish={values => command.mutate(values)}>
        <Form.Item label="Nhân viên" name="employeeId" rules={[{ required: true }, {
          validator: (_, employeeId) => selfId && employeeId === selfId ? Promise.reject(new Error("Hãy chọn nhân viên khác.")) : Promise.resolve(),
        }]}><EmployeePicker /></Form.Item>
        <Form.Item label="Ngày công" name="day" rules={[{ required: true }]}><Input type="date" /></Form.Item>
        {day && <PeriodNotice guard={guard} />}
        <Form.Item label="Giờ vào (giờ Việt Nam)" name="checkIn" rules={[{ required: true }]}><Input type="time" /></Form.Item>
        <Form.Item label="Giờ ra (giờ Việt Nam)" name="checkOut"><Input type="time" /></Form.Item>
        <Form.Item label="Lý do thêm công" name="reason"
          rules={[{ required: true, transform: (value: string) => value?.trim(), min: 10, message: "Nhập lý do ít nhất 10 ký tự." }]}><Input.TextArea maxLength={500} /></Form.Item>
        <Feedback error={command.error} />
        <Button type="primary" htmlType="submit" loading={command.isPending} disabled={!guard.canWrite}>Lưu chấm công bù</Button>
      </Form>
    </Modal>
  </>;
}

function RowActions({ row, selfId, identityKnown, onEdit }: { row: Attendance; selfId?: string; identityKnown: boolean; onEdit: (row: Attendance, mode: "adjust" | "overtime") => void }) {
  const guard = usePeriodGuard(row.businessDate);
  const isSelf = row.employeeId === selfId;
  if (guard.closed) return <Tag>Kỳ đã khóa · chỉ xem</Tag>;
  return <Space direction="vertical"><Space wrap>
    <Button disabled={!guard.canWrite || !identityKnown || isSelf} onClick={() => onEdit(row, "adjust")}>Điều chỉnh</Button>
    <Button disabled={!guard.canWrite || !identityKnown || isSelf || !row.checkOutUtc || Number(row.confirmedOvertimeMinutes) > 0} onClick={() => onEdit(row, "overtime")}>Xác nhận OT</Button>
  </Space>{isSelf && <span>Không tự điều chỉnh công.</span>}<Feedback error={guard.error} retry={() => void guard.refetch()} /></Space>;
}

function AttendanceRegister({ team, onNotice }: { team: boolean; onNotice: (text: string) => void }) {
  const { hasPermission } = useAuth();
  const compact = Grid.useBreakpoint().md === false;
  const [page, setPage] = useState(1);
  const [filters, setFilters] = useState<RegisterFilters>({});
  const [filterForm] = Form.useForm<RegisterFilters>();
  const [selected, setSelected] = useState<{ row: Attendance; mode: "adjust" | "overtime" }>();
  const [form] = Form.useForm<Edit>();
  const own = useQuery({ queryKey: ["my-profile"], queryFn: ({ signal }) => personnelApi.me(signal), enabled: team && hasPermission("attendance.manage"), retry: false });
  const noProfile = own.error instanceof ApiClientError && own.error.status === 404 && own.error.code === "employee.not_found";
  const query = useQuery({ queryKey: ["attendance", team ? "team" : "mine", page, filters], queryFn: ({ signal }) => team
    ? attendanceApi.team({ page, pageSize: 20, ...filters }, signal) : attendanceApi.mine(page, { from: filters.from, to: filters.to }, signal), retry: false });
  const clock = useQuery({ queryKey: ["business-time"], queryFn: ({ signal }) => calendarApi.now(signal), enabled: !team, retry: false });
  const businessDay = clock.data?.businessDate;
  const applyDateShortcut = (period?: "today" | "month") => {
    if (period && !businessDay) return;
    const [year, month] = (businessDay || "").split("-").map(Number);
    const from = period === "today" ? businessDay : period === "month" ? businessDay?.slice(0, 7) + "-01" : undefined;
    const to = period === "today" ? businessDay : period === "month" && year && month
      ? new Date(Date.UTC(year, month, 0)).toISOString().slice(0, 10) : undefined;
    filterForm.setFieldsValue({ from: from || "", to: to || "" });
    setPage(1);
    setFilters({ from, to });
  };
  const names = useEmployeeLabels(team && !query.isError ? query.data?.items.map(row => row.employeeId) || [] : []);
  const guard = usePeriodGuard(selected?.row.businessDate);
  const command = useCommand(async (values: Edit, key) => {
    const row = selected!.row;
    if (selected!.mode === "overtime") return attendanceApi.overtime(row, { minutes: values.minutes!, reason: values.reason, rowVersion: row.rowVersion }, key);
    return attendanceApi.adjust(row, { checkInUtc: businessInstant(values.checkInUtc, row.checkInUtc),
      checkOutUtc: values.checkOutUtc ? businessInstant(values.checkOutUtc, row.checkOutUtc) : null, reason: values.reason, rowVersion: row.rowVersion }, key);
  }, ["attendance", "period-state"], () => { onNotice("Đã lưu quyết định điều chỉnh công trên máy chủ."); setSelected(undefined); }, `${selected?.mode}:${selected?.row.id}:${selected?.row.rowVersion}`);
  const reload = useMutation({ mutationFn: () => attendanceApi.get(selected!.row.employeeId, selected!.row.businessDate),
    onSuccess: row => { setSelected(previous => previous && { ...previous, row }); form.setFieldsValue({ checkInUtc: businessTimeInput(row.checkInUtc), checkOutUtc: businessTimeInput(row.checkOutUtc), reason: "", minutes: "" }); command.reset(); } });
  const edit = (row: Attendance, mode: "adjust" | "overtime") => { command.reset(); reload.reset(); form.resetFields(); form.setFieldsValue({ checkInUtc: businessTimeInput(row.checkInUtc), checkOutUtc: businessTimeInput(row.checkOutUtc) }); setSelected({ row, mode }); };
  const conflict = command.error instanceof ApiClientError && command.error.isConflict;
  const rows = query.isError ? [] : query.data?.items ?? [];
  const total = query.isError ? 0 : query.data?.totalCount ?? 0;
  const registerTitle = team ? "Công trong phạm vi quản lý" : "Lịch sử công của tôi";
  const statusTag = (row: Attendance) => <Tag color={row.status === "MissingCheckout" ? "orange" : "blue"}>{labels[row.status] || row.status}</Tag>;
  const canAdjust = team && hasPermission("attendance.manage");
  const rowActions = (row: Attendance) => <RowActions row={row} selfId={own.isError ? undefined : own.data?.id}
    identityKnown={own.isSuccess || noProfile} onEdit={edit} />;
  return <>
    {!team && <Typography.Title level={3}>Lịch sử chấm công</Typography.Title>}
    <Form<RegisterFilters> form={filterForm} name="attendance-filters" layout={compact ? "vertical" : "inline"} className="business-filters"
      onFinish={v => { setPage(1); setFilters({ employeeId: v.employeeId || undefined, from: v.from || undefined, to: v.to || undefined, status: v.status || undefined }); }}>
      {team && hasPermission("employees.read") && <Form.Item name="employeeId" label="Nhân viên"><EmployeePicker /></Form.Item>}
      <Form.Item name="from" label="Từ ngày"><Input type="date" /></Form.Item>
      <Form.Item name="to" label="Đến ngày" dependencies={["from"]} rules={[({ getFieldValue }) => ({
        validator: (_, value: string | undefined) => value && getFieldValue("from") > value
          ? Promise.reject(new Error("Đến ngày phải từ Từ ngày trở đi.")) : Promise.resolve(),
      })]}><Input type="date" /></Form.Item>
      {team && <Form.Item name="status" label="Trạng thái công"><Select allowClear className="status-filter" options={Object.entries(labels).map(([value, label]) => ({ value, label }))} /></Form.Item>}
      <Button htmlType="submit">Lọc công</Button>
      {!team && <Space wrap>
        <Button disabled={!businessDay} onClick={() => applyDateShortcut("today")}>Hôm nay</Button>
        <Button disabled={!businessDay} onClick={() => applyDateShortcut("month")}>Tháng này</Button>
        <Button onClick={() => applyDateShortcut()}>Tất cả ngày</Button>
      </Space>}
    </Form>
    <Feedback error={query.error || names.error} retry={() => { void query.refetch(); void names.refetch(); }} />
    {team && hasPermission("attendance.manage") && !noProfile && <Feedback error={own.error} retry={() => void own.refetch()} />}
    {team && hasPermission("attendance.manage") && hasPermission("employees.read") && (own.isSuccess || noProfile) &&
      <RecordAttendance selfId={own.data?.id} onNotice={onNotice} />}
    {compact ? <section className="records-compact attendance-records" aria-label={registerTitle} aria-busy={query.isFetching}>
      <Spin spinning={query.isFetching}>
        {rows.length > 0 ? <ul className="records-cards" role="list">
          {rows.map(row => <li className="records-card compact-read-card attendance-record" key={row.id}>
            <header><h3>{team ? names.labels.get(row.employeeId) ?? "Nhân viên" : <time dateTime={row.businessDate}>{row.businessDate}</time>}</h3>{statusTag(row)}</header>
            {team && <time className="attendance-record-date" dateTime={row.businessDate}>{row.businessDate}</time>}
            <dl>
              <div><dt>Giờ vào</dt><dd>{timeOnDay(row.businessDate, row.checkInUtc)}</dd></div>
              <div><dt>Giờ ra</dt><dd>{timeOnDay(row.businessDate, row.checkOutUtc)}</dd></div>
              <div><dt>Phút công</dt><dd>{displayDecimal(row.eligibleMinutes)}</dd></div>
              <div><dt>OT đã xác nhận (phút)</dt><dd>{displayDecimal(row.confirmedOvertimeMinutes)}</dd></div>
              <div><dt>Đi muộn (phút)</dt><dd>{displayDecimal(row.lateMinutes)}</dd></div>
              <div><dt>Về sớm (phút)</dt><dd>{displayDecimal(row.earlyLeaveMinutes)}</dd></div>
            </dl>
            {canAdjust && <div className="attendance-record-actions">{rowActions(row)}</div>}
          </li>)}
        </ul> : !query.isFetching && !query.isError && <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="Không có bản ghi chấm công phù hợp" />}
      </Spin>
      {total > 20 && <Pagination simple current={page} pageSize={20} total={total} onChange={setPage} />}
    </section> : <div className="business-table" role="region" aria-label={registerTitle} tabIndex={0}><Table<Attendance> rowKey="id" dataSource={rows} loading={query.isFetching} scroll={{ x: team ? 1100 : 850 }} pagination={{ current: page, pageSize: 20, total, showSizeChanger: false, onChange: setPage }} columns={[
      { title: "Ngày công", dataIndex: "businessDate" }, ...(team ? [{ title: "Nhân viên", render: (_: unknown, row: Attendance) => names.labels.get(row.employeeId) || row.employeeId }] : []),
      { title: "Giờ vào", dataIndex: "checkInUtc", render: time }, { title: "Giờ ra", dataIndex: "checkOutUtc", render: time },
      { title: "Trạng thái", render: (_, row) => statusTag(row) },
      { title: "Phút công", dataIndex: "eligibleMinutes", render: displayDecimal }, { title: "Muộn / sớm (phút)", render: (_, row) => `${displayDecimal(row.lateMinutes)} / ${displayDecimal(row.earlyLeaveMinutes)}` },
      { title: "OT đã xác nhận (phút)", dataIndex: "confirmedOvertimeMinutes", render: displayDecimal },
      ...(canAdjust ? [{ title: "Thao tác", render: (_: unknown, row: Attendance) => rowActions(row) }] : []),
    ]} /></div>}
    <Modal open={!!selected} title={`${selected?.mode === "adjust" ? "Điều chỉnh công" : "Xác nhận OT"} · ${selected?.row.businessDate || ""}`} footer={null} destroyOnClose closable={!command.isPending} maskClosable={!command.isPending} onCancel={() => { if (!command.isPending) setSelected(undefined); }}>
      <p>Giờ nhập theo Việt Nam (UTC+07:00). Giờ ngoài ca không tự trở thành OT.</p><PeriodNotice guard={guard} />
      <Feedback error={command.error || reload.error} />
      {conflict && <Alert type="warning" message="Bản nhập được giữ lại" description={<><p>Tải dữ liệu mới trước khi quyết định lại. Thao tác này thay bản nhập bằng dữ liệu mới trên máy chủ.</p><Button loading={reload.isPending} onClick={() => reload.mutate()}>Dùng bản mới của ngày công</Button></>} />}
      <Form name="attendance-adjustment" form={form} layout="vertical" onFinish={v => command.mutate(v)} disabled={command.isPending}>
        {selected?.mode === "adjust" ? <><Form.Item name="checkInUtc" label="Giờ vào thực tế" rules={[{ required: true }]}><Input type="datetime-local" step="0.001" /></Form.Item>
          <Form.Item name="checkOutUtc" label="Giờ ra thực tế (có thể để trống)"><Input type="datetime-local" step="0.001" /></Form.Item></>
          : <Form.Item name="minutes" label="Số phút OT xác nhận" rules={[{ required: true }, { pattern: /^(?:\d+)(?:\.\d+)?$/, message: "Nhập số phút dương, tối đa 1440." }]}><Input inputMode="decimal" maxLength={20} /></Form.Item>}
        <Form.Item name="reason" label="Lý do điều chỉnh" rules={[{ required: true, min: 10, whitespace: true, message: "Nhập lý do ít nhất 10 ký tự." }]}><Input.TextArea maxLength={500} /></Form.Item>
        <Button type="primary" htmlType="submit" loading={command.isPending} disabled={!guard.canWrite || conflict}>Lưu quyết định công</Button>
      </Form>
    </Modal>
  </>;
}

function OwnClock({ onNotice }: { onNotice: (value: string) => void }) {
  const [note, setNote] = useState("");
  const shift = useQuery({ queryKey: ["attendance", "shift"], queryFn: ({ signal }) => attendanceApi.shift(signal), retry: false });
  const today = useQuery({ queryKey: ["attendance", "today"], queryFn: ({ signal }) => attendanceApi.today(signal), retry: false });
  const network = useQuery({ queryKey: ["attendance", "network"], queryFn: ({ signal }) => attendanceApi.network(signal), retry: false });
  const missing = today.error instanceof ApiClientError && today.error.status === 404 && today.error.code === "attendance.not_found";
  const guard = usePeriodGuard(shift.data?.businessDate);
  const check = useCommand(({ mode, note }: { mode: "in" | "out"; note: string }, key) => attendanceApi.check(mode, note, key), ["attendance"], () => onNotice("Đã ghi nhận chấm công theo giờ máy chủ."));
  const refreshNetwork = () => { void network.refetch(); };
  const ready = guard.canWrite && !check.isPending && !network.isFetching && network.isSuccess
    && network.data.canClock && shift.isSuccess && shift.data.calendarConfigured && !shift.data.approvedLeave && (today.isSuccess || missing);
  const submit = (mode: "in" | "out") => check.mutate({ mode, note }, {
    onError: error => {
      if (error instanceof ApiClientError && error.code?.startsWith("attendance.network_")) refreshNetwork();
    },
  });
  const networkMessage = network.data?.blockReason === "attendance.network_not_configured"
    ? "Chưa có danh sách mạng chấm công. Hãy liên hệ quản trị viên."
    : "Mạng hiện tại chưa được phép chấm công. Hãy kết nối mạng công ty rồi kiểm tra lại.";
  return <section className="clock-panel"><Typography.Title level={3}>Chấm công hôm nay</Typography.Title>
    <p>Ngày nghiệp vụ: {shift.data?.businessDate || "Đang tải…"} · Giờ máy chủ: {time(shift.data?.serverTimeUtc)}</p>
    <Feedback error={shift.error || (!missing && today.error) || check.error} retry={() => { void today.refetch(); void shift.refetch(); }} /><PeriodNotice guard={guard} />
    {shift.data && (
      !shift.data.calendarConfigured ? <Alert type="warning" showIcon message="Hôm nay chưa có lịch làm việc áp dụng. Hãy liên hệ quản trị viên." />
        : shift.data.approvedLeave ? <Alert type="info" showIcon message="Hôm nay bạn có ngày nghỉ phép đã duyệt." />
        : <p>{shift.data.shift ? `Ca làm ${shift.data.shift.startsAt.slice(0, 5)} – ${shift.data.shift.endsAt.slice(0, 5)}`
          : "Hôm nay là ngày nghỉ theo lịch."}</p>
    )}
    {network.isError && <Feedback error={network.error} retry={refreshNetwork} />}
    {!network.isError && <Space wrap>
      <span role="status">{network.isFetching ? "Đang kiểm tra mạng chấm công…"
        : network.data?.enforcementEnabled
          ? network.data.canClock ? "Mạng hiện tại được phép chấm công." : networkMessage
          : "Kiểm tra mạng trên máy chủ đang tắt."}</span>
      <Button onClick={refreshNetwork} loading={network.isFetching} disabled={check.isPending}>Kiểm tra lại mạng</Button>
    </Space>}
    <label>Ghi chú chấm công<Input.TextArea value={note} onChange={e => setNote(e.target.value)} maxLength={200} disabled={check.isPending} /></label>
    <Space wrap><Button type="primary" loading={check.isPending && check.variables?.mode === "in"} disabled={!ready || !!today.data} onClick={() => submit("in")}>Vào ca</Button>
      <Button loading={check.isPending && check.variables?.mode === "out"} disabled={!ready || !today.data || !!today.data.checkOutUtc} onClick={() => submit("out")}>Ra ca</Button></Space>
    <p>{today.data ? `Giờ vào: ${time(today.data.checkInUtc)} · Giờ ra: ${time(today.data.checkOutUtc)}` : missing ? "Chưa có lần vào ca hôm nay." : "Đang tải trạng thái công."}</p>
  </section>;
}

export function AttendancePage() {
  const { hasPermission } = useAuth();
  const [notice, setNotice] = useState("");
  const canTeam = hasPermission("attendance.read_all");
  return <section className="business-page"><Typography.Title level={2}>Chấm công</Typography.Title><Typography.Text type="secondary">Công tính theo lịch có phiên bản và giờ máy chủ. Dữ liệu kỳ đã khóa chỉ được xem.</Typography.Text>
    {notice && <Alert type="success" showIcon message={notice} closable onClose={() => setNotice("")} />}
    <Tabs defaultActiveKey={canTeam ? "team" : "mine"} destroyInactiveTabPane items={[
      ...(hasPermission("attendance.read_own") ? [{ key: "mine", label: "Công của tôi", children: <><OwnClock onNotice={setNotice} /><AttendanceRegister team={false} onNotice={setNotice} /></> }] : []),
      ...(canTeam ? [{ key: "team", label: "Quản lý công", children: <AttendanceRegister team onNotice={setNotice} /> }] : []),
    ]} />
  </section>;
}
