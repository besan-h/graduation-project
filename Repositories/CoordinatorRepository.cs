using AnnualR.Models;

namespace AnnualR.Repositories;

public interface ICoordinatorRepository
{
    Task<List<Course>> GetCoursesAsync(int coordinatorId);
    Task<List<int>> GetSectionIdsAsync(int courseId, int semesterId);
    Task<List<Plo>> GetPlosOfCourseAsync(int courseId);

    Task<Clo> AddCloAsync(int courseId, string description);
    Task UpdateCloDescriptionAsync(int cloId, string description);
    Task<bool> HasRemedialPlanAsync(int cloId);
    Task DeleteCloAsync(int cloId);

    Task SetLinkWeightAsync(int cloId, int ploId, double weight);

    Task<RemedialPlan?> GetPlanAsync(int evaluationId);

    // Creates the justification and remedial plan, or updates it. The plan goes back to the head as New.
    Task<RemedialPlan> SaveJustificationAsync(int evaluationId, int coordinatorId, string failureReason, string actionPlan);
}

// TEMPORARY in-memory version. Replace it with a database version later.
public class FakeCoordinatorRepository : ICoordinatorRepository
{
    private static readonly object Gate = new();

    public Task<List<Course>> GetCoursesAsync(int coordinatorId) =>
        Task.FromResult(MockData.Courses
            .Where(c => c.CoordinatorId == coordinatorId)
            .OrderBy(c => c.CourseCode)
            .ToList());

    public Task<List<int>> GetSectionIdsAsync(int courseId, int semesterId) =>
        Task.FromResult(MockData.Sections
            .Where(s => s.CourseId == courseId && s.SemesterId == semesterId)
            .Select(s => s.SectionId)
            .ToList());

    public Task<List<Plo>> GetPlosOfCourseAsync(int courseId)
    {
        var course = MockData.Courses.FirstOrDefault(c => c.CourseId == courseId);
        if (course == null)
            return Task.FromResult(new List<Plo>());

        return Task.FromResult(MockData.Plos
            .Where(p => p.ProgramId == course.ProgramId)
            .OrderBy(p => p.PloNumber)
            .ToList());
    }

    public Task<Clo> AddCloAsync(int courseId, string description)
    {
        lock (Gate)
        {
            var number = MockData.Clos
                .Where(c => c.CourseId == courseId)
                .Select(c => c.CloNumber)
                .DefaultIfEmpty(0)
                .Max() + 1;

            var clo = new Clo
            {
                CloId = MockData.Clos.Any() ? MockData.Clos.Max(c => c.CloId) + 1 : 1,
                CloNumber = number,
                Description = description,
                Weight = 1,
                CourseId = courseId
            };
            MockData.Clos.Add(clo);
            return Task.FromResult(clo);
        }
    }

    public Task UpdateCloDescriptionAsync(int cloId, string description)
    {
        lock (Gate)
        {
            var clo = MockData.Clos.FirstOrDefault(c => c.CloId == cloId);
            if (clo != null)
                clo.Description = description;
            return Task.CompletedTask;
        }
    }

    public Task<bool> HasRemedialPlanAsync(int cloId)
    {
        lock (Gate)
        {
            var evaluationIds = MockData.Evaluations
                .Where(e => e.CloId == cloId)
                .Select(e => e.EvaluationId)
                .ToHashSet();

            return Task.FromResult(MockData.RemedialPlans.Any(p => evaluationIds.Contains(p.EvaluationId)));
        }
    }

    public Task DeleteCloAsync(int cloId)
    {
        lock (Gate)
        {
            MockData.Clos.RemoveAll(c => c.CloId == cloId);
            MockData.Mappings.RemoveAll(m => m.CloId == cloId);
            MockData.Evaluations.RemoveAll(e => e.CloId == cloId);
            return Task.CompletedTask;
        }
    }

    public Task SetLinkWeightAsync(int cloId, int ploId, double weight)
    {
        lock (Gate)
        {
            var link = MockData.Mappings.FirstOrDefault(m => m.CloId == cloId && m.PloId == ploId);
            if (link != null)
                link.Weight = weight;
            return Task.CompletedTask;
        }
    }

    public Task<RemedialPlan?> GetPlanAsync(int evaluationId)
    {
        lock (Gate)
        {
            return Task.FromResult(MockData.RemedialPlans.FirstOrDefault(p => p.EvaluationId == evaluationId));
        }
    }

    public Task<RemedialPlan> SaveJustificationAsync(int evaluationId, int coordinatorId, string failureReason, string actionPlan)
    {
        lock (Gate)
        {
            var plan = MockData.RemedialPlans.FirstOrDefault(p => p.EvaluationId == evaluationId);
            if (plan == null)
            {
                plan = new RemedialPlan
                {
                    PlanId = MockData.RemedialPlans.Any() ? MockData.RemedialPlans.Max(p => p.PlanId) + 1 : 1,
                    EvaluationId = evaluationId
                };
                MockData.RemedialPlans.Add(plan);
            }

            plan.CoordinatorId = coordinatorId;
            plan.FailureReason = failureReason;
            plan.ActionPlan = actionPlan;
            plan.Status = HodStatus.New;
            plan.HodFeedback = null;

            return Task.FromResult(plan);
        }
    }
}
