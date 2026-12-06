using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HRM.Next.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SharedDesktopRecruitment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LegacyId",
                schema: "personnel",
                table: "JobPostings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PostedAt",
                schema: "personnel",
                table: "JobPostings",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PostedByEmployeeId",
                schema: "personnel",
                table: "JobPostings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AppliedAt",
                schema: "personnel",
                table: "Candidates",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LegacyId",
                schema: "personnel",
                table: "Candidates",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LegacyId",
                schema: "personnel",
                table: "CandidateInterviews",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobPostings_LegacyId",
                schema: "personnel",
                table: "JobPostings",
                column: "LegacyId",
                unique: true,
                filter: "[LegacyId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_JobPostings_PostedByEmployeeId",
                schema: "personnel",
                table: "JobPostings",
                column: "PostedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_Candidates_LegacyId",
                schema: "personnel",
                table: "Candidates",
                column: "LegacyId",
                unique: true,
                filter: "[LegacyId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CandidateInterviews_LegacyId",
                schema: "personnel",
                table: "CandidateInterviews",
                column: "LegacyId",
                unique: true,
                filter: "[LegacyId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_JobPostings_EmployeeProfiles_PostedByEmployeeId",
                schema: "personnel",
                table: "JobPostings",
                column: "PostedByEmployeeId",
                principalSchema: "personnel",
                principalTable: "EmployeeProfiles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                IF OBJECT_ID(N'dbo.TinTuyenDung', N'U') IS NULL
                    AND OBJECT_ID(N'dbo.UngVien', N'U') IS NULL
                    AND OBJECT_ID(N'dbo.PhongVan', N'U') IS NULL
                    RETURN;

                IF OBJECT_ID(N'dbo.TinTuyenDung', N'U') IS NULL
                    OR OBJECT_ID(N'dbo.UngVien', N'U') IS NULL
                    OR OBJECT_ID(N'dbo.PhongVan', N'U') IS NULL
                    OR OBJECT_ID(N'dbo.NhanVien', N'U') IS NULL
                    THROW 51030, 'Incomplete Windows recruitment schema.', 1;

                IF EXISTS (
                    SELECT 1 FROM dbo.TinTuyenDung job
                    LEFT JOIN personnel.Departments department ON department.DesktopId = job.MaPhongBan
                    LEFT JOIN dbo.NhanVien legacyAuthor ON legacyAuthor.MaNhanVien = job.NguoiTao
                    LEFT JOIN personnel.EmployeeProfiles author ON author.EmployeeCode = legacyAuthor.MaNV
                    WHERE (job.MaPhongBan IS NOT NULL AND department.Id IS NULL)
                       OR (job.NguoiTao IS NOT NULL AND author.Id IS NULL)
                       OR job.TrangThai NOT IN (N'Đang tuyển', N'Tạm dừng', N'Đã đóng', N'Hoàn thành')
                ) THROW 51031, 'A Windows posting has an unsupported state or an unlinked author or department.', 1;

                IF EXISTS (
                    SELECT 1 FROM dbo.UngVien candidate
                    LEFT JOIN dbo.TinTuyenDung job ON job.MaTinTuyenDung = candidate.MaTinTuyenDung
                    WHERE job.MaTinTuyenDung IS NULL OR candidate.NgayNop IS NULL
                       OR candidate.TrangThai NOT IN (N'Mới nộp', N'Đang sàng lọc', N'Chờ phỏng vấn',
                            N'Đã phỏng vấn', N'Trúng tuyển', N'Không đạt', N'Từ chối offer')
                ) THROW 51032, 'A Windows applicant has an unsupported state, missing date, or missing posting.', 1;

                IF EXISTS (
                    SELECT 1 FROM dbo.PhongVan interview
                    LEFT JOIN dbo.UngVien candidate ON candidate.MaUngVien = interview.MaUngVien
                    LEFT JOIN dbo.NhanVien legacyInterviewer ON legacyInterviewer.MaNhanVien = interview.NguoiPhongVan
                    LEFT JOIN personnel.EmployeeProfiles interviewer ON interviewer.EmployeeCode = legacyInterviewer.MaNV
                    WHERE candidate.MaUngVien IS NULL OR interview.NgayPhongVan IS NULL
                       OR (interview.NguoiPhongVan IS NOT NULL AND interviewer.Id IS NULL)
                       OR interview.KetQua NOT IN (N'Đạt', N'Không đạt', N'Chờ xem xét')
                       OR interview.TrangThai NOT IN (N'Đã lên lịch', N'Đã phỏng vấn', N'Hủy')
                ) THROW 51033, 'A Windows interview has an unsupported state, missing time, or unlinked participant.', 1;

                INSERT personnel.JobPostings
                    (Id, LegacyId, Title, DepartmentId, Description, Requirements, Openings, MinSalary,
                     MaxSalary, Deadline, Location, Status, PostedAt, PostedByEmployeeId)
                SELECT NEWID(), job.MaTinTuyenDung, job.ViTriTuyenDung, department.Id, job.MoTaCongViec,
                    job.YeuCauUngVien, job.SoLuongCanTuyen, job.MucLuongMin, job.MucLuongMax,
                    job.ThoiHanNhanHoSo, job.DiadiemLamViec,
                    CASE job.TrangThai WHEN N'Tạm dừng' THEN 'paused' WHEN N'Đã đóng' THEN 'closed'
                        WHEN N'Hoàn thành' THEN 'completed' ELSE 'open' END,
                    SWITCHOFFSET(TODATETIMEOFFSET(CONVERT(datetime2, job.NgayDang), '+07:00'), '+00:00'), author.Id
                FROM dbo.TinTuyenDung job
                LEFT JOIN personnel.Departments department ON department.DesktopId = job.MaPhongBan
                LEFT JOIN dbo.NhanVien legacyAuthor ON legacyAuthor.MaNhanVien = job.NguoiTao
                LEFT JOIN personnel.EmployeeProfiles author ON author.EmployeeCode = legacyAuthor.MaNV;

                INSERT personnel.Candidates
                    (Id, LegacyId, JobPostingId, FullName, Email, Phone, ResumeUrl, CoverLetterUrl,
                     Experience, Education, Skills, Classification, Status, Notes, AppliedOn, AppliedAt)
                SELECT NEWID(), candidate.MaUngVien, job.Id, candidate.HoTen, candidate.Email, candidate.SoDienThoai,
                    candidate.DuongDanCV, candidate.DuongDanThuXinViec, candidate.KinhNghiem, candidate.BangCap,
                    candidate.KyNang, candidate.PhanLoai,
                    CASE candidate.TrangThai WHEN N'Đang sàng lọc' THEN 'screening' WHEN N'Chờ phỏng vấn' THEN 'interview'
                        WHEN N'Đã phỏng vấn' THEN 'interviewed' WHEN N'Trúng tuyển' THEN 'hired'
                        WHEN N'Không đạt' THEN 'rejected' WHEN N'Từ chối offer' THEN 'offer_declined' ELSE 'applied' END,
                    candidate.GhiChu, CONVERT(date, candidate.NgayNop),
                    SWITCHOFFSET(TODATETIMEOFFSET(CONVERT(datetime2, candidate.NgayNop), '+07:00'), '+00:00')
                FROM dbo.UngVien candidate
                JOIN personnel.JobPostings job ON job.LegacyId = candidate.MaTinTuyenDung;

                INSERT personnel.CandidateInterviews
                    (Id, LegacyId, CandidateId, InterviewerId, Round, ScheduledAt, Location, Questions, Result, Score, Feedback, Status)
                SELECT NEWID(), interview.MaPhongVan, candidate.Id, interviewer.Id, COALESCE(interview.VongPhongVan, 1),
                    SWITCHOFFSET(TODATETIMEOFFSET(CONVERT(datetime2, interview.NgayPhongVan), '+07:00'), '+00:00'),
                    interview.DiaDiem, interview.CauHoiPhongVan,
                    CASE interview.KetQua WHEN N'Đạt' THEN 'passed' WHEN N'Không đạt' THEN 'failed'
                        WHEN N'Chờ xem xét' THEN 'pending' END,
                    interview.DiemDanhGia, interview.NhanXet,
                    CASE interview.TrangThai WHEN N'Đã phỏng vấn' THEN 'completed' WHEN N'Hủy' THEN 'cancelled' ELSE 'scheduled' END
                FROM dbo.PhongVan interview
                JOIN personnel.Candidates candidate ON candidate.LegacyId = interview.MaUngVien
                LEFT JOIN dbo.NhanVien legacyInterviewer ON legacyInterviewer.MaNhanVien = interview.NguoiPhongVan
                LEFT JOIN personnel.EmployeeProfiles interviewer ON interviewer.EmployeeCode = legacyInterviewer.MaNV;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_JobPostings_EmployeeProfiles_PostedByEmployeeId",
                schema: "personnel",
                table: "JobPostings");

            migrationBuilder.DropIndex(
                name: "IX_JobPostings_LegacyId",
                schema: "personnel",
                table: "JobPostings");

            migrationBuilder.DropIndex(
                name: "IX_JobPostings_PostedByEmployeeId",
                schema: "personnel",
                table: "JobPostings");

            migrationBuilder.DropIndex(
                name: "IX_Candidates_LegacyId",
                schema: "personnel",
                table: "Candidates");

            migrationBuilder.DropIndex(
                name: "IX_CandidateInterviews_LegacyId",
                schema: "personnel",
                table: "CandidateInterviews");

            migrationBuilder.DropColumn(
                name: "LegacyId",
                schema: "personnel",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "PostedAt",
                schema: "personnel",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "PostedByEmployeeId",
                schema: "personnel",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "AppliedAt",
                schema: "personnel",
                table: "Candidates");

            migrationBuilder.DropColumn(
                name: "LegacyId",
                schema: "personnel",
                table: "Candidates");

            migrationBuilder.DropColumn(
                name: "LegacyId",
                schema: "personnel",
                table: "CandidateInterviews");
        }
    }
}
