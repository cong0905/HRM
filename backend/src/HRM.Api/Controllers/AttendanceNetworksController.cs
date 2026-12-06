using HRM.Next.Api.Errors;
using HRM.Next.Application.Attendance;
using HRM.Next.Application.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRM.Next.Api.Controllers;

[ApiController]
[Authorize(Policy = HrmPolicies.AttendanceNetworksManage)]
[Route("api/v1/attendance/networks")]
public sealed class AttendanceNetworksController(IAttendanceNetworks networks) : ControllerBase
{
    [HttpGet(Name = "ListAttendanceNetworks")]
    [ProducesResponseType<AttendanceNetworksResponse>(200)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(403)]
    public Task<AttendanceNetworksResponse> List(CancellationToken token) => networks.ListAsync(token);

    [HttpPost(Name = "AddAttendanceNetwork")]
    [ProducesResponseType<AttendanceNetwork>(201)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(403)]
    [ProducesResponseType<ProblemDetails>(409)]
    public async Task<ActionResult<AttendanceNetwork>> Add(AddAttendanceNetworkRequest request, CancellationToken token)
    {
        return StatusCode(201, await networks.AddAsync(request, token));
    }

    [HttpDelete("{id:int}", Name = "RemoveAttendanceNetwork")]
    [ProducesResponseType(204)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(403)]
    [ProducesResponseType<ProblemDetails>(404)]
    [ProducesResponseType<ProblemDetails>(409)]
    public async Task<IActionResult> Remove(int id, CancellationToken token)
    {
        if (await networks.RemoveAsync(id, token)) return NoContent();
        return NotFound(ApiProblems.Create(HttpContext, 404, "attendance.network_not_found"));
    }
}
