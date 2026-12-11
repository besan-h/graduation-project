using AnnualR.Models;
using AnnualR.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AnnualR.Controllers;

public record AdminEditRequestRowDto(
    int RequestId,
    int PloNumber,
    string PloDescription,
    string RequestedBy,
    string Reason,
    string Status,
    DateTime CreatedAt);

// Status is Approved or Rejected.
public record AdminReviewBody(string Status);

[ApiController]
[Route("api/admin")]
[Authorize(Roles = RoleNames.Admin)]
public class AdminController : ControllerBase
{
    private readonly IPloEditRepository _edits;
    private readonly IUserRepository _users;

    public AdminController(IPloEditRepository edits, IUserRepository users)
    {
        _edits = edits;
        _users = users;
    }

    // Requests from heads of department who want to edit a PLO again.
    // Optional filter, for example ?status=Pending
    [HttpGet("edit-requests")]
    public async Task<ActionResult<List<AdminEditRequestRowDto>>> GetEditRequests([FromQuery] string? status)
    {
        EditRequestStatus? filter = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<EditRequestStatus>(status, true, out var parsed) || !Enum.IsDefined(parsed))
                return BadRequest(new { message = "Unknown status. Use Pending, Approved or Rejected." });
            filter = parsed;
        }

        var requests = await _edits.GetRequestsAsync(filter);

        var rows = new List<AdminEditRequestRowDto>();
        foreach (var request in requests)
        {
            var plo = await _edits.GetPloAsync(request.PloId);
            var user = await _users.GetByIdAsync(request.RequestedByUserId);

            rows.Add(new AdminEditRequestRowDto(
                request.RequestId,
                plo?.PloNumber ?? 0,
                plo?.Description ?? string.Empty,
                user?.Name ?? string.Empty,
                request.Reason,
                request.Status.ToString(),
                request.CreatedAt));
        }

        return Ok(rows);
    }

    // The admin approves or rejects a request.
    [HttpPut("edit-requests/{requestId:int}/review")]
    public async Task<IActionResult> Review(int requestId, AdminReviewBody body)
    {
        if (!Enum.TryParse<EditRequestStatus>(body.Status, true, out var newStatus)
            || !Enum.IsDefined(newStatus)
            || newStatus == EditRequestStatus.Pending)
        {
            return BadRequest(new { message = "Status must be Approved or Rejected." });
        }

        var request = await _edits.GetRequestAsync(requestId);
        if (request == null)
            return NotFound(new { message = "Request not found." });

        if (request.Status != EditRequestStatus.Pending)
            return Conflict(new { message = "This request was already reviewed." });

        await _edits.SetRequestStatusAsync(requestId, newStatus);

        return Ok(new { requestId, status = newStatus.ToString() });
    }
}
