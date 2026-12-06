$c = New-Object System.Data.SqlClient.SqlConnection("Server=.;Database=HRM_Desktop_Demo_d13b0520338242278be091f5630fabb8;Integrated Security=True;Encrypt=True;TrustServerCertificate=True")
$c.Open()
$cmd = $c.CreateCommand()
$cmd.CommandText = "IF NOT EXISTS (SELECT 1 FROM ChinhSach WHERE LoaiChinhSach = 'ChamCongWhitelist' AND NoiDung = '127.0.0.1/32') BEGIN INSERT INTO ChinhSach (TenChinhSach, LoaiChinhSach, NoiDung, PhamViApDung, NgayHieuLuc, PhienBan, TrangThai, NgayTao, NgayCapNhat) VALUES (N'Whitelist IP demo nội bộ: 127.0.0.1/32', 'ChamCongWhitelist', '127.0.0.1/32', N'Máy chủ nội bộ loopback', GETDATE(), 1, N'Hoạt động', GETDATE(), GETDATE()) END"
$cmd.ExecuteNonQuery() | Out-Null

$cmd.CommandText = "SELECT MaChinhSach, TenChinhSach, LoaiChinhSach, NoiDung, TrangThai FROM ChinhSach WHERE LoaiChinhSach = 'ChamCongWhitelist'"
$r = $cmd.ExecuteReader()
Write-Output "Updated Whitelist Rules:"
while ($r.Read()) {
    Write-Output "ID: $($r[0]) | Name: $($r[1]) | Rule: $($r[3]) | Status: $($r[4])"
}
$c.Close()
