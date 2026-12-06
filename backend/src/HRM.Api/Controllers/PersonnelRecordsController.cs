using System.Data;
using System.Diagnostics;
using HRM.Next.Application.Authorization;
using HRM.Next.Application.Common;
using HRM.Next.Domain.Audit;
using HRM.Next.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HRM.Next.Api.Controllers;

public abstract class PersonnelRecordsController(HrmDbContext db, ISecurityContext security, TimeProvider clock) : ControllerBase
{
    protected HrmDbContext Db { get; } = db;
    protected ISecurityContext Security { get; } = security;
    protected DateTimeOffset UtcNow => clock.GetUtcNow();

    protected static async Task<PagedResult<T>> Page<T>(IQueryable<T> query, int page, int pageSize, CancellationToken token)
    {
        var request = PageRequest.Create(page, pageSize, "name");
        return new(await query.Skip(request.Offset).Take(request.PageSize).ToListAsync(token), page, pageSize,
            await query.LongCountAsync(token));
    }

    protected async Task<ActionResult<T>> Save<T>(DbSet<T> records, Guid? id, byte[]? rowVersion,
        Func<Guid, T> create, Action<T> apply, CancellationToken token, Func<T, Task<bool>>? allowed = null)
        where T : class
    {
        if (id.HasValue && rowVersion is not { Length: 8 })
            return Problem(detail: "Cần tải lại bản ghi để lấy phiên bản hiện tại.", statusCode: 400);
        await using var transaction = allowed is null ? null : await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var record = id.HasValue ? await FindForWrite(records, id.Value, token) : create(Guid.NewGuid());
        if (record is null) return NotFound();
        var entry = Db.Entry(record);
        if (id.HasValue)
        {
            var version = entry.Property<byte[]>("RowVersion");
            if (!version.CurrentValue.AsSpan().SequenceEqual(rowVersion)) return VersionConflict();
            version.OriginalValue = rowVersion!;
        }

        apply(record);
        if (allowed is not null && !await allowed(record)) return Problem(detail: "Kỳ đánh giá đã đóng hoặc không tồn tại.", statusCode: 409);
        if (!id.HasValue) records.Add(record);
        Db.ChangeTracker.DetectChanges();
        if (id.HasValue && !entry.Properties.Any(property => property.IsModified)) return Ok(record);
        Audit<T>(id.HasValue ? "update" : "create", entry.Property<Guid>("Id").CurrentValue);
        var error = await Commit(token);
        if (error is not null) return error;
        if (transaction is not null) await transaction.CommitAsync(token);
        return id.HasValue ? Ok(record) : StatusCode(201, record);
    }

    protected async Task<IActionResult> Remove<T>(DbSet<T> records, Guid id, string rowVersion,
        CancellationToken token, Func<T, Task<bool>>? allowed = null) where T : class
    {
        byte[] version;
        try { version = Convert.FromBase64String(rowVersion); }
        catch (FormatException) { return Problem(detail: "Phiên bản bản ghi không hợp lệ.", statusCode: 400); }
        if (version.Length != 8) return Problem(detail: "Phiên bản bản ghi không hợp lệ.", statusCode: 400);
        await using var transaction = allowed is null ? null : await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var record = await FindForWrite(records, id, token);
        if (record is null) return NotFound();
        if (allowed is not null && !await allowed(record)) return Problem(detail: "Kỳ đánh giá đã đóng.", statusCode: 409);
        Db.Entry(record).Property<byte[]>("RowVersion").OriginalValue = version;
        records.Remove(record);
        Audit<T>("delete", id);
        var error = await Commit(token);
        if (error is not null) return error;
        if (transaction is not null) await transaction.CommitAsync(token);
        return NoContent();
    }

    protected static string? Optional(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static Task<T?> FindForWrite<T>(DbSet<T> records, Guid id, CancellationToken token) where T : class =>
        records.AsTracking().SingleOrDefaultAsync(record => EF.Property<Guid>(record, "Id") == id, token);

    private void Audit<T>(string action, Guid id) => Db.AuditEvents.Add(new AuditEvent
    {
        Id = Guid.NewGuid(), OccurredAtUtc = clock.GetUtcNow(), ActorId = Security.CurrentUserId,
        ActorUsername = Security.CurrentUsername, TraceId = Activity.Current?.Id ?? HttpContext.TraceIdentifier,
        Action = $"personnel.{typeof(T).Name.ToLowerInvariant()}.{action}", EntityName = typeof(T).Name,
        EntityId = id.ToString(), Reason = "Cập nhật hồ sơ nghiệp vụ"
    });

    private async Task<ActionResult?> Commit(CancellationToken token)
    {
        try { await Db.SaveChangesAsync(token); return null; }
        catch (DbUpdateConcurrencyException) { return VersionConflict(); }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 547 or 2601 or 2627 })
        {
            return Problem(detail: "Bản ghi bị trùng hoặc đang được tham chiếu bởi dữ liệu khác.", statusCode: 409);
        }
    }

    private ObjectResult VersionConflict() => Problem(detail: "Bản ghi đã thay đổi. Hãy tải lại.", statusCode: 409);
}
