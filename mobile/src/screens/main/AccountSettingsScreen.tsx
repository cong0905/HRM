import React from "react";
import Ionicons from "@expo/vector-icons/Ionicons";
import { View, Text, StyleSheet, ScrollView, Alert, Pressable } from "react-native";
import { SafeAreaView } from "react-native-safe-area-context";
import { Header } from "../../components/Header";
import { Button } from "../../components/Button";
import { useAuth } from "../../context/AuthContext";
import { colors } from "../../theme/colors";
import { spacing } from "../../theme/spacing";
import { typography } from "../../theme/typography";

export interface AccountSettingsScreenProps {
  onNavigateChangePassword: () => void;
  onNavigateProfile?: () => void;
}

const roleLabels: Record<string, string> = {
  SystemAdmin: "Quản trị viên",
  HR: "Nhân sự",
  Payroll: "Phụ trách lương",
  Employee: "Nhân viên",
};

export const AccountSettingsScreen: React.FC<AccountSettingsScreenProps> = ({
  onNavigateChangePassword,
  onNavigateProfile,
}) => {
  const { logout, isLoading, user } = useAuth();

  const handleLogoutPress = () => {
    Alert.alert(
      "Xác nhận đăng xuất",
      "Bạn sẽ cần đăng nhập lại trên thiết bị này.",
      [
        { text: "Hủy", style: "cancel" },
        {
          text: "Đăng xuất",
          style: "destructive",
          onPress: async () => {
            try {
              await logout();
            } catch {
              // Xóa phiên cục bộ đã hoàn tất
            }
          },
        },
      ]
    );
  };

  return (
    <SafeAreaView style={styles.safeArea} edges={["top", "left", "right"]}>
      <Header title="Tài khoản" />
      <ScrollView contentContainerStyle={styles.scrollContent}>
        {/* Thông tin tài khoản */}
        <View style={styles.card}>
          <View style={styles.identity}>
            <View style={styles.avatar}><Ionicons name="person-outline" size={25} color={colors.primary} /></View>
            <View style={styles.identityText}>
              <Text style={styles.usernameText}>{user?.username || "Tài khoản của bạn"}</Text>
              {user?.roles.length ? <Text style={styles.roleText}>{user.roles.map(role => roleLabels[role] ?? role).join(" · ")}</Text> : null}
            </View>
          </View>
          {onNavigateProfile && <Pressable accessibilityRole="button" onPress={onNavigateProfile}
            style={({ pressed }) => [styles.row, pressed && styles.pressed]}>
            <Ionicons name="id-card-outline" size={22} color={colors.primary} />
            <Text style={styles.rowLabel}>Hồ sơ cá nhân</Text>
            <Ionicons name="chevron-forward" size={18} color={colors.textSecondary} />
          </Pressable>}
          <Pressable accessibilityRole="button" onPress={onNavigateChangePassword}
            style={({ pressed }) => [styles.row, pressed && styles.pressed]}>
            <Ionicons name="lock-closed-outline" size={22} color={colors.primary} />
            <Text style={styles.rowLabel}>Đổi mật khẩu</Text>
            <Ionicons name="chevron-forward" size={18} color={colors.textSecondary} />
          </Pressable>
        </View>

        {/* Hành động Đăng xuất */}
        <View style={styles.logoutContainer}>
          <Button
            title="Đăng xuất"
            variant="secondary"
            textStyle={{ color: colors.error }}
            onPress={handleLogoutPress}
            loading={isLoading}
            disabled={isLoading}
          />
        </View>
      </ScrollView>
    </SafeAreaView>
  );
};

const styles = StyleSheet.create({
  safeArea: {
    flex: 1,
    backgroundColor: colors.background,
  },
  scrollContent: {
    padding: 20,
  },
  card: {
    backgroundColor: colors.surface,
    borderRadius: 18,
    borderWidth: 1,
    borderColor: colors.border,
    marginBottom: spacing.md,
    overflow: "hidden",
  },
  identity: { flexDirection: "row", alignItems: "center", gap: 12, padding: 16 },
  identityText: { flex: 1, gap: 3 },
  avatar: { width: 52, height: 52, alignItems: "center", justifyContent: "center", borderRadius: 16, backgroundColor: colors.primaryLight },
  usernameText: {
    ...typography.h2,
    color: colors.navigation,
  },
  roleText: { ...typography.caption, color: colors.textSecondary },
  row: { flexDirection: "row", alignItems: "center", minHeight: 56, gap: 12, padding: 16, borderTopWidth: StyleSheet.hairlineWidth, borderTopColor: colors.border },
  rowLabel: { flex: 1, ...typography.bodyMedium, color: colors.navigation },
  pressed: { backgroundColor: colors.primaryLight },
  logoutContainer: {
    marginTop: spacing.md,
  },
});
