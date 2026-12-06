import { useState } from "react";
import { useMutation, useQuery } from "@tanstack/react-query";
import { Alert, Button, Descriptions, Empty, Form, Grid, Input, InputNumber, Modal, Pagination, Select, Space, Spin, Table, Tabs, Tag, Typography } from "antd";
import { useAuth } from "../../context/AuthContext";
import { ApiClientError } from "../../api/types";
import { calendarApi, personnelApi, type Schema } from "../shared/api";
import { EmployeePicker } from "../shared/EmployeePicker";
import { Feedback } from "../shared/Feedback";
import { PeriodNotice, usePeriodGuard } from "../shared/PeriodGuard";
import { useCommand } from "../shared/commands";
import { leaveApi, leaveTypeLabels, type Leave, type LeaveInput, type LeaveTeamFilters } from "./api";
import { LeaveCalendar } from "./LeaveCalendar";
import { useEmployeeLabels } from "../shared/EmployeeLabels";
import { displayDecimal } from "../shared/display";

const statuses: Record<string, string> = { Pending: "Chờ duyệt", Approved: "Đã duyệt", Rejected: "Từ chối", Cancelled: "Đã hủy" };
const actions = { approve: "Duyệt đơn", reject: "Từ chối đơn", cancel: "Hủy đơn" };
type Mode = keyof typeof actions;
type LeaveFilterDraft = Omit<LeaveTeamFilters, "year"> & { year?: string };

function Balance({ rows }: { rows?: Schema<"LeaveBalanceResponse">[] }) {
  return rows?.length ? <Space direction="vertical" className="full-width">{rows.map(row => <Descriptions key={row.id} size="small" bordered column={{ xs: 1, sm: 3 }} items={[
    { key: "allocated", label: `Quỹ năm ${row.year}`, children: displayDecimal(row.allocatedDays) }, { key: "used", label: "Đã dùng (ngày)", children: displayDecimal(row.usedDays) }, { key: "remaining", label: "Còn lại (ngày)", children: displayDecimal(row.remainingDays) },
  ]} />)}</Space> : <Alert type="info" message="Chưa được cấp quỹ cho năm đã chọn. Liên hệ HR trước khi gửi đơn." />;
}

function LeaveBalancePanel({ onNotice }: { onNotice: (message: string) => void }) {
  type Grant = Schema<"GrantLeaveBalanceRequest">;
  const [form] = Form.useForm<Grant>();
  const employeeId: string | undefined = Form.useWatch("employeeId", form);
  const year: number | undefined = Form.useWatch("year", form);
  const validYear = year !== undefined && Number.isInteger(year) && year >= 2000 && year <= 2100;
  const currentYear = Number(new Intl.DateTimeFormat("en-US", { year: "numeric", timeZone: "Asia/Ho_Chi_Minh" }).format(new Date()));
  const balance = useQuery({ queryKey: ["leave-balances", employeeId, year], enabled: !!employeeId && validYear,
    queryFn: ({ signal }) => leaveApi.balances(employeeId!, year!, signal), retry: false });
  const grant = useCommand((value: Grant, key) => leaveApi.grantBalance({ ...value, reason: value.reason.trim() }, key),
    ["leave-balances"], () => onNotice("Đã cấp quỹ phép và ghi lịch sử thay đổi."), `${employeeId}:${year}`);
  const hasBalance = balance.isSuccess && balance.data.length !== 0;
  return <section className="clock-panel" aria-labelledby="leave-balance-title">
    <Typography.Title level={3} id="leave-balance-title">Cấp quỹ phép năm</Typography.Title>
    <Typography.Paragraph type="secondary">Chọn nhân viên và năm để xem số dư. Mỗi nhân viên được cấp quỹ một lần cho mỗi năm.</Typography.Paragraph>
    <Form<Grant> form={form} layout="vertical" name="leave-balance-grant" initialValues={{ year: currentYear, days: "12" }}
      disabled={grant.isPending} onValuesChange={changed => {
        if (grant.error) grant.reset();
        if ("employeeId" in changed || "year" in changed) form.setFieldsValue({ reason: "", days: "12" });
      }}
      onFinish={value => { if (balance.isSuccess && !hasBalance) grant.mutate(value); }}>
      <Form.Item name="employeeId" label="Nhân viên" rules={[{ required: true, message: "Chọn nhân viên." }]}><EmployeePicker /></Form.Item>
      <Form.Item name="year" label="Năm cấp phép" rules={[{ required: true, type: "integer", min: 2000, max: 2100, message: "Nhập năm từ 2000 đến 2100." }]}>
        <InputNumber min={2000} max={2100} precision={0} className="full-width" />
      </Form.Item>
      <Feedback error={balance.error} retry={() => void balance.refetch()} />
      {balance.isFetching && <p role="status">Đang tải quỹ phép…</p>}
      {hasBalance && <Balance rows={balance.data} />}
      {balance.isSuccess && !hasBalance && <>
        <Form.Item name="days" label="Số ngày cấp" rules={[{ required: true, message: "Nhập số ngày từ 1 đến 365." }]}>
          <InputNumber stringMode min="1" max="365" precision={2} step="0.5" className="full-width" />
        </Form.Item>
        <Form.Item name="reason" label="Lý do cấp quỹ" rules={[{ required: true, whitespace: true, message: "Nhập lý do cấp quỹ." }]}>
          <Input.TextArea maxLength={500} rows={3} />
        </Form.Item>
        <Button type="primary" htmlType="submit" loading={grant.isPending} disabled={balance.isFetching}>Cấp quỹ phép</Button>
      </>}
      <Feedback error={grant.error} />
    </Form>
  </section>;
}

