using BenildeTrack.Data;
using BenildeTrack.Models;
using BenildeTrack.Services;
using BenildeTrack.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BenildeTrack.Controllers;

// Admin only: create, edit and delete accounts. The list itself is on the admin dashboard.
[Authorize(Roles = AppRoles.Admin)]
public class AccountsController : Controller
{
    // FIX: SignInManager added so an admin stays logged in after resetting their own password
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly FileStorage _files;

    public AccountsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager, FileStorage files)
    {
        _db = db;
        _userManager = userManager;
        _signInManager = signInManager;
        _files = files;
    }

    // Every student needs a real course. Professors and admins never have one.
    private async Task CheckCourseAsync(AccountFormViewModel model)
    {
        if (model.Role == AppRoles.Student
            && (model.CourseId == null || !await _db.Courses.AnyAsync(c => c.Id == model.CourseId)))
            ModelState.AddModelError(nameof(model.CourseId), "Pick the student's course.");
    }

    // Keeps the StudentProfiles row in step with the form: students get one (with their course), others get none.
    private async Task SaveProfileAsync(string userId, AccountFormViewModel model)
    {
        var profile = await _db.StudentProfiles.FindAsync(userId);
        if (model.Role == AppRoles.Student)
        {
            if (profile == null) _db.StudentProfiles.Add(new StudentProfile { UserId = userId, CourseId = model.CourseId!.Value });
            else profile.CourseId = model.CourseId!.Value;
        }
        else if (profile != null)
        {
            _db.StudentProfiles.Remove(profile);
        }
        await _db.SaveChangesAsync();
    }

    // The course dropdown is not posted back, so refill it whenever the form is shown.
    private async Task<AccountFormViewModel> WithCoursesAsync(AccountFormViewModel model)
    {
        model.Courses = await _db.Courses.OrderBy(c => c.Code).ToListAsync();
        return model;
    }

    // ---------- Create ----------

    [HttpGet]
    // ?role=Professor (from the Staff tab) picks the role in advance. Anything unknown falls back to Student.
    public async Task<IActionResult> Create(string? role)
    {
        var model = new AccountFormViewModel { Role = AppRoles.All.Contains(role) ? role! : AppRoles.Student };
        return View(await WithCoursesAsync(model));
    }

    [HttpPost]
    public async Task<IActionResult> Create(AccountFormViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Password))
            ModelState.AddModelError(nameof(model.Password), "A password is required.");
        if (!AppRoles.All.Contains(model.Role))
            ModelState.AddModelError(nameof(model.Role), "Pick a role.");
        await CheckCourseAsync(model);
        if (!ModelState.IsValid)
            return View(await WithCoursesAsync(model));

        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            FullName = model.FullName.Trim(),
            EmailConfirmed = true
        };

        var result = await _userManager.CreateAsync(user, model.Password!);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
            return View(await WithCoursesAsync(model));
        }

        await _userManager.AddToRoleAsync(user, model.Role);
        await SaveProfileAsync(user.Id, model);
        TempData["Message"] = "Account created.";
        return RedirectToAction("Index", "Dashboard");
    }

    // ---------- Edit ----------

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();

        var roles = await _userManager.GetRolesAsync(user);
        var model = new AccountFormViewModel
        {
            Id = user.Id,
            Email = user.Email ?? "",
            FullName = user.FullName,
            Role = roles.FirstOrDefault() ?? AppRoles.Student,
            CourseId = (await _db.StudentProfiles.FindAsync(user.Id))?.CourseId
        };
        return View(await WithCoursesAsync(model));
    }

    [HttpPost]
    public async Task<IActionResult> Edit(AccountFormViewModel model)
    {
        var user = model.Id == null ? null : await _userManager.FindByIdAsync(model.Id);
        if (user == null) return NotFound();

        var currentRoles = await _userManager.GetRolesAsync(user);
        bool isMe = user.Id == _userManager.GetUserId(User);

        if (!AppRoles.All.Contains(model.Role))
            ModelState.AddModelError(nameof(model.Role), "Pick a role.");

        // Safety rules: an admin cannot demote themselves, and a professor with subjects cannot change role.
        if (isMe && model.Role != AppRoles.Admin)
            ModelState.AddModelError(nameof(model.Role), "You can't change your own role.");
        if (currentRoles.Contains(AppRoles.Professor) && model.Role != AppRoles.Professor
            && await _db.Subjects.AnyAsync(s => s.ProfessorId == user.Id))
            ModelState.AddModelError(nameof(model.Role), "This professor still teaches subjects.");
        await CheckCourseAsync(model);

        // A student's subjects must match their role and course, so changing either needs an empty schedule first.
        if (currentRoles.Contains(AppRoles.Student) && model.Role != AppRoles.Student
            && await _db.Enrollments.AnyAsync(e => e.StudentId == user.Id))
            ModelState.AddModelError(nameof(model.Role), "Remove this student from their subjects first (Records page).");
        var oldCourseId = (await _db.StudentProfiles.FindAsync(user.Id))?.CourseId;
        if (model.Role == AppRoles.Student && oldCourseId != null && oldCourseId != model.CourseId
            && await _db.Enrollments.AnyAsync(e => e.StudentId == user.Id && e.Subject!.CourseId == oldCourseId))
            ModelState.AddModelError(nameof(model.CourseId), "Remove the old course's major subjects first (Records page).");

        if (!ModelState.IsValid)
            return View(await WithCoursesAsync(model));

        user.FullName = model.FullName.Trim();
        var update = await _userManager.UpdateAsync(user);
        if (!update.Succeeded)
        {
            foreach (var error in update.Errors) ModelState.AddModelError("", error.Description);
            return View(await WithCoursesAsync(model));
        }

        if (!currentRoles.Contains(model.Role))
        {
            await _userManager.RemoveFromRolesAsync(user, currentRoles);
            await _userManager.AddToRoleAsync(user, model.Role);
            // FIX: log the user out of their old role
            await _userManager.UpdateSecurityStampAsync(user);
        }
        await SaveProfileAsync(user.Id, model);

        // Optional password reset.
        if (!string.IsNullOrWhiteSpace(model.Password))
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var reset = await _userManager.ResetPasswordAsync(user, token, model.Password);
            if (!reset.Succeeded)
            {
                foreach (var error in reset.Errors) ModelState.AddModelError("", error.Description);
                return View(await WithCoursesAsync(model));
            }

            // FIX: keep the admin logged in if they reset their own password
            if (isMe) await _signInManager.RefreshSignInAsync(user);
        }

        TempData["Message"] = "Account updated.";
        return RedirectToAction("Index", "Dashboard");
    }

    // ---------- Delete ----------

    [HttpPost]
    public async Task<IActionResult> Delete(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null) return NotFound();

        if (user.Id == _userManager.GetUserId(User))
        {
            TempData["Error"] = "You can't delete your own account.";
            return RedirectToAction("Index", "Dashboard");
        }

        // The excuse rows are deleted with the account, but their pictures live on disk. Note them first.
        var files = await _db.ExcuseDocuments
            .Where(d => d.StudentId == id)
            .Select(d => new { d.PictureFileName, d.SignatureFileName })
            .ToListAsync();

        try
        {
            // A student's enrollments, attendance, violations and excuses are deleted with the account.
            var result = await _userManager.DeleteAsync(user);
            // A professor's subjects stay on record and simply become unassigned (see ApplicationDbContext).
            TempData[result.Succeeded ? "Message" : "Error"] = result.Succeeded ? "Account deleted." : "Could not delete the account.";

            if (result.Succeeded)
            {
                foreach (var f in files)
                {
                    _files.Delete(f.PictureFileName);
                    _files.Delete(f.SignatureFileName);
                }
            }
        }
        catch (DbUpdateException)
        {
            TempData["Error"] = "That account could not be deleted because other records depend on it.";
        }

        return RedirectToAction("Index", "Dashboard");
    }
}
