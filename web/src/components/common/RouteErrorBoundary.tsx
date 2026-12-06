import { Component, type PropsWithChildren } from "react";
import { Alert, Button } from "antd";

export class RouteErrorBoundary extends Component<PropsWithChildren, { failed: boolean }> {
  state = { failed: false };

  static getDerivedStateFromError() {
    return { failed: true };
  }

  render() {
    if (!this.state.failed) return this.props.children;

    return (
      <Alert type="error" showIcon message="Không thể mở trang HRM."
        action={<Button onClick={() => window.location.reload()}>Tải lại trang</Button>} />
    );
  }
}
