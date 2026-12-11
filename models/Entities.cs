namespace AnnualR.Models;

public static class RoleNames
{
    public const string Admin = "Admin";
    public const string QA = "QA";
    public const string Dean = "Dean";
    public const string HOD = "HOD";
    public const string Coordinator = "Coordinator";
    public const string Instructor = "Instructor";
}

public static class Rules
{
    // A CLO whose course average is below this needs a justification.
    public const double PassMark = 50;
}

// New = just submitted, OnHold = set aside to review later.
public enum HodStatus { New, OnHold, Approved, Rejected }

public class User
{
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = new();
}

public class Department
{
    public int DepartmentId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int HeadUserId { get; set; }
}

public class AcademicProgram
{
    public int ProgramId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int DepartmentId { get; set; }
}

public class Semester
{
    public int SemesterId { get; set; }
    public string AcademicYear { get; set; } = string.Empty;
    public string Term { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

public class Course
{
    public int CourseId { get; set; }
    public string CourseCode { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public int ProgramId { get; set; }
    public int CoordinatorId { get; set; }
}

public class CourseSection
{
    public int SectionId { get; set; }
    public int SectionNumber { get; set; }
    public int CourseId { get; set; }
    public int SemesterId { get; set; }
    public int InstructorId { get; set; }
}

public class Clo
{
    public int CloId { get; set; }
    public int CloNumber { get; set; }
    public string Description { get; set; } = string.Empty;
    public double Weight { get; set; }
    public int CourseId { get; set; }
}

public class Plo
{
    public int PloId { get; set; }
    public int PloNumber { get; set; }
    public string Description { get; set; } = string.Empty;
    public int ProgramId { get; set; }
}

public class CloPloMapping
{
    public int CloId { get; set; }
    public int PloId { get; set; }

    // Percentage of the PLO that this CLO covers (set by the doctor).
    public double Weight { get; set; } = 1;
}

// Average of one CLO over ALL students of the course (all sections).
public class CourseCloEvaluation
{
    public int EvaluationId { get; set; }
    public int CourseId { get; set; }
    public int CloId { get; set; }
    public int SemesterId { get; set; }
    public double AverageScore { get; set; }
    public bool IsPassed => AverageScore >= Rules.PassMark;
}

public class RemedialPlan
{
    public int PlanId { get; set; }
    public int EvaluationId { get; set; }
    public int CoordinatorId { get; set; }
    public string FailureReason { get; set; } = string.Empty;
    public string ActionPlan { get; set; } = string.Empty;
    public HodStatus Status { get; set; } = HodStatus.New;
    public string? HodFeedback { get; set; }
}
