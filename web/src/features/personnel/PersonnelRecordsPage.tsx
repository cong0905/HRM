import { useSearchParams } from "react-router-dom";
import { Alert, Button, Empty, Form, Grid, Input, InputNumber, Modal, Pagination, Select, Space, Spin, Switch, Table, Tabs, Typography } from "antd";
import { DeleteOutlined, EditOutlined, LinkOutlined, PlusOutlined, ReloadOutlined } from "@ant-design/icons";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ApiClientError } from "../../api/types";
import { parseErrorMessage, secureFetch } from "../../api/client";
import { useAuth } from "../../context/AuthContext";
import { EmployeeEditor } from "./PersonnelPage";

type Value = string | number | boolean | null | undefined;
type RecordValues = Record<string, Value>;
type PersonnelRecord = RecordValues & { id: string; rowVersion: string };
type Choice = { value: string; label: string };
type Lookup = { path: string; label: string };
type Field = {
  name: string;
  label: string;
  type?: "text" | "textarea" | "decimal" | "integer" | "date" | "datetime" | "switch";
  required?: boolean;
  max?: number;
  choices?: Choice[];
  lookup?: Lookup;
};
type Section = {
  path: string;
  label: string;
  singular: string;
  fields: Field[];
  summary: [string, ...string[]];
  defaults: () => RecordValues;
};
type Page<T> = { items: T[]; totalCount: number };

function ResumeAction({ value }: { value: Value }) {
  if (typeof value !== "string") return null;
  let resume: URL;
  try {
    resume = new URL(value);
  } catch {
    return null;
  }
  if (!["https:", "http:"].includes(resume.protocol) || resume.username || resume.password) return null;

  const app = (window as Window & { ReactNativeWebView?: { postMessage(message: string): void } }).ReactNativeWebView;
  return app
    ? <Button icon={<LinkOutlined aria-hidden="true" />}
        onClick={() => app.postMessage(JSON.stringify({ type: "openRecruitmentResume", url: resume.href }))}>Mở CV</Button>
    : <Button icon={<LinkOutlined aria-hidden="true" />} href={resume.href} target="_blank" rel="noopener noreferrer">Mở CV</Button>;
}

const employees: Lookup = { path: "/api/v1/personnel-lookups/employees", label: "label" };
const jobs: Lookup = { path: "/api/v1/recruitment/jobs", label: "title" };
const candidates: Lookup = { path: "/api/v1/recruitment/candidates", label: "fullName" };
const periods: Lookup = { path: "/api/v1/performance/periods", label: "name" };
const departments: Lookup = { path: "/api/v1/departments", label: "name" };
const options = (labels: Record<string, string>): Choice[] => Object.entries(labels).map(([value, label]) => ({ value, label }));
const localTimestamp = (date: Date) => new Date(date.getTime() - date.getTimezoneOffset() * 60_000).toISOString().slice(0, 16);
const today = () => localTimestamp(new Date()).slice(0, 10);

