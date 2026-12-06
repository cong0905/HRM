import "core-js/actual/structured-clone";
import "core-js/actual/array/at";
import "core-js/actual/array/flat";
import "core-js/actual/array/flat-map";
import "core-js/actual/object/has-own";
import "core-js/actual/object/from-entries";
import "core-js/actual/promise/all-settled";
import "core-js/actual/string/replace-all";
import "core-js/actual/string/match-all";
import React from "react";
import ReactDOM from "react-dom/client";
import { BrowserRouter } from "react-router-dom";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { ConfigProvider } from "antd";
import { legacyLogicalPropertiesTransformer, StyleProvider } from "@ant-design/cssinjs";
import viVN from "antd/locale/vi_VN";
import { AuthProvider } from "./context/AuthContext";
import { App } from "./App";
import "./styles/product.css";

// Configure TanStack Query client for web SPA with cookie session
const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 5 * 60 * 1000,
      gcTime: 10 * 60 * 1000,
      refetchOnWindowFocus: false,
    },
  },
});

const rootElement = document.getElementById("root");
if (!rootElement) {
  throw new Error("Root element not found in DOM");
}

const supportsWhere = CSS.supports("selector(:where(*))");
const supportsLogicalMargins = CSS.supports("margin-inline-start", "1px");

ReactDOM.createRoot(rootElement).render(
  <React.StrictMode>
    <StyleProvider hashPriority={supportsWhere ? "low" : "high"}
      transformers={supportsLogicalMargins ? [] : [legacyLogicalPropertiesTransformer]}>
    <ConfigProvider
      locale={viVN}
      theme={{
        token: {
          colorPrimary: "#3157d5",
          colorText: "#20252b",
          colorTextSecondary: "#626b77",
          colorBorder: "#e3e6eb",
          colorBgLayout: "#edf1f6",
          controlHeight: 38,
          borderRadius: 6,
          fontFamily: "'Segoe UI', system-ui, sans-serif",
        },
      }}
    >
      <QueryClientProvider client={queryClient}>
        <BrowserRouter>
          <AuthProvider>
            <App />
          </AuthProvider>
        </BrowserRouter>
      </QueryClientProvider>
    </ConfigProvider>
    </StyleProvider>
  </React.StrictMode>
);
