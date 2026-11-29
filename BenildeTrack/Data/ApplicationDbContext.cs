using BenildeTrack.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BenildeTrack.Data;

// The gateway to the database. Each DbSet below becomes one table.
public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Course> Courses => Set<Course>();
    public DbSet<StudentProfile> StudentProfiles => Set<StudentProfile>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<ExcuseDocument> ExcuseDocuments => Set<ExcuseDocument>();
    public DbSet<Violation> Violations => Set<Violation>();
    public DbSet<Requirement> Requirements => Set<Requirement>();
    public DbSet<CompletedRequirement> CompletedRequirements => Set<CompletedRequirement>();
    public DbSet<HandbookSection> HandbookSections => Set<HandbookSection>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Identity needs this line, do not remove it.
        base.OnModelCreating(builder);

        // Safety nets: the database itself refuses duplicates.
        builder.Entity<Enrollment>().HasIndex(e => new { e.StudentId, e.SubjectId }).IsUnique();
        builder.Entity<CompletedRequirement>().HasIndex(c => new { c.StudentId, c.RequirementId }).IsUnique();
        builder.Entity<AttendanceRecord>().HasIndex(a => new { a.StudentId, a.SubjectId, a.Date }).IsUnique();

        // Deleting a professor keeps their subjects (and every attendance record): the subject just becomes unassigned.
        builder.Entity<Subject>()
            .HasOne(s => s.Professor)
            .WithMany()
            .HasForeignKey(s => s.ProfessorId)
            .OnDelete(DeleteBehavior.SetNull);

        // One profile per student. Deleting the account deletes the profile; a course with students cannot be deleted.
        builder.Entity<StudentProfile>(profile =>
        {
            profile.HasKey(p => p.UserId);
            profile.HasOne(p => p.User)
                .WithOne(u => u.StudentProfile)
                .HasForeignKey<StudentProfile>(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            profile.HasOne(p => p.Course)
                .WithMany()
                .HasForeignKey(p => p.CourseId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
