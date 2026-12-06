using System.Net;
using System.Net.Http.Json;
using HRM.Next.Application.Authorization;
using HRM.Next.Application.Common;
using HRM.Next.Application.Personnel;
using HRM.Next.Domain.Personnel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace HRM.Next.Tests.Integration;

public sealed partial class FoundationSqlTests
{
    [Fact]
    public async Task CandidateConversion_ConcurrentRequestsCreateOneEmployeeAndKeepTheCandidateLinked()
    {
        await using var harness = new AuthHarness(sql.ConnectionString);
        var recruiter = await CreateUserWithRolesAsync(harness, "hire-recruiter", HrmRoles.Hr, HrmRoles.SystemAdmin);
        var hr = await CreateUserWithRolesAsync(harness, "hire-hr", HrmRoles.Hr);
        await using var db = sql.CreateContext();
        var job = new JobPosting { Id = Guid.NewGuid(), Title = "Tin tuyển dụng thử nghiệm", Openings = 1, Status = "open" };
        var candidate = new Candidate { Id = Guid.NewGuid(), JobPostingId = job.Id, FullName = "Ứng viên thử nghiệm",
            Status = "hired", AppliedOn = new DateOnly(2026, 11, 30) };
        db.JobPostings.Add(job);
        db.Candidates.Add(candidate);
        await db.SaveChangesAsync();

        var input = new CreateEmployeeRequest("Ứng viên thử nghiệm", "001200000521", "converted@example.invalid",
            "0900000521", "Địa chỉ thử nghiệm", new DateOnly(1999, 5, 12), "Nam", new DateOnly(2026, 11, 30),
            null, null, null, "Chuyển ứng viên trúng tuyển thành nhân viên", CandidateId: candidate.Id,
            CandidateRowVersion: candidate.RowVersion);
        using var recruiterClient = await BearerClientAsync(harness, recruiter);
        using var hrClient = await BearerClientAsync(harness, hr);
        using (var denied = await hrClient.PostAsJsonAsync("/api/v1/employees", input))
            await ProblemAsync(denied, HttpStatusCode.Forbidden);
        using (var stale = await recruiterClient.PostAsJsonAsync("/api/v1/employees", input with { CandidateRowVersion = new byte[8] }))
            await ProblemAsync(stale, HttpStatusCode.Conflict);
        Assert.False(await db.EmployeeProfiles.AnyAsync(row => row.CitizenId == input.CitizenId));

        var responses = await Task.WhenAll(recruiterClient.PostAsJsonAsync("/api/v1/employees", input),
            recruiterClient.PostAsJsonAsync("/api/v1/employees", input));
        using var first = responses[0];
        using var second = responses[1];
        Assert.Equal(new[] { 201, 409 }, responses.Select(response => (int)response.StatusCode).Order().ToArray());
        var saved = await db.Candidates.AsNoTracking().SingleAsync(row => row.Id == candidate.Id);
        var employee = await db.EmployeeProfiles.AsNoTracking().SingleAsync(row => row.CitizenId == input.CitizenId);
        Assert.Equal("employed", saved.Status);
        Assert.Equal(employee.Id, saved.EmployeeProfileId);
        Assert.Equal(1, await db.Users.CountAsync(user => user.Email == input.Email));
        using var delete = await recruiterClient.DeleteAsync($"/api/v1/recruitment/candidates/{candidate.Id}?rowVersion=" +
            Uri.EscapeDataString(Convert.ToBase64String(saved.RowVersion)));
        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
    }

