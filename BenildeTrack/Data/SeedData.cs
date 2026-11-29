using BenildeTrack.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BenildeTrack.Data;

// Runs at startup. Everything else (courses, subjects, accounts, requirements, records) lives in the database
// and is managed by the admin inside the app. The only things created here:
//   1. the three roles,
//   2. the first admin account, so someone can log in to a brand-new database,
//   3. the handbook, imported from Data/handbook.json only if the handbook table is empty.
public static class SeedData
{
    // The one built-in account. Change its password in the app (Profile > Change email or password) after the first login.
    private const string AdminEmail = "admin@bt.test";
    private const string AdminFirstPassword = "Test@123";

    public static async Task InitializeAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();

        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        // Only when there is no admin at all (a brand-new database). An existing admin is never touched.
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        if ((await users.GetUsersInRoleAsync(AppRoles.Admin)).Count == 0)
        {
            var admin = new ApplicationUser { UserName = AdminEmail, Email = AdminEmail, FullName = "Admin", EmailConfirmed = true };
            var result = await users.CreateAsync(admin, AdminFirstPassword);
            if (!result.Succeeded)
                throw new Exception("Could not create the admin: " + string.Join("; ", result.Errors.Select(e => e.Description)));
            await users.AddToRoleAsync(admin, AppRoles.Admin);
        }

        await HandbookLoader.SeedAsync(
            db,
            services.GetRequiredService<IHostEnvironment>().ContentRootPath,
            services.GetRequiredService<ILoggerFactory>().CreateLogger("Handbook"));
    }
}
