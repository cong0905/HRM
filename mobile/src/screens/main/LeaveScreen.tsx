import React, { useEffect, useState, useCallback, useRef } from "react";
import {
  View,
  Text,
  StyleSheet,
  ScrollView,
  ActivityIndicator,
  TouchableOpacity,
  RefreshControl,
  TextInput,
  Modal,
  KeyboardAvoidingView,
  Platform,
} from "react-native";
import { SafeAreaView } from "react-native-safe-area-context";
import { Header } from "../../components/Header";
import { Button } from "../../components/Button";
import { PageControls } from "../../components/PageControls";
import { LeaveRequestCalendar } from "./LeaveRequestCalendar";
import { colors } from "../../theme/colors";
import { spacing } from "../../theme/spacing";
import { typography } from "../../theme/typography";
import {
  getMyLeaveBalances,
  getMyLeaveRequests,
  createLeaveRequest,
  cancelLeaveRequest,
  getLeaveRequest,
  getLeaveTypes,
  type LeaveType,
} from "../../api/leave";
import { ApiClientError, getFriendlyErrorMessage } from "../../api/errors";
import { generateIdempotencyKey } from "../../utils/uuid";
import type { LeaveBalanceResponse, LeaveRecordResponse } from "../../api/types";

interface LeaveScreenProps {
  onBack?: () => void;
}

