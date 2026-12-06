CREATE OR ALTER TRIGGER dbo.SyncEmployeeProfileToApi
ON dbo.NhanVien
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF TRIGGER_NESTLEVEL(OBJECT_ID(N'personnel.SyncEmployeeProfileToWindows'), 'AFTER', 'DML') > 0
        RETURN;

    UPDATE profile
    SET FullName = CASE WHEN EXISTS (SELECT currentRow.HoTen EXCEPT SELECT previous.HoTen) THEN currentRow.HoTen ELSE profile.FullName END,
        DateOfBirth = CASE WHEN EXISTS (SELECT currentRow.NgaySinh EXCEPT SELECT previous.NgaySinh) THEN CONVERT(date, currentRow.NgaySinh) ELSE profile.DateOfBirth END,
        Address = CASE WHEN EXISTS (SELECT currentRow.DiaChi EXCEPT SELECT previous.DiaChi) THEN COALESCE(currentRow.DiaChi, N'') ELSE profile.Address END,
        Phone = CASE WHEN EXISTS (SELECT currentRow.SoDienThoai EXCEPT SELECT previous.SoDienThoai) THEN COALESCE(currentRow.SoDienThoai, N'') ELSE profile.Phone END,
        UpdatedAtUtc = SYSUTCDATETIME()
    FROM personnel.EmployeeProfiles profile
    JOIN inserted currentRow ON currentRow.MaNV = profile.EmployeeCode
    JOIN deleted previous ON previous.MaNhanVien = currentRow.MaNhanVien
    WHERE EXISTS (
        SELECT currentRow.HoTen, currentRow.NgaySinh, currentRow.DiaChi, currentRow.SoDienThoai
        EXCEPT
        SELECT previous.HoTen, previous.NgaySinh, previous.DiaChi, previous.SoDienThoai
    );
END;
GO

CREATE OR ALTER TRIGGER personnel.SyncEmployeeProfileToWindows
ON personnel.EmployeeProfiles
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF TRIGGER_NESTLEVEL(OBJECT_ID(N'dbo.SyncEmployeeProfileToApi'), 'AFTER', 'DML') > 0
        RETURN;

    IF EXISTS (
        SELECT 1
        FROM inserted currentRow
        JOIN deleted previous ON previous.Id = currentRow.Id
        JOIN dbo.NhanVien employee ON employee.MaNV = currentRow.EmployeeCode
        WHERE (DATALENGTH(currentRow.FullName) > 200 AND EXISTS (SELECT currentRow.FullName EXCEPT SELECT previous.FullName))
           OR (DATALENGTH(currentRow.Phone) > 30 AND EXISTS (SELECT currentRow.Phone EXCEPT SELECT previous.Phone))
           OR (currentRow.DateOfBirth IS NULL AND previous.DateOfBirth IS NOT NULL)
    )
        THROW 51001, N'Hồ sơ Windows yêu cầu họ tên tối đa 100 ký tự, số điện thoại tối đa 15 ký tự và có ngày sinh.', 1;

    UPDATE employee
    SET HoTen = CASE WHEN EXISTS (SELECT currentRow.FullName EXCEPT SELECT previous.FullName) THEN currentRow.FullName ELSE employee.HoTen END,
        NgaySinh = CASE WHEN EXISTS (SELECT currentRow.DateOfBirth EXCEPT SELECT previous.DateOfBirth) THEN currentRow.DateOfBirth ELSE employee.NgaySinh END,
        DiaChi = CASE WHEN EXISTS (SELECT currentRow.Address EXCEPT SELECT previous.Address) THEN NULLIF(currentRow.Address, N'') ELSE employee.DiaChi END,
        SoDienThoai = CASE WHEN EXISTS (SELECT currentRow.Phone EXCEPT SELECT previous.Phone) THEN NULLIF(currentRow.Phone, N'') ELSE employee.SoDienThoai END,
        NgayCapNhat = SYSDATETIME()
    FROM dbo.NhanVien employee
    JOIN inserted currentRow ON currentRow.EmployeeCode = employee.MaNV
    JOIN deleted previous ON previous.Id = currentRow.Id
    WHERE EXISTS (
        SELECT currentRow.FullName, currentRow.DateOfBirth, currentRow.Address, currentRow.Phone
        EXCEPT
        SELECT previous.FullName, previous.DateOfBirth, previous.Address, previous.Phone
    );
END;