function LeaveComposer({ onNotice }: { onNotice: (message: string) => void }) {
  const [form] = Form.useForm<LeaveInput>();
  const start: string | undefined = Form.useWatch("startDate", form), end: string | undefined = Form.useWatch("endDate", form);
  const [showCalendar, setShowCalendar] = useState(false);
  const clock = useQuery({ queryKey: ["business-time"], queryFn: ({ signal }) => calendarApi.now(signal), retry: false });
  const year = Number(start?.slice(0, 4) || clock.data?.businessDate.slice(0, 4) || 0);
  const balance = useQuery({ queryKey: ["leave-balances", "mine", year], queryFn: ({ signal }) => leaveApi.ownBalances(year, signal), enabled: year >= 2000 && year <= 2100, retry: false });
  const guard = usePeriodGuard(start, end);
  const types = useQuery({ queryKey: ["leave-types"], queryFn: ({ signal }) => leaveApi.types(signal), retry: false });
  const selectedType = Form.useWatch("leaveTypeCode", form) ?? "Annual";
  const requiresBalance = types.data?.find(type => type.code === selectedType)?.usesAnnualBalance ?? true;
  const command = useCommand((values: LeaveInput, key) => leaveApi.create(values, key), ["leaves", "leave-balances"], () => { form.resetFields(); setShowCalendar(false); onNotice("Đã gửi đơn nghỉ phép. Với phép năm, quỹ chỉ bị trừ khi đơn được duyệt."); });
  return <section className="leave-composer"><Typography.Title level={3}>Gửi đơn nghỉ phép</Typography.Title>
    <Alert type="info" showIcon message="Chỉ hỗ trợ ngày nguyên trong cùng một năm" description="Đơn qua năm chưa được hỗ trợ; hãy tạo đơn riêng cho từng năm. Máy chủ kiểm tra quỹ, lịch làm việc, trùng đơn và kỳ đã khóa." />
    <Feedback error={clock.error || balance.error} retry={() => { void clock.refetch(); void balance.refetch(); }} />
    {balance.isSuccess && <Balance rows={balance.data} />}
    <Form name="leave-composer" form={form} initialValues={{ leaveTypeCode: "Annual" }} layout="vertical" onFinish={v => command.mutate(v)} disabled={command.isPending} onFinishFailed={({ errorFields }) => form.scrollToField(errorFields[0]?.name, { focus: true })}>
      <Form.Item name="leaveTypeCode" label="Loại nghỉ phép">
        <Select loading={types.isLoading} options={types.data?.map(type => ({ value: type.code, label: type.label })) ?? [{ value: "Annual", label: "Phép năm" }]} />
      </Form.Item>
      <div className="form-grid"><Form.Item name="startDate" label="Nghỉ từ ngày" rules={[{ required: true }]}><Input type="date" min="2000-01-01" max="2100-12-31" /></Form.Item>
        <Form.Item name="endDate" label="Nghỉ đến ngày" dependencies={["startDate"]} rules={[{ required: true }, { validator: (_, value: string) => !value || !start || (value >= start && value.slice(0, 4) === start.slice(0, 4)) ? Promise.resolve() : Promise.reject(new Error("Ngày kết thúc phải từ ngày bắt đầu và cùng năm.")) }]}><Input type="date" min="2000-01-01" max="2100-12-31" /></Form.Item></div>
      <Form.Item name="reason" label="Lý do nghỉ phép" rules={[{ required: true, whitespace: true }]}><Input.TextArea maxLength={500} /></Form.Item>
      <PeriodNotice guard={guard} /><Feedback error={command.error} />
      <Space wrap><Button type="primary" htmlType="submit" loading={command.isPending} disabled={!guard.canWrite || (requiresBalance && !balance.isSuccess)}>Gửi đơn nghỉ phép</Button>
        <Button disabled={!start || !end || start > end || start.slice(0, 4) !== end.slice(0, 4)} onClick={() => setShowCalendar(v => !v)}>Xem lịch ngày nghỉ</Button></Space>
    </Form>
    {showCalendar && start && end && <LeaveCalendar key={`${start}-${end}`} start={start} end={end} />}
  </section>;
}

