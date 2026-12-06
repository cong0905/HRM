import React, { useEffect, useState, useCallback } from "react";
import {
  View,
  Text,
  StyleSheet,
  ScrollView,
  ActivityIndicator,
  RefreshControl,
  TextInput,
} from "react-native";
import { SafeAreaView } from "react-native-safe-area-context";
import { Button } from "../../components/Button";
import { AttendanceNetworkNotice, useAttendanceNetwork } from "../../components/AttendanceNetworkNotice";
import { AttendanceShiftNotice } from "../../components/AttendanceShiftNotice";
import { Header } from "../../components/Header";
import { PageControls } from "../../components/PageControls";
import { colors } from "../../theme/colors";
import { spacing } from "../../theme/spacing";
import { typography } from "../../theme/typography";
import {
  getOwnTodayAttendance,
  getOwnAttendanceHistory,
  getAttendanceBusinessDate,
  getAttendanceShift,
  checkIn,
  checkOut,
  type AttendanceDateRange,
} from "../../api/attendance";
import { getFriendlyErrorMessage } from "../../api/errors";
import { generateIdempotencyKey } from "../../utils/uuid";
import type { AttendanceDayResponse, AttendanceShiftResponse } from "../../api/types";

interface AttendanceScreenProps {
  onBack?: () => void;
}

function validDay(value: string) {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return false;
  const date = new Date(value + "T00:00:00Z");
  return Number.isFinite(date.getTime()) && date.toISOString().slice(0, 10) === value;
}

const statusLabels: Record<string, string> = {
  MissingCheckout: "Thiếu giờ ra", Corrected: "Đã điều chỉnh", Complete: "Đủ giờ vào/ra",
  CheckedIn: "Đang trong ca", Incomplete: "Thiếu giờ ra sau điều chỉnh",
};

