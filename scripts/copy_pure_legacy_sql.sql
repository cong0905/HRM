-- Invoked by migrate_pure_legacy_sql.py only, after creating a new EF catalog.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_WARNINGS ON;
SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;

DECLARE @source sysname = N'$(LegacyDatabase)';
IF DB_NAME() = @source OR DB_ID(@source) IS NULL
    THROW 51001, 'Expected separate source and destination databases.', 1;
IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NULL
    OR SCHEMA_ID(N'legacy_archive') IS NOT NULL
    OR NOT EXISTS (
        SELECT 1 FROM sys.extended_properties
        WHERE class=0 AND name=N'HRM_PureLegacyImport' AND CONVERT(sysname,value)=@source
    )
    THROW 51002, 'Expected a newly initialized Windows database.', 1;

BEGIN TRANSACTION;

DECLARE @tables table (TableName sysname PRIMARY KEY);
INSERT @tables VALUES
    ('PhongBan'), ('ChucVu'), ('NhanVien'), ('TaiLieuNhanVien'), ('LichSuDieuChuyen'),
    ('ChamCong'), ('DieuChinhChamCong'), ('LoaiPhuCap'), ('PhuCapNhanVien'), ('ThuongPhat'),
    ('BangLuong'), ('LoaiNghiPhep'), ('SoNgayPhep'), ('DonNghiPhep'), ('KyDanhGia'),
    ('HieuSuatNhanVien'), ('ChuongTrinhDaoTao'), ('PhanCongDaoTao'), ('DanhGiaDaoTao'),
    ('ChungChi'), ('TinTuyenDung'), ('UngVien'), ('PhongVan'), ('QuyetDinhTuyenDung'),
    ('ChinhSach'), ('LichSuChinhSach'), ('XacNhanChinhSach'), ('TaiKhoan'), ('ThongBao');

CREATE TABLE #SourceColumns (
    TableName sysname COLLATE DATABASE_DEFAULT,
    ColumnName sysname COLLATE DATABASE_DEFAULT,
    IsComputed bit,
    LastIdentity bigint
);
DECLARE @sql nvarchar(max) = N'
    SELECT t.name, c.name, c.is_computed, NULL
    FROM ' + QUOTENAME(@source) + N'.sys.tables t
    JOIN ' + QUOTENAME(@source) + N'.sys.schemas s ON s.schema_id=t.schema_id
    JOIN ' + QUOTENAME(@source) + N'.sys.columns c ON c.object_id=t.object_id
    WHERE s.name=N''dbo'';';
INSERT #SourceColumns EXEC sys.sp_executesql @sql;

