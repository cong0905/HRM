import React, { useState, useEffect } from "react";
import Ionicons from "@expo/vector-icons/Ionicons";
import {
  View,
  Text,
  StyleSheet,
  ScrollView,
  KeyboardAvoidingView,
  Platform,
  TouchableOpacity,
} from "react-native";
import { SafeAreaView } from "react-native-safe-area-context";
import { StatusBar } from "expo-status-bar";
import { useAuth } from "../../context/AuthContext";
import { Input } from "../../components/Input";
import { Button } from "../../components/Button";
import { ErrorCard } from "../../components/ErrorCard";
import { colors } from "../../theme/colors";
import { spacing } from "../../theme/spacing";
import { typography } from "../../theme/typography";
import { getFriendlyErrorMessage } from "../../api/errors";

const FIELD_MIST_BG = "#F7F8FA";

export interface LoginScreenProps {
  onNavigateForgotPassword: () => void;
  onNavigateActivateAccount: () => void;
  onNavigateResetPassword: () => void;
}

export const LoginScreen: React.FC<LoginScreenProps> = ({
  onNavigateForgotPassword,
  onNavigateActivateAccount,
  onNavigateResetPassword,
}) => {
  const { login, isLoading, serverRevocationNotice, clearServerRevocationNotice } = useAuth();
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [traceId, setTraceId] = useState<string | undefined>(undefined);

  // Xóa mật khẩu khi rời màn hình để đảm bảo an toàn bộ nhớ
  useEffect(() => {
    return () => {
      setPassword("");
    };
  }, []);

  const handleLogin = async () => {
    setErrorMessage(null);
    setTraceId(undefined);
    clearServerRevocationNotice();

    const trimmedUser = username.trim();
    if (!trimmedUser || !password) {
      setErrorMessage("Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu.");
      return;
    }

    try {
      await login({
        username: trimmedUser,
        password,
      });
      setPassword(""); // Xóa ngay mật khẩu khỏi bộ nhớ sau khi đăng nhập xong
    } catch (error) {
      const parsed = getFriendlyErrorMessage(error, "Đăng nhập thất bại.");
      setErrorMessage(parsed.message);
      setTraceId(parsed.traceId);
    }
  };

  return (
    <SafeAreaView style={styles.safeArea} edges={["top", "left", "right", "bottom"]}>
      <StatusBar style="dark" backgroundColor={colors.background} />
      <KeyboardAvoidingView
        style={styles.keyboardView}
        behavior={Platform.OS === "ios" ? "padding" : undefined}
      >
        <ScrollView
          contentContainerStyle={styles.scrollContent}
          keyboardShouldPersistTaps="handled"
        >
          <View style={styles.contentWrapper}>
            <View style={styles.headerRow}>
              <View
                style={styles.brandMark}
                accessible={false}
                importantForAccessibility="no-hide-descendants"
              >
                <Ionicons name="people-outline" color={colors.textInverse} size={20} />
              </View>
              <View style={styles.headerCopy}>
                <Text accessibilityRole="header" style={styles.title} allowFontScaling={true}>
                  Đăng nhập hệ thống
                </Text>
                <Text style={styles.subtitle} allowFontScaling={true}>
                  Quản lý công việc và hồ sơ nhân sự
                </Text>
              </View>
            </View>

            <View style={styles.formCard}>
              {/* Thông báo thu hồi hoặc chưa xác nhận từ server sau khi logout */}
              {serverRevocationNotice && (
                <View style={styles.noticeCard} accessibilityRole="alert">
                  <Text style={styles.noticeText} allowFontScaling={true}>
                    {serverRevocationNotice}
                  </Text>
                </View>
              )}

              {errorMessage && (
                <ErrorCard
                  message={errorMessage}
                  traceId={traceId}
                  onRetry={handleLogin}
                />
              )}

              <Input
                label="Tên đăng nhập"
                placeholder="Nhập tên tài khoản"
                value={username}
                onChangeText={(text) => {
                  setUsername(text);
                  if (errorMessage) setErrorMessage(null);
                }}
                inputBackgroundColor={FIELD_MIST_BG}
                autoComplete="username"
                editable={!isLoading}
              />

              <Input
                label="Mật khẩu"
                placeholder="Nhập mật khẩu"
                value={password}
                onChangeText={(text) => {
                  setPassword(text);
                  if (errorMessage) setErrorMessage(null);
                }}
                inputBackgroundColor={FIELD_MIST_BG}
                isPassword={true}
                autoComplete="current-password"
                returnKeyType="go"
                onSubmitEditing={isLoading ? undefined : handleLogin}
                editable={!isLoading}
              />

              <Button
                title="Đăng nhập"
                onPress={handleLogin}
                loading={isLoading}
                disabled={isLoading}
                style={styles.submitButton}
              />

              <View style={styles.linksContainer}>
                <TouchableOpacity
                  style={styles.linkButton}
                  onPress={onNavigateForgotPassword}
                  accessibilityRole="button"
                  accessibilityLabel="Quên mật khẩu"
                >
                  <Text style={styles.linkTextPrimary} allowFontScaling={true}>
                    Quên mật khẩu?
                  </Text>
                </TouchableOpacity>

                <TouchableOpacity
                  style={styles.linkButton}
                  onPress={onNavigateResetPassword}
                  accessibilityRole="button"
                  accessibilityLabel="Đặt lại mật khẩu với mã"
                >
                  <Text style={styles.linkTextSecondary} allowFontScaling={true}>
                    Đặt lại mật khẩu bằng mã
                  </Text>
                </TouchableOpacity>

                <TouchableOpacity
                  style={styles.linkButton}
                  onPress={onNavigateActivateAccount}
                  accessibilityRole="button"
                  accessibilityLabel="Kích hoạt tài khoản mới"
                >
                  <Text style={styles.linkTextBrand} allowFontScaling={true}>
                    Kích hoạt tài khoản mới
                  </Text>
                </TouchableOpacity>
              </View>
            </View>
          </View>
        </ScrollView>
      </KeyboardAvoidingView>
    </SafeAreaView>
  );
};

