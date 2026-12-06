param(
    [Parameter(Mandatory)][string]$Server,
    [string]$Dotnet = 'dotnet',
    [string]$EvidenceDirectory = (Join-Path ([IO.Path]::GetTempPath()) 'hrm-pure-legacy-verification'),
    [switch]$CheckShared
)
$ErrorActionPreference = 'Stop'
$EvidenceDirectory = (New-Item -ItemType Directory -Path $EvidenceDirectory -Force).FullName
Set-Location (Resolve-Path (Join-Path $PSScriptRoot '..'))

$tag = [guid]::NewGuid().ToString('N')
$old = "HRM_PureLegacy_Rehearsal_$tag"
$new = if ($CheckShared) { "HRM_Desktop_Demo_$tag" } else { "HRM_PureLegacy_Upgraded_$tag" }
$rejected = "HRM_PureLegacy_Rejected_$tag"
$ownedSource = $false
$sql = Get-Content 'db/docs/HRM_Database.sql' -Raw -Encoding UTF8
$prologue = [regex]::Match($sql,'(?im)^USE HRM_System;\s*\r?\nGO[ \t]*\r?\n')
if (-not $prologue.Success) { throw 'Unexpected legacy DDL.' }
$body = $sql.Substring($prologue.Index + $prologue.Length)
if ($body -match '(?im)^\s*(USE\b|(?:DROP|CREATE|ALTER)\s+DATABASE\b|[:!])') { throw 'Unexpected legacy DDL command.' }
$file = Join-Path $EvidenceDirectory "pure-legacy-fixture-$tag.sql"
$seed = @'
INSERT dbo.NhanVien (HoTen,NgaySinh,MaPhongBan,MaChucVu,NgayVaoLam,MucLuong,Email,CCCD)
VALUES (N'Người thử nâng cấp','1995-04-01',1,1,'2025-01-01',0,'migration-test@example.invalid','000000000101');
INSERT dbo.NhanVien (HoTen,NgaySinh,NgayVaoLam,MucLuong,CCCD) VALUES (N'Mã đã xóa','1995-01-01','2025-01-01',0,'000000000102');
DELETE FROM dbo.NhanVien WHERE MaNhanVien=2;
INSERT dbo.TaiKhoan (MaNhanVien,TenDangNhap,MatKhauHash,VaiTro) VALUES (1,'migration_check','synthetic-no-password',N'Admin');
UPDATE dbo.PhongBan SET MaTruongPhong=1 WHERE MaPhongBan=1;
INSERT dbo.TaiLieuNhanVien (MaNhanVien,LoaiTaiLieu,TenTaiLieu,DuongDanFile) VALUES (1,N'Khác',N'Tài liệu thử',N'fixture/sample.txt');
INSERT dbo.LichSuDieuChuyen (MaNhanVien,MaPhongBanCu,MaPhongBanMoi,NgayThayDoi) VALUES (1,2,1,'2026-04-01');
INSERT dbo.ChamCong (MaNhanVien,NgayChamCong,GioVao,GioRa,HinhThuc) VALUES (1,'2026-04-02','08:00','17:00',N'Mobile');
INSERT dbo.DieuChinhChamCong (MaChamCong,NguoiDieuChinh,GioVaoMoi,LyDo) VALUES (1,1,'08:00',N'Điều chỉnh thử');
INSERT dbo.PhuCapNhanVien (MaNhanVien,MaPhuCap,NgayApDung) VALUES (1,1,'2026-04-01');
INSERT dbo.ThuongPhat (MaNhanVien,Loai,LyDo,SoTien,NgayApDung) VALUES (1,N'Thưởng',N'Mẫu thử',50000,'2026-04-01');
INSERT dbo.SoNgayPhep (MaNhanVien,Nam,TongSoNgayPhep,SoNgayDaSuDung) VALUES (1,2026,12,2);
INSERT dbo.DonNghiPhep (MaNhanVien,MaLoaiPhep,NgayBatDau,NgayKetThuc,SoNgayNghi,LyDo) VALUES (1,1,'2026-04-10','2026-04-10',1,N'Kiểm tra dấu tiếng Việt');
INSERT dbo.BangLuong (MaNhanVien,Thang,Nam,LuongCoBan,LuongThucNhan,TongThuNhap,TongKhauTru,TrangThai) VALUES (1,4,2026,0,0,0,0,N'Đã chốt');
INSERT dbo.KyDanhGia (TenKyDanhGia,NgayBatDau,NgayKetThuc) VALUES (N'Kỳ thử','2026-01-01','2026-06-30');
INSERT dbo.HieuSuatNhanVien (MaNhanVien,MaKyDanhGia,DiemKPI,KetQuaCongViec,XepHang,NguoiDanhGia,GhiChu)
VALUES (1,1,92.5,N'Kết quả tiếng Việt',N'Tốt',1,N'Ghi chú cần giữ');
INSERT dbo.ChuongTrinhDaoTao (TenKhoaHoc) VALUES (N'Khóa thử');
INSERT dbo.PhanCongDaoTao (MaDaoTao,MaNhanVien) VALUES (1,1);
INSERT dbo.DanhGiaDaoTao (MaDaoTao,MaNhanVien,ChatLuongKhoaHoc) VALUES (1,1,5);
INSERT dbo.ChungChi (MaNhanVien,TenChungChi,NgayCap) VALUES (1,N'Chứng chỉ thử','2026-04-06');
INSERT dbo.ChinhSach (TenChinhSach,NoiDung,NgayHieuLuc,NguoiPheDuyet) VALUES (N'Chính sách thử',N'Dữ liệu thử','2026-01-01',1);
INSERT dbo.LichSuChinhSach (MaChinhSach,LyDoSuaDoi,NguoiSuaDoi) VALUES (1,N'Sửa thử',1);
INSERT dbo.XacNhanChinhSach (MaChinhSach,MaNhanVien,DaDoc) VALUES (1,1,1);
INSERT dbo.ThongBao (MaNguoiNhan,TieuDe,NoiDung) VALUES (1,N'Thông báo thử',N'Nội dung thử');
INSERT dbo.TinTuyenDung (ViTriTuyenDung,MaPhongBan,NguoiTao) VALUES (N'Công việc thử',1,1);
INSERT dbo.UngVien (MaTinTuyenDung,HoTen) VALUES (1,N'Ứng viên thử');
INSERT dbo.PhongVan (MaUngVien,NgayPhongVan,NguoiPhongVan) VALUES (1,'2026-04-03T09:00:00',1);
INSERT dbo.QuyetDinhTuyenDung (MaUngVien,KetQua,NguoiQuyetDinh) VALUES (1,N'Trúng tuyển',1);
'@
[IO.File]::WriteAllText($file,($body + [Environment]::NewLine + $seed),[Text.UTF8Encoding]::new($true))
$results = Join-Path $EvidenceDirectory "pure-legacy-result-$tag.txt"
try {
    & sqlcmd -S $server -d master -E -C -b -Q "CREATE DATABASE [$old];"
    if ($LASTEXITCODE -ne 0) { throw 'Fixture database creation failed.' }
    $ownedSource = $true
    & sqlcmd -S $server -d $old -E -C -I -b -i $file
    if ($LASTEXITCODE -ne 0) { throw 'Loading actual legacy schema and seed failed.' }
    & python -B scripts/migrate_pure_legacy_sql.py --server $server --source $old --target $new --dotnet $Dotnet | Tee-Object -FilePath $results
    if ($LASTEXITCODE -ne 0) { throw 'Migration command failed.' }

    $checks = @'
IF (SELECT COUNT(*) FROM dbo.NhanVien WHERE MaNV='NV00001' AND MucLuong=0)<>1
    THROW 51010, 'Zero salary or employee identifier changed.', 1;
IF IDENT_CURRENT('dbo.NhanVien')<>2
    THROW 51018, 'The last allocated employee ID was lost.', 1;
IF (SELECT COUNT(*) FROM dbo.TaiKhoan WHERE TenDangNhap=N'migration_check')<>1
    OR (SELECT COUNT(*) FROM dbo.TaiKhoan)<>1
    THROW 51011, 'Stock account leaked or legacy identity changed.', 1;
IF (SELECT COUNT(*) FROM dbo.BangLuong WHERE LuongThucNhan=0)<>1
    THROW 51012, 'Zero payroll was lost.', 1;
IF (SELECT COUNT(*) FROM dbo.HieuSuatNhanVien h
    JOIN legacy_archive.HieuSuatNhanVien a ON a.MaHieuSuat=h.MaHieuSuat
    WHERE h.NhanXetCuaQuanLy=N'Kết quả tiếng Việt' AND a.XepHang=N'Tốt' AND a.NguoiDanhGia=1
      AND a.GhiChu=N'Ghi chú cần giữ')<>1
    THROW 51013, 'Performance history was not preserved.', 1;
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE is_disabled=1 OR is_not_trusted=1)
    THROW 51014, 'Unvalidated foreign key after conversion.', 1;
