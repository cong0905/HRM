import React, { useEffect, useState } from "react";
import Ionicons from "@expo/vector-icons/Ionicons";
import { BackHandler, View, Text, Pressable, StyleSheet } from "react-native";
import { useSafeAreaInsets } from "react-native-safe-area-context";
import { OverviewScreen } from "../screens/main/OverviewScreen";
import { AttendanceScreen } from "../screens/main/AttendanceScreen";
import { LeaveScreen } from "../screens/main/LeaveScreen";
import { PayrollScreen } from "../screens/main/PayrollScreen";
import { ProfileScreen } from "../screens/main/ProfileScreen";
import { AccountSettingsScreen } from "../screens/main/AccountSettingsScreen";
import { ChangePasswordScreen } from "../screens/main/ChangePasswordScreen";
import { HrmWorkspaceScreen } from "../screens/main/HrmWorkspaceScreen";
import { ModulesScreen } from "../screens/main/ModulesScreen";
import { useAuth } from "../context/AuthContext";
import { colors } from "../theme/colors";

export type MainTabKey =
  | "overview"
  | "modules"
  | "attendance"
  | "leaves"
  | "payroll"
  | "profile"
  | "account"
  | "workspace"
  | "changePassword";

export const MainNavigator: React.FC = () => {
  const [activeTab, setActiveTab] = useState<MainTabKey>("overview");
  const [workspace, setWorkspace] = useState({ path: "/", origin: "overview" as MainTabKey });
  const [moduleSearch, setModuleSearch] = useState("");
  const [profileOrigin, setProfileOrigin] = useState<"account" | "overview">("account");
  const openModule = (path: string) => {
    setWorkspace({ path, origin: activeTab });
    setActiveTab("workspace");
  };
  const navigateFromHome = (tab: MainTabKey) => {
    if (tab === "profile") setProfileOrigin("overview");
    setActiveTab(tab);
  };
  const insets = useSafeAreaInsets();
  const { hasPermission } = useAuth();
  const tabs = [
    { key: "overview", label: "Tổng quan", icon: "home-outline", activeIcon: "home" },
    { key: "modules", label: "Nghiệp vụ", icon: "grid-outline", activeIcon: "grid" },
    { key: "account", label: "Tài khoản", icon: "person-circle-outline", activeIcon: "person-circle" },
  ] as const;
  const ownPermissions = { attendance: "attendance.read_own", leaves: "leaves.read_own", payroll: "payroll.read_own" };
  const requiredPermission = activeTab === "attendance" || activeTab === "leaves" || activeTab === "payroll"
    ? ownPermissions[activeTab] : undefined;
  const screen = requiredPermission && !hasPermission(requiredPermission) ? "overview" : activeTab;
  const showTabs = tabs.some(tab => tab.key === screen);

  useEffect(() => {
    const handler = BackHandler.addEventListener("hardwareBackPress", () => {
      if (activeTab === "overview") return false;
      if (activeTab === "workspace") return false;
      if (activeTab === "changePassword" || activeTab === "profile") {
        setActiveTab(activeTab === "profile" ? profileOrigin : "account");
        return true;
      }
      setActiveTab("overview");
      return true;
    });
    return () => handler.remove();
  }, [activeTab, profileOrigin]);

  const renderContent = () => {
    switch (screen) {
      case "attendance":
        return <AttendanceScreen onBack={() => setActiveTab("overview")} />;
      case "leaves":
        return <LeaveScreen onBack={() => setActiveTab("overview")} />;
      case "payroll":
        return <PayrollScreen onBack={() => setActiveTab("overview")} />;
      case "profile":
        return <ProfileScreen onBack={() => setActiveTab(profileOrigin)} />;
      case "changePassword":
        return <ChangePasswordScreen onBack={() => setActiveTab("account")} />;
      case "workspace":
        return <HrmWorkspaceScreen path={workspace.path} returnLabel={workspace.origin === "modules" ? "Nghiệp vụ" : "Tổng quan"}
          onBack={() => setActiveTab(workspace.origin)} />;
      case "modules":
        return <ModulesScreen query={moduleSearch} onSearch={setModuleSearch} onOpenModule={openModule} />;
      case "account":
        return (
          <AccountSettingsScreen
            onNavigateChangePassword={() => setActiveTab("changePassword")}
            onNavigateProfile={() => { setProfileOrigin("account"); setActiveTab("profile"); }}
          />
        );
      case "overview":
      default:
        return <OverviewScreen onOpenModule={openModule} onNavigateTab={navigateFromHome} />;
    }
  };

  return (
    <View style={styles.container}>
      <View style={styles.contentArea}>{renderContent()}</View>

      {showTabs && (
        <View
          style={[styles.tabBar, { paddingBottom: Math.max(insets.bottom, 6) }]}
          accessibilityRole="tablist"
        >
          {tabs.map(tab => (
            <Pressable
              key={tab.key}
              style={({ pressed }) => [styles.tabButton, pressed && styles.tabPressed]}
              onPress={() => setActiveTab(tab.key)}
              accessibilityRole="tab"
              accessibilityLabel={`Màn hình ${tab.label}`}
              accessibilityState={{ selected: screen === tab.key }}
            >
              <View style={[styles.tabIcon, screen === tab.key && styles.tabIconActive]}>
                <Ionicons name={screen === tab.key ? tab.activeIcon : tab.icon} size={21}
                  color={screen === tab.key ? colors.primary : colors.textSecondary} accessible={false} />
              </View>
              <Text style={[styles.tabText, screen === tab.key && styles.tabTextActive]}>
                {tab.label}
              </Text>
            </Pressable>
          ))}
        </View>
      )}
    </View>
  );
};

const styles = StyleSheet.create({
  container: {
    flex: 1,
    backgroundColor: colors.background,
  },
  contentArea: {
    flex: 1,
  },
  tabBar: {
    minHeight: 56,
    backgroundColor: colors.surface,
    borderTopWidth: 1,
    borderTopColor: colors.border,
    flexDirection: "row",
    alignItems: "center",
    justifyContent: "space-around",
    paddingTop: 5,
    paddingHorizontal: 10,
  },
  tabButton: {
    flex: 1,
    minHeight: 52,
    alignItems: "center",
    justifyContent: "center",
    paddingVertical: 3,
    gap: 3,
  },
  tabIcon: {
    minWidth: 48,
    minHeight: 28,
    alignItems: "center",
    justifyContent: "center",
    borderRadius: 15,
  },
  tabIconActive: { backgroundColor: colors.primaryLight },
  tabPressed: { opacity: 0.65 },
  tabText: {
    color: colors.textSecondary,
    fontSize: 12,
    fontWeight: "600",
  },
  tabTextActive: {
    color: colors.primary,
    fontWeight: "700",
  },
});
