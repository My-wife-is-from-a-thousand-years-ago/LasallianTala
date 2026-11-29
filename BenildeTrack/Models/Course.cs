namespace BenildeTrack.Models;

// A degree program, for example "BSIS". A student belongs to one course and picks their subjects from it.
public class Course
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";

    // Subjects in the course with this code are MINOR subjects: open to students of every course.
    // Subjects in any other course are MAJOR subjects: only for students of that course.
    public const string MinorCode = "MINOR";
}
