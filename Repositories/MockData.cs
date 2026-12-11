using System.Security.Cryptography;
using System.Text;
using AnnualR.Models;

namespace AnnualR.Repositories;

// TEMPORARY: delete this file when the real database is connected.
public static class MockData
{
    // Same hashing is used by the login page. All mock users have password 123456.
    public static string Hash(string password) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(password)));

    public static readonly List<User> Users = new()
    {
        new User { UserId = 1, Name = "Dr. Layla Haddad", Email = "hod@univ.edu", PasswordHash = Hash("123456"),
                   Roles = { RoleNames.HOD, RoleNames.Coordinator, RoleNames.Instructor } },
        new User { UserId = 2, Name = "Dr. Omar Nasser", Email = "omar@univ.edu", PasswordHash = Hash("123456"),
                   Roles = { RoleNames.Coordinator, RoleNames.Instructor } },
        new User { UserId = 3, Name = "Dr. Sara Khalil", Email = "sara@univ.edu", PasswordHash = Hash("123456"),
                   Roles = { RoleNames.Coordinator, RoleNames.Instructor } },
        new User { UserId = 4, Name = "Dean", Email = "dean@univ.edu", PasswordHash = Hash("123456"),
                   Roles = { RoleNames.Dean } },
        new User { UserId = 5, Name = "Admin", Email = "admin@univ.edu", PasswordHash = Hash("123456"),
                   Roles = { RoleNames.Admin } },
        new User { UserId = 6, Name = "QA Officer", Email = "qa@univ.edu", PasswordHash = Hash("123456"),
                   Roles = { RoleNames.QA } },
    };

    public static readonly List<Department> Departments = new()
    {
        new Department { DepartmentId = 1, Name = "Software Engineering", HeadUserId = 1 }
    };

    public static readonly List<AcademicProgram> Programs = new()
    {
        new AcademicProgram { ProgramId = 1, Name = "B.Sc. Software Engineering", DepartmentId = 1 }
    };

    public static readonly List<Semester> Semesters = new()
    {
        new Semester { SemesterId = 1, AcademicYear = "2026/2027", Term = "First", IsActive = true }
    };

    // Course codes are samples: replace them with your real ones.
    public static readonly List<Course> Courses = new()
    {
        new Course { CourseId = 1, CourseCode = "2040-60", CourseName = "Software 1", ProgramId = 1, CoordinatorId = 1 },
        new Course { CourseId = 2, CourseCode = "2040-61", CourseName = "Software 2", ProgramId = 1, CoordinatorId = 2 },
        new Course { CourseId = 3, CourseCode = "2040-62", CourseName = "Systems Analysis", ProgramId = 1, CoordinatorId = 2 },
        new Course { CourseId = 4, CourseCode = "2040-63", CourseName = "Data Systems Development", ProgramId = 1, CoordinatorId = 3 },
        new Course { CourseId = 5, CourseCode = "2040-64", CourseName = "Artificial Intelligence", ProgramId = 1, CoordinatorId = 3 },
    };

    public static readonly List<CourseSection> Sections = new()
    {
        new CourseSection { SectionId = 1, SectionNumber = 1, CourseId = 1, SemesterId = 1, InstructorId = 1 },
        new CourseSection { SectionId = 2, SectionNumber = 2, CourseId = 1, SemesterId = 1, InstructorId = 2 },
        new CourseSection { SectionId = 3, SectionNumber = 1, CourseId = 2, SemesterId = 1, InstructorId = 2 },
        new CourseSection { SectionId = 4, SectionNumber = 2, CourseId = 2, SemesterId = 1, InstructorId = 3 },
        new CourseSection { SectionId = 5, SectionNumber = 3, CourseId = 2, SemesterId = 1, InstructorId = 3 },
        new CourseSection { SectionId = 6, SectionNumber = 1, CourseId = 3, SemesterId = 1, InstructorId = 2 },
        new CourseSection { SectionId = 7, SectionNumber = 1, CourseId = 4, SemesterId = 1, InstructorId = 3 },
        new CourseSection { SectionId = 8, SectionNumber = 2, CourseId = 4, SemesterId = 1, InstructorId = 3 },
        new CourseSection { SectionId = 9, SectionNumber = 1, CourseId = 5, SemesterId = 1, InstructorId = 3 },
    };

    // CLO ids: course 1 -> 1..4, course 2 -> 5..7, course 3 -> 8..10, course 4 -> 11..13, course 5 -> 14..16
    public static readonly List<Clo> Clos = BuildClos();

    private static List<Clo> BuildClos()
    {
        var list = new List<Clo>();
        int id = 1;
        void Add(int courseId, params string[] descriptions)
        {
            for (int i = 0; i < descriptions.Length; i++)
                list.Add(new Clo { CloId = id++, CloNumber = i + 1, Description = descriptions[i], Weight = 1, CourseId = courseId });
        }
        Add(1, "Explain software process models", "Gather and document requirements", "Design software using UML", "Apply basic testing techniques");
        Add(2, "Apply design patterns", "Build a layered application", "Use version control in a team");
        Add(3, "Model system requirements", "Draw data flow and use case diagrams", "Write a system specification");
        Add(4, "Design a relational schema", "Write SQL queries", "Develop a data-driven application");
        Add(5, "Explain search algorithms", "Apply machine learning basics", "Evaluate AI models");
        return list;
    }

    public static readonly List<Plo> Plos = new()
    {
        new Plo { PloId = 1, PloNumber = 1, Description = "Apply software engineering principles to analyze problems", ProgramId = 1 },
        new Plo { PloId = 2, PloNumber = 2, Description = "Design and implement software systems", ProgramId = 1 },
        new Plo { PloId = 3, PloNumber = 3, Description = "Verify and test software quality", ProgramId = 1 },
        new Plo { PloId = 4, PloNumber = 4, Description = "Apply modern computing and AI techniques", ProgramId = 1 },
        new Plo { PloId = 5, PloNumber = 5, Description = "Work effectively in a team and communicate", ProgramId = 1 },
    };

    public static readonly List<CloPloMapping> Mappings = new()
    {
        new CloPloMapping { CloId = 1, PloId = 1, Weight = 50 }, new CloPloMapping { CloId = 3, PloId = 1, Weight = 50 },
        new CloPloMapping { CloId = 2, PloId = 2, Weight = 50 }, new CloPloMapping { CloId = 5, PloId = 2, Weight = 50 },
        new CloPloMapping { CloId = 4, PloId = 3, Weight = 50 }, new CloPloMapping { CloId = 8, PloId = 3, Weight = 50 },
        new CloPloMapping { CloId = 14, PloId = 4, Weight = 50 }, new CloPloMapping { CloId = 15, PloId = 4, Weight = 50 },
        new CloPloMapping { CloId = 7, PloId = 5, Weight = 50 }, new CloPloMapping { CloId = 9, PloId = 5, Weight = 50 },
    };

    // Course-level averages. Four of them are below 50 on purpose, to test the HOD pages.
    public static readonly List<CourseCloEvaluation> Evaluations = new()
    {
        new CourseCloEvaluation { EvaluationId = 1, CourseId = 1, CloId = 3,  SemesterId = 1, AverageScore = 40 },
        new CourseCloEvaluation { EvaluationId = 2, CourseId = 1, CloId = 1,  SemesterId = 1, AverageScore = 72 },
        new CourseCloEvaluation { EvaluationId = 3, CourseId = 2, CloId = 6,  SemesterId = 1, AverageScore = 45 },
        new CourseCloEvaluation { EvaluationId = 4, CourseId = 5, CloId = 15, SemesterId = 1, AverageScore = 38 },
        new CourseCloEvaluation { EvaluationId = 5, CourseId = 3, CloId = 9,  SemesterId = 1, AverageScore = 48 },
        new CourseCloEvaluation { EvaluationId = 6, CourseId = 4, CloId = 12, SemesterId = 1, AverageScore = 65 },
    };

    public static readonly List<RemedialPlan> RemedialPlans = new()
    {
        new RemedialPlan { PlanId = 1, EvaluationId = 1, CoordinatorId = 1, Status = HodStatus.New,
            FailureReason = "The UML exam questions were harder than the practice material.",
            ActionPlan = "Add two practice workshops on UML next semester." },
        new RemedialPlan { PlanId = 2, EvaluationId = 3, CoordinatorId = 2, Status = HodStatus.OnHold,
            FailureReason = "Many students were absent during the team project weeks.",
            ActionPlan = "Make team project attendance part of the grade." },
        new RemedialPlan { PlanId = 3, EvaluationId = 4, CoordinatorId = 3, Status = HodStatus.Approved,
            FailureReason = "Students lacked the math background for this topic.",
            ActionPlan = "Add a short math refresher in week 1.", HodFeedback = "Approved, thank you." },
        new RemedialPlan { PlanId = 4, EvaluationId = 5, CoordinatorId = 2, Status = HodStatus.Rejected,
            FailureReason = "Exam was long.",
            ActionPlan = "Shorten the exam.", HodFeedback = "Please give a more detailed reason." },
    };
}
