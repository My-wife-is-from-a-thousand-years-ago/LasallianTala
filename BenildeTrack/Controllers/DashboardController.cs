using BenildeTrack.Data;
using BenildeTrack.Models;
using BenildeTrack.Services;
using BenildeTrack.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BenildeTrack.Controllers;

// One URL, three dashboards: the logged-in role decides which view is shown. It is the app's home page.
//   Student   -> "My standing": am I at risk, why, and what can I do
//   Professor -> spot at-risk students and review excuses
//   Admin     -> manage accounts (other data has its own pages in the Manage menu)
[Authorize]
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly StandingService _standing;
    private readonly ExcuseService _excuses;

    public DashboardController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        StandingService standing,
        ExcuseService excuses)
    {
        _db = db;
        _userManager = userManager;
        _signInManager = signInManager;
        _standing = standing;
        _excuses = excuses;
    }

    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User)!;

        if (User.IsInRole(AppRoles.Admin))
        {
            ViewBag.UnreviewedExcuses = await _excuses.GetPendingWithoutProfessorAsync();
            return View("Admin", await BuildAccountRowsAsync());
        }

        if (User.IsInRole(AppRoles.Professor))
        {
            var professorModel = new ProfessorDashboardViewModel
            {
                Subjects = await _standing.GetRostersAsync(userId),
                PendingExcuses = await _excuses.GetPendingForProfessorAsync(userId)
            };
            return View("Professor", professorModel);
        }

        // Sign out accounts that were deleted while logged in, instead of crashing.
        var student = await _db.Users.Include(u => u.StudentProfile).ThenInclude(p => p!.Course).FirstOrDefaultAsync(u => u.Id == userId);
        if (student == null)
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction(nameof(Index));
        }
        var studentModel = new DashboardViewModel
        {
            CourseName = student.StudentProfile?.Course?.Name ?? "",
            Subjects = await _standing.GetSubjectPointsAsync(userId),
            RecentExcuses = await _excuses.GetForStudentAsync(userId),
            Violations = await _standing.GetOpenViolationsAsync(userId),
            MissingClearances = await _standing.GetMissingAsync(userId, RequirementKind.Clearance),
            MissingObjectives = await _standing.GetMissingAsync(userId, RequirementKind.Objective)
        };
        return View("Student", studentModel);
    }

    // The admin's account list: every user with their role.
    private async Task<List<AccountRow>> BuildAccountRowsAsync()
    {
        var users = await _db.Users.Include(u => u.StudentProfile).ThenInclude(p => p!.Course).OrderBy(u => u.Email).ToListAsync();

        var userRoles = await (
            from ur in _db.UserRoles
            join r in _db.Roles on ur.RoleId equals r.Id
            select new { ur.UserId, RoleName = r.Name }
        ).ToListAsync();
        var roleByUser = userRoles.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.First().RoleName ?? "");

        // Which subjects each professor teaches, in one query.
        var taught = await _db.Subjects
            .Where(s => s.ProfessorId != null)
            .Select(s => new { s.ProfessorId, s.Code })
            .ToListAsync();
        var codesByProfessor = taught.GroupBy(t => t.ProfessorId!)
            .ToDictionary(g => g.Key, g => g.Select(t => t.Code).OrderBy(c => c).ToList());

        return users
            .Select(u => new AccountRow
            {
                User = u,
                Role = roleByUser.GetValueOrDefault(u.Id, ""),
                SubjectCodes = codesByProfessor.GetValueOrDefault(u.Id) ?? new List<string>()
            })
            .ToList();
    }
}
