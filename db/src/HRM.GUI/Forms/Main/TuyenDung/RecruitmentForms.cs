using HRM.GUI.Integration;

namespace HRM.GUI.Forms.Main.TuyenDung;

internal enum RecruitmentInput { Text, Notes, Integer, Money, Date, Time, Choice }

internal sealed record RecruitmentOption(string? Value, string Label)
{
    public override string ToString() => Label;
}

internal sealed record RecruitmentField(string Key, string Label, RecruitmentInput Input = RecruitmentInput.Text,
    bool Required = false, int MaxLength = 200, int Maximum = 10000, RecruitmentOption[]? Choices = null,
    string? Lookup = null, string? LookupLabel = null);

internal sealed record RecruitmentSection(string Title, string Path, string GridName, string AddLabel,
    RecruitmentField[] Fields, string[] Columns)
{
    internal static readonly RecruitmentSection Jobs = new("Tin tuyển dụng", ApiRecruitment.Jobs, "dgvTinTuyenDungChung", "Thêm tin",
    [
        new("title", "Vị trí tuyển dụng", Required: true),
        new("departmentId", "Phòng ban", RecruitmentInput.Choice, Lookup: ApiRecruitment.Departments, LookupLabel: "name"),
        new("openings", "Số lượng", RecruitmentInput.Integer, Required: true),
        new("status", "Trạng thái", RecruitmentInput.Choice, Required: true, Choices:
        [
            new("open", "Đang tuyển"), new("paused", "Tạm dừng"), new("closed", "Đã đóng"), new("completed", "Hoàn thành")
        ]),
        new("deadline", "Hạn nhận hồ sơ", RecruitmentInput.Date),
        new("location", "Địa điểm làm việc", MaxLength: 250),
        new("minSalary", "Lương tối thiểu (đ)", RecruitmentInput.Money),
        new("maxSalary", "Lương tối đa (đ)", RecruitmentInput.Money),
        new("description", "Mô tả công việc", RecruitmentInput.Notes, MaxLength: 4000),
        new("requirements", "Yêu cầu", RecruitmentInput.Notes, MaxLength: 4000)
    ], ["title", "departmentId", "status", "openings", "deadline"]);

    internal static readonly RecruitmentSection Candidates = new("Ứng viên", ApiRecruitment.Candidates, "dgvUngVienChung", "Thêm ứng viên",
    [
        new("fullName", "Họ và tên", Required: true),
        new("jobPostingId", "Tin tuyển dụng", RecruitmentInput.Choice, Required: true, Lookup: ApiRecruitment.Jobs, LookupLabel: "title"),
        new("email", "Email", MaxLength: 256),
        new("phone", "Số điện thoại", MaxLength: 40),
        new("appliedOn", "Ngày nộp", RecruitmentInput.Date, Required: true),
        new("status", "Trạng thái", RecruitmentInput.Choice, Required: true, Choices:
        [
            new("applied", "Mới nộp"), new("screening", "Đang sàng lọc"), new("interview", "Chờ phỏng vấn"),
            new("interviewed", "Đã phỏng vấn"), new("hired", "Trúng tuyển"), new("rejected", "Không đạt"),
            new("offer_declined", "Từ chối offer")
        ]),
        new("classification", "Phân loại", MaxLength: 100),
        new("resumeUrl", "Đường dẫn CV", MaxLength: 2000),
        new("coverLetterUrl", "Đường dẫn thư xin việc", MaxLength: 2000),
        new("experience", "Kinh nghiệm", RecruitmentInput.Notes, MaxLength: 2000),
        new("education", "Bằng cấp", MaxLength: 1000),
        new("skills", "Kỹ năng", MaxLength: 1000),
        new("notes", "Ghi chú", RecruitmentInput.Notes, MaxLength: 4000)
    ], ["fullName", "jobPostingId", "status", "email", "appliedOn"]);

    internal static readonly RecruitmentSection Interviews = new("Phỏng vấn", ApiRecruitment.Interviews, "dgvPhongVanChung", "Thêm lịch",
    [
        new("candidateId", "Ứng viên", RecruitmentInput.Choice, Required: true, Lookup: ApiRecruitment.Candidates, LookupLabel: "fullName"),
        new("round", "Vòng phỏng vấn", RecruitmentInput.Integer, Required: true, Maximum: 100),
        new("scheduledAt", "Thời gian phỏng vấn", RecruitmentInput.Time, Required: true),
        new("interviewerId", "Người phỏng vấn", RecruitmentInput.Choice, Lookup: ApiRecruitment.Employees, LookupLabel: "label"),
        new("location", "Địa điểm", MaxLength: 250),
        new("status", "Trạng thái", RecruitmentInput.Choice, Required: true, Choices:
        [
            new("scheduled", "Đã lên lịch"), new("completed", "Đã phỏng vấn"), new("cancelled", "Đã hủy")
        ]),
        new("result", "Kết quả", RecruitmentInput.Choice, Choices:
        [
            new("pending", "Chờ kết quả"), new("passed", "Đạt"), new("failed", "Không đạt")
        ]),
        new("score", "Điểm (0–100)", RecruitmentInput.Money, Maximum: 100),
        new("questions", "Câu hỏi", RecruitmentInput.Notes, MaxLength: 4000),
        new("feedback", "Nhận xét", RecruitmentInput.Notes, MaxLength: 4000)
    ], ["candidateId", "round", "scheduledAt", "interviewerId", "status", "result"]);
}