function LeaveActions({ row, team, selfId, identityKnown, onAction }: { row: Leave; team: boolean; selfId?: string; identityKnown: boolean; onAction: (row: Leave, mode: Mode) => void }) {
  const { hasPermission } = useAuth();
  const guard = usePeriodGuard(row.startDate, row.endDate);
  const self = row.employeeId === selfId;
  if (row.status !== "Pending") return <span>Đã xử lý</span>;
  if (guard.closed) return <Tag>Kỳ đã khóa · chỉ xem</Tag>;
  return <Space direction="vertical"><Space wrap>
    {!team && hasPermission("leaves.cancel_own") && <Button disabled={!guard.canWrite} onClick={() => onAction(row, "cancel")}>Hủy đơn</Button>}
    {team && hasPermission("leaves.approve") && <><Button disabled={!guard.canWrite || !identityKnown || self} onClick={() => onAction(row, "approve")}>Duyệt đơn</Button><Button danger disabled={!guard.canWrite || !identityKnown || self} onClick={() => onAction(row, "reject")}>Từ chối đơn</Button></>}
  </Space>{team && self && <span>Không được tự duyệt hoặc từ chối đơn của mình.</span>}<Feedback error={guard.error} retry={() => void guard.refetch()} /></Space>;
}

function LeaveRegister({ team, onNotice }: { team: boolean; onNotice: (message: string) => void }) {
  const { hasPermission } = useAuth();
  const compact = Grid.useBreakpoint().md === false;
  const [page, setPage] = useState(1);
  const [filters, setFilters] = useState<LeaveTeamFilters>({ status: "Pending" });
  const [filterForm] = Form.useForm<LeaveFilterDraft>();
  const [selected, setSelected] = useState<{ row: Leave; mode: Mode }>();
  const [calendar, setCalendar] = useState<Leave>();
  const [form] = Form.useForm<{ reason: string }>();
  const own = useQuery({ queryKey: ["my-profile"], queryFn: ({ signal }) => personnelApi.me(signal), retry: false });
  const noProfile = own.error instanceof ApiClientError && own.error.status === 404 && own.error.code === "employee.not_found";
  const query = useQuery({ queryKey: ["leaves", team ? "team" : "mine", page, filters], queryFn: ({ signal }) => team ? leaveApi.team({ page, pageSize: 20, ...filters }, signal) : leaveApi.mine(page, signal), retry: false });
  const names = useEmployeeLabels(team && !query.isError ? query.data?.items.map(row => row.employeeId) || [] : []);
  const guard = usePeriodGuard(selected?.row.startDate, selected?.row.endDate);
  const command = useCommand(({ reason }: { reason: string }, key) => leaveApi.decide(selected!.mode, selected!.row.id, { reason, rowVersion: selected!.row.rowVersion }, key), ["leaves", "leave-balances", "attendance", "period-state"], () => {
    onNotice("Máy chủ đã ghi nhận quyết định đối với đơn nghỉ phép."); setSelected(undefined);
  }, `${selected?.mode}:${selected?.row.id}:${selected?.row.rowVersion}`);
  const latest = useMutation({ mutationFn: () => leaveApi.get(selected!.row.id), onSuccess: row => { setSelected(previous => previous && { ...previous, row }); command.reset(); } });
  const balance = useQuery({ queryKey: ["leave-balances", selected?.row.employeeId, selected?.row.startDate.slice(0, 4)], enabled: !!selected && team,
    queryFn: ({ signal }) => leaveApi.balances(selected!.row.employeeId, Number(selected!.row.startDate.slice(0, 4)), signal), retry: false });
  const open = (row: Leave, mode: Mode) => { form.resetFields(); command.reset(); latest.reset(); setSelected({ row, mode }); };
  const conflict = command.error instanceof ApiClientError && command.error.isConflict;
  const rows = query.isError ? [] : query.data?.items ?? [];
  const title = team ? "Hàng đợi duyệt nghỉ phép" : "Đơn nghỉ phép của tôi";
  const leaveType = (row: Leave) => leaveTypeLabels[row.leaveTypeCode ?? "Annual"] ?? "—";
  const rowActions = (row: Leave) => <LeaveActions row={row} team={team} selfId={own.isError ? undefined : own.data?.id}
    identityKnown={own.isSuccess || noProfile} onAction={open} />;
  const statusTag = (row: Leave) => <Tag color={row.status === "Pending" ? "orange" : "blue"}>{statuses[row.status] || row.status}</Tag>;
  return <>
    {team && <Form<LeaveFilterDraft> name="leave-team-filters" form={filterForm} layout={compact ? "vertical" : "inline"}
      initialValues={{ status: "Pending", keyword: "", year: "", from: "", to: "" }} className="business-filters"
      onFinish={values => {
        setPage(1);
        setFilters({ employeeId: values.employeeId || undefined, status: values.status || undefined,
          year: values.year ? Number(values.year) : undefined, from: values.from || undefined,
          to: values.to || undefined, keyword: values.keyword?.trim() || undefined });
      }}>
      <Form.Item name="keyword" label="Tên hoặc mã nhân viên"><Input maxLength={150} autoComplete="off" /></Form.Item>
      {hasPermission("employees.read") && <Form.Item name="employeeId" label="Nhân viên"><EmployeePicker /></Form.Item>}
      <Form.Item name="status" label="Trạng thái đơn"><Select allowClear className="status-filter" options={Object.entries(statuses).map(([value, label]) => ({ value, label }))} /></Form.Item>
      <Form.Item name="year" label="Năm"><Input type="number" min={2000} max={2100} /></Form.Item>
      <Form.Item name="from" label="Từ ngày nghỉ"><Input type="date" /></Form.Item>
      <Form.Item name="to" label="Đến ngày nghỉ" dependencies={["from"]} rules={[({ getFieldValue }) => ({
        validator: (_, end?: string) => end && getFieldValue("from") > end
          ? Promise.reject(new Error("Ngày kết thúc phải bằng hoặc sau ngày bắt đầu.")) : Promise.resolve(),
      })]}><Input type="date" /></Form.Item>
      <Space wrap><Button type="primary" htmlType="submit">Lọc đơn</Button>
        <Button onClick={() => { filterForm.resetFields(); setPage(1); setFilters({ status: "Pending" }); }}>Đặt lại</Button></Space>
    </Form>}
    <Feedback error={query.error || (!noProfile && own.error) || names.error} retry={() => { void query.refetch(); void own.refetch(); void names.refetch(); }} />
    {compact ? <section className="records-compact" aria-label={title} aria-busy={query.isFetching}>
      <Spin spinning={query.isFetching}>
        {rows.length > 0 ? <ul className="records-cards" role="list">
          {rows.map(row => <li className="records-card compact-read-card" key={row.id}>
            <header><h3>{team ? names.labels.get(row.employeeId) ?? "Nhân viên" : leaveType(row)}</h3>{statusTag(row)}</header>
            <dl>
              {team && <div><dt>Loại phép</dt><dd>{leaveType(row)}</dd></div>}
              <div><dt>Ngày phép</dt><dd>{displayDecimal(row.workingDays)}</dd></div>
              <div className="compact-read-wide"><dt>Khoảng nghỉ</dt><dd>{row.startDate} đến {row.endDate}</dd></div>
              <div className="compact-read-wide"><dt>Lý do</dt><dd>{row.reason}</dd></div>
              {(row.decisionReason || row.cancellationReason) && <div className="compact-read-wide">
                <dt>Quyết định</dt><dd>{row.decisionReason || row.cancellationReason}</dd></div>}
            </dl>
            <Space direction="vertical"><Button onClick={() => setCalendar(row)}>Xem lịch ngày nghỉ</Button>{rowActions(row)}</Space>
          </li>)}
        </ul> : !query.isFetching && !query.isError && <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="Không có đơn nghỉ phù hợp" />}
      </Spin>
      {(query.data?.totalCount ?? 0) > 20 && <Pagination simple current={page} pageSize={20} total={query.data?.totalCount} onChange={setPage} />}
    </section> : <div className="business-table" role="region" aria-label={title} tabIndex={0}><Table<Leave> rowKey="id" dataSource={rows} loading={query.isFetching} scroll={{ x: 1000 }} pagination={{ current: page, pageSize: 20, total: query.data?.totalCount, showSizeChanger: false, onChange: setPage }} columns={[
      { title: "Loại phép", render: (_: unknown, row: Leave) => leaveType(row) },
      { title: "Khoảng nghỉ", render: (_, row) => <Button type="link" onClick={() => setCalendar(row)}>{row.startDate} → {row.endDate}</Button> },
      ...(team ? [{ title: "Nhân viên", render: (_: unknown, row: Leave) => names.labels.get(row.employeeId) || row.employeeId }] : []),
      { title: "Ngày phép", dataIndex: "workingDays", render: displayDecimal }, { title: "Lý do", dataIndex: "reason" },
      { title: "Trạng thái", render: (_, row) => statusTag(row) },
      { title: "Quyết định", render: (_, row) => row.decisionReason || row.cancellationReason || "—" },
      { title: "Thao tác", render: (_, row) => rowActions(row) },
    ]} /></div>}
    <Modal open={!!selected} title={selected ? actions[selected.mode] : "Xử lý đơn"} footer={null} onCancel={() => { if (!command.isPending) setSelected(undefined); }} closable={!command.isPending} maskClosable={!command.isPending} destroyOnClose>
      <p>{selected?.row.startDate} → {selected?.row.endDate} · {selected?.row.workingDays} ngày phép · {statuses[selected?.row.status || ""]}</p>
      <PeriodNotice guard={guard} /><Feedback error={command.error || latest.error || balance.error} />{team && balance.isSuccess && <Balance rows={balance.data} />}
      {conflict && <Alert type="warning" message="Quyết định chưa được ghi nhận từ thao tác này" description={<><p>Bản nhập của bạn vẫn giữ nguyên. Đơn có thể đã được xử lý ở phiên khác; tải quyết định thật từ máy chủ trước khi tiếp tục.</p><Button loading={latest.isPending} onClick={() => latest.mutate()}>Tải trạng thái đơn mới nhất</Button></>} />}
      <Form name={team ? "leave-team-decision" : "leave-own-decision"} form={form} layout="vertical"
        onFinish={v => command.mutate({ reason: v.reason?.trim() ?? "" })} disabled={command.isPending}>
        <Form.Item name="reason" label={selected?.mode === "cancel" ? "Lý do hủy (không bắt buộc)" : "Lý do quyết định"}
          rules={selected?.mode === "cancel" ? [] : [{ required: true, whitespace: true }]}><Input.TextArea maxLength={500} /></Form.Item>
        <Button type="primary" danger={selected?.mode !== "approve"} htmlType="submit" loading={command.isPending} disabled={!guard.canWrite || conflict || selected?.row.status !== "Pending"}>{selected ? actions[selected.mode] : "Xác nhận"}</Button>
      </Form>
    </Modal>
    <Modal title="Chi tiết lịch ngày nghỉ" open={!!calendar} footer={null} width={800} onCancel={() => setCalendar(undefined)} destroyOnClose>{calendar && <LeaveCalendar key={calendar.id} start={calendar.startDate} end={calendar.endDate} />}</Modal>
  </>;
}

