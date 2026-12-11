using AnnualR.Models;
using AnnualR.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AnnualR.Controllers;

// One row of the courses table (page 1).
public record CourseRowDto(
    int CourseId,
    string CourseCode,
    string CourseName,
    int SectionCount,
    string CoordinatorName);

// One CLO that feeds a PLO (page 2). AverageScore is null if the CLO has no average yet.
public record PloContributionDto(
    string CourseCode,
    string CourseName,
    int CloNumber,
    string CloDescription,
    double Weight,
    double? AverageScore);

// One PLO with its achievement (page 2). Achievement is null if no CLO has an average yet.
public record PloRowDto(
    int PloId,
    int PloNumber,
    string Description,
    double? Achievement,
    bool? IsAchieved,
    List<PloContributionDto> Contributions);

// One justification and remedial plan to review (page 3).
public record RemedialPlanRowDto(
    int PlanId,
    string CourseCode,
    string CourseName,
    int CloNumber,
    string CloDescription,
    double AverageScore,
    string CoordinatorName,
    string FailureReason,
    string ActionPlan,
    string Status,
    string? HodFeedback);

// Status is one of: Approved, OnHold, Rejected.
public record ReviewRequest(string Status, string? Feedback);

[ApiController]
[Route("api/hod")]
[Authorize(Roles = RoleNames.HOD)]
public class HeadOfDepartmentController : ControllerBase
{
    private readonly IDepartmentRepository _departments;
    private readonly ICourseRepository _courses;
    private readonly ISemesterRepository _semesters;
    private readonly IUserRepository _users;
    private readonly ICloRepository _clos;
    private readonly IPloRepository _plos;
    private readonly IEvaluationRepository _evaluations;
    private readonly IRemedialPlanRepository _remedialPlans;

    public HeadOfDepartmentController(
        IDepartmentRepository departments,
        ICourseRepository courses,
        ISemesterRepository semesters,
        IUserRepository users,
        ICloRepository clos,
        IPloRepository plos,
        IEvaluationRepository evaluations,
        IRemedialPlanRepository remedialPlans)
    {
        _departments = departments;
        _courses = courses;
        _semesters = semesters;
        _users = users;
        _clos = clos;
        _plos = plos;
        _evaluations = evaluations;
        _remedialPlans = remedialPlans;
    }

    // The department of the logged-in head. Null if this person heads no department.
    private async Task<Department?> GetMyDepartmentAsync()
    {
        var idText = User.FindFirst("sub")?.Value;
        if (!int.TryParse(idText, out var userId))
            return null;

        return await _departments.GetByHeadUserIdAsync(userId);
    }

    private ObjectResult NotHead() =>
        StatusCode(StatusCodes.Status403Forbidden,
            new { message = "You are not the head of any department." });

    // Page 1: courses of MY department, with the number of sections this semester.
    [HttpGet("courses")]
    public async Task<ActionResult<List<CourseRowDto>>> GetCourses()
    {
        var department = await GetMyDepartmentAsync();
        if (department == null)
            return NotHead();

        var semester = await _semesters.GetActiveAsync();
        if (semester == null)
            return NotFound(new { message = "There is no active semester." });

        var courses = await _courses.GetByDepartmentAsync(department.DepartmentId);

        var rows = new List<CourseRowDto>();
        foreach (var course in courses)
        {
            var sectionCount = await _courses.GetSectionCountAsync(course.CourseId, semester.SemesterId);
            var coordinator = await _users.GetByIdAsync(course.CoordinatorId);

            rows.Add(new CourseRowDto(
                course.CourseId,
                course.CourseCode,
                course.CourseName,
                sectionCount,
                coordinator?.Name ?? string.Empty));
        }

        return Ok(rows);
    }

    // Page 2: PLOs of my department. Each PLO shows the CLOs that feed it
    // and its achievement = weighted average of those CLOs' course averages.
    [HttpGet("plos")]
    public async Task<ActionResult<List<PloRowDto>>> GetPlos()
    {
        var department = await GetMyDepartmentAsync();
        if (department == null)
            return NotHead();

        var semester = await _semesters.GetActiveAsync();
        if (semester == null)
            return NotFound(new { message = "There is no active semester." });

        var plos = await _plos.GetByDepartmentAsync(department.DepartmentId);
        var mappings = await _plos.GetMappingsAsync();
        var clos = await _clos.GetAllAsync();
        var evaluations = await _evaluations.GetBySemesterAsync(semester.SemesterId);
        var courses = await _courses.GetByDepartmentAsync(department.DepartmentId);

        var rows = new List<PloRowDto>();
        foreach (var plo in plos)
        {
            var contributions = new List<PloContributionDto>();

            foreach (var mapping in mappings.Where(m => m.PloId == plo.PloId))
            {
                var clo = clos.FirstOrDefault(c => c.CloId == mapping.CloId);
                if (clo == null) continue;

                // Skip CLOs of courses outside my department.
                var course = courses.FirstOrDefault(c => c.CourseId == clo.CourseId);
                if (course == null) continue;

                var evaluation = evaluations.FirstOrDefault(e => e.CloId == clo.CloId);

                contributions.Add(new PloContributionDto(
                    course.CourseCode,
                    course.CourseName,
                    clo.CloNumber,
                    clo.Description,
                    mapping.Weight,
                    evaluation?.AverageScore));
            }

            // Weighted average over the CLOs that already have an average.
            // The percentages do not have to add up to 100.
            var measured = contributions.Where(c => c.AverageScore.HasValue).ToList();
            double? achievement = null;
            if (measured.Count > 0)
            {
                var totalWeight = measured.Sum(c => c.Weight);
                if (totalWeight > 0)
                {
                    var weightedSum = measured.Sum(c => c.AverageScore!.Value * c.Weight);
                    achievement = Math.Round(weightedSum / totalWeight, 1);
                }
            }

            bool? isAchieved = null;
            if (achievement.HasValue)
                isAchieved = achievement.Value >= Rules.PassMark;

            rows.Add(new PloRowDto(
                plo.PloId,
                plo.PloNumber,
                plo.Description,
                achievement,
                isAchieved,
                contributions));
        }

        return Ok(rows);
    }

