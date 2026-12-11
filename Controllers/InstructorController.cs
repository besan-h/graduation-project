using AnnualR.Models;
using AnnualR.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AnnualR.Controllers;

// One section in the doctor's list ("My courses").
public record SectionRowDto(
    int SectionId,
    string CourseCode,
    string CourseName,
    int SectionNumber,
    int StudentCount,
    int CloCount,
    bool IsSubmitted,
    bool IsCoordinator);

public record CloColumnDto(int CloId, int CloNumber, string Description);
public record MarkCellDto(int CloId, double? Score);
public record StudentMarksRowDto(int StudentId, string UniversityId, string Name, List<MarkCellDto> Marks);

// The average of one CLO over all students of the course (all sections).
public record CloAverageDto(int CloNumber, double? Average, bool? IsPassed);

// The marks table of one section: students as rows, CLOs as columns.
public record SectionMarksDto(
    int SectionId,
    string CourseCode,
    string CourseName,
    int SectionNumber,
    bool IsSubmitted,
    List<CloColumnDto> Clos,
    List<StudentMarksRowDto> Students,
    List<CloAverageDto> CourseAverages);

public record SaveMarksRequest(List<MarkEntry> Marks);

// The doctor enters the CLO marks of the students of his own sections.
[ApiController]
[Route("api/instructor")]
[Authorize(Roles = RoleNames.Instructor)]
public class InstructorController : ControllerBase
{
    private readonly IInstructorRepository _repo;
    private readonly ISemesterRepository _semesters;
    private readonly ICourseRepository _courses;
    private readonly ICloRepository _clos;

    public InstructorController(
        IInstructorRepository repo,
        ISemesterRepository semesters,
        ICourseRepository courses,
        ICloRepository clos)
    {
        _repo = repo;
        _semesters = semesters;
        _courses = courses;
        _clos = clos;
    }

    private int? GetUserId() =>
        int.TryParse(User.FindFirst("sub")?.Value, out var id) ? id : (int?)null;

    // Finds the section and checks that it is mine and that it belongs to the active semester.
    private async Task<(CourseSection? Section, IActionResult? Error)> GetMySectionAsync(int sectionId)
    {
        var userId = GetUserId();
        if (userId == null)
            return (null, Unauthorized());

        var section = await _repo.GetSectionAsync(sectionId);

        // The same answer for "not found" and "not mine", so nobody can discover other sections.
        if (section == null || section.InstructorId != userId.Value)
            return (null, NotFound(new { message = "Section not found." }));

        var semester = await _semesters.GetActiveAsync();
        if (semester == null || section.SemesterId != semester.SemesterId)
            return (null, NotFound(new { message = "Section not found in the active semester." }));

        return (section, null);
    }

    private async Task<SectionMarksDto> BuildMarksViewAsync(CourseSection section)
    {
        var course = await _courses.GetByIdAsync(section.CourseId);
        var clos = await _clos.GetByCourseAsync(section.CourseId);
        var students = await _repo.GetStudentsAsync(section.SectionId);
        var marks = await _repo.GetMarksAsync(section.SectionId);
        var averages = await _repo.GetCourseCloAveragesAsync(section.CourseId, section.SemesterId);

        var cloColumns = clos
            .Select(c => new CloColumnDto(c.CloId, c.CloNumber, c.Description))
            .ToList();

        var studentRows = students
            .Select(s => new StudentMarksRowDto(
                s.StudentId,
                s.UniversityId,
                s.Name,
                clos.Select(c => new MarkCellDto(
                    c.CloId,
                    marks.FirstOrDefault(m => m.StudentId == s.StudentId && m.CloId == c.CloId)?.Score)).ToList()))
            .ToList();

        var averageRows = clos
            .Select(c =>
            {
                averages.TryGetValue(c.CloId, out var average);
                bool? passed = average.HasValue ? average.Value >= Rules.PassMark : (bool?)null;
                return new CloAverageDto(c.CloNumber, average, passed);
            })
            .ToList();

        return new SectionMarksDto(
            section.SectionId,
            course?.CourseCode ?? string.Empty,
            course?.CourseName ?? string.Empty,
            section.SectionNumber,
            await _repo.IsSubmittedAsync(section.SectionId),
            cloColumns,
            studentRows,
            averageRows);
    }

