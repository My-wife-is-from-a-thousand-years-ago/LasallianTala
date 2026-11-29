using BenildeTrack.Data;
using BenildeTrack.Models;
using BenildeTrack.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BenildeTrack.Controllers;

// Handbook page for every role: the whole handbook with a table of contents, plus live search.
// Admins also add, edit and delete sections here. Tala reads the same table, so edits reach Tala right away.
[Authorize]
public class HandbookController : Controller
{
    private readonly HandbookService _handbook;
    private readonly ApplicationDbContext _db;

    public HandbookController(HandbookService handbook, ApplicationDbContext db)
    {
        _handbook = handbook;
        _db = db;
    }

    public async Task<IActionResult> Index(string? q)
    {
        // The page always gets the whole handbook (for the contents). A search typed in the box,
        // or passed as ?q=, is run by the page's live search script.
        ViewBag.Query = q;
        return View(await _handbook.GetAllAsync());
    }

    // Live search: the page calls this while you type and gets back the matching section numbers,
    // best match first. The page already has every section, so it only needs to know which ones to show.
    [HttpGet]
    public async Task<IActionResult> Search(string? q)
    {
        if (string.IsNullOrWhiteSpace(q)) return Json(Array.Empty<string>());

        var sections = await _handbook.SearchAsync(q);
        return Json(sections.Select(s => s.Number));
    }

    // ---------- Admin: edit the handbook ----------

    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return View(new HandbookSection());
        var section = await _db.HandbookSections.FindAsync(id);
        return section == null ? NotFound() : View(section);
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    public async Task<IActionResult> Edit([Bind("Id,Number,Title,Keywords,Text")] HandbookSection section)
    {
        ModelState.Remove(nameof(HandbookSection.Keywords)); // keywords are optional
        section.Number = (section.Number ?? "").Trim();
        section.Title = (section.Title ?? "").Trim();
        section.Keywords = (section.Keywords ?? "").Trim();
        section.Text = (section.Text ?? "").Trim();

        if (section.Number.Length > 30) ModelState.AddModelError(nameof(HandbookSection.Number), "Keep the number under 30 characters.");
        if (section.Title.Length > 200) ModelState.AddModelError(nameof(HandbookSection.Title), "Keep the title under 200 characters.");
        if (section.Text.Length > 20000) ModelState.AddModelError(nameof(HandbookSection.Text), "Keep the text under 20,000 characters.");
        if (await _db.HandbookSections.AnyAsync(s => s.Number == section.Number && s.Id != section.Id))
            ModelState.AddModelError(nameof(HandbookSection.Number), "Another section already uses this number.");
        if (section.Id != 0 && !await _db.HandbookSections.AnyAsync(s => s.Id == section.Id)) return NotFound();
        if (!ModelState.IsValid) return View(section);

        if (section.Id == 0) _db.HandbookSections.Add(section);
        else _db.HandbookSections.Update(section);
        await _db.SaveChangesAsync();

        TempData["Message"] = "Section saved.";
        return Redirect(Url.Action(nameof(Index)) + "#sec-" + Uri.EscapeDataString(section.Number.Replace(' ', '-')));
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var section = await _db.HandbookSections.FindAsync(id);
        if (section == null) return NotFound();

        _db.HandbookSections.Remove(section);
        await _db.SaveChangesAsync();
        TempData["Message"] = "Section deleted.";
        return RedirectToAction(nameof(Index));
    }
}
