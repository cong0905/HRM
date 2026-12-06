using System.Net;

namespace HRM.Next.Application.Attendance;

public sealed record AttendanceNetwork(int Id, string Rule, string? Note, DateTime CreatedAt);
public sealed record AttendanceNetworksResponse(bool Available, IReadOnlyList<AttendanceNetwork> Rules);
public sealed record AttendanceNetworkStatus(bool EnforcementEnabled, bool CanClock, string? BlockReason);
public sealed record AddAttendanceNetworkRequest(string Rule, string? Note = null);

public interface IAttendanceNetworks
{
    Task<AttendanceNetworksResponse> ListAsync(CancellationToken token);
    Task<AttendanceNetwork> AddAsync(AddAttendanceNetworkRequest request, CancellationToken token);
    Task<bool> RemoveAsync(int id, CancellationToken token);
    Task EnsureClockAllowedAsync(IPAddress? address, CancellationToken token);
    Task<AttendanceNetworkStatus> GetClockStatusAsync(IPAddress? address, CancellationToken token);
}
