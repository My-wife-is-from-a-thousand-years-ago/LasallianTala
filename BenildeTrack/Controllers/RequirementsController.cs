using BenildeTrack.Data;
using BenildeTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BenildeTrack.Controllers;

// Admin only: the shared checklist of objectives (Benire 1, BAWC interview...) and clearances.
// Which student finished what is set on each student's Records page.
[Authorize(Roles = AppRoles.Admin)]
public class RequirementsController : Controller
{
    private readonly ApplicationDbContext _db;

    public RequirementsController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        return View(await _db.Requirements.OrderBy(r => r.Kind).ThenBy(r => r.Name).ToListAsync());
    }

    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return View(new Requirement());
        var requirement = await _db.Requirements.FindAsync(id);
        return requirement == null ? NotFound() : View(requirement);
    }

    [HttpPost]
    public async Task<IActionResult> Edit([Bind("Id,Kind,Name,Guide")] Requirement requirement)
    {
        requirement.Name = (requirement.Name ?? "").Trim();
        requirement.Guide = (requirement.Guide ?? "").Trim();

        if (!Enum.IsDefined(requirement.Kind)) ModelState.AddModelError(nameof(Requirement.Kind), "Pick objective or clearance.");
        if (requirement.Name.Length > 100) ModelState.AddModelError(nameof(Requirement.Name), "Keep the name under 100 characters.");
        if (requirement.Guide.Length > 300) ModelState.AddModelError(nameof(Requirement.Guide), "Keep the guide under 300 characters.");
        if (requirement.Id != 0 && !await _db.Requirements.AnyAsync(r => r.Id == requirement.Id)) return NotFound();
        if (!ModelState.IsValid) return View(requirement);

        if (requirement.Id == 0) _db.Requirements.Add(requirement);
        else _db.Requirements.Update(requirement);
        await _db.SaveChangesAsync();

        TempData["Message"] = "Requirement saved.";
        return RedirectToAction(nameof(Index));
    }

    // Also removes every student's "done" mark for it.
    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var requirement = await _db.Requirements.FindAsync(id);
        if (requirement == null) return NotFound();

        _db.Requirements.Remove(requirement);
        await _db.SaveChangesAsync();
        TempData["Message"] = "Requirement deleted.";
        return RedirectToAction(nameof(Index));
    }
}
