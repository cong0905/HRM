import Ionicons from "@expo/vector-icons/Ionicons";
import { WorkforceOverview } from "./WorkforceOverview";
import React, { useEffect, useState, useCallback } from "react";
import {
  View,
  Text,
  StyleSheet,
  ScrollView,
  Pressable,
  ActivityIndicator,
  RefreshControl,
} from "react-native";
import { SafeAreaView } from "react-native-safe-area-context";
import { useAuth } from "../../context/AuthContext";
import { colors } from "../../theme/colors";
import { getAttendanceShift, getOwnTodayAttendance, checkIn, checkOut } from "../../api/attendance";
import { getMyProfile } from "../../api/profile";
import { ApiClientError, getFriendlyErrorMessage } from "../../api/errors";
import { generateIdempotencyKey } from "../../utils/uuid";
import type { AttendanceDayResponse, AttendanceShiftResponse, EmployeeProfileResponse } from "../../api/types";
import { AttendanceNetworkNotice, useAttendanceNetwork } from "../../components/AttendanceNetworkNotice";
import { AttendanceShiftNotice } from "../../components/AttendanceShiftNotice";
import { teamLeaveModule } from "../../navigation/workspaceModules";

type HomeDestination = "attendance" | "leaves" | "payroll" | "profile" | "modules" | "account";

interface OverviewScreenProps {
  onOpenModule: (path: string) => void;
  onNavigateTab: (tabKey: HomeDestination) => void;
}

