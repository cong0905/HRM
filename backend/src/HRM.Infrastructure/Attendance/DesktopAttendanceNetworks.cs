using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using HRM.Next.Application.Attendance;
using HRM.Next.Application.Audit;
using HRM.Next.Application.Authorization;
using HRM.Next.Application.Common;
using HRM.Next.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace HRM.Next.Infrastructure.Attendance;

public sealed class DesktopAttendanceNetworks(
    HrmDbContext db, ISecurityContext security, IAuditRepository audit, TimeProvider clock,
    IConfiguration configuration) : IAttendanceNetworks
{
    private async Task<bool> IsAvailableAsync(CancellationToken token) =>
        db.Database.IsSqlServer() && await db.Database.SqlQueryRaw<int>("""
            SELECT CASE WHEN OBJECT_ID(N'dbo.ChinhSach', N'U') IS NULL THEN 0 ELSE 1 END AS Value
            """).AnyAsync(value => value == 1, token);

    public async Task<AttendanceNetworksResponse> ListAsync(CancellationToken token)
    {
        if (!await IsAvailableAsync(token)) return new(false, []);

        var rules = await db.Database.SqlQueryRaw<AttendanceNetwork>("""
            SELECT MaChinhSach AS Id, NoiDung AS [Rule], PhamViApDung AS Note, NgayTao AS CreatedAt
            FROM dbo.ChinhSach
            WHERE LoaiChinhSach = N'ChamCongWhitelist' AND TrangThai = N'Hoạt động'
            """).OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id).ToListAsync(token);
        return new(true, rules);
    }

    public async Task EnsureClockAllowedAsync(IPAddress? address, CancellationToken token)
    {
        var status = await GetClockStatusAsync(address, token);
        if (status.BlockReason is string reason)
            throw new AttendanceAccessDeniedException(reason);
    }

    public async Task<AttendanceNetworkStatus> GetClockStatusAsync(IPAddress? address, CancellationToken token)
    {
        if (!configuration.GetValue<bool>("AttendanceNetworks:Enforce")) return new(false, true, null);
        var configured = await ListAsync(token);
        if (!configured.Available || configured.Rules.Count == 0)
            return new(true, false, "attendance.network_not_configured");

        if (address?.IsIPv4MappedToIPv6 == true) address = address.MapToIPv4();
        if (address?.AddressFamily == AddressFamily.InterNetwork)
        {
            foreach (var entry in configured.Rules)
            {
                var rule = ParseRule(entry.Rule);
                if (rule is null) continue;
                if (IPAddress.TryParse(rule, out var ip) && ip.Equals(address)) return new(true, true, null);
                if (IPNetwork.TryParse(rule, out var network) && network.Contains(address)) return new(true, true, null);
            }
        }

        return new(true, false, "attendance.network_not_allowed");
    }

    public async Task<AttendanceNetwork> AddAsync(AddAttendanceNetworkRequest request, CancellationToken token)
    {
        var rule = ParseRule(request.Rule) ??
            throw new RequestValidationException("attendance.invalid_network_rule", "Nhập địa chỉ IPv4 hoặc dải IPv4/CIDR hợp lệ.");
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note?.Length > 250)
            throw new RequestValidationException("attendance.network_note_too_long", "Ghi chú có tối đa 250 ký tự.");
        await RequireAvailableAsync(token);

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var existing = await db.Database.SqlQueryRaw<string>("""
            SELECT NoiDung AS Value FROM dbo.ChinhSach WITH (UPDLOCK, HOLDLOCK)
            WHERE LoaiChinhSach = N'ChamCongWhitelist' AND TrangThai = N'Hoạt động'
            """).ToListAsync(token);
        if (existing.Any(value => ParseRule(value) == rule))
            throw new ResourceConflictException("attendance.network_duplicate", "Mạng này đã có trong danh sách.");

        var name = $"Whitelist mạng chấm công: {rule}";
        var saved = await db.Database.SqlQuery<AttendanceNetwork>($"""
            INSERT dbo.ChinhSach
                (TenChinhSach, LoaiChinhSach, NoiDung, PhamViApDung,
                 NgayHieuLuc, PhienBan, TrangThai, NgayTao, NgayCapNhat)
            OUTPUT inserted.MaChinhSach AS Id, inserted.NoiDung AS [Rule],
                inserted.PhamViApDung AS Note, inserted.NgayTao AS CreatedAt
            VALUES ({name}, N'ChamCongWhitelist', {rule}, {note}, SYSDATETIME(), 1, N'Hoạt động', SYSDATETIME(), SYSDATETIME())
            """).ToListAsync(token);
        var row = saved.Single();
        await RecordAuditAsync("attendance.network_added", row.Id, "Thêm mạng chấm công", token);
        await transaction.CommitAsync(token);
        return row;
    }

    public async Task<bool> RemoveAsync(int id, CancellationToken token)
    {
        await RequireAvailableAsync(token);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var affected = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE dbo.ChinhSach SET TrangThai = N'Ngừng áp dụng', NgayCapNhat = SYSDATETIME()
            WHERE MaChinhSach = {id} AND LoaiChinhSach = N'ChamCongWhitelist' AND TrangThai = N'Hoạt động'
            """, token);
        if (affected == 0) return false;
        await RecordAuditAsync("attendance.network_removed", id, "Ngừng áp dụng mạng chấm công", token);
        await transaction.CommitAsync(token);
        return true;
    }

    private async Task RequireAvailableAsync(CancellationToken token)
    {
        if (!await IsAvailableAsync(token))
            throw new ResourceConflictException("attendance.networks_unavailable", "Cơ sở dữ liệu chưa có danh sách mạng chấm công Windows.");
    }

    private Task RecordAuditAsync(string action, int id, string reason, CancellationToken token) =>
        audit.RecordAsync(new()
        {
            Id = Guid.NewGuid(), OccurredAtUtc = clock.GetUtcNow(), ActorId = security.CurrentUserId,
            ActorUsername = security.CurrentUsername, TraceId = Activity.Current?.Id ?? Guid.NewGuid().ToString(),
            Action = action, EntityName = "AttendanceNetwork", EntityId = id.ToString(CultureInfo.InvariantCulture), Reason = reason
        }, token);

    private static string? ParseRule(string? input)
    {
        if (string.IsNullOrWhiteSpace(input) || input.Length > 64) return null;
        var parts = input.Trim().Split('/');
        if (parts.Length > 2 || !IPAddress.TryParse(parts[0], out var ip) || ip.AddressFamily != AddressFamily.InterNetwork)
            return null;
        if (parts.Length == 1) return ip.ToString();

        if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var prefix) || prefix is < 0 or > 32)
            return null;
        if (prefix == 32) return ip.ToString();
        var bytes = ip.GetAddressBytes();
        var mask = prefix == 0 ? 0u : uint.MaxValue << (32 - prefix);
        BinaryPrimitives.WriteUInt32BigEndian(bytes, BinaryPrimitives.ReadUInt32BigEndian(bytes) & mask);
        return $"{new IPAddress(bytes)}/{prefix}";
    }
}
