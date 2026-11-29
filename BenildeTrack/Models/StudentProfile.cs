namespace BenildeTrack.Models;

// Student-only details, kept out of the account table so professors and admins never have an empty course (3NF).
// One row per student: UserId is both the key and the link to the account.
public class StudentProfile
{
    public string UserId { get; set; } = "";
    public ApplicationUser? User { get; set; }

    public int CourseId { get; set; }
    public Course? Course { get; set; }
}