export const OverviewScreen: React.FC<OverviewScreenProps> = ({ onNavigateTab, onOpenModule }) => {
  const { user, hasPermission } = useAuth();
  const canSeeWorkforce = user?.roles?.includes("SystemAdmin") || hasPermission("employees.read");
  const [workforceRevision, setWorkforceRevision] = useState(0);
  const canSeeAttendance = hasPermission("attendance.read_own");
  const network = useAttendanceNetwork(canSeeAttendance);
  const refreshNetwork = network.refresh;
  const [profile, setProfile] = useState<EmployeeProfileResponse | null>(null);
  const [todayAttendance, setTodayAttendance] = useState<AttendanceDayResponse | null>(null);
  const [schedule, setSchedule] = useState<AttendanceShiftResponse | null>();
  const canWork = schedule?.calendarConfigured && !schedule.approvedLeave;
  const [isSubmitting, setIsSubmitting] = useState<boolean>(false);
  const [refreshing, setRefreshing] = useState<boolean>(false);
  const [bannerError, setBannerError] = useState<string | null>(null);
  const [bannerSuccess, setBannerSuccess] = useState<string | null>(null);
  const [attendanceLoaded, setAttendanceLoaded] = useState(false);
  const [dataError, setDataError] = useState<string | null>(null);

  const loadData = useCallback(async (bypassCache = false) => {
    try {
      setDataError(null);
      setAttendanceLoaded(false);
      const [profRes, attRes, shiftRes] = await Promise.allSettled([
        getMyProfile(bypassCache),
        canSeeAttendance ? getOwnTodayAttendance(bypassCache) : Promise.resolve(null),
        canSeeAttendance ? getAttendanceShift() : Promise.resolve(null),
      ]);
      setSchedule(shiftRes.status === "fulfilled" ? shiftRes.value : null);
      if (profRes.status === "fulfilled") setProfile(profRes.value);
      else if (profRes.reason instanceof ApiClientError && profRes.reason.status === 404) setProfile(null);
      else setDataError(getFriendlyErrorMessage(profRes.reason, "Không thể tải hồ sơ.").message);
      if (attRes.status === "fulfilled") {
        setTodayAttendance(attRes.value);
        setAttendanceLoaded(true);
      } else {
        setDataError(getFriendlyErrorMessage(attRes.reason, "Không thể tải trạng thái chấm công.").message);
      }
    } finally {
      setRefreshing(false);
    }
  }, [canSeeAttendance]);

  useEffect(() => {
    void loadData();
  }, [loadData]);

  const onRefresh = useCallback(() => {
    setRefreshing(true);
    setWorkforceRevision(value => value + 1);
    setBannerError(null);
    setBannerSuccess(null);
    refreshNetwork();
    void loadData(true);
  }, [loadData, refreshNetwork]);

  const handleQuickCheckIn = async () => {
    if (!canSeeAttendance || !attendanceLoaded || isSubmitting || !network.canClock || !canWork) return;
    setIsSubmitting(true);
    setBannerError(null);
    setBannerSuccess(null);

    const idempotencyKey = generateIdempotencyKey();

    try {
      const updated = await checkIn("Check-in nhanh từ trang chủ", idempotencyKey);
      setTodayAttendance(updated);
      setBannerSuccess("Đã ghi nhận giờ vào.");
      setWorkforceRevision(value => value + 1);
    } catch (err) {
      // Mất mạng: tuyệt đối không hiển thị thành công
      const friendly = getFriendlyErrorMessage(err, "Chấm công vào thất bại.");
      if (friendly.code?.startsWith("attendance.network_")) refreshNetwork();
      setBannerError(friendly.message);
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleQuickCheckOut = async () => {
    if (!canSeeAttendance || !attendanceLoaded || isSubmitting || !network.canClock || !canWork) return;
    setIsSubmitting(true);
    setBannerError(null);
    setBannerSuccess(null);

    const idempotencyKey = generateIdempotencyKey();

    try {
      const updated = await checkOut("Check-out nhanh từ trang chủ", idempotencyKey);
      setTodayAttendance(updated);
      setBannerSuccess("Đã ghi nhận giờ ra.");
      setWorkforceRevision(value => value + 1);
    } catch (err) {
      // Mất mạng: tuyệt đối không hiển thị thành công
      const friendly = getFriendlyErrorMessage(err, "Chấm công ra thất bại.");
      if (friendly.code?.startsWith("attendance.network_")) refreshNetwork();
      setBannerError(friendly.message);
    } finally {
      setIsSubmitting(false);
    }
  };

  const formatTime = (isoString?: string | null): string => {
    if (!isoString) return "--:--";
    try {
      const d = new Date(isoString);
      return d.toLocaleTimeString("vi-VN", {
        timeZone: "Asia/Ho_Chi_Minh",
        hour: "2-digit",
        minute: "2-digit",
      });
    } catch {
      return isoString;
    }
  };

  const hasCheckedIn = Boolean(todayAttendance?.checkInUtc);
  const hasCheckedOut = Boolean(todayAttendance?.checkOutUtc);

  const name = profile?.fullName || user?.username || "Nhân viên";
  const today = new Intl.DateTimeFormat("vi-VN", {
    weekday: "long", day: "numeric", month: "numeric", timeZone: "Asia/Ho_Chi_Minh",
  }).format(new Date());
  const shortcuts = [
    { title: "Lịch sử công", icon: "time-outline", tab: "attendance", visible: canSeeAttendance },
    { title: "Nghỉ phép", icon: "calendar-outline", tab: "leaves", visible: hasPermission("leaves.read_own") },
    { title: "Phiếu lương", icon: "wallet-outline", tab: "payroll", visible: hasPermission("payroll.read_own") },
    { title: "Hồ sơ", icon: "person-outline", tab: "profile", visible: Boolean(profile) },
    { title: "Nhân viên", icon: "people-outline", path: "/personnel", visible: hasPermission("employees.read") },
    { title: "Quản lý công", icon: "time-outline", path: "/attendance", visible: hasPermission("attendance.read_all") },
    { title: teamLeaveModule.title, icon: teamLeaveModule.icon, path: teamLeaveModule.path, visible: teamLeaveModule.permission.some(hasPermission) },
    { title: "Bảng lương", icon: "wallet-outline", path: "/payroll", visible: hasPermission("payroll.read_all") },
  ] as const;
  const visibleShortcuts = shortcuts.filter(shortcut => shortcut.visible);

  return (
    <SafeAreaView style={styles.screen} edges={["top", "left", "right"]}>
      <ScrollView contentContainerStyle={styles.content}
        refreshControl={<RefreshControl refreshing={refreshing} onRefresh={onRefresh} colors={[colors.primary]} />}>
        <View style={styles.header}>
          <View style={styles.headerText}>
            <Text style={styles.date}>{today}</Text>
            <Text accessibilityRole="header" style={styles.greeting}>Xin chào, {name}</Text>
            {profile && <Text style={styles.subtitle}>Mã nhân viên {profile.employeeCode}</Text>}
          </View>
          <Pressable accessibilityRole="button" accessibilityLabel="Mở tài khoản" onPress={() => onNavigateTab("account")}
            style={({ pressed }) => [styles.avatar, pressed && styles.pressed]}>
            <Ionicons name="person-outline" size={22} color={colors.primary} />
          </Pressable>
        </View>

        {(dataError || bannerError) && <View style={styles.warning} accessibilityRole="alert">
          <Text style={styles.warningText}>{bannerError || dataError}</Text>
          {dataError && <Pressable accessibilityRole="button" onPress={onRefresh} style={styles.textButton}>
            <Text style={styles.link}>Tải lại dữ liệu</Text>
          </Pressable>}
        </View>}

        {canSeeAttendance && <View style={styles.attendance}>
          <View style={styles.attendanceHeader}>
            <Ionicons name="time-outline" size={23} color={colors.textInverse} accessible={false} />
            <View style={styles.attendanceLabels}>
              <Text accessibilityRole="header" style={styles.attendanceTitle}>Chấm công hôm nay</Text>
              <Text accessibilityLiveRegion="polite" style={styles.attendanceStatus}>
                {!attendanceLoaded ? (dataError ? "Chưa tải được trạng thái" : "Đang tải trạng thái…")
                  : hasCheckedOut ? "Đã hoàn tất ca làm" : hasCheckedIn ? "Đang trong ca" : "Chưa vào ca"}
              </Text>
            </View>
          </View>
          {attendanceLoaded && <View style={styles.times}>
            <View style={styles.time}><Text style={styles.attendanceStatus}>Giờ vào</Text>
              <Text style={styles.timeValue}>{formatTime(todayAttendance?.checkInUtc)}</Text></View>
            <View style={styles.time}><Text style={styles.attendanceStatus}>Giờ ra</Text>
              <Text style={styles.timeValue}>{formatTime(todayAttendance?.checkOutUtc)}</Text></View>
          </View>}
          <AttendanceShiftNotice schedule={schedule} />
          {!hasCheckedOut && <AttendanceNetworkNotice status={network.status} refresh={refreshNetwork} />}
          {attendanceLoaded && !hasCheckedOut && <Pressable accessibilityRole="button"
            accessibilityState={{ disabled: isSubmitting || !network.canClock || !canWork, busy: isSubmitting }}
            disabled={isSubmitting || !network.canClock || !canWork}
            onPress={hasCheckedIn ? handleQuickCheckOut : handleQuickCheckIn}
            style={({ pressed }) => [styles.clockButton, (pressed || !network.canClock || !canWork) && styles.pressed]}>
            {isSubmitting && <ActivityIndicator size="small" color={colors.navigation} />}
            <Text style={styles.clockButtonText}>{isSubmitting ? "Đang ghi nhận…" : hasCheckedIn ? "Ra ca" : "Vào ca"}</Text>
          </Pressable>}
          {bannerSuccess && <Text accessibilityLiveRegion="polite" style={styles.success}>{bannerSuccess}</Text>}
        </View>}

        {visibleShortcuts.length > 0 && <View style={styles.shortcuts}>
          <Text accessibilityRole="header" style={styles.sectionTitle}>Truy cập nhanh</Text>
          <View style={styles.grid}>
            {visibleShortcuts.map(shortcut => <Pressable key={shortcut.title} accessibilityRole="button"
              onPress={() => "tab" in shortcut ? onNavigateTab(shortcut.tab) : onOpenModule(shortcut.path)}
              style={({ pressed }) => [styles.shortcut, pressed && styles.pressed]}>
              <View style={styles.shortcutIcon}><Ionicons name={shortcut.icon} size={22} color={colors.primary} /></View>
              <Text style={styles.shortcutText}>{shortcut.title}</Text>
            </Pressable>)}
          </View>
        </View>}

        {canSeeWorkforce && <WorkforceOverview revision={workforceRevision} />}
      </ScrollView>
    </SafeAreaView>
  );
};

const styles = StyleSheet.create({
  screen: { flex: 1, backgroundColor: colors.background },
  content: { paddingHorizontal: 20, paddingTop: 14, paddingBottom: 22, gap: 20 },
  header: { flexDirection: "row", alignItems: "flex-start", gap: 12 },
  headerText: { flex: 1, gap: 5 },
  date: { fontSize: 14, color: colors.textSecondary, fontWeight: "600" },
  greeting: { fontSize: 30, fontWeight: "800", color: colors.navigation },
  subtitle: { fontSize: 14, color: colors.textSecondary },
  avatar: { width: 48, height: 48, alignItems: "center", justifyContent: "center", backgroundColor: colors.surface, borderRadius: 16, borderWidth: 1, borderColor: colors.border },
  attendance: { backgroundColor: colors.navigation, borderRadius: 20, padding: 16, gap: 14 },
  attendanceHeader: { flexDirection: "row", alignItems: "center", gap: 10 },
  attendanceLabels: { flex: 1, gap: 3 },
  attendanceTitle: { fontSize: 19, fontWeight: "700", color: colors.textInverse },
  attendanceStatus: { fontSize: 14, color: "#DCE6FA" },
  times: { flexDirection: "row", gap: 10 },
  time: { flex: 1, backgroundColor: "#293C61", borderRadius: 12, padding: 12, gap: 4 },
  timeValue: { fontSize: 23, fontWeight: "700", color: colors.textInverse, fontVariant: ["tabular-nums"] },
  clockButton: { minHeight: 48, flexDirection: "row", alignItems: "center", justifyContent: "center", gap: 8, padding: 8, borderRadius: 12, backgroundColor: colors.surface },
  clockButtonText: { fontSize: 16, fontWeight: "800", color: colors.navigation },
  success: { color: "#D3F7E2", fontSize: 14 },
  warning: { padding: 12, borderRadius: 12, backgroundColor: colors.errorLight },
  warningText: { fontSize: 15, color: "#9D2222" },
  textButton: { minHeight: 44, justifyContent: "center", alignSelf: "flex-start" },
  link: { color: colors.primary, fontWeight: "700", fontSize: 14 },
  shortcuts: { gap: 10 },
  sectionTitle: { fontSize: 20, fontWeight: "800", color: colors.navigation },
  grid: { flexDirection: "row", flexWrap: "wrap", gap: 10 },
  shortcut: { width: "48%", flexGrow: 1, flexDirection: "row", alignItems: "center", gap: 8, minHeight: 66, padding: 10, backgroundColor: colors.surface, borderRadius: 14, borderWidth: 1, borderColor: colors.border },
  shortcutIcon: { width: 38, height: 38, alignItems: "center", justifyContent: "center", backgroundColor: colors.primaryLight, borderRadius: 11 },
  shortcutText: { flex: 1, fontSize: 14, fontWeight: "700", color: colors.navigation },
  pressed: { opacity: 0.75 },
});