    // "My courses": my sections this semester.
    [HttpGet("sections")]
    public async Task<ActionResult<List<SectionRowDto>>> GetSections()
    {
        var userId = GetUserId();
        if (userId == null)
            return Unauthorized();

        var semester = await _semesters.GetActiveAsync();
        if (semester == null)
            return NotFound(new { message = "There is no active semester." });

        var sections = await _repo.GetSectionsAsync(userId.Value, semester.SemesterId);

        var rows = new List<SectionRowDto>();
        foreach (var section in sections)
        {
            var course = await _courses.GetByIdAsync(section.CourseId);
            var clos = await _clos.GetByCourseAsync(section.CourseId);
            var students = await _repo.GetStudentsAsync(section.SectionId);

            rows.Add(new SectionRowDto(
                section.SectionId,
                course?.CourseCode ?? string.Empty,
                course?.CourseName ?? string.Empty,
                section.SectionNumber,
                students.Count,
                clos.Count,
                await _repo.IsSubmittedAsync(section.SectionId),
                course != null && course.CoordinatorId == userId.Value));
        }

        return Ok(rows);
    }

    // The marks table of one of my sections.
    [HttpGet("sections/{sectionId:int}/marks")]
    public async Task<IActionResult> GetMarks(int sectionId)
    {
        var (section, error) = await GetMySectionAsync(sectionId);
        if (section == null)
            return error!;

        return Ok(await BuildMarksViewAsync(section));
    }

    // Save marks. A mark is a number from 0 to 100. A null score removes the mark.
    [HttpPut("sections/{sectionId:int}/marks")]
    public async Task<IActionResult> SaveMarks(int sectionId, SaveMarksRequest request)
    {
        var (section, error) = await GetMySectionAsync(sectionId);
        if (section == null)
            return error!;

        if (await _repo.IsSubmittedAsync(sectionId))
            return Conflict(new { message = "The final marks were already submitted. This section is locked." });

        var entries = request.Marks ?? new List<MarkEntry>();
        if (entries.Count == 0)
            return BadRequest(new { message = "Send at least one mark." });

        var students = await _repo.GetStudentsAsync(sectionId);
        var studentIds = students.Select(s => s.StudentId).ToHashSet();
        var clos = await _clos.GetByCourseAsync(section.CourseId);
        var cloIds = clos.Select(c => c.CloId).ToHashSet();

        foreach (var entry in entries)
        {
            if (!studentIds.Contains(entry.StudentId))
                return BadRequest(new { message = "Student " + entry.StudentId + " is not in this section." });

            if (!cloIds.Contains(entry.CloId))
                return BadRequest(new { message = "CLO " + entry.CloId + " does not belong to this course." });

            if (entry.Score.HasValue &&
                (double.IsNaN(entry.Score.Value) || entry.Score.Value < 0 || entry.Score.Value > 100))
                return BadRequest(new { message = "A mark must be between 0 and 100." });
        }

        var duplicate = entries.GroupBy(e => (e.StudentId, e.CloId)).FirstOrDefault(g => g.Count() > 1);
        if (duplicate != null)
            return BadRequest(new { message = "The same student and CLO appear twice in the request." });

        await _repo.SaveMarksAsync(sectionId, entries);
        await _repo.RecalculateEvaluationsAsync(section.CourseId, section.SemesterId);

        return Ok(await BuildMarksViewAsync(section));
    }

    // Final submit: every student must have a mark in every CLO. After that the section is locked.
    [HttpPost("sections/{sectionId:int}/submit")]
    public async Task<IActionResult> Submit(int sectionId)
    {
        var (section, error) = await GetMySectionAsync(sectionId);
        if (section == null)
            return error!;

        if (await _repo.IsSubmittedAsync(sectionId))
            return Conflict(new { message = "The final marks were already submitted." });

        var students = await _repo.GetStudentsAsync(sectionId);
        if (students.Count == 0)
            return BadRequest(new { message = "This section has no students." });

        var clos = await _clos.GetByCourseAsync(section.CourseId);
        var studentIds = students.Select(s => s.StudentId).ToHashSet();
        var cloIds = clos.Select(c => c.CloId).ToHashSet();

        var marks = await _repo.GetMarksAsync(sectionId);
        var entered = marks.Count(m => studentIds.Contains(m.StudentId) && cloIds.Contains(m.CloId));
        var missing = students.Count * clos.Count - entered;

        if (missing > 0)
            return BadRequest(new { message = "Some marks are missing.", missing });

        await _repo.SubmitAsync(sectionId);

        return Ok(new { sectionId, isSubmitted = true });
    }
}