export const AttendanceScreen: React.FC<AttendanceScreenProps> = ({ onBack }) => {
  const network = useAttendanceNetwork();
  const refreshNetwork = network.refresh;
  const [todayAttendance, setTodayAttendance] = useState<AttendanceDayResponse | null>(null);
  const [schedule, setSchedule] = useState<AttendanceShiftResponse | null>();
  const canWork = schedule?.calendarConfigured && !schedule.approvedLeave;
  const [historyItems, setHistoryItems] = useState<AttendanceDayResponse[]>([]);
  const [isLoading, setIsLoading] = useState<boolean>(true);
  const [isSubmitting, setIsSubmitting] = useState<boolean>(false);
  const [refreshing, setRefreshing] = useState<boolean>(false);
  const [errorBanner, setErrorBanner] = useState<string | null>(null);
  const [successBanner, setSuccessBanner] = useState<string | null>(null);
  const [note, setNote] = useState<string>("");
  const [page, setPage] = useState(1);
  const [totalPages, setTotalPages] = useState(1);
  const [dataAvailable, setDataAvailable] = useState(false);
  const [range, setRange] = useState<AttendanceDateRange>({});
  const [draftFrom, setDraftFrom] = useState("");
  const [draftTo, setDraftTo] = useState("");
  const [showDates, setShowDates] = useState(false);
  const [dateError, setDateError] = useState("");
  const [presetBusy, setPresetBusy] = useState(false);

  const loadData = useCallback(async (bypassCache = false, requestedPage = 1) => {
    setIsLoading(true);
    setErrorBanner(null);
    try {
      const [todayRes, historyRes, shiftRes] = await Promise.all([
        getOwnTodayAttendance(bypassCache),
        getOwnAttendanceHistory(requestedPage, 20, bypassCache, range),
        getAttendanceShift().catch(() => null),
      ]);
      setSchedule(shiftRes);
      setTodayAttendance(todayRes);
      setHistoryItems(historyRes.items || []);
      setPage(requestedPage);
      setTotalPages(historyRes.totalPages ?? Math.ceil(historyRes.totalCount / 20));
      setDataAvailable(true);
    } catch (err) {
      setDataAvailable(false);
      const friendly = getFriendlyErrorMessage(err, "Không thể tải dữ liệu chấm công.");
      setErrorBanner(friendly.message);
    } finally {
      setIsLoading(false);
      setRefreshing(false);
    }
  }, [range]);

  useEffect(() => {
    void loadData();
  }, [loadData]);

  const onRefresh = useCallback(() => {
    setRefreshing(true);
    setErrorBanner(null);
    setSuccessBanner(null);
    refreshNetwork();
    void loadData(true, page);
  }, [loadData, page, refreshNetwork]);

  const applyRange = (next: AttendanceDateRange) => {
    setDraftFrom(next.from || "");
    setDraftTo(next.to || "");
    setDateError("");
    setIsLoading(true);
    setRange(next);
  };

  const applyCustomDates = () => {
    const from = draftFrom.trim();
    const to = draftTo.trim();
    if ((from && !validDay(from)) || (to && !validDay(to))) {
      setDateError("Nhập ngày hợp lệ theo dạng YYYY-MM-DD.");
      return;
    }
    if (from && to && from > to) {
      setDateError("Ngày kết thúc phải bằng hoặc sau ngày bắt đầu.");
      return;
    }
    applyRange({ from: from || undefined, to: to || undefined });
  };

  const useBusinessPeriod = async (period: "today" | "month") => {
    setPresetBusy(true);
    setDateError("");
    try {
      const day = await getAttendanceBusinessDate();
      if (!validDay(day)) throw new Error("Ngày nghiệp vụ không hợp lệ.");
      const year = Number(day.slice(0, 4));
      const month = Number(day.slice(5, 7));
      applyRange(period === "today" ? { from: day, to: day }
        : { from: day.slice(0, 7) + "-01", to: new Date(Date.UTC(year, month, 0)).toISOString().slice(0, 10) });
    } catch (error) {
      setDateError(getFriendlyErrorMessage(error, "Không thể lấy ngày nghiệp vụ.").message);
    } finally {
      setPresetBusy(false);
    }
  };

  const handleCheckIn = async () => {
    if (!dataAvailable || isLoading || isSubmitting || !network.canClock || !canWork) return;
    setIsSubmitting(true);
    setErrorBanner(null);
    setSuccessBanner(null);

    const idempotencyKey = generateIdempotencyKey();

    try {
      const updated = await checkIn(note.trim() || undefined, idempotencyKey);
      // Chỉ cập nhật trạng thái khi đã nhận phản hồi xác nhận từ máy chủ
      setTodayAttendance(updated);
      setSuccessBanner("Chấm công vào (Check-in) thành công lúc " + formatTime(updated.checkInUtc));
      setNote("");
      // Tải lại lịch sử công
      void loadData(true);
    } catch (err) {
      // Mất mạng hoặc timeout: tuyệt đối không coi là thành công
      const friendly = getFriendlyErrorMessage(err, "Chấm công vào thất bại. Vui lòng thử lại.");
      if (friendly.code?.startsWith("attendance.network_")) refreshNetwork();
      setErrorBanner(friendly.message);
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleCheckOut = async () => {
    if (!dataAvailable || isLoading || isSubmitting || !network.canClock || !canWork) return;
    setIsSubmitting(true);
    setErrorBanner(null);
    setSuccessBanner(null);

    const idempotencyKey = generateIdempotencyKey();

    try {
      const updated = await checkOut(note.trim() || undefined, idempotencyKey);
      // Chỉ cập nhật trạng thái khi đã nhận phản hồi xác nhận từ máy chủ
      setTodayAttendance(updated);
      setSuccessBanner(
        "Chấm công ra (Check-out) thành công lúc " +
          (updated.checkOutUtc ? formatTime(updated.checkOutUtc) : "bây giờ")
      );
      setNote("");
      // Tải lại lịch sử công
      void loadData(true);
    } catch (err) {
      // Mất mạng hoặc timeout: tuyệt đối không coi là thành công
      const friendly = getFriendlyErrorMessage(err, "Chấm công ra thất bại. Vui lòng thử lại.");
      if (friendly.code?.startsWith("attendance.network_")) refreshNetwork();
      setErrorBanner(friendly.message);
    } finally {
      setIsSubmitting(false);
    }
  };

  const formatTime = (isoString?: string | null): string => {
    if (!isoString) return "--:--";
    try {
      const d = new Date(isoString);
      return d.toLocaleTimeString("vi-VN", {
        hour: "2-digit",
        minute: "2-digit",
        second: "2-digit",
      });
    } catch {
      return isoString;
    }
  };

  const formatDate = (isoString?: string | null): string => {
    if (!isoString) return "";
    try {
      const d = new Date(isoString);
      return d.toLocaleDateString("vi-VN", {
        timeZone: "Asia/Ho_Chi_Minh",
        weekday: "short",
        day: "2-digit",
        month: "2-digit",
        year: "numeric",
      });
    } catch {
      return isoString;
    }
  };

  const hasCheckedIn = Boolean(todayAttendance?.checkInUtc);
  const hasCheckedOut = Boolean(todayAttendance?.checkOutUtc);

  return (
    <SafeAreaView style={styles.safeArea}>
      <Header title="Chấm công" onBack={onBack} />
      <ScrollView
        keyboardShouldPersistTaps="handled"
        contentContainerStyle={styles.scrollContent}
        refreshControl={
          <RefreshControl refreshing={refreshing} onRefresh={onRefresh} colors={[colors.primary]} />
        }
      >
        {/* Banner thông báo trạng thái */}
        {errorBanner && (
          <View style={styles.bannerError} accessibilityRole="alert">
            <Text style={styles.bannerErrorText}>{errorBanner}</Text>
          </View>
        )}

        {successBanner && (
          <View style={styles.bannerSuccess}>
            <Text style={styles.bannerSuccessText}>{successBanner}</Text>
          </View>
        )}

        {/* Khối trạng thái hôm nay */}
        <View style={styles.cardToday}>
          <Text style={styles.sectionSubtitle}>Ca làm hôm nay</Text>
          <Text style={styles.todayDateText}>{formatDate(schedule?.serverTimeUtc)}</Text>

          <View style={styles.timeRowContainer}>
            <View style={styles.timeBox}>
              <Text style={styles.timeLabel}>Giờ vào</Text>
              <Text style={styles.timeValue}>{formatTime(todayAttendance?.checkInUtc)}</Text>
            </View>

            <View style={styles.timeDivider} />

            <View style={styles.timeBox}>
              <Text style={styles.timeLabel}>Giờ ra</Text>
              <Text style={styles.timeValue}>{formatTime(todayAttendance?.checkOutUtc)}</Text>
            </View>
          </View>

          {todayAttendance && (
            <View style={styles.metricsRow}>
              <View style={styles.metricItem}>
                <Text style={styles.metricVal}>{todayAttendance.eligibleMinutes || "0"} ph</Text>
                <Text style={styles.metricLbl}>Công hợp lệ</Text>
              </View>
              <View style={styles.metricItem}>
                <Text style={styles.metricVal}>{todayAttendance.lateMinutes || "0"} ph</Text>
                <Text style={styles.metricLbl}>Đi trễ</Text>
              </View>
              <View style={styles.metricItem}>
                <Text style={styles.metricVal}>{todayAttendance.earlyLeaveMinutes || "0"} ph</Text>
                <Text style={styles.metricLbl}>Về sớm</Text>
              </View>
              <View style={styles.metricItem}>
                <Text style={styles.metricVal}>
                  {todayAttendance.confirmedOvertimeMinutes || "0"} ph
                </Text>
                <Text style={styles.metricLbl}>Tăng ca đã duyệt</Text>
              </View>
            </View>
          )}

          <AttendanceShiftNotice schedule={schedule} />
          {hasCheckedOut ? (
            <Text style={styles.completed}>Đã hoàn tất ca làm</Text>
          ) : (
            <>
              <AttendanceNetworkNotice status={network.status} refresh={refreshNetwork} />
              <TextInput
                accessibilityLabel="Ghi chú chấm công"
                style={styles.noteInput}
                placeholder="Ghi chú (không bắt buộc)"
                placeholderTextColor={colors.textSecondary}
                maxLength={200}
                value={note}
                onChangeText={setNote}
                editable={!isSubmitting}
              />
              <Button
                title={hasCheckedIn ? "Ra ca" : "Vào ca"}
                onPress={hasCheckedIn ? handleCheckOut : handleCheckIn}
                disabled={!dataAvailable || isLoading || !network.canClock || !canWork}
                loading={isSubmitting}
              />
            </>
          )}
        </View>

        {/* Lịch sử chấm công */}
        <View style={styles.historySection}>
          <Text style={styles.sectionTitle}>Lịch sử chấm công</Text>
          <View style={styles.dateFilters}>
            <View style={styles.dateShortcuts}>
              <Button title="Hôm nay" variant="secondary" disabled={presetBusy || isLoading || isSubmitting}
                onPress={() => void useBusinessPeriod("today")} />
              <Button title="Tháng này" variant="secondary" disabled={presetBusy || isLoading || isSubmitting}
                onPress={() => void useBusinessPeriod("month")} />
              <Button title="Tất cả ngày" variant="secondary" disabled={presetBusy || isLoading || isSubmitting}
                onPress={() => applyRange({})} />
            </View>
            <Text style={styles.appliedRange}>{range.from || range.to
              ? (range.from || "Đầu lịch sử") + " — " + (range.to || "Hiện tại")
              : "Đang xem tất cả ngày"}</Text>
            <Button title={showDates ? "Ẩn khoảng ngày" : "Chọn khoảng ngày"} variant="ghost" onPress={() => setShowDates(!showDates)} />
            {showDates && <>
              <Text style={styles.appliedRange}>Từ ngày</Text>
              <TextInput style={styles.dateInput} accessibilityLabel="Từ ngày" placeholder="YYYY-MM-DD" maxLength={10}
                autoCorrect={false} autoCapitalize="none" value={draftFrom} onChangeText={setDraftFrom} />
              <Text style={styles.appliedRange}>Đến ngày</Text>
              <TextInput style={styles.dateInput} accessibilityLabel="Đến ngày" placeholder="YYYY-MM-DD" maxLength={10}
                autoCorrect={false} autoCapitalize="none" value={draftTo} onChangeText={setDraftTo} />
              <Button title="Áp dụng khoảng ngày" disabled={presetBusy || isLoading || isSubmitting} onPress={applyCustomDates} />
            </>}
            {dateError ? <Text style={styles.bannerErrorText} accessibilityRole="alert">{dateError}</Text> : null}
          </View>

          {isLoading && !refreshing ? (
            <ActivityIndicator
              size="large"
              color={colors.primary}
              style={{ marginVertical: spacing.lg }}
            />
          ) : !dataAvailable ? null : historyItems.length === 0 ? (
            <View style={styles.emptyCard}>
              <Text style={styles.emptyText}>{range.from || range.to
                ? "Không có bản ghi trong khoảng ngày đã chọn." : "Chưa có bản ghi chấm công nào."}</Text>
            </View>
          ) : (
            historyItems.map((item) => (
              <View key={item.id} style={styles.historyCard}>
                <View style={styles.historyCardHeader}>
                  <Text style={styles.historyDate}>{item.businessDate}</Text>
                  <View
                    style={[
                      styles.statusPill,
                      ["DuCong", "Approved", "Complete", "Corrected"].includes(item.status)
                        ? styles.pillSuccess
                        : styles.pillDefault,
                    ]}
                  >
                    <Text style={styles.pillText}>{statusLabels[item.status] || item.status}</Text>
                  </View>
                </View>

                <View style={styles.historyDetails}>
                  <Text style={styles.historyDetailText}>
                    Vào: {formatTime(item.checkInUtc)} | Ra: {formatTime(item.checkOutUtc)}
                  </Text>
                  <Text style={styles.historyDetailSub}>
                    Công: {item.eligibleMinutes} phút | Trễ: {item.lateMinutes} phút | Sớm:{" "}
                    {item.earlyLeaveMinutes} phút
                  </Text>
                </View>
              </View>
            ))
          )}
          <PageControls page={page} totalPages={totalPages} disabled={isLoading || isSubmitting}
            onChange={next => void loadData(true, next)} />
        </View>
      </ScrollView>
    </SafeAreaView>
  );
};

const styles = StyleSheet.create({
  dateFilters: { backgroundColor: colors.surface, borderColor: colors.border, borderWidth: 1, borderRadius: 14,
    padding: spacing.md, gap: spacing.sm, marginBottom: spacing.md },
  dateShortcuts: { flexDirection: "row", flexWrap: "wrap", gap: spacing.xs },
  appliedRange: { ...typography.body, color: colors.textPrimary },
  dateInput: { minHeight: 44, borderWidth: 1, borderColor: colors.border, borderRadius: 8,
    paddingHorizontal: spacing.sm, color: colors.textPrimary },
  safeArea: {
    flex: 1,
    backgroundColor: colors.background,
  },
  scrollContent: {
    padding: spacing.lg,
  },
  bannerError: {
    backgroundColor: colors.errorLight,
    padding: spacing.md,
    borderRadius: spacing.radiusSm,
    marginBottom: spacing.md,
    borderWidth: 1,
    borderColor: colors.error,
  },
  bannerErrorText: {
    ...typography.captionMedium,
    color: colors.error,
  },
  bannerSuccess: {
    backgroundColor: colors.successLight,
    padding: spacing.md,
    borderRadius: spacing.radiusSm,
    marginBottom: spacing.md,
    borderWidth: 1,
    borderColor: colors.success,
  },
  bannerSuccessText: {
    ...typography.captionMedium,
    color: colors.success,
  },
  cardToday: {
    backgroundColor: colors.surface,
    padding: spacing.lg,
    borderRadius: spacing.radiusSm,
    borderWidth: 1,
    borderColor: colors.border,
    marginBottom: spacing.lg,
  },
  sectionSubtitle: {
    ...typography.captionMedium,
    color: colors.textSecondary,
    letterSpacing: 0.5,
  },
  todayDateText: {
    ...typography.h2,
    color: colors.textPrimary,
    marginTop: 2,
    marginBottom: spacing.md,
  },
  timeRowContainer: {
    flexDirection: "row",
    alignItems: "center",
    justifyContent: "space-between",
    backgroundColor: colors.background,
    padding: spacing.md,
    borderRadius: spacing.radiusSm,
    marginBottom: spacing.md,
  },
  timeBox: {
    flex: 1,
    alignItems: "center",
  },
  timeLabel: {
    ...typography.caption,
    color: colors.textSecondary,
    marginBottom: 4,
  },
  timeValue: {
    ...typography.h1,
    color: colors.primary,
    fontSize: 22,
  },
  timeDivider: {
    width: 1,
    height: 40,
    backgroundColor: colors.border,
  },
  metricsRow: {
    flexDirection: "row",
    justifyContent: "space-around",
    backgroundColor: colors.background,
    padding: spacing.sm,
    borderRadius: spacing.radiusSm,
    marginBottom: spacing.md,
  },
  metricItem: {
    alignItems: "center",
  },
  metricVal: {
    ...typography.captionMedium,
    fontWeight: "700",
    color: colors.textPrimary,
  },
  metricLbl: {
    ...typography.caption,
    fontSize: 11,
    color: colors.textSecondary,
  },
  noteInput: {
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: spacing.radiusSm,
    minHeight: 48,
    padding: spacing.md,
    color: colors.textPrimary,
    backgroundColor: colors.background,
    marginBottom: spacing.md,
    fontSize: 14,
  },
  completed: {
    backgroundColor: colors.successLight,
    color: colors.success,
    fontWeight: "700",
    padding: 12,
    borderRadius: spacing.radiusSm,
  },
  historySection: {
    marginTop: spacing.xs,
  },
  sectionTitle: {
    ...typography.h3,
    color: colors.textPrimary,
    marginBottom: spacing.md,
  },
  emptyCard: {
    backgroundColor: colors.surface,
    padding: spacing.lg,
    borderRadius: spacing.radiusSm,
    borderWidth: 1,
    borderColor: colors.border,
    alignItems: "center",
  },
  emptyText: {
    ...typography.caption,
    color: colors.textMuted,
  },
  historyCard: {
    backgroundColor: colors.surface,
    padding: spacing.md,
    borderRadius: spacing.radiusSm,
    borderWidth: 1,
    borderColor: colors.border,
    marginBottom: spacing.sm,
  },
  historyCardHeader: {
    flexDirection: "row",
    justifyContent: "space-between",
    alignItems: "center",
    marginBottom: spacing.xs,
  },
  historyDate: {
    ...typography.bodyMedium,
    color: colors.textPrimary,
    fontWeight: "700",
  },
  statusPill: {
    paddingHorizontal: spacing.sm,
    paddingVertical: 2,
    borderRadius: spacing.radiusSm,
  },
  pillSuccess: {
    backgroundColor: colors.successLight,
  },
  pillDefault: {
    backgroundColor: colors.background,
  },
  pillText: {
    ...typography.captionMedium,
    fontSize: 12,
    color: colors.textPrimary,
  },
  historyDetails: {
    marginTop: 2,
  },
  historyDetailText: {
    ...typography.captionMedium,
    color: colors.textPrimary,
  },
  historyDetailSub: {
    ...typography.caption,
    color: colors.textSecondary,
    marginTop: 2,
  },
});