const recruitment: Section[] = [
  {
    path: jobs.path, label: "Tin tuyển dụng", singular: "tin tuyển dụng", defaults: () => ({ openings: 1, status: "open" }),
    summary: ["title", "status", "departmentId", "openings", "deadline"],
    fields: [
      { name: "title", label: "Vị trí tuyển dụng", required: true, max: 200 },
      { name: "departmentId", label: "Phòng ban", lookup: departments },
      { name: "openings", label: "Số lượng cần tuyển", required: true, type: "integer", max: 10000 },
      { name: "status", label: "Trạng thái", required: true, choices: options({ open: "Đang tuyển", paused: "Tạm dừng", closed: "Đã đóng", completed: "Hoàn thành" }) },
      { name: "deadline", label: "Hạn nhận hồ sơ", type: "date" },
      { name: "location", label: "Địa điểm làm việc", max: 250 },
      { name: "minSalary", label: "Lương tối thiểu (VND)", type: "decimal" },
      { name: "maxSalary", label: "Lương tối đa (VND)", type: "decimal" },
      { name: "description", label: "Mô tả công việc", type: "textarea", max: 4000 },
      { name: "requirements", label: "Yêu cầu", type: "textarea", max: 4000 },
    ],
  },
  {
    path: candidates.path, label: "Ứng viên", singular: "ứng viên", defaults: () => ({ status: "applied", appliedOn: today() }),
    summary: ["fullName", "status", "jobPostingId", "email", "appliedOn"],
    fields: [
      { name: "fullName", label: "Họ và tên", required: true, max: 200 },
      { name: "jobPostingId", label: "Tin tuyển dụng", required: true, lookup: jobs },
      { name: "email", label: "Email", max: 256 },
      { name: "phone", label: "Số điện thoại", max: 40 },
      { name: "appliedOn", label: "Ngày nộp", required: true, type: "date" },
      { name: "status", label: "Trạng thái", required: true, choices: options({ applied: "Mới nộp", screening: "Đang sàng lọc", interview: "Chờ phỏng vấn", interviewed: "Đã phỏng vấn", hired: "Trúng tuyển", rejected: "Không đạt", offer_declined: "Từ chối offer" }) },
      { name: "classification", label: "Phân loại ứng viên", max: 100 },
      { name: "resumeUrl", label: "Đường dẫn CV", max: 2000 },
      { name: "coverLetterUrl", label: "Đường dẫn thư xin việc", max: 2000 },
      { name: "experience", label: "Kinh nghiệm", type: "textarea", max: 2000 },
      { name: "education", label: "Bằng cấp", max: 1000 },
      { name: "skills", label: "Kỹ năng", max: 1000 },
      { name: "notes", label: "Ghi chú", type: "textarea", max: 4000 },
    ],
  },
  {
    path: "/api/v1/recruitment/interviews", label: "Phỏng vấn", singular: "lịch phỏng vấn",
    defaults: () => ({ round: 1, status: "scheduled", scheduledAt: localTimestamp(new Date()) }),
    summary: ["candidateId", "round", "scheduledAt", "status", "result"],
    fields: [
      { name: "candidateId", label: "Ứng viên", required: true, lookup: candidates },
      { name: "round", label: "Vòng phỏng vấn", required: true, type: "integer", max: 100 },
      { name: "scheduledAt", label: "Thời gian theo giờ trên thiết bị", required: true, type: "datetime" },
      { name: "interviewerId", label: "Người phỏng vấn", lookup: employees },
      { name: "location", label: "Địa điểm", max: 250 },
      { name: "status", label: "Trạng thái", required: true, choices: options({ scheduled: "Đã lên lịch", completed: "Đã phỏng vấn", cancelled: "Đã hủy" }) },
      { name: "result", label: "Kết quả", choices: options({ pending: "Chờ kết quả", passed: "Đạt", failed: "Không đạt" }) },
      { name: "score", label: "Điểm (0–100)", type: "decimal", max: 100 },
      { name: "questions", label: "Câu hỏi", type: "textarea", max: 4000 },
      { name: "feedback", label: "Nhận xét", type: "textarea", max: 4000 },
    ],
  },
];

const performance: Section[] = [
  {
    path: periods.path, label: "Kỳ đánh giá", singular: "kỳ đánh giá", defaults: () => ({ isClosed: false, startDate: today(), endDate: today() }),
    summary: ["name", "startDate", "endDate", "isClosed"],
    fields: [
      { name: "name", label: "Tên kỳ", required: true, max: 160 },
      { name: "startDate", label: "Từ ngày", required: true, type: "date" },
      { name: "endDate", label: "Đến ngày", required: true, type: "date" },
      { name: "isClosed", label: "Đóng kỳ đánh giá", type: "switch" },
    ],
  },
  {
    path: "/api/v1/performance/reviews", label: "Đánh giá nhân viên", singular: "bản đánh giá", defaults: () => ({}),
    summary: ["employeeId", "reviewPeriodId", "reviewedOn", "totalScore", "completionStatus"],
    fields: [
      { name: "employeeId", label: "Nhân viên", required: true, lookup: employees },
      { name: "reviewPeriodId", label: "Kỳ đánh giá", required: true, lookup: periods },
      { name: "reviewedOn", label: "Ngày đánh giá", type: "date" },
      { name: "kpiScore", label: "Điểm KPI (40%)", type: "decimal", max: 100 },
      { name: "deadlineScore", label: "Hoàn thành đúng hạn (30%)", type: "decimal", max: 100 },
      { name: "attendanceScore", label: "Chuyên cần (30%)", type: "decimal", max: 100 },
      { name: "notes", label: "Nhận xét của quản lý", type: "textarea", max: 4000 },
    ],
  },
];

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await secureFetch(path, {
    ...init,
    headers: init?.body ? { "Content-Type": "application/json" } : undefined,
  });
  if (!response.ok) {
    const data = await response.json().catch(() => undefined);
    throw new ApiClientError({ status: response.status, message: typeof data === "string" ? data : data?.detail || data?.title || "Không thể xử lý yêu cầu." });
  }
  return response.status === 204 ? undefined as T : response.json();
}

