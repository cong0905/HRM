import Ionicons from "@expo/vector-icons/Ionicons";
import { Pressable, ScrollView, StyleSheet, Text, TextInput, View } from "react-native";
import { SafeAreaView } from "react-native-safe-area-context";
import { useAuth } from "../../context/AuthContext";
import { workspaceGroups } from "../../navigation/workspaceModules";
import { colors } from "../../theme/colors";

const searchable = (value: string) => value.normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase().replace(/đ/g, "d");

export function ModulesScreen({ query, onSearch, onOpenModule }: {
  query: string;
  onSearch: (value: string) => void;
  onOpenModule: (path: string) => void;
}) {
  const { hasPermission } = useAuth();
  const search = searchable(query.trim());
  const groups = workspaceGroups.map(group => ({
    ...group,
    modules: group.modules.filter(module =>
      (!module.permission || (Array.isArray(module.permission) ? module.permission.some(hasPermission) : hasPermission(module.permission))) &&
      searchable(`${group.title} ${module.title} ${module.description}`).includes(search)),
  })).filter(group => group.modules.length > 0);

  return (
    <SafeAreaView style={styles.screen} edges={["top", "left", "right"]}>
      <View style={styles.header}>
        <Text accessibilityRole="header" style={styles.title}>Nghiệp vụ</Text>
        <View style={styles.search}>
          <Ionicons name="search-outline" size={21} color={colors.textSecondary} accessible={false} />
          <TextInput accessibilityLabel="Tìm chức năng" placeholder="Tìm chức năng"
            placeholderTextColor={colors.textSecondary} value={query} onChangeText={onSearch}
            autoCapitalize="none" autoCorrect={false} returnKeyType="search" style={styles.input} />
          {query.length > 0 && <Pressable accessibilityRole="button" accessibilityLabel="Xóa tìm kiếm"
            onPress={() => onSearch("")} style={styles.clear}>
            <Ionicons name="close-circle" size={22} color={colors.textSecondary} />
          </Pressable>}
        </View>
      </View>
      <ScrollView keyboardShouldPersistTaps="handled" keyboardDismissMode="on-drag" contentContainerStyle={styles.content}>
        {groups.map(group => <View key={group.title} style={styles.group}>
          <Text accessibilityRole="header" style={styles.groupTitle}>{group.title}</Text>
          <View style={styles.list}>
            {group.modules.map((module, index) => <Pressable key={module.path} accessibilityRole="button"
              accessibilityLabel={module.title} accessibilityHint={module.description} onPress={() => onOpenModule(module.path)}
              style={({ pressed }) => [styles.row, index > 0 && styles.divider, pressed && styles.pressed]}>
              <View style={styles.icon}><Ionicons name={module.icon} size={21} color={colors.primary} /></View>
              <View style={styles.rowText}>
                <Text style={styles.rowTitle}>{module.title}</Text>
                <Text style={styles.description}>{module.description}</Text>
              </View>
              <Ionicons name="chevron-forward" size={18} color={colors.textSecondary} />
            </Pressable>)}
          </View>
        </View>)}
        {groups.length === 0 && <Text accessibilityLiveRegion="polite" style={styles.empty}>Không tìm thấy chức năng phù hợp.</Text>}
      </ScrollView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  screen: { flex: 1, backgroundColor: colors.background },
  header: { gap: 14, paddingHorizontal: 20, paddingTop: 14, paddingBottom: 12 },
  title: { fontSize: 30, fontWeight: "800", color: colors.navigation },
  search: { flexDirection: "row", alignItems: "center", gap: 10, minHeight: 50, borderRadius: 14, borderWidth: 1, borderColor: colors.border, paddingLeft: 14, paddingRight: 4, backgroundColor: colors.surface },
  input: { flex: 1, minHeight: 48, fontSize: 16, color: colors.textPrimary },
  clear: { width: 44, minHeight: 44, alignItems: "center", justifyContent: "center" },
  content: { paddingHorizontal: 20, paddingTop: 8, paddingBottom: 24, gap: 20 },
  group: { gap: 8 },
  groupTitle: { fontSize: 18, fontWeight: "700", color: colors.navigation },
  list: { borderRadius: 16, borderWidth: 1, borderColor: colors.border, backgroundColor: colors.surface, overflow: "hidden" },
  row: { flexDirection: "row", alignItems: "center", minHeight: 68, padding: 12, gap: 12 },
  divider: { borderTopWidth: StyleSheet.hairlineWidth, borderTopColor: colors.border },
  pressed: { backgroundColor: colors.primaryLight },
  icon: { width: 40, height: 40, borderRadius: 12, alignItems: "center", justifyContent: "center", backgroundColor: colors.primaryLight },
  rowText: { flex: 1, gap: 3 },
  rowTitle: { fontSize: 16, fontWeight: "700", color: colors.textPrimary },
  description: { fontSize: 13, color: colors.textSecondary },
  empty: { paddingVertical: 28, textAlign: "center", color: colors.textSecondary, fontSize: 16 },
});
