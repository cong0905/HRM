import { useEffect, useRef } from "react";
import { Alert, Card, Col, Row, Statistic } from "antd";
import { useQuery } from "@tanstack/react-query";
import { secureFetch } from "../../api/client";
import { useAuth } from "../../context/AuthContext";

type Point = { label: string; count: number };
type Overview = { employees: number; present: number; onLeave: number; late: number; employeeGrowthPercent: string; presentPercent: string; leaveChange: number; lateChange: number; departments: Point[]; months: Point[] };

const seriesColors = ["#2581ba", "#26a96c", "#ea9b17", "#9459ad", "#df5748"];
const metrics = [
  { key: "employees", title: "Tổng nhân viên" },
  { key: "present", title: "Đi làm hôm nay" },
  { key: "onLeave", title: "Nghỉ phép hôm nay" },
  { key: "late", title: "Đi muộn hôm nay" },
] as const;

function DepartmentChart({ points }: { points: Point[] }) {
  const total = points.reduce((sum, point) => sum + point.count, 0);
  let offset = 0;
  const segments = points.map((point, index) => {
    const start = offset;
    offset += 100 * point.count / total;
    return `${seriesColors[index % seriesColors.length]} ${start}% ${offset}%`;
  });
  return <Card title="Nhân viên theo phòng ban" className="workforce-chart">
    {total ? <div className="workforce-departments">
      <div className="workforce-ring" style={{ background: `conic-gradient(${segments.join(",")})` }} aria-hidden="true">
        <strong>{total}</strong>
      </div>
      <ul>{points.map((point, index) => <li key={point.label}>
        <span aria-hidden="true" style={{ background: seriesColors[index % seriesColors.length] }} />
        {point.label} · {point.count} ({Math.round(100 * point.count / total)}%)
      </li>)}</ul>
    </div> : "Chưa có dữ liệu phòng ban."}
  </Card>;
}

function GrowthChart({ points }: { points: Point[] }) {
  const canvas = useRef<HTMLCanvasElement>(null);
  useEffect(() => {
    const ctx = canvas.current?.getContext("2d");
    if (!ctx || points.length === 0) return;
    const width = 680, height = 310;
    const max = Math.max(4, ...points.map(point => point.count));
    const positions = points.map((p, i) => ({ ...p, x: 54 + i * 110, y: 265 - p.count * 220 / max }));
    const first = positions[0], last = positions[positions.length - 1];
    if (!first || !last) return;
    ctx.clearRect(0, 0, width, height);
    ctx.font = "15px Segoe UI, sans-serif";
    ctx.textAlign = "center";
    for (let i = 0; i <= 4; i++) {
      const y = 265 - i * 55;
      ctx.strokeStyle = "#e0e7f0";
      ctx.beginPath(); ctx.moveTo(48, y); ctx.lineTo(624, y); ctx.stroke();
      ctx.fillStyle = "#52647b"; ctx.fillText(String(Number((max * i / 4).toFixed(1))), 22, y + 5);
    }
    ctx.beginPath();
    positions.forEach(({x,y}, i) => i === 0 ? ctx.moveTo(x,y) : ctx.lineTo(x,y));
    ctx.lineTo(last.x, 265); ctx.lineTo(first.x, 265);
    ctx.fillStyle = "#e4f2fa"; ctx.fill();
    ctx.beginPath();
    positions.forEach(({x,y}, i) => i === 0 ? ctx.moveTo(x,y) : ctx.lineTo(x,y));
    ctx.lineWidth = 3; ctx.strokeStyle = "#2581ba"; ctx.stroke();
    positions.forEach(({x,y,count,label}) => {
      ctx.beginPath(); ctx.arc(x,y,5,0,2 * Math.PI);
      ctx.fillStyle = "#fff"; ctx.fill(); ctx.stroke();
      ctx.fillStyle = "#1c2b4c"; ctx.fillText(String(count), x, y - 11);
      ctx.fillText(label, x + 10, 292);
    });
  }, [points]);
  return <Card title="Tăng trưởng nhân sự (6 tháng gần nhất)" className="workforce-chart">
    <canvas ref={canvas} width={680} height={310} className="workforce-line"
      role="img" aria-label={points.map(point => `${point.label}: ${point.count} nhân viên`).join(", ")} />
  </Card>;
}

export function WorkforceDashboard() {
  const { user, hasPermission } = useAuth();
  const isAdmin = user?.roles?.includes("SystemAdmin");
  const allowed = isAdmin || hasPermission("employees.read");
  const result = useQuery({
    queryKey: ["dashboard-workforce", user?.username],
    enabled: !!allowed,
    queryFn: async ({ signal }): Promise<Overview> => {
      const response = await secureFetch("/api/v1/dashboard/workforce", { signal });
      if (!response.ok) throw new Error("Không thể tải tổng quan nhân sự.");
      return response.json();
    },
  });
  if (!allowed) return null;
  if (result.isError) return <Alert type="error" message="Không thể tải tổng quan nhân sự." />;
  if (!result.data) return <Card loading />;
  const data = result.data;
  const change = (value: number) => `${value > 0 ? "+" : ""}${value} so với hôm qua`;
  const details = [`${data.employeeGrowthPercent}% so với tháng trước`, `${data.presentPercent}% tổng nhân viên`,
    change(data.leaveChange), change(data.lateChange)];
  return <section className="workforce-overview" aria-label={isAdmin ? "Tổng quan nhân sự toàn hệ thống" : "Tổng quan nhân sự phụ trách"}>
    <Row gutter={[16,16]}>
      {metrics.map(({ key, title }, index) =>
        <Col key={key} xs={12} md={6}><Card className="workforce-stat"
          style={{ borderTopColor: seriesColors[index === 3 ? 4 : index] }}>
          <Statistic title={title} value={data[key]} />
          <div className={`workforce-caption workforce-caption-${index}`}>{details[index]}</div>
        </Card></Col>)}
      <Col xs={24} lg={12}><DepartmentChart points={data.departments} /></Col>
      <Col xs={24} lg={12}><GrowthChart points={data.months} /></Col>
    </Row>
  </section>;
}
