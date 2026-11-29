using BenildeTrack.Data;
using BenildeTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BenildeTrack.Controllers;

// Admin only: add, edit and delete degree programs (courses).
// Every admin page follows the same pattern: Index (list), Edit (add when there is no id), Delete.
[Authorize(Roles = AppRoles.Admin)]
public class CoursesController : Controller
{
    private readonly ApplicationDbContext _db;

    public CoursesController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.SubjectCounts = await _db.Subjects
            .GroupBy(s => s.CourseId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
        return View(await _db.Courses.OrderBy(c => c.Name).ToListAsync());
    }

    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return View(new Course());
        var course = await _db.Courses.FindAsync(id);
        return course == null ? NotFound() : View(course);
    }

    [HttpPost]
    public async Task<IActionResult> Edit([Bind("Id,Code,Name")] Course course)
    {
        course.Code = (course.Code ?? "").Trim().ToUpperInvariant();
        course.Name = (course.Name ?? "").Trim();

        if (course.Code.Length > 20) ModelState.AddModelError(nameof(Course.Code), "Keep the code under 20 characters.");
        if (course.Name.Length > 100) ModelState.AddModelError(nameof(Course.Name), "Keep the name under 100 characters.");
        if (await _db.Courses.AnyAsync(c => c.Code == course.Code && c.Id != course.Id))
            ModelState.AddModelError(nameof(Course.Code), "Another course already uses this code.");
        if (course.Id != 0 && !await _db.Courses.AnyAsync(c => c.Id == course.Id)) return NotFound();
        // The minor-subjects course is found by its code, so its code must not change.
        if (course.Id != 0 && await _db.Courses.AnyAsync(c => c.Id == course.Id && c.Code == Course.MinorCode) && course.Code != Course.MinorCode)
            ModelState.AddModelError(nameof(Course.Code), "This is the minor-subjects course. Its code must stay " + Course.MinorCode + ".");
        if (!ModelState.IsValid) return View(course);

        if (course.Id == 0) _db.Courses.Add(course);
        else _db.Courses.Update(course);
        await _db.SaveChangesAsync();

        TempData["Message"] = "Course saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var course = await _db.Courses.FindAsync(id);
        if (course == null) return NotFound();

        // Students and subjects point at a course, so it must be empty before it can go.
        if (await _db.Subjects.AnyAsync(s => s.CourseId == id) || await _db.StudentProfiles.AnyAsync(p => p.CourseId == id))
        {
            TempData["Error"] = "This course still has subjects or students. Move or delete them first.";
            return RedirectToAction(nameof(Index));
        }

        _db.Courses.Remove(course);
        await _db.SaveChangesAsync();
        TempData["Message"] = "Course deleted.";
        return RedirectToAction(nameof(Index));
    }
}
