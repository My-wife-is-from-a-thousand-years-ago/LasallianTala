using BenildeTrack.Models;

namespace BenildeTrack.ViewModels;

// What the student dashboard ("My standing") needs.
public class DashboardViewModel
{
    public string CourseName { get; set; } = "";
    public List<SubjectPoints> Subjects { get; set; } = new();
    public List<ExcuseDocument> RecentExcuses { get; set; } = new();
    public List<Violation> Violations { get; set; } = new();
    public List<Requirement> MissingClearances { get; set; } = new();
    public List<Requirement> MissingObjectives { get; set; } = new();
}
