import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Alert, Button, Input, Select, Space, Table } from "antd";
import { hrmClient } from "../../api/client";
import { Feedback } from "../shared/Feedback";
import { unwrap, type Schema } from "../shared/api";

type Employee = Schema<"ScopeEmployeeResponse">;

export function AccountScopeEditor({ id }: { id: string }) {
  const client = useQueryClient();
  const [keyword, setKeyword] = useState("");
  const [filter, setFilter] = useState("all");
  const [page, setPage] = useState(1);
  const [selected, setSelected] = useState<Employee[]>([]);
  const [reason, setReason] = useState("");
  const [notice, setNotice] = useState("");
  const queryKey = ["account-scope-employees", id];
  const directory = useQuery({
    queryKey: [...queryKey, keyword, filter, page],
    queryFn: async ({ signal }) => unwrap(await hrmClient.GET("/api/v1/accounts/{id}/scope-employees", {
      params: { path: { id }, query: {
        page, pageSize: 20, keyword, assigned: filter === "all" ? undefined : filter === "assigned",
      } },
      signal,
    })),
    retry: false,
  });
  const update = useMutation({
    mutationFn: async (action: "grant" | "revoke") => action === "grant"
      ? unwrap(await hrmClient.POST("/api/v1/accounts/{id}/scopes", {
          params: { path: { id } },
          body: { employeeIds: selected.filter(row => !row.isAssigned).map(row => row.employeeId), reason: reason.trim() },
        }))
      : unwrap(await hrmClient.DELETE("/api/v1/accounts/{id}/scopes/{employeeId}", {
          params: { path: { id, employeeId: selected[0]!.employeeId } },
          body: { reason: reason.trim() },
        })),
    onSuccess: async (_, action) => {
      setSelected([]);
      setReason("");
      setPage(1);
      setNotice(action === "grant" ? "Đã cấp phạm vi cho hồ sơ đã chọn." : "Đã thu hồi phạm vi của hồ sơ đã chọn.");
      await client.invalidateQueries({ queryKey });
    },
  });
  const unavailable = directory.isFetching || directory.isError || update.isPending;
  const canGrant = !unavailable && Boolean(reason.trim()) && selected.some(row => !row.isAssigned);
  const canRevoke = !unavailable && Boolean(reason.trim()) && selected.length === 1 && selected[0]!.isAssigned;

  return <Space direction="vertical" size="middle" className="full-width">
    {notice && <Alert type="success" message={notice} showIcon closable onClose={() => setNotice("")} />}
    <Feedback error={directory.error} retry={() => void directory.refetch()} />
    <Feedback error={update.error} />
    <Space wrap>
      <Input.Search aria-label="Tìm nhân viên phân quyền" placeholder="Tên hoặc mã nhân viên" allowClear maxLength={100}
        disabled={update.isPending} onSearch={value => { setKeyword(value.trim()); setPage(1); setSelected([]); }} />
      <Select aria-label="Lọc trạng thái phạm vi" value={filter} disabled={update.isPending} onChange={value => {
        setFilter(value); setPage(1); setSelected([]);
      }} options={[{ value: "all", label: "Tất cả hồ sơ" }, { value: "assigned", label: "Đã cấp" }, { value: "available", label: "Chưa cấp" }]} />
    </Space>
    <Table<Employee> aria-label="Phạm vi quản lý hồ sơ" size="small" rowKey="employeeId"
      dataSource={directory.isError ? [] : directory.data?.items ?? []} loading={directory.isFetching}
      rowSelection={{ selectedRowKeys: selected.map(row => row.employeeId), getCheckboxProps: () => ({ disabled: unavailable }),
        onChange: (_, rows) => setSelected(rows) }}
      pagination={{ current: page, total: directory.data?.totalCount, pageSize: 20, showSizeChanger: false,
        disabled: update.isPending, onChange: value => { setPage(value); setSelected([]); } }}
      columns={[
        { title: "Mã NV", dataIndex: "employeeCode" },
        { title: "Họ và tên", dataIndex: "fullName" },
        { title: "Phạm vi", render: (_, row) => row.isAssigned ? "Đã cấp" : "Chưa cấp" },
      ]} />
    <Input.TextArea aria-label="Lý do thay đổi phạm vi" placeholder="Lý do cấp hoặc thu hồi phạm vi" rows={2} maxLength={500}
      value={reason} disabled={update.isPending} onChange={event => setReason(event.target.value)} />
    <Space wrap>
      <Button type="primary" disabled={!canGrant} onClick={() => update.mutate("grant")}>Cấp phạm vi</Button>
      <Button disabled={!canRevoke} onClick={() => update.mutate("revoke")}>Thu hồi</Button>
    </Space>
  </Space>;
}
