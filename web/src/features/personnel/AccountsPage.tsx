import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Alert, Button, Form, Input, Modal, Select, Space, Table, Tag, Typography } from "antd";
import { hrmClient } from "../../api/client";
import { useAuth } from "../../context/AuthContext";
import { unwrap, type Schema } from "../shared/api";
import { Feedback } from "../shared/Feedback";
import { AccountScopeEditor } from "./AccountScopeEditor";

type Account = Schema<"AccountResponse">;
export function AccountsPage() {
  const [page, setPage] = useState(1);
  const [username, setUsername] = useState("");
  const [selected, setSelected] = useState<Account>();
  const [mode, setMode] = useState<"roles" | "disable" | "enable" | "scopes">();
  const [notice, setNotice] = useState("");
  const [form] = Form.useForm<{ roles: string[]; reason: string }>();
  const { user, hasPermission } = useAuth();
  const client = useQueryClient();
  const query = useQuery({ queryKey: ["accounts", page, username], queryFn: async ({ signal }) => unwrap(await hrmClient.GET("/api/v1/accounts", { params: { query: { page, pageSize: 20, username } }, signal })), retry: false });
  const write = useMutation({ mutationFn: async (values: { roles: string[]; reason: string }) => mode === "roles"
    ? unwrap(await hrmClient.PUT("/api/v1/accounts/{id}/roles", { params: { path: { id: selected!.id } }, body: values }))
    : mode === "enable"
      ? unwrap(await hrmClient.POST("/api/v1/accounts/{id}/enable", { params: { path: { id: selected!.id } }, body: { reason: values.reason } }))
      : unwrap(await hrmClient.POST("/api/v1/accounts/{id}/disable", { params: { path: { id: selected!.id } }, body: { reason: values.reason } })),
    onSuccess: () => { setNotice(mode === "enable" ? "Đã mở khóa. Người dùng có thể đăng nhập lại." : "Đã cập nhật tài khoản và thu hồi các phiên cũ."); setMode(undefined); void client.invalidateQueries({ queryKey: ["accounts"] }); } });
  const open = (next: typeof mode, account: Account) => { setSelected(account); form.resetFields(); form.setFieldsValue({ roles: account.roles }); write.reset(); setMode(next); };
  return <section className="business-page"><Typography.Title level={2}>Tài khoản và vai trò</Typography.Title>
    <Form layout="inline" className="business-filters" onFinish={v => { setUsername(v.username || ""); setPage(1); }}><Form.Item name="username" label="Tên đăng nhập"><Input allowClear maxLength={100} /></Form.Item><Button htmlType="submit">Tìm kiếm</Button></Form>
    {notice && <Alert type="success" message={notice} showIcon closable onClose={() => setNotice("")} />}<Feedback error={query.error} retry={() => void query.refetch()} />
    <div className="business-table" role="region" aria-label="Danh sách tài khoản" tabIndex={0}><Table<Account> rowKey="id" dataSource={query.isError ? [] : query.data?.items} loading={query.isFetching} scroll={{ x: 650 }} pagination={{ current: page, total: query.data?.totalCount, pageSize: 20, showSizeChanger: false, onChange: setPage }} columns={[
      { title: "Tên đăng nhập", dataIndex: "username" }, { title: "Trạng thái", render: (_, a) => a.isActive ? "Hoạt động" : a.canEnable ? "Đã khóa" : "Chưa hoạt động" },
      { title: "Vai trò", render: (_, a) => a.roles.map(role => <Tag key={role}>{role}</Tag>) },
      { title: "Thao tác", render: (_, a) => <Space wrap>{hasPermission("accounts.assign_roles") && <Button disabled={a.id === user?.id} onClick={() => open("roles", a)}>Đổi vai trò</Button>}
        {hasPermission("hr.scope_manage") && a.roles.includes("HR") && <Button disabled={a.id === user?.id} onClick={() => open("scopes", a)}>Phạm vi hồ sơ</Button>}
        {a.canEnable
          ? <Button disabled={a.id === user?.id} onClick={() => open("enable", a)}>Mở khóa</Button>
          : <Button danger disabled={!a.isActive || a.id === user?.id} onClick={() => open("disable", a)}>Khóa tài khoản</Button>}</Space> },
    ]} /></div>
    <Modal title={`${mode === "roles" ? "Đổi vai trò" : mode === "scopes" ? "Phạm vi hồ sơ" : mode === "enable" ? "Mở khóa tài khoản" : "Khóa tài khoản"} · ${selected?.username || ""}`} open={!!mode}
      width={mode === "scopes" ? 720 : undefined} onCancel={() => { if (!write.isPending) setMode(undefined); }} footer={null}
      closable={!write.isPending} maskClosable={mode !== "scopes" && !write.isPending}>
      {mode === "scopes" && selected ? <AccountScopeEditor key={selected.id} id={selected.id} /> : <>
      <Alert type={mode === "enable" ? "info" : "warning"} showIcon
        message={mode === "enable" ? "Người dùng có thể đăng nhập lại sau khi mở khóa." : "Các phiên đăng nhập cũ sẽ bị thu hồi"} />
      <Feedback error={write.error} />
      <Form form={form} layout="vertical" onFinish={values => write.mutate(values)} disabled={write.isPending}>
        {mode === "roles" && <Form.Item name="roles" label="Vai trò"><Select mode="multiple" options={["Employee", "HR", "Payroll", "SystemAdmin"].map(value => ({ value, label: value }))} /></Form.Item>}
        <Form.Item name="reason" label="Lý do thay đổi" rules={[{ required: true, whitespace: true }]}><Input.TextArea maxLength={500} /></Form.Item>
        <Button danger={mode === "disable"} type="primary" htmlType="submit" loading={write.isPending}>Xác nhận thay đổi</Button>
      </Form>
      </>}
    </Modal>
  </section>;
}