export function LeavePage() {
  const { hasPermission } = useAuth();
  const [notice, setNotice] = useState("");
  const canApprove = hasPermission("leaves.approve");
  const team = hasPermission("leaves.read_all") || canApprove;
  return <section className="business-page"><Typography.Title level={2}>Nghỉ phép</Typography.Title><Typography.Text type="secondary">Quỹ, trạng thái đơn và quyết định đều lấy từ máy chủ.</Typography.Text>
    {notice && <Alert type="success" showIcon message={notice} closable onClose={() => setNotice("")} />}
    <Tabs defaultActiveKey={team ? "team" : "mine"} destroyInactiveTabPane items={[
      ...(hasPermission("leaves.read_own") ? [{ key: "mine", label: "Phép của tôi", children: <>{hasPermission("leaves.create_own") && <LeaveComposer onNotice={setNotice} />}<LeaveRegister team={false} onNotice={setNotice} /></> }] : []),
      ...(team ? [{ key: "team", label: canApprove ? "Hàng đợi duyệt" : "Đơn của nhân viên", children: <LeaveRegister team onNotice={setNotice} /> }] : []),
      ...(canApprove && hasPermission("employees.read")
        ? [{ key: "balance", label: "Quỹ phép năm", children: <LeaveBalancePanel onNotice={setNotice} /> }] : []),
    ]} />
  </section>;
}
