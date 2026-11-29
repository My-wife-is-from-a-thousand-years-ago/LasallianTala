using System.Text.Json;
using BenildeTrack.Models;
using Microsoft.EntityFrameworkCore;

namespace BenildeTrack.Data;

// Fills an EMPTY HandbookSections table from Data/handbook.json (first run only).
// After that, admins edit the handbook in the app (Handbook page), and those edits are kept.
public static class HandbookLoader
{
    private class Entry
    {
        public string Number { get; set; } = "";
        public string Title { get; set; } = "";
        public string Keywords { get; set; } = "";
        public string Text { get; set; } = "";
    }

    public static async Task SeedAsync(ApplicationDbContext db, string contentRoot, ILogger logger)
    {
        if (await db.HandbookSections.AnyAsync()) return; // already filled: never overwrite admin edits

        var path = Path.Combine(contentRoot, "Data", "handbook.json");
        if (!File.Exists(path))
        {
            logger.LogWarning("Handbook file not found at {Path}. Leaving the handbook table as it is.", path);
            return;
        }

        List<Entry>? entries;
        try
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            entries = JsonSerializer.Deserialize<List<Entry>>(await File.ReadAllTextAsync(path), options);
        }
        catch (JsonException ex)
        {
            // A typo in the JSON must not crash the app: keep whatever is already in the database.
            logger.LogError(ex, "handbook.json is not valid JSON. Leaving the handbook table as it is.");
            return;
        }

        if (entries == null || entries.Count == 0) return;

        db.HandbookSections.AddRange(entries
            .Where(e => e.Number != "")
            .Select(e => new HandbookSection { Number = e.Number, Title = e.Title, Keywords = e.Keywords, Text = e.Text }));
        await db.SaveChangesAsync();
    }
}
