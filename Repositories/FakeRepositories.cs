using AnnualR.Models;

namespace AnnualR.Repositories;

// TEMPORARY: when the database is ready, write Ef* versions of these
// classes (same interfaces) and change the registrations in Program.cs.

public class FakeUserRepository : IUserRepository
{
    public Task<User?> GetByEmailAsync(string email) =>
        Task.FromResult(MockData.Users.FirstOrDefault(u =>
            u.Email.Equals(email, StringComparison.OrdinalIgnoreCase)));

    public Task<User?> GetByIdAsync(int userId) =>
        Task.FromResult(MockData.Users.FirstOrDefault(u => u.UserId == userId));
}

public class FakeDepartmentRepository : IDepartmentRepository
{
    public Task<Department?> GetByHeadUserIdAsync(int userId) =>
        Task.FromResult(MockData.Departments.FirstOrDefault(d => d.HeadUserId == userId));
}

public class FakeSemesterRepository : ISemesterRepository
{
    public Task<Semester?> GetActiveAsync() =>
        Task.FromResult(MockData.Semesters.FirstOrDefault(s => s.IsActive));
}

public class FakeCourseRepository : ICourseRepository
{
    public Task<List<Course>> GetByDepartmentAsync(int departmentId)
    {
        var programIds = MockData.Programs
            .Where(p => p.DepartmentId == departmentId)
            .Select(p => p.ProgramId)
            .ToList();

        var courses = MockData.Courses
            .Where(c => programIds.Contains(c.ProgramId))
            .OrderBy(c => c.CourseCode)
            .ToList();

        return Task.FromResult(courses);
    }

    public Task<Course?> GetByIdAsync(int courseId) =>
        Task.FromResult(MockData.Courses.FirstOrDefault(c => c.CourseId == courseId));

    public Task<int> GetSectionCountAsync(int courseId, int semesterId) =>
        Task.FromResult(MockData.Sections.Count(s => s.CourseId == courseId && s.SemesterId == semesterId));
}

public class FakeCloRepository : ICloRepository
{
    public Task<List<Clo>> GetByCourseAsync(int courseId) =>
        Task.FromResult(MockData.Clos.Where(c => c.CourseId == courseId).OrderBy(c => c.CloNumber).ToList());

    public Task<List<Clo>> GetAllAsync() => Task.FromResult(MockData.Clos.ToList());
}

public class FakePloRepository : IPloRepository
{
    public Task<List<Plo>> GetByDepartmentAsync(int departmentId)
    {
        var programIds = MockData.Programs
            .Where(p => p.DepartmentId == departmentId)
            .Select(p => p.ProgramId)
            .ToList();

        return Task.FromResult(MockData.Plos
            .Where(p => programIds.Contains(p.ProgramId))
            .OrderBy(p => p.PloNumber)
            .ToList());
    }

    public Task<List<CloPloMapping>> GetMappingsAsync() => Task.FromResult(MockData.Mappings.ToList());
}

public class FakeEvaluationRepository : IEvaluationRepository
{
    public Task<CourseCloEvaluation?> GetByIdAsync(int evaluationId) =>
        Task.FromResult(MockData.Evaluations.FirstOrDefault(e => e.EvaluationId == evaluationId));

    public Task<List<CourseCloEvaluation>> GetBySemesterAsync(int semesterId) =>
        Task.FromResult(MockData.Evaluations.Where(e => e.SemesterId == semesterId).ToList());
}

public class FakeRemedialPlanRepository : IRemedialPlanRepository
{
    public Task<List<RemedialPlan>> GetByDepartmentAsync(int departmentId, int semesterId)
    {
        var programIds = MockData.Programs
            .Where(p => p.DepartmentId == departmentId)
            .Select(p => p.ProgramId)
            .ToList();

        var courseIds = MockData.Courses
            .Where(c => programIds.Contains(c.ProgramId))
            .Select(c => c.CourseId)
            .ToList();

        var plans = MockData.RemedialPlans
            .Where(plan =>
            {
                var eval = MockData.Evaluations.FirstOrDefault(e => e.EvaluationId == plan.EvaluationId);
                return eval != null && eval.SemesterId == semesterId && courseIds.Contains(eval.CourseId);
            })
            .ToList();

        return Task.FromResult(plans);
    }

    public Task<RemedialPlan?> GetByIdAsync(int planId) =>
        Task.FromResult(MockData.RemedialPlans.FirstOrDefault(p => p.PlanId == planId));

    public Task UpdateStatusAsync(int planId, HodStatus status, string? feedback)
    {
        var plan = MockData.RemedialPlans.FirstOrDefault(p => p.PlanId == planId);
        if (plan != null)
        {
            plan.Status = status;
            plan.HodFeedback = feedback;
        }
        return Task.CompletedTask;
    }
}
