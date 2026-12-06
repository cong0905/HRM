import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Alert, Button, Card, Empty, Form, Input, Modal, Space, Spin, Typography } from "antd";
import { hrmClient } from "../../api/client";
import { unwrap, type Schema } from "../shared/api";
import { Feedback } from "../shared/Feedback";

type Rule = Schema<"AttendanceNetwork">;
type Draft = Schema<"AddAttendanceNetworkRequest">;
const queryKey = ["attendance-networks"];

export function AttendanceNetworksPage() {
  const [form] = Form.useForm<Draft>();
  const [selected, setSelected] = useState<Rule>();
  const [notice, setNotice] = useState("");
  const cache = useQueryClient();
  const list = useQuery({
    queryKey,
    queryFn: async ({ signal }) => unwrap(await hrmClient.GET("/api/v1/attendance/networks", { signal })),
    retry: false,
  });
  const added = useMutation({
    mutationFn: async (draft: Draft) => unwrap(await hrmClient.POST("/api/v1/attendance/networks", {
      body: { rule: draft.rule, note: draft.note || null },
    })),
    onSuccess: async () => {
      form.resetFields();
      setNotice("Đã thêm mạng vào danh sách dùng chung với WinForms.");
      await cache.invalidateQueries({ queryKey });
    },
  });
  const removed = useMutation({
    mutationFn: async (id: number) => unwrap(await hrmClient.DELETE("/api/v1/attendance/networks/{id}", { params: { path: { id } } })),
    onSuccess: async () => {
      setSelected(undefined);
      setNotice("Đã ngừng áp dụng mạng.");
      await cache.invalidateQueries({ queryKey });
    },
  });
  const busy = added.isPending || removed.isPending;

  return (
    <section className="business-page">
      <Typography.Title level={2}>Mạng chấm công</Typography.Title>
      <Typography.Paragraph type="secondary">
        Quản lý danh sách mạng được phép chấm công trong WinForms. Thay đổi được lưu vào cơ sở dữ liệu chung.
      </Typography.Paragraph>
      <Feedback error={list.error} retry={() => void list.refetch()} />
      {notice && <Alert type="success" showIcon message={notice} closable onClose={() => setNotice("")} />}
      {list.isPending && <Spin aria-label="Đang tải mạng chấm công" />}
      {list.isSuccess && !list.data.available && (
        <Alert type="info" showIcon message="Cơ sở dữ liệu chưa có danh sách mạng chấm công Windows." />
      )}
      {list.isSuccess && list.data.available && (
        <Space direction="vertical" size="middle" style={{ display: "flex" }}>
          <Card title="Thêm mạng">
            <Feedback error={added.error} />
            <Form<Draft> name="attendance-network" form={form} layout="vertical" disabled={busy}
              onFinish={draft => { setNotice(""); added.mutate(draft); }}>
              <Form.Item label="Địa chỉ IPv4 hoặc CIDR" name="rule" rules={[{ required: true, whitespace: true, message: "Nhập địa chỉ IPv4 hoặc CIDR." }]}>
                <Input placeholder="192.168.1.0/24" maxLength={64} autoComplete="off" />
              </Form.Item>
              <Form.Item label="Ghi chú" name="note">
                <Input maxLength={250} placeholder="Ví dụ Văn phòng Hà Nội" />
              </Form.Item>
              <Button type="primary" htmlType="submit" loading={added.isPending}>Thêm mạng</Button>
            </Form>
          </Card>
          <section aria-labelledby="attendance-networks-active">
            <Typography.Title level={3} id="attendance-networks-active">Mạng đang áp dụng</Typography.Title>
            {list.data.rules.length === 0 && <Empty description="Chưa cấu hình mạng chấm công." />}
            <Space direction="vertical" size="small" style={{ display: "flex" }}>
              {list.data.rules.map(row => (
                <Card key={row.id} size="small">
                  <Space direction="vertical" size="small">
                    <Typography.Text strong>{row.rule}</Typography.Text>
                    {row.note && <Typography.Text type="secondary" style={{ overflowWrap: "anywhere" }}>{row.note}</Typography.Text>}
                    <Button danger disabled={busy} aria-label={`Ngừng áp dụng ${row.rule}`}
                      onClick={() => { setNotice(""); removed.reset(); setSelected(row); }}>Ngừng áp dụng</Button>
                  </Space>
                </Card>
              ))}
            </Space>
          </section>
        </Space>
      )}
      <Modal open={!!selected} title="Ngừng áp dụng mạng" okText="Ngừng áp dụng" cancelText="Hủy"
        confirmLoading={removed.isPending} okButtonProps={{ danger: true }}
        onOk={() => { if (selected) removed.mutate(selected.id); }}
        onCancel={() => { if (!removed.isPending) setSelected(undefined); }}>
        <p>Mạng {selected?.rule} sẽ được gỡ khỏi danh sách đang áp dụng trong WinForms.</p>
        <Feedback error={removed.error} />
      </Modal>
    </section>
  );
}