IF EXISTS (SELECT DISTINCT TableName FROM #SourceColumns EXCEPT SELECT TableName FROM @tables)
    OR EXISTS (SELECT TableName FROM @tables EXCEPT SELECT DISTINCT TableName FROM #SourceColumns)
    THROW 51003, 'Source tables differ from HRM_Database.sql. Review the schema before copying.', 1;

DECLARE @mapping table (TableName sysname, TargetColumn sysname, SourceColumn sysname, PRIMARY KEY (TableName, TargetColumn));
INSERT @mapping
SELECT t.name, c.name, s.ColumnName
FROM @tables expected
JOIN sys.tables t ON t.name=expected.TableName AND SCHEMA_NAME(t.schema_id)=N'dbo'
JOIN sys.columns c ON c.object_id=t.object_id
JOIN #SourceColumns s ON s.TableName=t.name AND s.ColumnName=c.name
WHERE c.is_computed=0 AND s.IsComputed=0;

INSERT @mapping VALUES
    ('HieuSuatNhanVien','NhanXetCuaQuanLy','KetQuaCongViec'),
    ('ChinhSach','NguoiPheDuyetNavMaNhanVien','NguoiPheDuyet'),
    ('LichSuChinhSach','ChinhSachMaChinhSach','MaChinhSach'),
    ('LichSuChinhSach','NguoiSuaDoiNavMaNhanVien','NguoiSuaDoi'),
    ('XacNhanChinhSach','ChinhSachMaChinhSach','MaChinhSach'),
    ('XacNhanChinhSach','NhanVienMaNhanVien','MaNhanVien'),
    ('ThongBao','NhanVienMaNhanVien','MaNguoiNhan');

IF EXISTS (
    SELECT 1 FROM #SourceColumns s
    WHERE NOT EXISTS (SELECT 1 FROM @mapping m WHERE m.TableName=s.TableName AND m.SourceColumn=s.ColumnName)
      AND NOT (
          (s.TableName=N'HieuSuatNhanVien' AND s.ColumnName IN (N'XepHang',N'NguoiDanhGia',N'GhiChu'))
          OR (s.IsComputed=1 AND (
              (s.TableName=N'NhanVien' AND s.ColumnName=N'MaNV')
              OR (s.TableName=N'SoNgayPhep' AND s.ColumnName=N'SoNgayConLai')
          ))
      )
)
    THROW 51004, 'The source contains a column without a preservation rule.', 1;

DECLARE @name sysname, @target nvarchar(300), @from nvarchar(450), @constraint sysname, @message nvarchar(2048);
DECLARE table_cursor CURSOR LOCAL FAST_FORWARD FOR SELECT TableName FROM @tables ORDER BY TableName;
OPEN table_cursor;
FETCH NEXT FROM table_cursor INTO @name;
WHILE @@FETCH_STATUS=0
BEGIN
    SET @target=N'dbo.' + QUOTENAME(@name);
    SET @from=QUOTENAME(@source) + N'.' + @target;
    IF OBJECT_ID(@target,N'U') IS NULL
        THROW 51005, 'The destination is missing a required Windows table.', 1;

    -- Establish a consistent snapshot across tables and block competing writers.
    SET @sql=N'DECLARE @locked bigint; SELECT @locked=COUNT_BIG(*) FROM ' + @from + N' WITH (TABLOCK, HOLDLOCK);';
    EXEC sys.sp_executesql @sql;

    IF @name NOT IN (N'ChucVu',N'LoaiNghiPhep',N'LoaiPhuCap',N'PhongBan',N'NhanVien',N'TaiKhoan')
    BEGIN
        SET @sql=N'IF EXISTS (SELECT 1 FROM ' + @target + N' WITH (TABLOCKX, HOLDLOCK)) '
            + N'THROW 51006, ''A destination business table already contains data.'', 1;';
        EXEC sys.sp_executesql @sql;
    END;
    -- Department/employee/account references can form a cycle. All foreign
    -- keys are validated again before committing. Check constraints stay on.
    DECLARE disable_keys CURSOR LOCAL FAST_FORWARD FOR
        SELECT name FROM sys.foreign_keys WHERE parent_object_id=OBJECT_ID(@target);
    OPEN disable_keys;
    FETCH NEXT FROM disable_keys INTO @constraint;
    WHILE @@FETCH_STATUS=0
    BEGIN
        SET @sql=N'ALTER TABLE ' + @target + N' NOCHECK CONSTRAINT ' + QUOTENAME(@constraint);
        EXEC sys.sp_executesql @sql;
        FETCH NEXT FROM disable_keys INTO @constraint;
    END;
    CLOSE disable_keys;
    DEALLOCATE disable_keys;
    FETCH NEXT FROM table_cursor INTO @name;
END;
CLOSE table_cursor;

SET @sql=N'UPDATE sc SET LastIdentity=TRY_CONVERT(bigint,i.last_value)
    FROM #SourceColumns sc
    JOIN ' + QUOTENAME(@source) + N'.sys.tables t ON t.name=sc.TableName
    JOIN ' + QUOTENAME(@source) + N'.sys.schemas s ON s.schema_id=t.schema_id AND s.name=N''dbo''
    JOIN ' + QUOTENAME(@source) + N'.sys.identity_columns i ON i.object_id=t.object_id AND i.name=sc.ColumnName;';
EXEC sys.sp_executesql @sql;

-- Replace only the stock EF sample rows in the newly created database.
DELETE FROM dbo.TaiKhoan;
DELETE FROM dbo.NhanVien;
DELETE FROM dbo.PhongBan;
DELETE FROM dbo.LoaiPhuCap;
DELETE FROM dbo.LoaiNghiPhep;
DELETE FROM dbo.ChucVu;

EXEC(N'CREATE SCHEMA legacy_archive AUTHORIZATION dbo;');
SET @sql=N'SELECT MaHieuSuat, XepHang, NguoiDanhGia, GhiChu INTO legacy_archive.HieuSuatNhanVien FROM '
    + QUOTENAME(@source) + N'.dbo.HieuSuatNhanVien;';
EXEC sys.sp_executesql @sql;
ALTER TABLE legacy_archive.HieuSuatNhanVien ADD PRIMARY KEY (MaHieuSuat);

DECLARE @destColumns nvarchar(max), @sourceColumns nvarchar(max), @withIdentity bit;
DECLARE @count bigint, @copied bigint, @reseed bigint;
DECLARE @result table (TableName sysname, SourceRows bigint, DestinationRows bigint);
OPEN table_cursor;
FETCH NEXT FROM table_cursor INTO @name;
WHILE @@FETCH_STATUS=0
BEGIN
    SET @target=N'dbo.' + QUOTENAME(@name);
    SET @from=QUOTENAME(@source) + N'.' + @target;
    SELECT @destColumns=STRING_AGG(CONVERT(nvarchar(max),QUOTENAME(TargetColumn)),N',') WITHIN GROUP (ORDER BY TargetColumn),
           @sourceColumns=STRING_AGG(CONVERT(nvarchar(max),QUOTENAME(SourceColumn)),N',') WITHIN GROUP (ORDER BY TargetColumn)
    FROM @mapping WHERE TableName=@name;
    SET @withIdentity=CASE WHEN EXISTS (SELECT 1 FROM sys.identity_columns WHERE object_id=OBJECT_ID(@target)) THEN 1 ELSE 0 END;

    BEGIN TRY
        SET @sql=CASE @withIdentity WHEN 1 THEN N'SET IDENTITY_INSERT ' + @target + N' ON; ' ELSE N'' END
            + N'INSERT ' + @target + N' (' + @destColumns + N') SELECT ' + @sourceColumns + N' FROM ' + @from + N'; '
            + CASE @withIdentity WHEN 1 THEN N'SET IDENTITY_INSERT ' + @target + N' OFF; ' ELSE N'' END
            + N'SELECT @count=COUNT_BIG(*) FROM ' + @from + N'; SELECT @copied=COUNT_BIG(*) FROM ' + @target + N'; '
            + N'IF EXISTS (SELECT ' + @sourceColumns + N' FROM ' + @from + N' EXCEPT SELECT ' + @destColumns + N' FROM ' + @target + N') '
            + N'OR EXISTS (SELECT ' + @destColumns + N' FROM ' + @target + N' EXCEPT SELECT ' + @sourceColumns + N' FROM ' + @from + N') '
            + N'THROW 51007, ''Source and destination values differ.'', 1;';
        EXEC sys.sp_executesql @sql,N'@count bigint OUTPUT,@copied bigint OUTPUT',@count OUTPUT,@copied OUTPUT;
        IF @count<>@copied THROW 51008, 'Source and destination counts differ.', 1;

        -- Preserve deleted IDs as well as IDs still present in the table.
        SET @reseed=NULL;
        SELECT @reseed=s.LastIdentity + CASE WHEN i.last_value IS NULL THEN CONVERT(bigint,i.increment_value) ELSE 0 END
        FROM sys.identity_columns i
        JOIN #SourceColumns s ON s.TableName=@name AND s.ColumnName=i.name
        WHERE i.object_id=OBJECT_ID(@target)
          AND s.LastIdentity IS NOT NULL
          AND (i.last_value IS NULL OR s.LastIdentity>CONVERT(bigint,i.last_value));
        IF @reseed IS NOT NULL
        BEGIN
            SET @sql=N'DBCC CHECKIDENT (''' + @target + N''', RESEED, '
                + CONVERT(nvarchar(25),@reseed) + N') WITH NO_INFOMSGS;';
            EXEC sys.sp_executesql @sql;
        END;
    END TRY
    BEGIN CATCH
        SET @message=LEFT(CONCAT(@name,N': ',ERROR_MESSAGE()),2048);
        THROW 51009, @message, 1;
    END CATCH;
    INSERT @result VALUES (@name,@count,@copied);
    FETCH NEXT FROM table_cursor INTO @name;
END;
CLOSE table_cursor;
DEALLOCATE table_cursor;

DECLARE enable_keys CURSOR LOCAL FAST_FORWARD FOR
    SELECT t.name, f.name
    FROM sys.foreign_keys f JOIN sys.tables t ON t.object_id=f.parent_object_id
    JOIN @tables expected ON expected.TableName=t.name
    WHERE SCHEMA_NAME(t.schema_id)=N'dbo';
OPEN enable_keys;
FETCH NEXT FROM enable_keys INTO @name,@constraint;
WHILE @@FETCH_STATUS=0
BEGIN
    SET @sql=N'ALTER TABLE dbo.' + QUOTENAME(@name) + N' WITH CHECK CHECK CONSTRAINT ' + QUOTENAME(@constraint);
    EXEC sys.sp_executesql @sql;
    FETCH NEXT FROM enable_keys INTO @name,@constraint;
END;
CLOSE enable_keys;
DEALLOCATE enable_keys;
EXEC sys.sp_dropextendedproperty @name=N'HRM_PureLegacyImport';
COMMIT;

SELECT TableName,SourceRows,DestinationRows FROM @result ORDER BY TableName;
