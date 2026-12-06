import { StyleSheet, Text, View } from "react-native";
import { Button } from "./Button";
import { spacing } from "../theme/spacing";
import { colors } from "../theme/colors";

export function PageControls({ page, totalPages, disabled, onChange }: {
  page: number;
  totalPages: number;
  disabled: boolean;
  onChange: (page: number) => void;
}) {
  if (totalPages <= 1) return null;
  return (
    <View style={styles.row}>
      <Button title="Trang trước" variant="secondary" disabled={disabled || page <= 1} onPress={() => onChange(page - 1)} />
      <Text style={styles.label} accessibilityLiveRegion="polite">Trang {page}/{totalPages}</Text>
      <Button title="Trang sau" variant="secondary" disabled={disabled || page >= totalPages} onPress={() => onChange(page + 1)} />
    </View>
  );
}

const styles = StyleSheet.create({
  row: { flexDirection: "row", flexWrap: "wrap", alignItems: "center", justifyContent: "space-between", gap: spacing.sm },
  label: { color: colors.textSecondary },
});