    // Page 3: justifications and remedial plans written by the coordinators of MY department.
    // Optional filter, e.g. ?status=OnHold shows only the plans set aside for later.
    [HttpGet("remedial-plans")]
    public async Task<ActionResult<List<RemedialPlanRowDto>>> GetRemedialPlans([FromQuery] string? status)
    {
        var department = await GetMyDepartmentAsync();
        if (department == null)
            return NotHead();

        var semester = await _semesters.GetActiveAsync();
        if (semester == null)
            return NotFound(new { message = "There is no active semester." });

        HodStatus? filter = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<HodStatus>(status, true, out var parsed) || !Enum.IsDefined(parsed))
                return BadRequest(new { message = "Unknown status. Use New, OnHold, Approved or Rejected." });
            filter = parsed;
        }

        var plans = await _remedialPlans.GetByDepartmentAsync(department.DepartmentId, semester.SemesterId);
        var courses = await _courses.GetByDepartmentAsync(department.DepartmentId);
        var clos = await _clos.GetAllAsync();

        var rows = new List<RemedialPlanRowDto>();
        foreach (var plan in plans.OrderBy(p => p.PlanId))
        {
            if (filter.HasValue && plan.Status != filter.Value)
                continue;

            var evaluation = await _evaluations.GetByIdAsync(plan.EvaluationId);
            if (evaluation == null) continue;

            var course = courses.FirstOrDefault(c => c.CourseId == evaluation.CourseId);
            var clo = clos.FirstOrDefault(c => c.CloId == evaluation.CloId);
            if (course == null || clo == null) continue;

            var coordinator = await _users.GetByIdAsync(plan.CoordinatorId);

            rows.Add(new RemedialPlanRowDto(
                plan.PlanId,
                course.CourseCode,
                course.CourseName,
                clo.CloNumber,
                clo.Description,
                evaluation.AverageScore,
                coordinator?.Name ?? string.Empty,
                plan.FailureReason,
                plan.ActionPlan,
                plan.Status.ToString(),
                plan.HodFeedback));
        }

        return Ok(rows);
    }

    // The head reviews one plan: Approved, OnHold (come back to it later) or Rejected (needs a reason).
    [HttpPut("remedial-plans/{planId:int}/status")]
    public async Task<IActionResult> ReviewRemedialPlan(int planId, ReviewRequest request)
    {
        var department = await GetMyDepartmentAsync();
        if (department == null)
            return NotHead();

        if (!Enum.TryParse<HodStatus>(request.Status, true, out var newStatus)
            || !Enum.IsDefined(newStatus)
            || newStatus == HodStatus.New)
        {
            return BadRequest(new { message = "Status must be Approved, OnHold or Rejected." });
        }

        if (newStatus == HodStatus.Rejected && string.IsNullOrWhiteSpace(request.Feedback))
            return BadRequest(new { message = "Please write the reason for rejecting the plan." });

        var plan = await _remedialPlans.GetByIdAsync(planId);
        if (plan == null)
            return NotFound(new { message = "Plan not found." });

        // The plan must belong to a course of MY department.
        var evaluation = await _evaluations.GetByIdAsync(plan.EvaluationId);
        var courses = await _courses.GetByDepartmentAsync(department.DepartmentId);
        if (evaluation == null || !courses.Any(c => c.CourseId == evaluation.CourseId))
            return NotFound(new { message = "Plan not found." });

        // Only plans that are new or set aside can be reviewed.
        if (plan.Status == HodStatus.Approved || plan.Status == HodStatus.Rejected)
            return Conflict(new { message = "This plan was already reviewed." });

        await _remedialPlans.UpdateStatusAsync(planId, newStatus, request.Feedback);

        return Ok(new { planId, status = newStatus.ToString(), feedback = request.Feedback });
    }
}
