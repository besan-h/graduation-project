using AnnualR.Models;
using AnnualR.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AnnualR.Controllers;

public record CoordinatorCourseDto(
    int CourseId,
    string CourseCode,
    string CourseName,
    int CloCount,
    int SectionCount,
    int SubmittedSections,
    bool AllSectionsSubmitted);

// A PLO that the CLO is linked to, with the percentage set by the coordinator.
public record PloLinkDto(int PloId, int PloNumber, string PloDescription, double Weight);

public record CoordinatorCloDto(
    int CloId,
    int CloNumber,
    string Description,
    double? CourseAverage,
    bool? IsPassed,
    bool HasMarks,
    List<PloLinkDto> PloLinks);

public record CloBody(string Description);
public record PloLinkInput(int CloId, int PloId, double Weight);
public record PloLinksBody(List<PloLinkInput> Links);

// A CLO with a course average below 50 and its justification (if it was written).
public record JustificationRowDto(
    int CloId,
    int CloNumber,
    string CloDescription,
    double Average,
    bool CanWrite,
    int? PlanId,
    string? FailureReason,
    string? ActionPlan,
    string? Status,
    string? HodFeedback);

public record JustificationBody(string FailureReason, string ActionPlan);

// The course coordinator manages his course: CLOs, PLO percentages and justifications.
// Being a coordinator belongs to a course, so every call checks that this is MY course.
[ApiController]
[Route("api/coordinator")]
[Authorize(Roles = RoleNames.Coordinator)]
public class CoordinatorController : ControllerBase
{
    private readonly ICoordinatorRepository _repo;
    private readonly IInstructorRepository _instructors;
    private readonly ICourseRepository _courses;
    private readonly ICloRepository _clos;
    private readonly IPloRepository _plos;
    private readonly IEvaluationRepository _evaluations;
    private readonly ISemesterRepository _semesters;

    public CoordinatorController(
        ICoordinatorRepository repo,
        IInstructorRepository instructors,
        ICourseRepository courses,
        ICloRepository clos,
        IPloRepository plos,
        IEvaluationRepository evaluations,
        ISemesterRepository semesters)
    {
        _repo = repo;
        _instructors = instructors;
        _courses = courses;
        _clos = clos;
        _plos = plos;
        _evaluations = evaluations;
        _semesters = semesters;
    }

    private int? GetUserId() =>
        int.TryParse(User.FindFirst("sub")?.Value, out var id) ? id : (int?)null;

    // Finds the course and checks that I am its coordinator. The same answer for "not found"
    // and "not mine", so nobody can discover other courses.
    private async Task<(Course? Course, Semester? Semester, IActionResult? Error)> GetMyCourseAsync(int courseId)
    {
        var userId = GetUserId();
        if (userId == null)
            return (null, null, Unauthorized());

        var course = await _courses.GetByIdAsync(courseId);
        if (course == null || course.CoordinatorId != userId.Value)
            return (null, null, NotFound(new { message = "Course not found." }));

        var semester = await _semesters.GetActiveAsync();
        if (semester == null)
            return (null, null, NotFound(new { message = "There is no active semester." }));

        return (course, semester, null);
    }

    private async Task<(int Total, int Submitted)> CountSubmittedAsync(int courseId, int semesterId)
    {
        var sectionIds = await _repo.GetSectionIdsAsync(courseId, semesterId);

        var submitted = 0;
        foreach (var sectionId in sectionIds)
        {
            if (await _instructors.IsSubmittedAsync(sectionId))
                submitted++;
        }
        return (sectionIds.Count, submitted);
    }

    private async Task<bool> HasMarksAsync(int courseId, int semesterId, int cloId)
    {
        var sectionIds = await _repo.GetSectionIdsAsync(courseId, semesterId);
        foreach (var sectionId in sectionIds)
        {
            var marks = await _instructors.GetMarksAsync(sectionId);
            if (marks.Any(m => m.CloId == cloId))
                return true;
        }
        return false;
    }

    // My courses (the ones I coordinate).
    [HttpGet("courses")]
    public async Task<ActionResult<List<CoordinatorCourseDto>>> GetCourses()
    {
        var userId = GetUserId();
        if (userId == null)
            return Unauthorized();

        var semester = await _semesters.GetActiveAsync();
        if (semester == null)
            return NotFound(new { message = "There is no active semester." });

        var courses = await _repo.GetCoursesAsync(userId.Value);

        var rows = new List<CoordinatorCourseDto>();
        foreach (var course in courses)
        {
            var clos = await _clos.GetByCourseAsync(course.CourseId);
            var (total, submitted) = await CountSubmittedAsync(course.CourseId, semester.SemesterId);

            rows.Add(new CoordinatorCourseDto(
                course.CourseId,
                course.CourseCode,
                course.CourseName,
                clos.Count,
                total,
                submitted,
                total > 0 && submitted == total));
        }

        return Ok(rows);
    }

