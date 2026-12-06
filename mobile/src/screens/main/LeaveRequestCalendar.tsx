import React, { useEffect, useState } from "react";
import { ActivityIndicator, Modal, ScrollView, StyleSheet, Text, View } from "react-native";
import { SafeAreaView } from "react-native-safe-area-context";
import { getLeaveCalendarMonth } from "../../api/leave";
import { Button } from "../../components/Button";
import { Header } from "../../components/Header";
import { colors } from "../../theme/colors";
import { spacing } from "../../theme/spacing";

function adjacentMonth(month: string, offset: number) {
  const date = new Date(`${month}-01T00:00:00Z`);
  date.setUTCMonth(date.getUTCMonth() + offset);
  return date.toISOString().slice(0, 7);
}

function formatDate(date: string) {
  return date.split("-").reverse().join("/");
}

type MonthDays = Awaited<ReturnType<typeof getLeaveCalendarMonth>>["days"];

export function LeaveRequestCalendar({ start, end, onClose }: { start: string; end: string; onClose: () => void }) {
  const first = start.slice(0, 7);
  const last = end.slice(0, 7);
  const [month, setMonth] = useState(first);
  const [retry, setRetry] = useState(0);
  const [days, setDays] = useState<MonthDays>();
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    getLeaveCalendarMonth(month, controller.signal)
      .then(result => {
        if (!controller.signal.aborted) setDays(result.days.filter(day => day.date >= start && day.date <= end));
      })
      .catch(() => {
        if (!controller.signal.aborted) setFailed(true);
      });
    return () => controller.abort();
  }, [month, retry, start, end]);

  function changeMonth(offset: number) {
    setDays(undefined);
    setFailed(false);
    setMonth(adjacentMonth(month, offset));
  }

  return <Modal visible onRequestClose={onClose} animationType="slide">
    <SafeAreaView style={styles.screen} accessibilityViewIsModal>
      <Header title="Lịch ngày nghỉ" onBack={onClose} />
      <ScrollView contentContainerStyle={styles.content}>
        <Text style={styles.summary}>Khoảng nghỉ {formatDate(start)} – {formatDate(end)}</Text>
        <Text accessibilityRole="header" style={styles.month}>Tháng {formatDate(month)}</Text>
        <View style={styles.navigation}>
          <Button title="Tháng trước" variant="secondary" disabled={month <= first} onPress={() => changeMonth(-1)} style={styles.button} />
          <Button title="Tháng sau" variant="secondary" disabled={month >= last} onPress={() => changeMonth(1)} style={styles.button} />
        </View>
        {failed ? <>
          <Text accessibilityRole="alert" style={styles.summary}>Không tải được lịch ngày nghỉ.</Text>
          <Button title="Tải lại" variant="secondary" onPress={() => { setFailed(false); setRetry(attempt => attempt + 1); }} />
        </> : days === undefined ? <ActivityIndicator accessibilityLabel="Đang tải lịch" color={colors.primary} /> :
          days.length === 0 ? <Text style={styles.summary}>Không có ngày trong đơn ở tháng này.</Text> :
            days.map(day => <View key={day.date} style={styles.day}>
              <Text style={styles.date}>{formatDate(day.date)}</Text>
              <Text style={styles.summary}>{Number(day.standardMinutes) > 0 ? "Ngày làm việc trong đơn" : "Ngày nghỉ trong đơn"}</Text>
            </View>)}
      </ScrollView>
    </SafeAreaView>
  </Modal>;
}

const styles = StyleSheet.create({
  screen: { flex: 1, backgroundColor: colors.background },
  content: { padding: spacing.lg, gap: spacing.sm },
  navigation: { flexDirection: "row", gap: spacing.sm },
  button: { flex: 1 },
  summary: { color: colors.textSecondary, fontSize: 14 },
  month: { color: colors.textPrimary, fontWeight: "700", fontSize: 19, marginTop: spacing.sm },
  day: { backgroundColor: colors.surface, borderRadius: 10, padding: spacing.md, gap: 4 },
  date: { color: colors.textPrimary, fontWeight: "600", fontSize: 15 },
});