async function loadAll(path: string, signal?: AbortSignal) {
  const items: PersonnelRecord[] = [];
  for (let page = 1; ; page += 1) {
    const result = await request<Page<PersonnelRecord>>(`${path}?page=${page}&pageSize=100`, { signal });
    items.push(...result.items);
    if (items.length >= result.totalCount || result.items.length === 0) return items;
  }
}

function Records({ section }: { section: Section }) {
  const cache = useQueryClient();
  const { hasPermission } = useAuth();
  const compact = Grid.useBreakpoint().md === false;
  const [form] = Form.useForm<RecordValues>();
  const employeeId = Form.useWatch<string>("employeeId", form);
  const reviewPeriodId = Form.useWatch<string>("reviewPeriodId", form);
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");
  const [editing, setEditing] = useState<PersonnelRecord | "new" | null>(null);
  const [deleting, setDeleting] = useState<PersonnelRecord | null>(null);
  const [candidateToHire, setCandidateToHire] = useState<PersonnelRecord | null>(null);
  const [successMessage, setSuccessMessage] = useState("");
  const records = useQuery({
    queryKey: ["personnel-records", section.path, page, search],
    queryFn: ({ signal }) => request<Page<PersonnelRecord>>(`${section.path}?page=${page}&search=${encodeURIComponent(search)}`, { signal }),
    staleTime: 0,
    refetchOnWindowFocus: true,
  });
  const lookups = useQuery({
    queryKey: ["personnel-records", section.path, "lookups"],
    queryFn: async ({ signal }) => Object.fromEntries(await Promise.all(section.fields.filter(field => field.lookup).map(async field => {
      const lookup = field.lookup!;
      const rows = await loadAll(lookup.path, signal);
      return [field.name, rows.map(row => ({ value: row.id, label: String(row[lookup.label]) }))] as const;
    }))) as Record<string, Choice[]>,
  });

  const save = useMutation({
    mutationFn: (values: RecordValues) => {
      const record = editing === "new" ? null : editing;
      const body = Object.fromEntries(section.fields.map(field => {
        const value = values[field.name];
        return [field.name, field.type === "datetime" && typeof value === "string" && value ? new Date(value).toISOString() : value === "" || value === undefined ? null : value];
      }));
      if (record) body.rowVersion = record.rowVersion;
      if (section === performance[1] && attendance.isSuccess && attendance.variables.employee === values.employeeId &&
          attendance.variables.period === values.reviewPeriodId && Number(attendance.data.attendanceScore) === Number(values.attendanceScore)) {
        body.useAttendance = true;
      }
      return request(section.path + (record ? `/${record.id}` : ""), { method: record ? "PUT" : "POST", body: JSON.stringify(body) });
    },
    onSuccess: async () => {
      setEditing(null);
      await cache.invalidateQueries({ queryKey: ["personnel-records"] });
    },
  });
  const remove = useMutation({
    mutationFn: (record: PersonnelRecord) => request(`${section.path}/${record.id}?rowVersion=${encodeURIComponent(record.rowVersion)}`, { method: "DELETE" }),
    onSuccess: async () => {
      setDeleting(null);
      if ((records.data?.items.length ?? 0) === 1 && page > 1) setPage(page - 1);
      await cache.invalidateQueries({ queryKey: ["personnel-records"] });
    },
  });
  const attendance = useMutation({
    mutationFn: ({ employee, period }: { employee: string; period: string }) => request<{ attendanceScore: string }>(
      `/api/v1/performance/attendance?employeeId=${encodeURIComponent(employee)}&periodId=${encodeURIComponent(period)}`,
    ),
    onSuccess: (value, { employee, period }) => {
      if (form.getFieldValue("employeeId") === employee && form.getFieldValue("reviewPeriodId") === period)
        form.setFieldValue("attendanceScore", value.attendanceScore);
    },
  });

  function open(record: PersonnelRecord | "new") {
    save.reset();
    attendance.reset();
    form.resetFields();
    form.setFieldsValue(record === "new" ? section.defaults() : Object.fromEntries(section.fields.map(field => {
      const value = record[field.name];
      return [field.name, field.type === "datetime" && typeof value === "string" ? localTimestamp(new Date(value)) : value];
    })));
    setEditing(record);
  }

  function show(record: PersonnelRecord, name: string) {
    const value = record[name];
    if (value === null || value === undefined || value === "") return "—";
    if (section === recruitment[1] && name === "status" && value === "employed") return "Đã đi làm";
    if (typeof value === "boolean") return value ? "Đã đóng" : "Đang mở";
    const field = section.fields.find(item => item.name === name);
    if (field?.type === "datetime") return new Date(String(value)).toLocaleString("vi-VN");
    if (field?.type === "date") return String(value).split("-").reverse().join("/");
    return (field?.choices ?? lookups.data?.[name])?.find(option => option.value === value)?.label ?? String(value);
  }

  const fields = section.summary.map(name => ({
    key: name,
    title: section.fields.find(field => field.name === name)?.label ?? (name === "completionStatus" ? "Tiến độ" : "Điểm tổng"),
    render: (_: unknown, record: PersonnelRecord) => show(record, name),
  }));
  const [primaryField] = section.summary;
  const actions = (record: PersonnelRecord) => {
    const candidate = section === recruitment[1];
    const linked = candidate && record.status === "employed";
    return <Space wrap size={compact ? 0 : 6}>
      <Button disabled={linked} icon={<EditOutlined aria-hidden="true" />} onClick={() => open(record)}>Sửa</Button>
      <Button disabled={linked} danger icon={<DeleteOutlined aria-hidden="true" />} onClick={() => { remove.reset(); setDeleting(record); }}>Xóa</Button>
      {candidate && <ResumeAction value={record.resumeUrl} />}
      {candidate && record.status === "hired" && hasPermission("employees.manage") &&
        <Button onClick={() => { setSuccessMessage(""); setCandidateToHire(record); }}>Tạo hồ sơ nhân viên</Button>}
    </Space>;
  };
  return (
    <Space direction="vertical" size="middle" style={{ width: "100%" }}>
      <div className="record-toolbar">
        <Input.Search aria-label={`Tìm ${section.singular}`} placeholder={`Tìm ${section.singular}`} allowClear onSearch={term => { setSearch(term.trim()); setPage(1); }} />
        <Button type="primary" icon={<PlusOutlined />} onClick={() => open("new")}>Thêm {section.singular}</Button>
        <Button icon={<ReloadOutlined />} onClick={() => { void records.refetch(); void lookups.refetch(); }}>Làm mới</Button>
        {section === performance[1] && <Button href="/api/v1/performance/reviews/export" download>Xuất CSV</Button>}
      </div>
      {successMessage && <Alert type="success" message={successMessage} />}
      {(records.isError || lookups.isError) && <Alert type="error" message={parseErrorMessage(records.error ?? lookups.error, "Không thể tải dữ liệu.").message} action={<Button onClick={() => { void records.refetch(); void lookups.refetch(); }}>Thử lại</Button>} />}
      {compact ? <section className="records-compact" aria-label={section.label} aria-busy={records.isFetching}>
        <Spin spinning={records.isFetching}>
          {records.data?.items.length ? <ul className="records-cards" role="list">
            {records.data.items.map(record => <li className="records-card" key={record.id}>
              <h3>{show(record, primaryField)}</h3>
              <dl>
                {fields.slice(1).map(field => <div key={field.key}>
                  <dt>{field.title}</dt>
                  <dd>{show(record, field.key)}</dd>
                </div>)}
              </dl>
              {actions(record)}
            </li>)}
          </ul> : !records.isFetching && !records.isError &&
            <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="Chưa có bản ghi phù hợp" />}
        </Spin>
        {(records.data?.totalCount ?? 0) > 20 && <Pagination current={page} total={records.data?.totalCount}
          pageSize={20} onChange={setPage} showSizeChanger={false} simple />}
      </section> : <div className="business-table records-table" role="region" aria-label={section.label} tabIndex={0}>
        <Table<PersonnelRecord>
          rowKey="id" dataSource={records.data?.items} loading={records.isFetching}
          scroll={{ x: 780 }}
          locale={{ emptyText: <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="Chưa có bản ghi phù hợp" /> }}
          pagination={{ current: page, pageSize: 20, total: records.data?.totalCount, onChange: setPage, showSizeChanger: false }}
          columns={[...fields, {
            key: "actions", title: "Thao tác", width: 208,
            render: (_, record) => actions(record),
          }]}
        />
      </div>}
      <Modal className="record-editor-modal" open={editing !== null} title={`${editing === "new" ? "Thêm" : "Sửa"} ${section.singular}`} onCancel={() => setEditing(null)}
        onOk={() => form.submit()} okText="Lưu" cancelText="Hủy" confirmLoading={save.isPending} okButtonProps={{ disabled: attendance.isPending }} cancelButtonProps={{ disabled: save.isPending }} maskClosable={!save.isPending} keyboard={!save.isPending} closable={!save.isPending} forceRender>
        {save.isError && <Alert type="error" showIcon message={parseErrorMessage(save.error, "Không thể lưu bản ghi.").message} />}
        <Form form={form} layout="vertical" onFinish={values => save.mutate(values)} disabled={save.isPending}>
          {section.fields.map(field => {
            const isRequired = field.required === true;
            const choices = field.choices ?? lookups.data?.[field.name];
            const locked = editing !== "new" && section === performance[1] && !!field.lookup;
            return (
              <Form.Item key={field.name} name={field.name} label={field.label} valuePropName={field.type === "switch" ? "checked" : "value"}
                rules={[
                  {
                    required: isRequired,
                    ...(field.type === "integer" ? { type: "integer" as const } : isRequired && !choices ? { whitespace: true } : {}),
                    message: `Nhập ${field.label.toLowerCase()}.`,
                  },
                  ...(field.type === "decimal" ? [{ pattern: /^\d+(?:\.\d{1,2})?$/, message: "Nhập số không âm, tối đa hai chữ số thập phân." }] : []),
                  ...(field.name === "email" ? [{ type: "email" as const, message: "Email không hợp lệ." }] : []),
                ]}>
                {choices || field.lookup ? <Select showSearch optionFilterProp="label" options={choices} loading={lookups.isLoading} disabled={locked} allowClear={!isRequired} />
                  : field.type === "switch" ? <Switch />
                  : field.type === "textarea" ? <Input.TextArea rows={3} maxLength={field.max} />
                  : field.type === "integer" ? <InputNumber min={1} max={field.max} precision={0} style={{ width: "100%" }} />
                  : <Input type={field.type === "datetime" ? "datetime-local" : field.type === "date" ? "date" : "text"} maxLength={field.type === "decimal" ? 19 : field.max} inputMode={field.type === "decimal" ? "decimal" : field.name === "email" ? "email" : field.name === "phone" ? "tel" : undefined} />}
              </Form.Item>
            );
          })}
        </Form>
        {section === performance[1] && <Space direction="vertical">
          <Button disabled={!employeeId || !reviewPeriodId || save.isPending} loading={attendance.isPending}
            onClick={() => employeeId && reviewPeriodId && attendance.mutate({ employee: employeeId, period: reviewPeriodId })}>Tính chuyên cần từ chấm công</Button>
          {attendance.isError && <Alert type="error" message={parseErrorMessage(attendance.error, "Không tính được chuyên cần.").message} />}
        </Space>}
      </Modal>
      <Modal open={candidateToHire !== null} title="Tạo hồ sơ nhân viên từ ứng viên" footer={null} onCancel={() => setCandidateToHire(null)}>
        {candidateToHire && <EmployeeEditor onDone={message => { setCandidateToHire(null); setSuccessMessage(message); void records.refetch(); }}
          onCancel={() => setCandidateToHire(null)} candidate={{ id: candidateToHire.id, rowVersion: candidateToHire.rowVersion }}
          initialDraft={{ fullName: String(candidateToHire.fullName),
            email: String(candidateToHire.email ?? ""), phone: String(candidateToHire.phone ?? "") }} />}
      </Modal>
      <Modal open={deleting !== null} title={`Xóa ${section.singular}?`} cancelText="Hủy" okText="Xóa" okButtonProps={{ danger: true }}
        onCancel={() => setDeleting(null)} onOk={() => deleting && remove.mutate(deleting)} confirmLoading={remove.isPending}>
        {deleting && <p>{show(deleting, section.summary[0])}</p>}
        {remove.isError && <Alert type="error" message={parseErrorMessage(remove.error, "Không thể xóa bản ghi.").message} />}
      </Modal>
    </Space>
  );
}

function PersonnelRecordsPage({ title, sections }: { title: string; sections: Section[] }) {
  const [params, setParams] = useSearchParams();
  const items = sections.map(section => ({
    key: section.path.slice(section.path.lastIndexOf("/") + 1),
    label: section.label,
    children: <Records section={section} />,
  }));
  const active = items.find(item => item.key === params.get("tab")) ?? items[0];
  return <section className="business-page">
    <Typography.Title level={2}>{title}</Typography.Title>
    <Tabs destroyInactiveTabPane activeKey={active?.key}
      onChange={tab => setParams({ tab }, { replace: true })} items={items} />
  </section>;
}

export const RecruitmentPage = () => <PersonnelRecordsPage title="Tuyển dụng" sections={recruitment} />;
export const PerformancePage = () => <PersonnelRecordsPage title="Hiệu suất" sections={performance} />;
