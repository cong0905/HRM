import { useCallback, useEffect, useState } from "react";
import { StyleSheet, Text, View } from "react-native";
import { getAttendanceNetworkStatus, type AttendanceNetworkStatus } from "../api/attendance";
import { colors } from "../theme/colors";
import { Button } from "./Button";

export function useAttendanceNetwork(enabled = true) {
  const [status, setStatus] = useState<AttendanceNetworkStatus | "error">();
  const [revision, setRevision] = useState(0);
  const refresh = useCallback(() => {
    setStatus(undefined);
    setRevision(previous => previous + 1);
  }, []);

  useEffect(() => {
    if (!enabled) return;
    const request = new AbortController();
    void getAttendanceNetworkStatus(request.signal).then(
      result => { if (!request.signal.aborted) setStatus(result); },
      () => { if (!request.signal.aborted) setStatus("error"); },
    );
    return () => request.abort();
  }, [enabled, revision]);

  return { status, refresh, canClock: enabled && status !== "error" && status?.canClock === true };
}

export function AttendanceNetworkNotice({ status, refresh }: Pick<ReturnType<typeof useAttendanceNetwork>, "status" | "refresh">) {
  let message = "Đang kiểm tra mạng chấm công…";
  if (status === "error") message = "Không thể kiểm tra mạng chấm công. Hãy thử lại.";
  else if (status) {
    if (!status.enforcementEnabled) message = "Kiểm tra mạng trên máy chủ đang tắt.";
    else if (status.canClock) message = "Mạng hiện tại được phép chấm công.";
    else if (status.blockReason === "attendance.network_not_configured")
      message = "Chưa có danh sách mạng chấm công. Hãy liên hệ quản trị viên.";
    else message = "Mạng hiện tại chưa được phép chấm công. Hãy kết nối mạng công ty rồi kiểm tra lại.";
  }

  return (
    <View style={styles.box}>
      <Text style={styles.message} accessibilityLiveRegion="polite">{message}</Text>
      {status && <Button title="Kiểm tra lại mạng" onPress={refresh} variant="ghost" />}
    </View>
  );
}

const styles = StyleSheet.create({
  box: { backgroundColor: colors.primaryLight, borderRadius: 12, padding: 12, gap: 4 },
  message: { color: colors.textPrimary, fontSize: 14, lineHeight: 20 },
});