IF COL_LENGTH(N'dbo.ChamCong', N'Hwid') IS NULL OR OBJECT_ID(N'dbo.PasswordResetTokens',N'U') IS NULL
    THROW 51015, 'Required Windows schema is missing.', 1;
IF (SELECT COUNT(*) FROM dbo.__EFMigrationsHistory WHERE MigrationId='20261110141626_FixLegacySchemaAndConstraints')<>1
    THROW 51016, 'Latest Windows migrations were not applied.', 1;
PRINT 'Legacy employee, account, payroll, performance archive and constraints verified.';
'@
    $verify = Join-Path $EvidenceDirectory "pure-legacy-verify-$tag.sql"
    [IO.File]::WriteAllText($verify,$checks,[Text.UTF8Encoding]::new($true))
    & sqlcmd -S $server -d $new -E -C -I -b -i $verify | Tee-Object -FilePath $results -Append
    if ($LASTEXITCODE -ne 0) { throw 'Data preservation assertions failed.' }
    & sqlcmd -S $server -d $old -E -C -I -b -Q "IF OBJECT_ID(N'dbo.__EFMigrationsHistory') IS NOT NULL OR (SELECT COUNT(*) FROM dbo.NhanVien)<>1 THROW 51017,'Source changed.',1;"
    if ($LASTEXITCODE -ne 0) { throw 'Source validation failed.' }

    if ($CheckShared) {
        $sharedConnection = "Server=$Server;Database=$new;Trusted_Connection=True;TrustServerCertificate=True"
        & $Dotnet run --project ops/migration/HrmMigration.csproj -- share-desktop --legacy $sharedConnection --target $sharedConnection | Tee-Object -FilePath $results -Append
        if ($LASTEXITCODE -ne 0) { throw 'Preparing the upgraded catalog for the shared API failed.' }
        $sharedCheck = @'
IF (SELECT COUNT(*) FROM dbo.NhanVien)<>1 OR (SELECT COUNT(*) FROM personnel.EmployeeProfiles WHERE EmployeeCode='NV00001')<>1
    THROW 51021, 'Windows and the API do not expose the same employee.', 1;
IF (SELECT COUNT(*) FROM payroll.Payslips WHERE Amount=0)<>1 OR (SELECT COUNT(*) FROM payroll.PayrollPeriods WHERE Status='Locked')<>1
    THROW 51022, 'The API did not preserve the locked zero-value payslip.', 1;
IF NOT EXISTS (
    SELECT 1 FROM personnel.JobPostings j
    JOIN personnel.Candidates c ON c.JobPostingId=j.Id
    JOIN personnel.CandidateInterviews i ON i.CandidateId=c.Id
    WHERE j.LegacyId=1 AND c.LegacyId=1 AND i.LegacyId=1 AND j.PostedByEmployeeId=i.InterviewerId
)
    THROW 51023, 'The API did not preserve the Windows recruitment links.', 1;
PRINT 'Shared catalog verified for personnel, locked zero payroll and linked recruitment.';
'@
        & sqlcmd -S $server -d $new -E -C -I -b -Q $sharedCheck | Tee-Object -FilePath $results -Append
        if ($LASTEXITCODE -ne 0) { throw 'Verification of the shared Windows/API catalog failed.' }
    }

    # A nullable field in the original schema cannot invent a value for a later required field.
    & sqlcmd -S $server -d $old -E -C -I -b -Q "UPDATE dbo.TaiKhoan SET NgayTao=NULL WHERE MaTaiKhoan=1;"
    if ($LASTEXITCODE -ne 0) { throw 'Could not create incompatible test row.' }
    $rejectOutput = (& python -B scripts/migrate_pure_legacy_sql.py --server $server --source $old --target $rejected --dotnet $Dotnet 2>&1) -join [Environment]::NewLine
    $rejectCode = $LASTEXITCODE
    $rejectOutput | Tee-Object -FilePath $results -Append
    if ($rejectCode -eq 0 -or $rejectOutput -notmatch 'TaiKhoan:.*NgayTao') { throw 'Expected rejection of the source account without a creation date.' }
    $rollbackCheck = @'
