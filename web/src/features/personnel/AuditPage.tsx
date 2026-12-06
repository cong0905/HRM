import { useRef, useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { Button, Empty, Form, Grid, Input, Pagination, Spin, Table, Typography } from "antd";
import { hrmClient } from "../../api/client";
import { unwrap, type Schema } from "../shared/api";
import { Feedback } from "../shared/Feedback";

const pageSize = 20;
const occurredAt = (value: string) => new Date(value).toLocaleString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh" });

export function AuditPage() {
  const compact = Grid.useBreakpoint().md === false;
  const records = useRef<HTMLElement>(null);
  const [page, setPage] = useState(1);
  const [action, setAction] = useState("");
  const query = useQuery({ queryKey: ["audit", page, action], queryFn: async ({ signal }) => unwrap(await hrmClient.GET("/api/v1/audit-events", { params: { query: { page, pageSize, action: action || undefined } }, signal })), retry: false });
  const items = query.isError ? [] : query.data?.items;
  return <section className="business-page"><Typography.Title level={2}>Nhật ký hệ thống</Typography.Title>
    <Form<{ action?: string }> layout={compact ? "vertical" : "inline"} className="business-filters audit-filters" onFinish={({ action }) => { setAction(action?.trim() || ""); setPage(1); }}><Form.Item name="action" label="Hành động"><Input allowClear maxLength={100} /></Form.Item><Button htmlType="submit">Lọc nhật ký</Button></Form>
    <Feedback error={query.error} retry={() => void query.refetch()} />
    {compact ? <section ref={records} className="records-compact" aria-label="Các bản ghi nhật ký" aria-busy={query.isFetching}>
      <Spin spinning={query.isFetching}>
        {items?.length ? <ul className="records-cards" role="list">
          {items.map(event => <li className="records-card compact-read-card" key={event.id}>
            <header><h3>{event.action}</h3></header>
            <dl>
              <div><dt>Thời điểm</dt><dd><time dateTime={event.occurredAtUtc}>{occurredAt(event.occurredAtUtc)}</time></dd></div>
              <div><dt>Người thực hiện</dt><dd>{event.actorUsername || "—"}</dd></div>
              <div className="compact-read-wide"><dt>Đối tượng</dt><dd>{event.entityName}</dd></div>
              <div className="compact-read-wide"><dt>Lý do</dt><dd>{event.reason || "—"}</dd></div>
            </dl>
          </li>)}
        </ul> : !query.isFetching && !query.isError &&
          <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description="Chưa có bản ghi nhật ký phù hợp" />}
      </Spin>
      {(query.data?.totalCount ?? 0) > pageSize && <Pagination simple current={page} total={query.data?.totalCount}
        pageSize={pageSize} onChange={next => { setPage(next); records.current?.scrollIntoView({ block: "start" }); }} />}
    </section> : <div className="business-table" role="region" aria-label="Nhật ký hệ thống" tabIndex={0}><Table<Schema<"AuditEventResponse">> rowKey="id" dataSource={items} loading={query.isFetching} scroll={{ x: 850 }} pagination={{ current: page, total: query.data?.totalCount, pageSize, showSizeChanger: false, onChange: setPage }} columns={[
      { title: "Thời điểm", dataIndex: "occurredAtUtc", render: occurredAt },
      { title: "Người thực hiện", dataIndex: "actorUsername" }, { title: "Hành động", dataIndex: "action" }, { title: "Đối tượng", dataIndex: "entityName" }, { title: "Lý do", dataIndex: "reason" },
    ]} /></div>}
  </section>;
}
