using System.ComponentModel.DataAnnotations;
using HRM.Next.Application.Common;
using HRM.Next.Application.Payroll;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRM.Next.Api.Controllers;

[ApiController, Authorize]
public sealed class DesktopPayrollArchiveController(IDesktopPayrollArchive archive) : ControllerBase
{
    [HttpGet("api/v1/payroll/desktop-archive", Name = "ListDesktopPayrollArchive")]
    [ProducesResponseType<PagedResult<DesktopPayrollRow>>(200)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(403)]
    public Task<PagedResult<DesktopPayrollRow>> List(CancellationToken token,
        [FromQuery, Range(2000, 2100)] int? year = null, [FromQuery, Range(1, 12)] int? month = null,
        [FromQuery, StringLength(150)] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        archive.ListAsync(year, month, search, PageRequest.Create(page, pageSize), token);

    [HttpGet("api/v1/payroll/desktop-archive/export", Name = "ExportDesktopPayrollArchive")]
    [ProducesResponseType(typeof(FileContentResult), 200, "text/csv")]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(403)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Export(CancellationToken token,
        [FromQuery, Range(2000, 2100)] int? year = null, [FromQuery, Range(1, 12)] int? month = null,
        [FromQuery, StringLength(150)] string? search = null)
    {
        var file = await archive.ExportAsync(year, month, search, token);
        return File(file.Content, "text/csv; charset=utf-8", file.FileName);
    }
}