    // The CLOs of my course with the course average, and the PLOs each CLO is linked to.
    [HttpGet("courses/{courseId:int}/clos")]
    public async Task<IActionResult> GetClos(int courseId)
    {
        var (course, semester, error) = await GetMyCourseAsync(courseId);
        if (course == null || semester == null)
            return error!;

        var clos = await _clos.GetByCourseAsync(courseId);
        var evaluations = await _evaluations.GetBySemesterAsync(semester.SemesterId);
        var plos = await _repo.GetPlosOfCourseAsync(courseId);
        var mappings = await _plos.GetMappingsAsync();

        var rows = new List<CoordinatorCloDto>();
        foreach (var clo in clos)
        {
            var evaluation = evaluations.FirstOrDefault(e => e.CourseId == courseId && e.CloId == clo.CloId);

            var links = new List<PloLinkDto>();
            foreach (var mapping in mappings.Where(m => m.CloId == clo.CloId))
            {
                var plo = plos.FirstOrDefault(p => p.PloId == mapping.PloId);
                if (plo != null)
                    links.Add(new PloLinkDto(plo.PloId, plo.PloNumber, plo.Description, mapping.Weight));
            }

            rows.Add(new CoordinatorCloDto(
                clo.CloId,
                clo.CloNumber,
                clo.Description,
                evaluation?.AverageScore,
                evaluation == null ? (bool?)null : evaluation.IsPassed,
                await HasMarksAsync(courseId, semester.SemesterId, clo.CloId),
                links.OrderBy(l => l.PloNumber).ToList()));
        }

        return Ok(rows);
    }

    // Add a CLO to my course. It gets the next number.
    [HttpPost("courses/{courseId:int}/clos")]
    public async Task<IActionResult> AddClo(int courseId, CloBody body)
    {
        var (course, semester, error) = await GetMyCourseAsync(courseId);
        if (course == null || semester == null)
            return error!;

        if (string.IsNullOrWhiteSpace(body.Description))
            return BadRequest(new { message = "Please write a description for the CLO." });

        var clo = await _repo.AddCloAsync(courseId, body.Description.Trim());

        return Ok(new { cloId = clo.CloId, cloNumber = clo.CloNumber, description = clo.Description });
    }

    // Change the description of a CLO.
    [HttpPut("courses/{courseId:int}/clos/{cloId:int}")]
    public async Task<IActionResult> UpdateClo(int courseId, int cloId, CloBody body)
    {
        var (course, semester, error) = await GetMyCourseAsync(courseId);
        if (course == null || semester == null)
            return error!;

        var clos = await _clos.GetByCourseAsync(courseId);
        if (!clos.Any(c => c.CloId == cloId))
            return NotFound(new { message = "CLO not found." });

        if (string.IsNullOrWhiteSpace(body.Description))
            return BadRequest(new { message = "Please write a description for the CLO." });

        await _repo.UpdateCloDescriptionAsync(cloId, body.Description.Trim());

        return Ok(new { cloId, description = body.Description.Trim() });
    }

    // Delete a CLO. Not allowed after marks were entered on it, or after a justification was written.
    [HttpDelete("courses/{courseId:int}/clos/{cloId:int}")]
    public async Task<IActionResult> DeleteClo(int courseId, int cloId)
    {
        var (course, semester, error) = await GetMyCourseAsync(courseId);
        if (course == null || semester == null)
            return error!;

        var clos = await _clos.GetByCourseAsync(courseId);
        if (!clos.Any(c => c.CloId == cloId))
            return NotFound(new { message = "CLO not found." });

        if (await HasMarksAsync(courseId, semester.SemesterId, cloId))
            return Conflict(new { message = "Marks were already entered on this CLO, so it cannot be deleted." });

        if (await _repo.HasRemedialPlanAsync(cloId))
            return Conflict(new { message = "A justification was written for this CLO, so it cannot be deleted." });

        await _repo.DeleteCloAsync(cloId);

        return Ok(new { deleted = cloId });
    }

