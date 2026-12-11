namespace AnnualR.Models;

public class Student
{
    public int StudentId { get; set; }
    public string UniversityId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

// A student registered in a section.
public class SectionStudent
{
    public int SectionId { get; set; }
    public int StudentId { get; set; }
}

// The mark (0 to 100) of one student in one CLO, in one section.
public class StudentCloMark
{
    public int MarkId { get; set; }
    public int SectionId { get; set; }
    public int StudentId { get; set; }
    public int CloId { get; set; }
    public double Score { get; set; }
}

// One mark sent by the doctor. A null score removes the mark.
public record MarkEntry(int StudentId, int CloId, double? Score);