    [Fact]
    public async Task SharedRecruitmentImport_PreservesWindowsRecordsAndRelationships()
    {
        await using var migrationDatabase = new SqlDatabaseFixture();
        await migrationDatabase.InitializeAsync();
        await using var harness = new AuthHarness(migrationDatabase.ConnectionString);
        var authorAccount = await CreateUserWithRolesAsync(harness, "recruitment-author", HrmRoles.Employee);
        var author = await CreateEmployeeProfileAsync(harness, authorAccount, "Người phỏng vấn thử nghiệm", "001200000441");
        await using var db = migrationDatabase.CreateContext();
        var webPosting = new JobPosting { Id = Guid.NewGuid(), Title = "Tin đã có trên web", Openings = 1, Status = "open" };
        db.JobPostings.Add(webPosting);
        await db.SaveChangesAsync();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261130164737_AdministrativeAccountLock");
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE dbo.NhanVien (MaNhanVien int NOT NULL PRIMARY KEY, MaNV nvarchar(50) NOT NULL);
            CREATE TABLE dbo.TinTuyenDung (
                MaTinTuyenDung int NOT NULL PRIMARY KEY, ViTriTuyenDung nvarchar(200), MaPhongBan int NULL,
                MoTaCongViec nvarchar(max) NULL, YeuCauUngVien nvarchar(max) NULL, SoLuongCanTuyen int,
                MucLuongMin decimal(18,2) NULL, MucLuongMax decimal(18,2) NULL, ThoiHanNhanHoSo date NULL,
                DiadiemLamViec nvarchar(200) NULL, TrangThai nvarchar(30) NULL, NguoiTao int NULL, NgayDang datetime NULL);
            CREATE TABLE dbo.UngVien (
                MaUngVien int NOT NULL PRIMARY KEY, MaTinTuyenDung int NOT NULL, HoTen nvarchar(100),
                Email varchar(100) NULL, SoDienThoai varchar(15) NULL, DuongDanCV nvarchar(500) NULL,
                DuongDanThuXinViec nvarchar(500) NULL, KinhNghiem nvarchar(500) NULL, BangCap nvarchar(200) NULL,
                KyNang nvarchar(500) NULL, PhanLoai nvarchar(30) NULL, TrangThai nvarchar(30) NULL,
                GhiChu nvarchar(500) NULL, NgayNop datetime);
            CREATE TABLE dbo.PhongVan (
                MaPhongVan int NOT NULL PRIMARY KEY, MaUngVien int NOT NULL, VongPhongVan int NULL,
                NgayPhongVan datetime, DiaDiem nvarchar(200) NULL, NguoiPhongVan int NULL,
                CauHoiPhongVan nvarchar(max) NULL, KetQua nvarchar(20) NULL, DiemDanhGia decimal(5,2) NULL,
                NhanXet nvarchar(1000) NULL, TrangThai nvarchar(20) NULL);
            """);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT dbo.NhanVien VALUES (10, {author.EmployeeCode});
            INSERT dbo.TinTuyenDung VALUES (12, N'Tin thử nghiệm Windows', NULL, N'Mô tả', N'Yêu cầu', 2, 0, 9300000,
                '20261230', N'Văn phòng', N'Tạm dừng', 10, '2026-11-25T08:00:00');
            INSERT dbo.UngVien VALUES (23, 12, N'Ứng viên thử nghiệm', 'fixture@example.invalid', NULL,
                N'cv.pdf', N'thu.pdf', N'Kinh nghiệm', N'Bằng cấp', N'Kỹ năng', N'Phù hợp', N'Đã phỏng vấn',
                N'Ghi chú', '2026-11-27T08:30:00');
            INSERT dbo.PhongVan VALUES (34, 23, 2, '2026-11-29T09:15:00', N'Phòng họp', 10, N'Câu hỏi',
                N'Đạt', 91.25, N'Nhận xét', N'Đã phỏng vấn');
            """);

        await migrator.MigrateAsync();
        var job = await db.JobPostings.AsNoTracking().SingleAsync(row => row.LegacyId == 12);
        var candidate = await db.Candidates.AsNoTracking().SingleAsync(row => row.LegacyId == 23);
        var interview = await db.CandidateInterviews.AsNoTracking().SingleAsync(row => row.LegacyId == 34);
        Assert.Equal("paused", job.Status);
        Assert.Equal(author.Id, job.PostedByEmployeeId);
        Assert.Equal(0m, job.MinSalary);
        Assert.Equal(new DateTimeOffset(2026, 11, 25, 1, 0, 0, TimeSpan.Zero), job.PostedAt);
        Assert.Equal(job.Id, candidate.JobPostingId);
        Assert.Equal("interviewed", candidate.Status);
        Assert.Equal("Phù hợp", candidate.Classification);
        Assert.Equal("cv.pdf", candidate.ResumeUrl);
        Assert.Equal(new DateOnly(2026, 11, 27), candidate.AppliedOn);
        Assert.Equal(new DateTimeOffset(2026, 11, 27, 1, 30, 0, TimeSpan.Zero), candidate.AppliedAt);
        Assert.Equal(candidate.Id, interview.CandidateId);
        Assert.Equal(author.Id, interview.InterviewerId);
        Assert.Equal("completed", interview.Status);
        Assert.Equal("passed", interview.Result);
        Assert.Equal(91.25m, interview.Score);
        Assert.Equal(new DateTimeOffset(2026, 11, 29, 2, 15, 0, TimeSpan.Zero), interview.ScheduledAt);
        Assert.True(await db.JobPostings.AnyAsync(row => row.Id == webPosting.Id && row.LegacyId == null));
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM dbo.TinTuyenDung").SingleAsync());

        var admin = await CreateUserWithRolesAsync(harness, "recruitment-admin", HrmRoles.SystemAdmin);
        using var client = await BearerClientAsync(harness, admin);
        var listing = await client.GetFromJsonAsync<PagedResult<JobPosting>>("/api/v1/recruitment/jobs", LeaveJsonOptions);
        Assert.Contains(listing!.Items, row => row.Id == job.Id && row.Status == "paused");
        var change = new
        {
            job.Title, job.Openings, Status = "completed", job.Description, job.Requirements,
            MinSalary = "0", MaxSalary = "9300000", job.Deadline, job.Location, job.RowVersion
        };
        using var updated = await client.PutAsJsonAsync($"/api/v1/recruitment/jobs/{job.Id}", change);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var sharedJob = await updated.Content.ReadFromJsonAsync<JobPosting>(LeaveJsonOptions);
        Assert.Equal("completed", sharedJob!.Status);
        Assert.Equal(job.LegacyId, sharedJob.LegacyId);
        Assert.Equal(job.PostedAt, sharedJob.PostedAt);
        using var stale = await client.PutAsJsonAsync($"/api/v1/recruitment/jobs/{job.Id}", change);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
    }
}