export const LeaveScreen: React.FC<LeaveScreenProps> = ({ onBack }) => {
  const [balances, setBalances] = useState<LeaveBalanceResponse[]>([]);
  const [requests, setRequests] = useState<LeaveRecordResponse[]>([]);
  const [isLoading, setIsLoading] = useState<boolean>(true);
  const [refreshing, setRefreshing] = useState<boolean>(false);
  const [isSubmitting, setIsSubmitting] = useState<boolean>(false);
  const creationInFlight = useRef(false);
  const creationReceipt = useRef<{ draft: string; key: string } | undefined>(undefined);
  const [cancellingId, setCancellingId] = useState<string | null>(null);
  const [cancelItem, setCancelItem] = useState<LeaveRecordResponse>();
  const [calendarItem, setCalendarItem] = useState<LeaveRecordResponse>();
  const [cancelReason, setCancelReason] = useState("");
  const [cancelError, setCancelError] = useState("");
  const [cancelNeedsReload, setCancelNeedsReload] = useState(false);
  const [loadingCancelItem, setLoadingCancelItem] = useState(false);
  const cancellationInFlight = useRef(false);
  const cancellationReceipt = useRef<{ draft: string; key: string } | undefined>(undefined);

  // Form tạo đơn nghỉ phép
  const [showCreateForm, setShowCreateForm] = useState<boolean>(false);
  const [startDate, setStartDate] = useState<string>("");
  const [endDate, setEndDate] = useState<string>("");
  const [leaveTypes, setLeaveTypes] = useState<LeaveType[]>([{ code: "Annual", label: "Phép năm", paid: true, usesAnnualBalance: true }]);
  const [leaveType, setLeaveType] = useState("Annual");
  const [reason, setReason] = useState<string>("");
  const [formError, setFormError] = useState<string | null>(null);
  const [bannerSuccess, setBannerSuccess] = useState<string | null>(null);
  const [bannerError, setBannerError] = useState<string | null>(null);
  const [page, setPage] = useState(1);
  const [totalPages, setTotalPages] = useState(1);
  const [dataAvailable, setDataAvailable] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    getLeaveTypes(controller.signal).then(types => { if (!controller.signal.aborted) setLeaveTypes(types); })
      .catch(() => { /* Annual remains available during catalog outages. */ });
    return () => controller.abort();
  }, []);

  const loadData = useCallback(async (bypassCache = false, requestedPage = 1) => {
    setIsLoading(true);
    setBannerError(null);
    try {
      const currentYear = new Date().getFullYear();
      const [balRes, reqRes] = await Promise.all([
        getMyLeaveBalances(currentYear, bypassCache),
        getMyLeaveRequests(requestedPage, 20, bypassCache),
      ]);
      setBalances(balRes || []);
      setRequests(reqRes.items || []);
      setPage(requestedPage);
      setTotalPages(reqRes.totalPages ?? Math.ceil(reqRes.totalCount / 20));
      setDataAvailable(true);
    } catch (err) {
      setDataAvailable(false);
      const friendly = getFriendlyErrorMessage(err, "Không thể tải dữ liệu phép.");
      setBannerError(friendly.message);
    } finally {
      setIsLoading(false);
      setRefreshing(false);
    }
  }, []);

  useEffect(() => {
    void loadData();
  }, [loadData]);

  const onRefresh = useCallback(() => {
    setRefreshing(true);
    setBannerError(null);
    setBannerSuccess(null);
    void loadData(true, page);
  }, [loadData, page]);

  const handleCreateRequest = async () => {
    if (creationInFlight.current) return;
    setFormError(null);
    const trimmedStart = startDate.trim();
    const trimmedEnd = endDate.trim();
    const trimmedReason = reason.trim();

    if (!trimmedStart || !trimmedEnd) {
      setFormError("Vui lòng nhập ngày bắt đầu và kết thúc (YYYY-MM-DD).");
      return;
    }

    const dateRegex = /^\d{4}-\d{2}-\d{2}$/;
    if (!dateRegex.test(trimmedStart) || !dateRegex.test(trimmedEnd)) {
      setFormError("Định dạng ngày không hợp lệ. Vui lòng sử dụng YYYY-MM-DD (VD: 2026-11-20).");
      return;
    }

    if (trimmedStart > trimmedEnd) {
      setFormError("Ngày bắt đầu không được lớn hơn ngày kết thúc.");
      return;
    }

    if (!trimmedReason) {
      setFormError("Vui lòng nhập lý do xin nghỉ phép.");
      return;
    }

    const input = { startDate: trimmedStart, endDate: trimmedEnd, reason: trimmedReason, leaveTypeCode: leaveType };
    const draft = JSON.stringify(input);
    if (creationReceipt.current?.draft !== draft) {
      creationReceipt.current = { draft, key: generateIdempotencyKey() };
    }
    creationInFlight.current = true;
    setIsSubmitting(true);
    setBannerError(null);
    setBannerSuccess(null);

    try {
      await createLeaveRequest(input, creationReceipt.current.key);
      creationReceipt.current = undefined;

      setBannerSuccess("Tạo đơn nghỉ phép thành công. Đơn đang chờ cấp quản lý phê duyệt.");
      setShowCreateForm(false);
      setStartDate("");
      setEndDate("");
      setReason("");
      setLeaveType("Annual");
      // Tải lại dữ liệu sau khi tạo đơn
      void loadData(true);
    } catch (err) {
      const friendly = getFriendlyErrorMessage(err, "Tạo đơn nghỉ phép thất bại.");
      const couldHaveBeenSent = err instanceof ApiClientError && (err.isNetworkError || err.status >= 500);
      setFormError(couldHaveBeenSent
        ? "Chưa nhận được xác nhận. Giữ nguyên nội dung và nhấn Gửi đơn để thử lại."
        : friendly.message);
    } finally {
      creationInFlight.current = false;
      setIsSubmitting(false);
    }
  };

  const openCancellation = (item: LeaveRecordResponse) => {
    setCancelReason("");
    setCancelError("");
    setCancelNeedsReload(false);
    setCancelItem(item);
  };

  const closeCancellation = () => {
    if (!cancellationInFlight.current && !loadingCancelItem) setCancelItem(undefined);
  };

  const reloadCancellation = async (item: LeaveRecordResponse) => {
    setLoadingCancelItem(true);
    setCancelError("");
    try {
      const latest = await getLeaveRequest(item.id);
      setCancelItem(latest);
      setRequests(previous => previous.map(row => row.id === latest.id ? latest : row));
      setCancelNeedsReload(false);
    } catch (err) {
      setCancelError(getFriendlyErrorMessage(err, "Không thể tải trạng thái mới của đơn.").message);
    } finally {
      setLoadingCancelItem(false);
    }
  };

  const handleCancelRequest = async (item: LeaveRecordResponse) => {
    if (cancellationInFlight.current || cancelNeedsReload || item.status !== "Pending") return;
    cancellationInFlight.current = true;
    setCancellingId(item.id);
    setCancelError("");
    setBannerError(null);
    setBannerSuccess(null);

    const reasonToSend = cancelReason.trim();
    const draft = JSON.stringify([item.id, item.rowVersion, reasonToSend]);
    if (cancellationReceipt.current?.draft !== draft) {
      cancellationReceipt.current = { draft, key: generateIdempotencyKey() };
    }

    try {
      await cancelLeaveRequest(item.id, reasonToSend, item.rowVersion || undefined, cancellationReceipt.current.key);
      cancellationReceipt.current = undefined;
      setCancelItem(undefined);
      setBannerSuccess(`Đã hủy thành công đơn nghỉ phép ngày ${item.startDate}.`);
      void loadData(true, page);
    } catch (err) {
      const friendly = getFriendlyErrorMessage(err, "Không thể hủy đơn nghỉ phép này.");
      setCancelError(friendly.message);
      if (err instanceof ApiClientError && err.status === 409) setCancelNeedsReload(true);
    } finally {
      cancellationInFlight.current = false;
      setCancellingId(null);
    }
  };

  const currentBalance = dataAvailable ? balances[0] : undefined;

  return (
    <SafeAreaView style={styles.safeArea}>
      <Header title="Nghỉ phép" onBack={onBack} />
      <ScrollView
        contentContainerStyle={styles.scrollContent}
        keyboardShouldPersistTaps="handled"
        refreshControl={
          <RefreshControl refreshing={refreshing} onRefresh={onRefresh} colors={[colors.primary]} />
        }
      >
        {/* Banner thông báo */}
        {bannerError && (
          <View style={styles.bannerError}>
            <Text style={styles.bannerErrorText}>{bannerError}</Text>
          </View>
        )}

        {bannerSuccess && (
          <View style={styles.bannerSuccess}>
            <Text style={styles.bannerSuccessText}>{bannerSuccess}</Text>
          </View>
        )}

        {/* Quỹ phép (Leave Balance Preview) */}
        <View style={styles.cardBalance}>
          <Text style={styles.cardHeaderTitle}>
            Quỹ phép năm {currentBalance?.year || new Date().getFullYear()}
          </Text>

          <View style={styles.balanceGrid}>
            <View style={styles.balanceCol}>
              <Text style={styles.balanceNumHighlight}>
                {currentBalance?.remainingDays ?? "--"}
              </Text>
              <Text style={styles.balanceLabel}>Ngày còn lại</Text>
            </View>

            <View style={styles.balanceDivider} />

            <View style={styles.balanceCol}>
              <Text style={styles.balanceNum}>{currentBalance?.usedDays ?? "—"}</Text>
              <Text style={styles.balanceLabel}>Đã sử dụng</Text>
            </View>

            <View style={styles.balanceDivider} />

            <View style={styles.balanceCol}>
              <Text style={styles.balanceNum}>{currentBalance?.allocatedDays ?? "—"}</Text>
              <Text style={styles.balanceLabel}>Được cấp</Text>
            </View>
          </View>
        </View>

        {/* Nút bật form tạo đơn */}
        {!showCreateForm ? (
          <TouchableOpacity
            style={styles.openFormBtn}
            accessibilityRole="button"
            onPress={() => {
              setShowCreateForm(true);
              setFormError(null);
            }}
          >
            <Text style={styles.openFormBtnText}>Tạo đơn nghỉ phép</Text>
          </TouchableOpacity>
        ) : (
          /* Form tạo đơn nghỉ phép */
          <View style={styles.formCard}>
            <Text accessibilityRole="header" style={styles.formTitle}>Đơn nghỉ phép mới</Text>

            <Text style={styles.inputLabel}>Loại nghỉ phép</Text>
            <View style={styles.leaveTypeChoices}>
              {leaveTypes.map(type => <TouchableOpacity key={type.code} accessibilityRole="radio"
                accessibilityState={{ checked: leaveType === type.code }} disabled={isSubmitting}
                style={[styles.leaveTypeChoice, leaveType === type.code && styles.leaveTypeSelected]}
                onPress={() => setLeaveType(type.code)}><Text style={styles.leaveTypeText}>{type.label}</Text></TouchableOpacity>)}
            </View>
            {formError && (
              <View style={styles.formErrorBox}>
                <Text style={styles.formErrorText}>{formError}</Text>
              </View>
            )}

            <Text style={styles.inputLabel}>Từ ngày (năm-tháng-ngày)</Text>
            <TextInput
              accessibilityLabel="Từ ngày"
              style={styles.input}
              placeholder="VD: 2026-11-20"
              placeholderTextColor={colors.textMuted}
              value={startDate}
              onChangeText={setStartDate}
              editable={!isSubmitting}
            />

            <Text style={styles.inputLabel}>Đến ngày (năm-tháng-ngày)</Text>
            <TextInput
              accessibilityLabel="Đến ngày"
              style={styles.input}
              placeholder="VD: 2026-11-21"
              placeholderTextColor={colors.textMuted}
              value={endDate}
              onChangeText={setEndDate}
              editable={!isSubmitting}
            />

            <Text style={styles.inputLabel}>Lý do nghỉ phép</Text>
            <TextInput
              accessibilityLabel="Lý do nghỉ phép"
              style={[styles.input, styles.textArea]}
              placeholder="Nhập lý do chi tiết..."
              placeholderTextColor={colors.textMuted}
              value={reason}
              onChangeText={setReason}
              multiline={true}
              numberOfLines={3}
              editable={!isSubmitting}
            />

            <View style={styles.formBtnRow}>
              <TouchableOpacity
                style={styles.cancelBtn}
                accessibilityRole="button"
                onPress={() => setShowCreateForm(false)}
                disabled={isSubmitting}
              >
                <Text style={styles.cancelBtnText}>Hủy bỏ</Text>
              </TouchableOpacity>

              <TouchableOpacity
                style={[styles.submitBtn, isSubmitting && styles.disabledBtn]}
                accessibilityRole="button"
                accessibilityState={{ disabled: isSubmitting, busy: isSubmitting }}
                onPress={handleCreateRequest}
                disabled={isSubmitting}
              >
                {isSubmitting ? (
                  <ActivityIndicator size="small" color="#fff" />
                ) : (
                  <Text style={styles.submitBtnText}>Gửi đơn</Text>
                )}
              </TouchableOpacity>
            </View>
          </View>
        )}

        {/* Danh sách đơn nghỉ phép */}
        <View style={styles.listSection}>
          <Text style={styles.sectionTitle}>Lịch sử đơn nghỉ phép</Text>

          {isLoading && !refreshing ? (
            <ActivityIndicator
              size="large"
              color={colors.primary}
              style={{ marginVertical: spacing.lg }}
            />
          ) : !dataAvailable ? null : requests.length === 0 ? (
            <View style={styles.emptyCard}>
              <Text style={styles.emptyText}>Chưa có đơn xin nghỉ phép nào.</Text>
            </View>
          ) : (
            requests.map((item) => {
              const isPending = item.status === "Pending";
              const isApproved = item.status === "Approved";
              const isRejected = item.status === "Rejected";
              const isCancelled = item.status === "Cancelled";

              return (
                <View key={item.id} style={styles.requestCard}>
                  <View style={styles.requestCardHeader}>
                    <Text style={styles.requestDates}>
                      {item.startDate} → {item.endDate}
                    </Text>
                    <View
                      style={[
                        styles.statusPill,
                        isApproved && styles.pillApproved,
                        isPending && styles.pillPending,
                        isRejected && styles.pillRejected,
                        isCancelled && styles.pillCancelled,
                      ]}
                    >
                      <Text
                        style={[
                          styles.statusPillText,
                          isApproved && styles.textApproved,
                          isPending && styles.textPending,
                          isRejected && styles.textRejected,
                          isCancelled && styles.textCancelled,
                        ]}
                      >
                        {isPending ? "Chờ duyệt" : isApproved ? "Đã duyệt" : isRejected ? "Từ chối" : isCancelled ? "Đã hủy" : item.status}
                      </Text>
                    </View>
                  </View>

                  <Text style={styles.requestDays}>Số ngày làm việc: {item.workingDays} ngày</Text>
                  <Text style={styles.requestReason}>{leaveTypes.find(type => type.code === (item.leaveTypeCode ?? "Annual"))?.label ?? "Nghỉ phép"}</Text>
                  <Text style={styles.requestReason}>Lý do: {item.reason}</Text>

                  {item.decisionReason && (
                    <Text style={styles.decisionNote}>Phản hồi duyệt: {item.decisionReason}</Text>
                  )}

                  {item.cancellationReason && (
                    <Text style={styles.cancelNote}>Lý do hủy: {item.cancellationReason}</Text>
                  )}

                  <View style={styles.actionRow}>
                    <Button title="Xem lịch ngày nghỉ" variant="secondary" onPress={() => setCalendarItem(item)} />
                    {isPending && (
                      <TouchableOpacity
                        style={[
                          styles.cancelRequestBtn,
                          cancellingId === item.id && styles.disabledBtn,
                        ]}
                        accessibilityRole="button"
                        onPress={() => openCancellation(item)}
                        disabled={Boolean(cancellingId)}
                      >
                        {cancellingId === item.id ? (
                          <ActivityIndicator size="small" color="#dc2626" />
                        ) : (
                          <Text style={styles.cancelRequestBtnText}>Hủy đơn</Text>
                        )}
                      </TouchableOpacity>
                    )}
                  </View>
                </View>
              );
            })
          )}
          <PageControls page={page} totalPages={totalPages} disabled={isLoading || isSubmitting || Boolean(cancellingId)}
            onChange={next => void loadData(true, next)} />
        </View>
      </ScrollView>
      <Modal transparent visible={!!cancelItem} animationType="fade" onRequestClose={closeCancellation}>
        <KeyboardAvoidingView style={styles.dialogOverlay} behavior={Platform.OS === "ios" ? "padding" : undefined}>
          <ScrollView contentContainerStyle={styles.dialogContainer} keyboardShouldPersistTaps="handled">
            {cancelItem && <View style={styles.dialog} accessibilityViewIsModal>
              <Text accessibilityRole="header" style={styles.dialogTitle}>Hủy đơn nghỉ phép</Text>
              <Text style={styles.requestReason}>{cancelItem.startDate} đến {cancelItem.endDate}</Text>
              {cancelItem.status === "Pending" ? <>
                <Text style={styles.inputLabel}>Lý do hủy (không bắt buộc)</Text>
                <TextInput accessibilityLabel="Lý do hủy" value={cancelReason} onChangeText={setCancelReason}
                  style={styles.cancelReasonInput} multiline maxLength={500} textAlignVertical="top"
                  editable={!cancellingId && !loadingCancelItem} />
              </> : <Text style={styles.requestReason}>Đơn đã được xử lý. Chỉ đơn đang chờ duyệt mới có thể hủy.</Text>}
              {!!cancelError && <Text accessibilityRole="alert" style={styles.bannerErrorText}>{cancelError}</Text>}
              {cancelNeedsReload && <Button title="Tải trạng thái đơn" onPress={() => void reloadCancellation(cancelItem)}
                variant="secondary" loading={loadingCancelItem} />}
              <View style={styles.dialogActions}>
                <Button title="Quay lại" variant="secondary" disabled={!!cancellingId || loadingCancelItem}
                  onPress={closeCancellation} style={styles.dialogButton} />
                {cancelItem.status === "Pending" && <Button title="Xác nhận hủy" variant="danger"
                  loading={!!cancellingId} disabled={loadingCancelItem || cancelNeedsReload}
                  onPress={() => void handleCancelRequest(cancelItem)} style={styles.dialogButton} />}
              </View>
            </View>}
          </ScrollView>
        </KeyboardAvoidingView>
      </Modal>
      {calendarItem && <LeaveRequestCalendar start={calendarItem.startDate} end={calendarItem.endDate}
        onClose={() => setCalendarItem(undefined)} />}
    </SafeAreaView>
  );
};

