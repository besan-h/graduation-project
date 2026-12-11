using AnnualR.Models;
using AnnualR.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AnnualR.Controllers;

public record CreatePloRequest(int PloNumber, string Description, List<int> CloIds);
public record ReplacePloClosRequest(List<int> CloIds);
public record EditRequestBody(string Reason);

// The head of department defines the PLOs of the department and changes which CLOs make up a PLO.
// Creating a PLO is free. The first change of its CLOs is free.
// Every later change needs an approved request from the admin.
[ApiController]
[Route("api/hod/plos")]
[Authorize(Roles = RoleNames.HOD)]
public class HodPloEditController : ControllerBase
{
    // A program can have at most this many PLOs.
    private const int MaxPlos = 10;

    private readonly IDepartmentRepository _departments;
    private readonly IPloRepository _plos;
    private readonly ICloRepository _clos;
    private readonly ICourseRepository _courses;
    private readonly IPloEditRepository _edits;

    public HodPloEditController(
        IDepartmentRepository departments,
        IPloRepository plos,
        ICloRepository clos,
        ICourseRepository courses,
        IPloEditRepository edits)
    {
        _departments = departments;
        _plos = plos;
        _clos = clos;
        _courses = courses;
        _edits = edits;
    }

    private int? GetUserId() =>
        int.TryParse(User.FindFirst("sub")?.Value, out var id) ? id : (int?)null;

    private ObjectResult NotHead() =>
        StatusCode(StatusCodes.Status403Forbidden,
            new { message = "You are not the head of any department." });

    // Returns an error message, or null if every CLO belongs to a course of my department.
    private async Task<string?> CheckCloIdsAsync(Department department, List<int> cloIds)
    {
        var courses = await _courses.GetByDepartmentAsync(department.DepartmentId);
        var courseIds = courses.Select(c => c.CourseId).ToHashSet();
        var clos = await _clos.GetAllAsync();
        var validCloIds = clos
            .Where(c => courseIds.Contains(c.CourseId))
            .Select(c => c.CloId)
            .ToHashSet();

        var unknown = cloIds.Where(id => !validCloIds.Contains(id)).ToList();
        if (unknown.Count > 0)
            return "These CLO ids are not in your department: " + string.Join(", ", unknown);

        return null;
    }

    // Create a new PLO, for example PLO6 = CLO3 + CLO7.
    [HttpPost]
    public async Task<IActionResult> CreatePlo(CreatePloRequest request)
    {
        var userId = GetUserId();
        if (userId == null)
            return Unauthorized();

        var department = await _departments.GetByHeadUserIdAsync(userId.Value);
        if (department == null)
            return NotHead();

        if (request.PloNumber < 1)
            return BadRequest(new { message = "The PLO number must be 1 or more." });

        if (string.IsNullOrWhiteSpace(request.Description))
            return BadRequest(new { message = "Please write a description for the PLO." });

        var cloIds = (request.CloIds ?? new List<int>()).Distinct().ToList();
        if (cloIds.Count == 0)
            return BadRequest(new { message = "A PLO needs at least one CLO." });

        var plos = await _plos.GetByDepartmentAsync(department.DepartmentId);
        if (plos.Count >= MaxPlos)
            return BadRequest(new { message = "A program can have at most " + MaxPlos + " PLOs." });

        if (plos.Any(p => p.PloNumber == request.PloNumber))
            return Conflict(new { message = "A PLO with this number already exists." });

        var cloError = await CheckCloIdsAsync(department, cloIds);
        if (cloError != null)
            return BadRequest(new { message = cloError });

        var programId = await _edits.GetProgramIdAsync(department.DepartmentId);
        if (programId == null)
            return NotFound(new { message = "Your department has no academic program." });

        var created = await _edits.CreatePloAsync(
            programId.Value, request.PloNumber, request.Description.Trim(), cloIds);

        return Ok(new
        {
            ploId = created.PloId,
            ploNumber = created.PloNumber,
            description = created.Description,
            cloIds
        });
    }

