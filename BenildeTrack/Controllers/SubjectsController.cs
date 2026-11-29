using BenildeTrack.Data;
using BenildeTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BenildeTrack.Controllers;

// Admin only: subjects and which professor teaches each one (or none yet: "Unassigned").
// Students are put into subjects on each student's Records page.
[Authorize(Roles = AppRoles.Admin)]
public class SubjectsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public SubjectsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.StudentCounts = await _db.Enrollments
            .GroupBy(e => e.SubjectId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
        return View(await _db.Subjects
            .Include(s => s.Course)
            .Include(s => s.Professor)
            .OrderBy(s => s.Course!.Name).ThenBy(s => s.Code)
            .ToListAsync());
    }

    public async Task<IActionResult> Edit(int? id)
    {
        var subject = id == null ? new Subject() : await _db.Subjects.FindAsync(id);
        if (subject == null) return NotFound();

        await FillDropdownsAsync();
        return View(subject);
    }

    [HttpPost]
    public async Task<IActionResult> Edit([Bind("Id,Code,MaxPoints,CourseId,ProfessorId")] Subject subject)
    {
        subject.Code = (subject.Code ?? "").Trim().ToUpperInvariant();

        if (subject.Code.Length > 20) ModelState.AddModelError(nameof(Subject.Code), "Keep the code under 20 characters.");
        if (subject.MaxPoints is < 1 or > 99) ModelState.AddModelError(nameof(Subject.MaxPoints), "The dropout limit must be between 1 and 99 points.");
        if (!await _db.Courses.AnyAsync(c => c.Id == subject.CourseId))
            ModelState.AddModelError(nameof(Subject.CourseId), "Pick a course from the list.");

        // The professor is optional ("Unassigned"), but if one is picked it must really be a professor.
        if (string.IsNullOrEmpty(subject.ProfessorId))
        {
            subject.ProfessorId = null;
        }
        else
        {
            var professor = await _userManager.FindByIdAsync(subject.ProfessorId);
            if (professor == null || !await _userManager.IsInRoleAsync(professor, AppRoles.Professor))
                ModelState.AddModelError(nameof(Subject.ProfessorId), "Pick a professor from the list.");
        }

        if (subject.Id != 0 && !await _db.Subjects.AnyAsync(s => s.Id == subject.Id)) return NotFound();
        if (subject.Id != 0 && await _db.Subjects.AnyAsync(s => s.Id == subject.Id && s.CourseId != subject.CourseId)
            && await _db.Enrollments.AnyAsync(e => e.SubjectId == subject.Id))
            ModelState.AddModelError(nameof(Subject.CourseId), "Students are enrolled. Remove them before moving the subject to another course.");
        if (!ModelState.IsValid)
        {
            await FillDropdownsAsync();
            return View(subject);
        }

        if (subject.Id == 0) _db.Subjects.Add(subject);
        else _db.Subjects.Update(subject);
        await _db.SaveChangesAsync();

        TempData["Message"] = "Subject saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var subject = await _db.Subjects.FindAsync(id);
        if (subject == null) return NotFound();

        // Deleting a subject would also delete its attendance records and excuses, so it must be empty first.
        if (await _db.Enrollments.AnyAsync(e => e.SubjectId == id) || await _db.AttendanceRecords.AnyAsync(r => r.SubjectId == id))
        {
            TempData["Error"] = "This subject still has students or attendance records. Remove its students first.";
            return RedirectToAction(nameof(Index));
        }

        _db.Subjects.Remove(subject);
        await _db.SaveChangesAsync();
        TempData["Message"] = "Subject deleted.";
        return RedirectToAction(nameof(Index));
    }

    private async Task FillDropdownsAsync()
    {
        ViewBag.Courses = new SelectList(await _db.Courses.OrderBy(c => c.Name).ToListAsync(), "Id", "Name");
        var professors = (await _userManager.GetUsersInRoleAsync(AppRoles.Professor)).OrderBy(p => p.DisplayName);
        ViewBag.Professors = new SelectList(professors, "Id", "DisplayName");
    }
}
