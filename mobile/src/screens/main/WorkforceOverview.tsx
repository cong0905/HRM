import { useEffect, useState } from "react";
import { StyleSheet, Text, View } from "react-native";
import { mobileFetch } from "../../api/client";
import { Button } from "../../components/Button";
import { colors } from "../../theme/colors";

type Point = { label: string; count: number };
type Overview = {
  employees: number; present: number; onLeave: number; late: number;
  employeeGrowthPercent: string; presentPercent: string; leaveChange: number; lateChange: number;
  departments: Point[]; months: Point[];
};
const palette = ["#2581ba", "#20824d", "#dd8916", "#9b5aab", "#cd463a"];

function Growth({ points }: { points: Point[] }) {
  const [width, setWidth] = useState(0);
  const max = Math.max(1, ...points.map(p => p.count));
  const positions = points.map((point, i) => ({
    ...point,
    x: 20 + i * Math.max(0, width - 40) / Math.max(1, points.length - 1),
    y: 116 - point.count / max * 86,
  }));
  return <View accessibilityLabel={points.map(p => `${p.label}, ${p.count} nhân viên`).join("; ")}
    onLayout={event => setWidth(event.nativeEvent.layout.width)} style={styles.plot}>
    {width > 0 && positions.slice(1).map((p, index) => {
      const from = positions[index];
      if (!from) return null;
      const dx = p.x - from.x, dy = p.y - from.y;
      const length = Math.hypot(dx, dy);
      return <View key={from.label} style={[styles.line, {
        width: length, left: (p.x + from.x - length) / 2, top: (p.y + from.y) / 2,
        transform: [{ rotate: `${Math.atan2(dy, dx)}rad` }],
      }]} />;
    })}
    {width > 0 && positions.map(p => <View key={p.label} style={[styles.mark, { left: p.x - 20 }]}>
      <Text style={[styles.count, { top: p.y - 24 }]}>{p.count}</Text>
      <View style={[styles.dot, { top: p.y - 4 }]} />
      <Text style={styles.month}>{p.label.split("/")[0]}</Text>
    </View>)}
  </View>;
}

export function WorkforceOverview({ revision }: { revision: number }) {
  const [data, setData] = useState<Overview>();
  const [error, setError] = useState(false);
  const [retry, setRetry] = useState(0);
  useEffect(() => {
    let current = true;
    setError(false);
    mobileFetch<Overview>("/api/v1/dashboard/workforce", { method: "GET" })
      .then(result => { if (current) setData(result); })
      .catch(() => { if (current) setError(true); });
    return () => { current = false; };
  }, [revision, retry]);
  if (error) return <View style={styles.card}><Text>Không thể tải tổng quan nhân sự.</Text>
    <Button title="Thử lại" onPress={() => setRetry(value => value + 1)} /></View>;
  if (!data) return <Text accessibilityLiveRegion="polite">Đang tải tổng quan nhân sự…</Text>;
  const total = data.departments.reduce((sum, point) => sum + point.count, 0);
  const dailyChange = (difference: number) => `${difference > 0 ? "+" : ""}${difference} so với hôm qua`;
  const cards = [
    ["Tổng nhân viên", data.employees, `${data.employeeGrowthPercent}% so với tháng trước`],
    ["Đi làm hôm nay", data.present, `${data.presentPercent}% tổng nhân viên`],
    ["Nghỉ phép hôm nay", data.onLeave, dailyChange(data.leaveChange)],
    ["Đi muộn hôm nay", data.late, dailyChange(data.lateChange)],
  ] as const;
  return <View style={styles.group}>
    <Text accessibilityRole="header" style={styles.heading}>Tổng quan hệ thống</Text>
    <View style={styles.grid}>{cards.map(([title, value, detail], i) =>
      <View key={title} style={[styles.card, styles.metric, { borderTopColor: palette[i === 3 ? 4 : i] }]}>
        <Text style={styles.label}>{title}</Text><Text style={styles.value}>{value}</Text>
        <Text style={styles.label}>{detail}</Text>
      </View>)}</View>
    <View style={styles.card}><Text accessibilityRole="header" style={styles.title}>Nhân viên theo phòng ban</Text>
      {total > 0 ? <>
        <View style={styles.stack} accessible={false}>{data.departments.map((p, i) =>
          <View key={p.label} style={{ flex: p.count, backgroundColor: palette[i % palette.length] }} />)}</View>
        {data.departments.map((p, i) => <View key={p.label} style={styles.legend}>
          <View style={[styles.swatch, { backgroundColor: palette[i % palette.length] }]} />
          <Text style={styles.legendText}>{p.label} · {p.count} ({Math.round(100 * p.count / total)}%)</Text>
        </View>)}
      </> : <Text>Chưa có dữ liệu phòng ban.</Text>}
    </View>
    <View style={styles.card}><Text accessibilityRole="header" style={styles.title}>Tăng trưởng nhân sự (6 tháng gần nhất)</Text>
      <Growth points={data.months} />
    </View>
  </View>;
}

const styles = StyleSheet.create({
  group: { gap: 12 },
  heading: { fontSize: 20, fontWeight: "800", color: colors.navigation },
  grid: { flexDirection: "row", flexWrap: "wrap", gap: 10 },
  card: { padding: 14, borderRadius: 14, borderWidth: 1, borderColor: colors.border, backgroundColor: colors.surface },
  metric: { flexBasis: "46%", flexGrow: 1, borderTopWidth: 3, gap: 3 },
  label: { color: colors.textSecondary, fontSize: 13 },
  value: { fontSize: 30, color: colors.navigation, fontWeight: "700" },
  title: { fontSize: 16, fontWeight: "700", color: colors.navigation, marginBottom: 10 },
  stack: { flexDirection: "row", height: 18, borderRadius: 4, overflow: "hidden", marginBottom: 8 },
  legend: { flexDirection: "row", alignItems: "center", gap: 8, marginBottom: 4 },
  legendText: { flexShrink: 1, color: colors.textPrimary },
  swatch: { width: 10, height: 10 },
  plot: { height: 142, position: "relative" },
  line: { backgroundColor: "#2581ba", height: 2, position: "absolute" },
  mark: { position: "absolute", width: 40, height: 142, alignItems: "center" },
  dot: { position: "absolute", width: 9, height: 9, borderWidth: 2, borderColor: "#2581ba", borderRadius: 5, backgroundColor: "#fff" },
  count: { position: "absolute", fontSize: 13, color: colors.navigation },
  month: { position: "absolute", top: 125, color: colors.textSecondary },
});
