using AnnualR.Models;

namespace AnnualR.Repositories;

public interface IInstructorRepository
{
    Task<List<CourseSection>> GetSectionsAsync(int instructorId, int semesterId);
    Task<CourseSection?> GetSectionAsync(int sectionId);
    Task<List<Student>> GetStudentsAsync(int sectionId);
    Task<List<StudentCloMark>> GetMarksAsync(int sectionId);
    Task<bool> IsSubmittedAsync(int sectionId);
    Task SaveMarksAsync(int sectionId, List<MarkEntry> entries);
    Task SubmitAsync(int sectionId);

    // Average of each CLO over ALL students of the course (all sections). Null if there is no mark yet.
    Task<Dictionary<int, double?>> GetCourseCloAveragesAsync(int courseId, int semesterId);

    // Updates the course averages that the head of department pages read.
    Task RecalculateEvaluationsAsync(int courseId, int semesterId);
}

// TEMPORARY in-memory version with mock students (four in every section).
// In the real system the students come from the admission and registration system,
// and this class is replaced by a database version.
public class FakeInstructorRepository : IInstructorRepository
{
    private static readonly object Gate = new();
    private static readonly List<Student> Students = new();
    private static readonly List<SectionStudent> Enrollments = new();
    private static readonly List<StudentCloMark> Marks = new();
    private static readonly HashSet<int> Submitted = new();
    private static int _nextMarkId = 1;

    static FakeInstructorRepository()
    {
        var firstNames = new[]
        {
            "Bisan", "Mohammad", "Lina", "Yousef", "Rama", "Omar",
            "Dana", "Hadi", "Noor", "Tariq", "Sara", "Adam"
        };
        var lastNames = new[] { "Ahmad", "Saleh", "Hamdan" };

        var id = 1;
        foreach (var section in MockData.Sections)
        {
            for (var i = 0; i < 4; i++)
            {
                Students.Add(new Student
                {
                    StudentId = id,
                    UniversityId = "2022" + (1000 + id),
                    Name = firstNames[(id - 1) % firstNames.Length] + " " + lastNames[((id - 1) / firstNames.Length) % lastNames.Length]
                });
                Enrollments.Add(new SectionStudent { SectionId = section.SectionId, StudentId = id });
                id++;
            }
        }

        // Demo data: the sections of Systems Analysis, Data Systems and AI are already submitted,
        // so the coordinator can write justifications for them.
        foreach (var section in MockData.Sections.Where(s => s.CourseId >= 3))
            Submitted.Add(section.SectionId);
    }

    public Task<List<CourseSection>> GetSectionsAsync(int instructorId, int semesterId) =>
        Task.FromResult(MockData.Sections
            .Where(s => s.InstructorId == instructorId && s.SemesterId == semesterId)
            .OrderBy(s => s.CourseId)
            .ThenBy(s => s.SectionNumber)
            .ToList());

    public Task<CourseSection?> GetSectionAsync(int sectionId) =>
        Task.FromResult(MockData.Sections.FirstOrDefault(s => s.SectionId == sectionId));

    public Task<List<Student>> GetStudentsAsync(int sectionId)
    {
        var ids = Enrollments.Where(e => e.SectionId == sectionId).Select(e => e.StudentId).ToHashSet();
        return Task.FromResult(Students.Where(s => ids.Contains(s.StudentId)).OrderBy(s => s.Name).ToList());
    }

    public Task<List<StudentCloMark>> GetMarksAsync(int sectionId)
    {
        lock (Gate)
        {
            return Task.FromResult(Marks.Where(m => m.SectionId == sectionId).ToList());
        }
    }

    public Task<bool> IsSubmittedAsync(int sectionId)
    {
        lock (Gate)
        {
            return Task.FromResult(Submitted.Contains(sectionId));
        }
    }

    public Task SaveMarksAsync(int sectionId, List<MarkEntry> entries)
    {
        lock (Gate)
        {
            foreach (var entry in entries)
            {
                var existing = Marks.FirstOrDefault(m =>
                    m.SectionId == sectionId && m.StudentId == entry.StudentId && m.CloId == entry.CloId);

                if (entry.Score.HasValue)
                {
                    if (existing == null)
                    {
                        Marks.Add(new StudentCloMark
                        {
                            MarkId = _nextMarkId++,
                            SectionId = sectionId,
                            StudentId = entry.StudentId,
                            CloId = entry.CloId,
                            Score = entry.Score.Value
                        });
                    }
                    else
                    {
                        existing.Score = entry.Score.Value;
                    }
                }
                else if (existing != null)
                {
                    Marks.Remove(existing);
                }
            }

            return Task.CompletedTask;
        }
    }

    public Task SubmitAsync(int sectionId)
    {
        lock (Gate)
        {
            Submitted.Add(sectionId);
            return Task.CompletedTask;
        }
    }

    public Task<Dictionary<int, double?>> GetCourseCloAveragesAsync(int courseId, int semesterId)
    {
        lock (Gate)
        {
            return Task.FromResult(ComputeAverages(courseId, semesterId));
        }
    }

    public Task RecalculateEvaluationsAsync(int courseId, int semesterId)
    {
        lock (Gate)
        {
            var averages = ComputeAverages(courseId, semesterId);

            foreach (var pair in averages)
            {
                if (!pair.Value.HasValue)
                    continue;

                var evaluation = MockData.Evaluations.FirstOrDefault(e =>
                    e.CourseId == courseId && e.CloId == pair.Key && e.SemesterId == semesterId);

                if (evaluation == null)
                {
                    var nextId = MockData.Evaluations.Any() ? MockData.Evaluations.Max(e => e.EvaluationId) + 1 : 1;
                    MockData.Evaluations.Add(new CourseCloEvaluation
                    {
                        EvaluationId = nextId,
                        CourseId = courseId,
                        CloId = pair.Key,
                        SemesterId = semesterId,
                        AverageScore = pair.Value.Value
                    });
                }
                else
                {
                    evaluation.AverageScore = pair.Value.Value;
                }
            }

            return Task.CompletedTask;
        }
    }

    // Call this only while holding the lock.
    private static Dictionary<int, double?> ComputeAverages(int courseId, int semesterId)
    {
        var sectionIds = MockData.Sections
            .Where(s => s.CourseId == courseId && s.SemesterId == semesterId)
            .Select(s => s.SectionId)
            .ToHashSet();

        var result = new Dictionary<int, double?>();
        foreach (var clo in MockData.Clos.Where(c => c.CourseId == courseId))
        {
            var scores = Marks
                .Where(m => sectionIds.Contains(m.SectionId) && m.CloId == clo.CloId)
                .Select(m => m.Score)
                .ToList();

            result[clo.CloId] = scores.Count == 0 ? (double?)null : Math.Round(scores.Average(), 1);
        }
        return result;
    }
}