    // Change the CLOs of one PLO, for example PLO1 = CLO2 + CLO6.
    [HttpPut("{ploId:int}/clos")]
    public async Task<IActionResult> ReplaceClos(int ploId, ReplacePloClosRequest request)
    {
        var userId = GetUserId();
        if (userId == null)
            return Unauthorized();

        var department = await _departments.GetByHeadUserIdAsync(userId.Value);
        if (department == null)
            return NotHead();

        // The PLO must belong to my department.
        var plos = await _plos.GetByDepartmentAsync(department.DepartmentId);
        if (!plos.Any(p => p.PloId == ploId))
            return NotFound(new { message = "PLO not found." });

        var cloIds = (request.CloIds ?? new List<int>()).Distinct().ToList();
        if (cloIds.Count == 0)
            return BadRequest(new { message = "A PLO needs at least one CLO." });

        var cloError = await CheckCloIdsAsync(department, cloIds);
        if (cloError != null)
            return BadRequest(new { message = cloError });

        // The first edit is free. Later edits need an approved request.
        int? usedRequestId = null;
        var editCount = await _edits.GetEditCountAsync(ploId);
        if (editCount >= 1)
        {
            var approved = await _edits.GetUnusedApprovedRequestAsync(ploId);
            if (approved == null)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "You already edited this PLO once. Ask the admin for permission first."
                });
            }
            usedRequestId = approved.RequestId;
        }

        await _edits.ApplyEditAsync(ploId, cloIds, usedRequestId);

        return Ok(new { ploId, cloIds, editCount = editCount + 1 });
    }

    // Ask the admin for permission to edit the PLO again.
    [HttpPost("{ploId:int}/edit-requests")]
    public async Task<IActionResult> RequestEdit(int ploId, EditRequestBody body)
    {
        var userId = GetUserId();
        if (userId == null)
            return Unauthorized();

        var department = await _departments.GetByHeadUserIdAsync(userId.Value);
        if (department == null)
            return NotHead();

        var plos = await _plos.GetByDepartmentAsync(department.DepartmentId);
        if (!plos.Any(p => p.PloId == ploId))
            return NotFound(new { message = "PLO not found." });

        if (string.IsNullOrWhiteSpace(body.Reason))
            return BadRequest(new { message = "Please write why you need another edit." });

        if (await _edits.GetEditCountAsync(ploId) < 1)
            return BadRequest(new { message = "You can still edit this PLO without permission." });

        if (await _edits.HasPendingRequestAsync(ploId))
            return Conflict(new { message = "You already have a pending request for this PLO." });

        if (await _edits.GetUnusedApprovedRequestAsync(ploId) != null)
            return Conflict(new { message = "Your request was approved. You can edit the PLO now." });

        var created = await _edits.CreateRequestAsync(ploId, userId.Value, body.Reason.Trim());

        return Ok(new { requestId = created.RequestId, status = created.Status.ToString() });
    }

    // See the requests I made for one PLO and what the admin decided.
    [HttpGet("{ploId:int}/edit-requests")]
    public async Task<IActionResult> GetMyRequests(int ploId)
    {
        var userId = GetUserId();
        if (userId == null)
            return Unauthorized();

        var department = await _departments.GetByHeadUserIdAsync(userId.Value);
        if (department == null)
            return NotHead();

        var plos = await _plos.GetByDepartmentAsync(department.DepartmentId);
        if (!plos.Any(p => p.PloId == ploId))
            return NotFound(new { message = "PLO not found." });

        var requests = await _edits.GetRequestsAsync(null);

        var rows = requests
            .Where(r => r.PloId == ploId)
            .Select(r => new
            {
                requestId = r.RequestId,
                reason = r.Reason,
                status = r.Status.ToString(),
                used = r.Used,
                createdAt = r.CreatedAt
            })
            .ToList();

        return Ok(rows);
    }
}