IF SCHEMA_ID(N'legacy_archive') IS NOT NULL OR EXISTS(SELECT 1 FROM dbo.TaiKhoan WHERE TenDangNhap=N'migration_check')
    THROW 51019, 'A rejected copy left migrated data in its destination.', 1;
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE is_disabled=1 OR is_not_trusted=1)
    THROW 51020, 'A rejected copy left unvalidated foreign keys.', 1;
PRINT 'Incompatible data was rejected without committing a partial copy.';
'@
    & sqlcmd -S $server -d $rejected -E -C -I -b -Q $rollbackCheck | Tee-Object -FilePath $results -Append
    if ($LASTEXITCODE -ne 0) { throw 'Rollback verification failed.' }
    "Evidence saved to $results"
} finally {
    foreach ($target in $new,$rejected) {
        if ($target -in @("HRM_PureLegacy_Upgraded_$tag","HRM_PureLegacy_Rejected_$tag","HRM_Desktop_Demo_$tag")) {
            & sqlcmd -S $server -d master -E -C -b -Q "DROP DATABASE IF EXISTS [$target];"
            if ($LASTEXITCODE -ne 0) { Write-Error 'Could not clean up the owned target.' }
        }
    }
    if ($ownedSource -and $old -match '^HRM_PureLegacy_Rehearsal_[a-f0-9]{32}$') {
        & sqlcmd -S $server -d master -E -C -b -Q "DROP DATABASE [$old];"
        if ($LASTEXITCODE -ne 0) { Write-Error 'Could not clean up the owned source.' }
    }
}