const styles = StyleSheet.create({
  dialogOverlay: { flex: 1, backgroundColor: colors.overlay },
  dialogContainer: { flexGrow: 1, justifyContent: "center", alignItems: "center", padding: spacing.lg },
  dialog: { width: "100%", maxWidth: 440, borderRadius: 16, gap: 10, padding: spacing.lg, backgroundColor: colors.surface },
  dialogTitle: { color: colors.textPrimary, fontSize: 20, fontWeight: "700" },
  cancelReasonInput: { color: colors.textPrimary, minHeight: 90, padding: 10, borderRadius: 8, borderWidth: 1, borderColor: colors.border },
  dialogActions: { flexDirection: "row", gap: 10, marginTop: 4 },
  dialogButton: { flex: 1 },
  leaveTypeChoices: { flexDirection: "row", flexWrap: "wrap", gap: 8, marginBottom: 12 },
  leaveTypeChoice: { minHeight: 44, paddingHorizontal: 12, justifyContent: "center", borderWidth: 1, borderColor: colors.border, borderRadius: 6 },
  leaveTypeSelected: { borderColor: colors.primary, backgroundColor: colors.primaryLight },
  leaveTypeText: { color: colors.textPrimary },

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
  cardBalance: {
    backgroundColor: colors.surface,
    padding: spacing.lg,
    borderRadius: spacing.radiusSm,
    borderWidth: 1,
    borderColor: colors.border,
    marginBottom: spacing.md,
  },
  cardHeaderTitle: {
    ...typography.h3,
    color: colors.textPrimary,
    marginBottom: spacing.md,
    textAlign: "center",
  },
  balanceGrid: {
    flexDirection: "row",
    alignItems: "center",
    justifyContent: "space-around",
  },
  balanceCol: {
    alignItems: "center",
    flex: 1,
  },
  balanceNumHighlight: {
    ...typography.h1,
    color: colors.primary,
    fontSize: 26,
    fontWeight: "700",
  },
  balanceNum: {
    ...typography.h1,
    color: colors.textPrimary,
    fontSize: 22,
  },
  balanceLabel: {
    ...typography.caption,
    color: colors.textSecondary,
    marginTop: 4,
  },
  balanceDivider: {
    width: 1,
    height: 40,
    backgroundColor: colors.border,
  },
  openFormBtn: {
    backgroundColor: colors.primary,
    padding: spacing.md,
    borderRadius: spacing.radiusSm,
    alignItems: "center",
    marginBottom: spacing.lg,
  },
  openFormBtnText: {
    ...typography.button,
    color: "#fff",
  },
  formCard: {
    backgroundColor: colors.surface,
    padding: spacing.lg,
    borderRadius: spacing.radiusSm,
    borderWidth: 1,
    borderColor: colors.border,
    marginBottom: spacing.lg,
  },
  formTitle: {
    ...typography.h3,
    color: colors.textPrimary,
    marginBottom: spacing.md,
  },
  formErrorBox: {
    backgroundColor: colors.errorLight,
    padding: spacing.sm,
    borderRadius: spacing.radiusSm,
    marginBottom: spacing.sm,
    borderWidth: 1,
    borderColor: colors.error,
  },
  formErrorText: {
    ...typography.caption,
    color: colors.error,
  },
  inputLabel: {
    ...typography.captionMedium,
    color: colors.textSecondary,
    marginBottom: 4,
    marginTop: spacing.xs,
  },
  input: {
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: spacing.radiusSm,
    padding: spacing.sm,
    color: colors.textPrimary,
    backgroundColor: colors.background,
    marginBottom: spacing.sm,
    fontSize: 14,
  },
  textArea: {
    minHeight: 64,
    textAlignVertical: "top",
  },
  formBtnRow: {
    flexDirection: "row",
    justifyContent: "flex-end",
    gap: spacing.md,
    marginTop: spacing.sm,
  },
  cancelBtn: {
    paddingVertical: spacing.sm,
    paddingHorizontal: spacing.md,
    borderRadius: spacing.radiusSm,
  },
  cancelBtnText: {
    ...typography.captionMedium,
    color: colors.textSecondary,
  },
  submitBtn: {
    backgroundColor: colors.primary,
    paddingVertical: spacing.sm,
    paddingHorizontal: spacing.lg,
    borderRadius: spacing.radiusSm,
    minWidth: 90,
    alignItems: "center",
  },
  submitBtnText: {
    ...typography.button,
    color: "#fff",
  },
  disabledBtn: {
    opacity: 0.5,
  },
  listSection: {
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
  requestCard: {
    backgroundColor: colors.surface,
    padding: spacing.md,
    borderRadius: spacing.radiusSm,
    borderWidth: 1,
    borderColor: colors.border,
    marginBottom: spacing.sm,
  },
  requestCardHeader: {
    flexDirection: "row",
    justifyContent: "space-between",
    alignItems: "center",
    marginBottom: spacing.xs,
  },
  requestDates: {
    ...typography.bodyMedium,
    fontWeight: "700",
    color: colors.textPrimary,
  },
  statusPill: {
    paddingHorizontal: spacing.sm,
    paddingVertical: 2,
    borderRadius: spacing.radiusSm,
  },
  pillApproved: {
    backgroundColor: colors.successLight,
  },
  pillPending: {
    backgroundColor: "#fef3c7",
  },
  pillRejected: {
    backgroundColor: colors.errorLight,
  },
  pillCancelled: {
    backgroundColor: colors.background,
  },
  statusPillText: {
    ...typography.captionMedium,
    fontSize: 12,
  },
  textApproved: {
    color: colors.success,
  },
  textPending: {
    color: "#b45309",
  },
  textRejected: {
    color: colors.error,
  },
  textCancelled: {
    color: colors.textMuted,
  },
  requestDays: {
    ...typography.caption,
    color: colors.textSecondary,
    marginBottom: 2,
  },
  requestReason: {
    ...typography.body,
    color: colors.textPrimary,
    fontSize: 13,
  },
  decisionNote: {
    ...typography.caption,
    color: colors.primary,
    marginTop: 4,
    fontStyle: "italic",
  },
  cancelNote: {
    ...typography.caption,
    color: colors.textMuted,
    marginTop: 4,
    fontStyle: "italic",
  },
  actionRow: {
    marginTop: spacing.sm,
    alignItems: "flex-end",
    gap: spacing.sm,
  },
  cancelRequestBtn: {
    borderWidth: 1,
    borderColor: "#dc2626",
    paddingHorizontal: spacing.md,
    paddingVertical: 4,
    borderRadius: spacing.radiusSm,
  },
  cancelRequestBtnText: {
    ...typography.captionMedium,
    color: "#dc2626",
  },
});
