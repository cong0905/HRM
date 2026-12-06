import React from "react";
import Ionicons from "@expo/vector-icons/Ionicons";
import { View, Text, TouchableOpacity, StyleSheet } from "react-native";
import { colors } from "../theme/colors";
import { spacing } from "../theme/spacing";
import { typography } from "../theme/typography";

export interface HeaderProps {
  title: string;
  subtitle?: string;
  onBack?: () => void;
  rightAction?: React.ReactNode;
}

export const Header: React.FC<HeaderProps> = ({
  title,
  subtitle,
  onBack,
  rightAction,
}) => {
  return (
    <View style={styles.container}>
      <View style={styles.topRow}>
        {onBack ? (
          <TouchableOpacity
            style={styles.backButton}
            onPress={onBack}
            accessibilityRole="button"
            accessibilityLabel="Quay lại"
          >
            <Ionicons name="arrow-back" size={23} color={colors.navigation} />
          </TouchableOpacity>
        ) : null}

        <View style={styles.titleWrapper}>
          <Text accessibilityRole="header" style={styles.title} allowFontScaling={true}>
            {title}
          </Text>
        </View>

        {rightAction && <View style={styles.rightWrapper}>{rightAction}</View>}
      </View>

      {subtitle && (
        <Text style={styles.subtitle} allowFontScaling={true}>
          {subtitle}
        </Text>
      )}
    </View>
  );
};

const styles = StyleSheet.create({
  container: {
    backgroundColor: colors.surface,
    borderBottomWidth: 1,
    borderBottomColor: colors.border,
    paddingHorizontal: 20,
    paddingVertical: spacing.sm,
  },
  topRow: {
    flexDirection: "row",
    alignItems: "center",
    gap: 12,
    minHeight: spacing.minTouchTarget,
  },
  backButton: {
    width: spacing.minTouchTarget,
    minHeight: spacing.minTouchTarget,
    justifyContent: "center",
    alignItems: "center",
    borderRadius: 12,
    backgroundColor: colors.primaryLight,
  },
  titleWrapper: {
    flex: 1,
    justifyContent: "center",
  },
  title: {
    ...typography.h2,
    color: colors.navigation,
  },
  rightWrapper: {
    minWidth: 60,
    minHeight: spacing.minTouchTarget,
    justifyContent: "center",
    alignItems: "flex-end",
  },
  subtitle: {
    ...typography.caption,
    marginTop: spacing.xs,
    marginBottom: spacing.xs,
  },
});
