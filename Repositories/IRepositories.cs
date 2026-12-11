using AnnualR.Models;

namespace AnnualR.Repositories;

public interface IUserRepository
{
    Task<User?> GetByEmailAsync(string email);
    Task<User?> GetByIdAsync(int userId);
}

public interface IDepartmentRepository
{
    Task<Department?> GetByHeadUserIdAsync(int userId);
}

public interface ISemesterRepository
{
    Task<Semester?> GetActiveAsync();
}

public interface ICourseRepository
{
    Task<List<Course>> GetByDepartmentAsync(int departmentId);
    Task<Course?> GetByIdAsync(int courseId);
    Task<int> GetSectionCountAsync(int courseId, int semesterId);
}

public interface ICloRepository
{
    Task<List<Clo>> GetByCourseAsync(int courseId);
    Task<List<Clo>> GetAllAsync();
}

public interface IPloRepository
{
    Task<List<Plo>> GetByDepartmentAsync(int departmentId);
    Task<List<CloPloMapping>> GetMappingsAsync();
}

public interface IEvaluationRepository
{
    Task<CourseCloEvaluation?> GetByIdAsync(int evaluationId);
    Task<List<CourseCloEvaluation>> GetBySemesterAsync(int semesterId);
}

public interface IRemedialPlanRepository
{
    Task<List<RemedialPlan>> GetByDepartmentAsync(int departmentId, int semesterId);
    Task<RemedialPlan?> GetByIdAsync(int planId);
    Task UpdateStatusAsync(int planId, HodStatus status, string? feedback);
}