const styles = StyleSheet.create({
  safeArea: {
    flex: 1,
    backgroundColor: colors.background,
  },
  keyboardView: {
    flex: 1,
  },
  scrollContent: {
    flexGrow: 1,
    justifyContent: "center",
    paddingHorizontal: spacing.lg,
    paddingVertical: spacing.xl,
    backgroundColor: colors.background,
  },
  contentWrapper: {
    width: "100%",
    maxWidth: 420,
    alignSelf: "center",
  },
  headerRow: {
    flexDirection: "row",
    alignItems: "center",
    gap: 12,
    marginBottom: 18,
  },
  brandMark: {
    width: 40,
    height: 40,
    borderRadius: 8,
    alignItems: "center",
    justifyContent: "center",
    backgroundColor: colors.navigation,
  },
  headerCopy: {
    flex: 1,
  },
  title: {
    ...typography.h2,
    color: colors.navigation,
  },
  subtitle: {
    ...typography.caption,
    color: colors.textSecondary,
    marginTop: 2,
  },
  formCard: {
    width: "100%",
    padding: 18,
    backgroundColor: colors.surface,
    borderRadius: spacing.radiusSm,
    borderWidth: 1,
    borderColor: colors.border,
  },
  noticeCard: {
    backgroundColor: colors.warningLight,
    borderWidth: 1,
    borderColor: colors.warning,
    borderRadius: 8,
    padding: spacing.md,
    marginBottom: spacing.md,
  },
  noticeText: {
    ...typography.caption,
    color: colors.textPrimary,
    lineHeight: 18,
  },
  submitButton: {
    marginTop: spacing.xs,
    minHeight: spacing.buttonHeight,
    borderRadius: 8,
  },
  linksContainer: {
    marginTop: spacing.lg,
    paddingTop: spacing.md,
    borderTopWidth: 1,
    borderTopColor: colors.border,
    alignItems: "center",
  },
  linkButton: {
    minHeight: spacing.minTouchTarget,
    justifyContent: "center",
    paddingVertical: 6,
    paddingHorizontal: spacing.md,
  },
  linkTextPrimary: {
    ...typography.captionMedium,
    fontSize: 14,
    color: colors.primary,
  },
  linkTextSecondary: {
    ...typography.caption,
    fontSize: 14,
    color: colors.textSecondary,
  },
  linkTextBrand: {
    ...typography.captionMedium,
    fontSize: 14,
    color: colors.navigation,
  },
});