    // Set the percentage of my CLOs inside the PLOs. The head of department decides which CLOs make up a PLO.
    // The coordinator only sets the percentage of those links (0 to 100).
    [HttpPut("courses/{courseId:int}/plo-links")]
    public async Task<IActionResult> SetPloLinks(int courseId, PloLinksBody body)
    {
        var (course, semester, error) = await GetMyCourseAsync(courseId);
        if (course == null || semester == null)
            return error!;

        var links = body.Links ?? new List<PloLinkInput>();
        if (links.Count == 0)
            return BadRequest(new { message = "Send at least one link." });

        var clos = await _clos.GetByCourseAsync(courseId);
        var cloIds = clos.Select(c => c.CloId).ToHashSet();
        var mappings = await _plos.GetMappingsAsync();

        foreach (var link in links)
        {
            if (!cloIds.Contains(link.CloId))
                return BadRequest(new { message = "CLO " + link.CloId + " is not in this course." });

            if (!mappings.Any(m => m.CloId == link.CloId && m.PloId == link.PloId))
                return BadRequest(new
                {
                    message = "CLO " + link.CloId + " is not part of PLO " + link.PloId +
                              ". The head of department decides which CLOs make up a PLO."
                });

            if (double.IsNaN(link.Weight) || link.Weight < 0 || link.Weight > 100)
                return BadRequest(new { message = "The percentage must be between 0 and 100." });
        }

        foreach (var link in links)
            await _repo.SetLinkWeightAsync(link.CloId, link.PloId, link.Weight);

        return await GetClos(courseId);
    }

    // The CLOs of my course whose average is below 50, with their justifications.
    [HttpGet("courses/{courseId:int}/justifications")]
    public async Task<IActionResult> GetJustifications(int courseId)
    {
        var (course, semester, error) = await GetMyCourseAsync(courseId);
        if (course == null || semester == null)
            return error!;

        var clos = await _clos.GetByCourseAsync(courseId);
        var evaluations = await _evaluations.GetBySemesterAsync(semester.SemesterId);
        var (total, submitted) = await CountSubmittedAsync(courseId, semester.SemesterId);
        var allSubmitted = total > 0 && submitted == total;

        var rows = new List<JustificationRowDto>();
        foreach (var clo in clos)
        {
            var evaluation = evaluations.FirstOrDefault(e => e.CourseId == courseId && e.CloId == clo.CloId);
            if (evaluation == null || evaluation.IsPassed)
                continue;

            var plan = await _repo.GetPlanAsync(evaluation.EvaluationId);

            rows.Add(new JustificationRowDto(
                clo.CloId,
                clo.CloNumber,
                clo.Description,
                evaluation.AverageScore,
                allSubmitted,
                plan?.PlanId,
                plan?.FailureReason,
                plan?.ActionPlan,
                plan?.Status.ToString(),
                plan?.HodFeedback));
        }

        return Ok(rows);
    }

    // Write (or rewrite, after a rejection) the justification and the remedial plan of one CLO.
    [HttpPut("courses/{courseId:int}/clos/{cloId:int}/justification")]
    public async Task<IActionResult> SaveJustification(int courseId, int cloId, JustificationBody body)
    {
        var (course, semester, error) = await GetMyCourseAsync(courseId);
        if (course == null || semester == null)
            return error!;

        var userId = GetUserId()!.Value;

        if (string.IsNullOrWhiteSpace(body.FailureReason) || string.IsNullOrWhiteSpace(body.ActionPlan))
            return BadRequest(new { message = "Please write the reason and the action plan." });

        var clos = await _clos.GetByCourseAsync(courseId);
        if (!clos.Any(c => c.CloId == cloId))
            return NotFound(new { message = "CLO not found." });

        var evaluations = await _evaluations.GetBySemesterAsync(semester.SemesterId);
        var evaluation = evaluations.FirstOrDefault(e => e.CourseId == courseId && e.CloId == cloId);
        if (evaluation == null)
            return BadRequest(new { message = "This CLO has no average yet." });

        if (evaluation.IsPassed)
            return BadRequest(new { message = "The course average of this CLO is 50 or more, so no justification is needed." });

        var (total, submitted) = await CountSubmittedAsync(courseId, semester.SemesterId);
        if (total == 0 || submitted < total)
            return Conflict(new { message = "Wait until all sections submit their final marks." });

        var existing = await _repo.GetPlanAsync(evaluation.EvaluationId);
        if (existing != null && existing.Status == HodStatus.Approved)
            return Conflict(new { message = "The head of department already approved this plan." });

        var plan = await _repo.SaveJustificationAsync(
            evaluation.EvaluationId, userId, body.FailureReason.Trim(), body.ActionPlan.Trim());

        return Ok(new { planId = plan.PlanId, status = plan.Status.ToString() });
    }
}
