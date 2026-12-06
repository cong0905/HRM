import { mobileFetch } from "../../api/client";
import React, { useEffect, useRef, useState } from "react";
import { ActivityIndicator, Alert, BackHandler, Linking, NativeModules, Platform, StyleSheet, Text, View } from "react-native";
import { SafeAreaView } from "react-native-safe-area-context";
import { WebView, type WebViewMessageEvent } from "react-native-webview";
import { Button } from "../../components/Button";
import { Header } from "../../components/Header";
import { getAppConfig } from "../../config/env";
import { colors } from "../../theme/colors";
import { spacing } from "../../theme/spacing";
import { typography } from "../../theme/typography";

const archivePath = "/payroll/desktop-archive";
const csvDocument = Platform.OS === "android" ? NativeModules.HrmCsvDocument as
  { save(fileName: string, csv: string): Promise<boolean> } | undefined : undefined;

function getWorkspaceUrl(): URL | null {
  try {
    const url = new URL(process.env.EXPO_PUBLIC_HRM_WEB_URL || getAppConfig().apiOrigin);
    return url.protocol === "https:" && !url.username && !url.password && !url.search && !url.hash ? url : null;
  } catch {
    return null;
  }
}

export function HrmWorkspaceScreen({ onBack, path, returnLabel }: {
  onBack: () => void;
  path: string;
  returnLabel: string;
}) {
  const [url] = useState(getWorkspaceUrl);
  const [code, setCode] = useState<string>();
  const [failed, setFailed] = useState(false);
  const [navigationKey, setNavigationKey] = useState(0);
  const canGoBack = useRef(false);
  const browser = useRef<WebView>(null);
  const archiveRequest = useRef<AbortController | null>(null);

  useEffect(() => () => archiveRequest.current?.abort(), []);

  const handleWorkspaceMessage = async ({ nativeEvent }: WebViewMessageEvent) => {
    if (!url || nativeEvent.data.length > 5000) return;
    let source: URL;
    let data: { type?: unknown; url?: unknown; year?: unknown; month?: unknown; search?: unknown };
    try {
      source = new URL(nativeEvent.url);
      if (source.origin !== url.origin) return;
      data = JSON.parse(nativeEvent.data);
    } catch {
      return;
    }
    if (source.pathname === "/recruitment" && data?.type === "openRecruitmentResume" && typeof data.url === "string") {
      let resume: URL;
      try {
        resume = new URL(data.url);
      } catch {
        return;
      }
      if (!["https:", "http:"].includes(resume.protocol) || resume.username || resume.password) return;
      Alert.alert("Mở CV", `Mở CV từ ${resume.host} trong trình duyệt?`, [
        { text: "Hủy", style: "cancel" },
        { text: "Mở trình duyệt", onPress: () => {
          void Linking.openURL(resume.href).catch(() => Alert.alert("Không thể mở đường dẫn CV."));
        } },
      ]);
      return;
    }
    if (source.pathname !== archivePath || !csvDocument || archiveRequest.current || nativeEvent.data.length > 1000 ||
        data?.type !== "exportDesktopPayroll" ||
        (data.search !== undefined && (typeof data.search !== "string" || data.search.length > 150))) return;
    const { year, month, search } = data;
    if (year !== undefined || month !== undefined) {
      if (typeof year !== "number" || typeof month !== "number" || !Number.isInteger(year) ||
          !Number.isInteger(month) || year < 2000 || year > 2100 || month < 1 || month > 12) return;
    }
    const period = year !== undefined && month !== undefined ? `-${year}-${String(month).padStart(2, "0")}` : "";
    const query = [];
    if (period) query.push(`year=${year}`, `month=${month}`);
    if (typeof search === "string" && search) query.push("search=" + encodeURIComponent(search));
    const request = new AbortController();
    archiveRequest.current = request;
    try {
      const csv = await mobileFetch<string>("/api/v1" + archivePath + "/export?" + query.join("&"), { signal: request.signal });
      if (request.signal.aborted) return;
      if (typeof csv !== "string" || !csv.replace(/^\uFEFF/, "").startsWith("Mã nhân viên,")) {
        throw new Error("Máy chủ chưa trả về tệp CSV hợp lệ.");
      }
      if (await csvDocument.save(`lich-su-luong-windows${period}.csv`, csv)) {
        Alert.alert("Đã lưu tệp CSV");
      }
    } catch (error) {
      if (!request.signal.aborted) Alert.alert("Không thể xuất CSV", error instanceof Error ? error.message : undefined);
    } finally {
      archiveRequest.current = null;
    }
  };

  const goBack = React.useCallback(() => {
    if (canGoBack.current && browser.current) browser.current.goBack();
    else onBack();
  }, [onBack]);

  useEffect(() => {
    const subscription = BackHandler.addEventListener("hardwareBackPress", () => {
      goBack();
      return true;
    });
    return () => subscription.remove();
  }, [goBack]);

  useEffect(() => {
    if (!url) return;
    const controller = new AbortController();
    setCode(undefined);
    setFailed(false);
    canGoBack.current = false;
    mobileFetch<{ code: string }>("/api/v1/auth/workspace/issue", {
      method: "POST", body: JSON.stringify({ path }), signal: controller.signal,
    }).then(result => { if (!controller.signal.aborted) setCode(result.code); })
      .catch(() => { if (!controller.signal.aborted) setFailed(true); });
    return () => controller.abort();
  }, [url, path, navigationKey]);


  return (
    <SafeAreaView style={styles.container}>
      <Header title={returnLabel} onBack={goBack} />
      {!url || failed ? (
        <View accessibilityRole="alert" style={styles.feedback}>
          <Text style={styles.message}>{url ? "Không thể mở nghiệp vụ HRM." : "Địa chỉ nghiệp vụ HRM cần dùng HTTPS."}</Text>
          {url && <Button title="Thử lại" onPress={() => { setFailed(false); setNavigationKey(key => key + 1); }} />}
        </View>
      ) : !code ? (
        <View style={styles.feedback}><ActivityIndicator accessibilityLabel="Đang mở nghiệp vụ HRM" color={colors.primary} /></View>
      ) : (
        <WebView key={navigationKey} ref={browser} source={{ uri: new URL("/api/v1/auth/workspace/exchange", url.origin).href, headers: { "X-Hrm-Workspace-Code": code } }}
          originWhitelist={["*"]} onShouldStartLoadWithRequest={request => {
            try { return new URL(request.url).origin === url.origin; } catch { return false; }
          }}
          applicationNameForUserAgent={path === "/" ? undefined : "HRMNativeWorkspace/1"}
          onMessage={handleWorkspaceMessage}
          incognito allowFileAccess={false} allowFileAccessFromFileURLs={false} allowUniversalAccessFromFileURLs={false}
          mixedContentMode="never" javaScriptCanOpenWindowsAutomatically={false} thirdPartyCookiesEnabled={false}
          setSupportMultipleWindows={false} startInLoadingState
          renderLoading={() => <View style={styles.feedback}><ActivityIndicator accessibilityLabel="Đang tải nghiệp vụ HRM" color={colors.primary} /></View>}
          onError={() => setFailed(true)}
          onHttpError={event => { if (event.nativeEvent.url.includes("/api/v1/auth/workspace/exchange")) setFailed(true); }}
          onNavigationStateChange={event => {
            const exchange = new URL("/api/v1/auth/workspace/exchange", url.origin).href;
            const current = event.url.split("#", 1)[0];
            // At the entry route, Back returns to the app rather than revisiting the one-time exchange.
            canGoBack.current = event.canGoBack && current !== exchange && current !== new URL(path, url.origin).href;
          }}
        />
      )}
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, backgroundColor: colors.background },
  feedback: { flex: 1, justifyContent: "center", padding: spacing.lg, gap: spacing.md },
  message: { ...typography.body, color: colors.textPrimary, textAlign: "center" },
});
