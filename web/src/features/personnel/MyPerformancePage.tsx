import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { Empty, Pagination, Spin, Tag, Typography } from "antd";
import { hrmClient } from "../../api/client";
import { useAuth } from "../../context/AuthContext";
import { unwrap } from "../shared/api";
import { displayDecimal } from "../shared/display";
import { Feedback } from "../shared/Feedback";

const pageSize = 10;
const score = (value: string | null) => value === null ? "—" : displayDecimal(value).replace(".", ",");
const day = (date: string) => date.split("-").reverse().join("/");

export function MyPerformancePage() {
  const { user } = useAuth();
  const [page, setPage] = useState(1);
  const reviews = useQuery({
    queryKey: ["my-performance", user?.id, page],
    queryFn: async ({ signal }) => unwrap(await hrmClient.GET("/api/v1/me/performance", {
      params: { query: { page, pageSize } }, signal,
    })),
    retry: false,
  });
  const rows = reviews.data?.items ?? [];
  const total = reviews.data?.totalCount ?? 0;

  return <section className="business-page">
    <Typography.Title level={2}>Hiệu suất của tôi</Typography.Title>
    <p>Kết quả từ các kỳ đánh giá đã chốt.</p>
    <Feedback error={reviews.error} retry={() => void reviews.refetch()} />
    <section className="records-compact" aria-label="Kết quả đánh giá cá nhân" aria-busy={reviews.isFetching}>
      <Spin spinning={reviews.isFetching}>
        {rows.length > 0 ? <ul className="records-cards" role="list">
          {rows.map(row => <li className="records-card" key={row.id}>
            <header>
              <h3>{row.periodName}</h3>
              {row.completionStatus && <Tag color="blue">{row.completionStatus}</Tag>}
            </header>
            <p>{day(row.startDate)} – {day(row.endDate)}</p>
            <dl>
              <div><dt>Điểm tổng</dt><dd><strong>{score(row.totalScore)}</strong></dd></div>
              <div><dt>KPI</dt><dd>{score(row.kpiScore)}</dd></div>
              <div><dt>Đúng hạn</dt><dd>{score(row.deadlineScore)}</dd></div>
              <div><dt>Chuyên cần</dt><dd>{score(row.attendanceScore)}</dd></div>
            </dl>
          </li>)}
        </ul> : !reviews.isFetching && !reviews.isError && <Empty
          image={Empty.PRESENTED_IMAGE_SIMPLE} description="Chưa có kết quả đánh giá đã chốt." />}
      </Spin>
      {total > pageSize && <Pagination simple current={page} total={total} pageSize={pageSize} onChange={setPage} />}
    </section>
  </section>;
}
