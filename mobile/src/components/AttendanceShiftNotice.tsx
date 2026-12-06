import { StyleSheet, Text } from "react-native";
import type { AttendanceShiftResponse } from "../api/types";
import { colors } from "../theme/colors";

export function AttendanceShiftNotice({ schedule }: { schedule: AttendanceShiftResponse | null | undefined }) {
  let text = "Đang tải giờ ca làm…";
  if (schedule === null) text = "Không thể tải giờ ca làm. Vuốt xuống để tải lại.";
  else if (schedule) {
    if (!schedule.calendarConfigured) text = "Hôm nay chưa có lịch làm việc áp dụng. Hãy liên hệ quản trị viên.";
    else if (schedule.approvedLeave) text = "Hôm nay bạn có ngày nghỉ phép đã duyệt.";
    else if (schedule.shift) text = `Ca làm ${schedule.shift.startsAt.slice(0, 5)} – ${schedule.shift.endsAt.slice(0, 5)}`;
    else text = "Hôm nay là ngày nghỉ theo lịch.";
  }
  return <Text style={styles.label} accessibilityLiveRegion="polite">{text}</Text>;
}

const styles = StyleSheet.create({
  label: { backgroundColor: colors.primaryLight, color: colors.textPrimary, borderRadius: 10, padding: 10, fontSize: 14 },
});
