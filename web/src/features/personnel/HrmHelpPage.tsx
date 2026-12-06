import { secureFetch } from "../../api/client";
import { Alert, Button, Card, Collapse, Empty, Input, Space, Typography } from "antd";
import { useState } from "react";
import { Link } from "react-router-dom";
import { useAuth } from "../../context/AuthContext";

const topics = [
  { title: "Tôi xem và cập nhật hồ sơ của mình ở đâu?", keywords: "nhân viên thông tin cá nhân", answer: "Mở Hồ sơ của tôi để xem thông tin. Nếu thông tin cần sửa, hãy liên hệ nhân sự phụ trách.", path: "/my-profile", label: "Hồ sơ của tôi", permissions: [] },
  { title: "Tôi chấm công vào và ra thế nào?", keywords: "giờ vào ra đi làm", answer: "Mở Chấm công và chọn thao tác vào hoặc ra. Xem lại lịch sử để kiểm tra thời gian đã ghi nhận.", path: "/attendance", label: "Chấm công", permissions: ["attendance.read_own", "attendance.read_all"] },
  { title: "Tôi theo dõi đơn nghỉ phép thế nào?", keywords: "ngày phép số dư gửi đơn hủy đơn", answer: "Mở Nghỉ phép để xem đơn và trạng thái xét duyệt. Các thao tác gửi hoặc duyệt đơn sẽ hiện theo quyền tài khoản.", path: "/leave", label: "Nghỉ phép", permissions: ["leaves.read_own", "leaves.read_all", "leaves.approve"] },
  { title: "Tôi tìm phiếu lương và các khoản thưởng, phạt ở đâu?", keywords: "tiền lương phụ cấp khấu trừ thưởng phạt", answer: "Mở Bảng lương để xem phiếu đã công bố. Người có quyền quản lý kỳ lương có thể xem và nhập các khoản phụ cấp, điều chỉnh hoặc khấu trừ.", path: "/payroll", label: "Bảng lương", permissions: ["payroll.read_own", "payroll.read_all"] },
  { title: "Tôi theo dõi một ứng viên thế nào?", keywords: "tuyển dụng ứng viên phỏng vấn tin CV", answer: "Tạo tin tuyển dụng, thêm ứng viên vào tin rồi lập lịch và ghi lại kết quả phỏng vấn.", path: "/recruitment", label: "Tuyển dụng", permissions: ["recruitment.manage"] },
  { title: "Điểm hiệu suất được tính ra sao?", keywords: "KPI đánh giá chuyên cần deadline", answer: "Điểm tổng gồm 40% KPI, 30% hoàn thành đúng hạn và 30% chuyên cần. Điểm hiệu suất không tự động điều chỉnh bảng lương.", path: "/performance", label: "Hiệu suất", permissions: ["performance.manage"] },
  { title: "Tôi đổi mật khẩu thế nào?", keywords: "tài khoản bảo mật", answer: "Mở Đổi mật khẩu, nhập mật khẩu hiện tại và mật khẩu mới. Nếu quên mật khẩu, dùng chức năng Quên mật khẩu ở màn đăng nhập.", path: "/change-password", label: "Đổi mật khẩu", permissions: [] },
];

const normalize = (value: string) => value.toLocaleLowerCase("vi").normalize("NFD").replace(/\p{M}/gu, "").replace(/đ/g, "d");

export function HrmHelpPage() {
  const { hasPermission } = useAuth();
  const [search, setSearch] = useState("");
  const [question, setQuestion] = useState("");
  const [messages, setMessages] = useState<{question: string; answer: string}[]>([]);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState("");
  async function ask() {
    const text = question.trim();
    if (!text || pending) return;
    setPending(true);
    setError("");
    try {
      const response = await secureFetch("/api/v1/assistant", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ question: text }) });
      const result = await response.json();
      if (!response.ok || !result.answer) throw new Error(result.detail || "Không thể nhận câu trả lời.");
      setMessages(history => [...history, {question: text, answer: result.answer}]);
      setQuestion("");
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : "Không thể kết nối.");
    } finally {
      setPending(false);
    }
  }
  const words = normalize(search).trim().split(/\s+/).filter(Boolean);
  const visible = topics.filter(topic => {
    if (topic.permissions.length && !topic.permissions.some(hasPermission)) return false;
    const content = normalize(`${topic.title} ${topic.keywords} ${topic.answer}`);
    return words.every(word => content.includes(word));
  });
  return (
    <Space direction="vertical" size="middle" style={{ width: "100%", maxWidth: 900 }}>
      <Typography.Title level={2} style={{ margin: 0 }}>Trợ lý HRM</Typography.Title>
      <Card title="Trợ lý AI">
        <div aria-live="polite">{messages.map((item, index) => <div key={index}><strong>{item.question}</strong><p style={{whiteSpace: "pre-wrap"}}>{item.answer}</p></div>)}</div>
        {error && <Alert type="error" message={error} />}
        <form onSubmit={event => { event.preventDefault(); void ask(); }}>
          <Input aria-label="Câu hỏi cho trợ lý" placeholder="Tôi còn bao nhiêu ngày phép?" maxLength={2000} disabled={pending} value={question} onChange={event => setQuestion(event.target.value)} />
          <Button htmlType="submit" type="primary" loading={pending} disabled={!question.trim()}>Gửi câu hỏi</Button>
        </form>
      </Card>
      <Card>
        <Input allowClear aria-label="Tìm hướng dẫn HRM" placeholder="Tìm theo tên nghiệp vụ, ví dụ nghỉ phép" value={search} onChange={event => setSearch(event.target.value)} />
      </Card>
      {visible.length ? <Collapse items={visible.map(topic => ({ key: topic.path, label: topic.title, children: <><p>{topic.answer}</p><Link to={topic.path}>{topic.label}</Link></> }))} />
        : <Empty description="Không tìm thấy hướng dẫn phù hợp" />}
    </Space>
  );
}
