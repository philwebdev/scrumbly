using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Scrumbly.Modules.Identity.Application;

public static class AdminSeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
    {
        const string defaultUsername = "admin";
        const string defaultPassword = "passwordTestAdmin123";

        var username = configuration["ADMIN_USERNAME"];
        var password = configuration["ADMIN_PASSWORD"];

        if (string.IsNullOrWhiteSpace(username))
        {
            username = defaultUsername;
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            password = defaultPassword;
            logger.LogInformation(
                "ADMIN_PASSWORD not set; using built-in demo password for user '{Username}'. Override with ADMIN_USERNAME / ADMIN_PASSWORD.",
                username);
        }

        using var scope = services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var existing = await userManager.FindByNameAsync(username);
        if (existing is not null)
        {
            logger.LogInformation("Admin seed skipped (user already exists).");
            return;
        }

        var user = new ApplicationUser { UserName = username };
        var result = await userManager.CreateAsync(user, password);

        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => $"{e.Code}:{e.Description}"));
            throw new InvalidOperationException($"Admin seed failed: {errors}");
        }

        logger.LogInformation("Admin user seeded: {Username}", username);
    }
}
