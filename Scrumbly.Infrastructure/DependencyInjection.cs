using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Scrumbly.Infrastructure.Data;
using Scrumbly.Modules.PlanningPoker.Application;
using Scrumbly.Modules.Stories.Application;
using Scrumbly.Modules.Teams.Application;
using Scrumbly.Modules.Workspaces.Application;

namespace Scrumbly.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddScrumblyInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlite(configuration.GetConnectionString("Default")));

        services.AddScoped<IWorkspacesDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<ITeamsDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IStoriesDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IPlanningPokerDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        return services;
    }
}

