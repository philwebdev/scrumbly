using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Scrumbly.Modules.Identity;
using Scrumbly.Modules.Teams.Application;
using Scrumbly.Modules.PlanningPoker.Domain;
using Scrumbly.Modules.PlanningPoker.Application;
using Scrumbly.Modules.Stories.Application;
using Scrumbly.Modules.Stories.Domain;
using Scrumbly.Modules.Teams.Domain;
using Scrumbly.Modules.Workspaces.Application;
using Scrumbly.Modules.Workspaces.Domain;

namespace Scrumbly.Infrastructure.Data;

public sealed class AppDbContext :
    IdentityDbContext<ApplicationUser>,
    IWorkspacesDbContext,
    ITeamsDbContext,
    IStoriesDbContext,
    IPlanningPokerDbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<TeamSettings> TeamSettings => Set<TeamSettings>();
    public DbSet<Story> Stories => Set<Story>();
    public DbSet<StoryTask> StoryTasks => Set<StoryTask>();

    public DbSet<PokerSession> PokerSessions => Set<PokerSession>();
    public DbSet<PokerVote> PokerVotes => Set<PokerVote>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Workspace>(b =>
        {
            b.ToTable("workspaces");
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.Property(x => x.CreatedByUserId).HasMaxLength(450).IsRequired();
        });

        builder.Entity<Team>(b =>
        {
            b.ToTable("teams");
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.HasOne<Workspace>()
                .WithMany()
                .HasForeignKey(x => x.WorkspaceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TeamMember>(b =>
        {
            b.ToTable("team_members");
            b.HasKey(x => new { x.TeamId, x.UserId });
            b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
            b.Property(x => x.Role).HasConversion<string>().HasMaxLength(50).IsRequired();
            b.HasOne<Team>()
                .WithMany()
                .HasForeignKey(x => x.TeamId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TeamSettings>(b =>
        {
            b.ToTable("team_settings");
            b.HasKey(x => x.TeamId);
            b.Property(x => x.DeckType).HasConversion<string>().HasMaxLength(50).IsRequired();
            b.Property(x => x.DeckValuesJson).HasMaxLength(4000).IsRequired();
            b.Property(x => x.SelfAssignStories).IsRequired();
            b.Property(x => x.DevCanEditTitle).IsRequired();
            b.Property(x => x.DevCanEditDescription).IsRequired();
            b.Property(x => x.DevCanEditStatus).IsRequired();
            b.HasOne<Team>()
                .WithOne()
                .HasForeignKey<TeamSettings>(x => x.TeamId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Story>(b =>
        {
            b.ToTable("stories");
            b.HasKey(x => x.Id);
            b.Property(x => x.Title).HasMaxLength(300).IsRequired();
            b.Property(x => x.Description).HasMaxLength(8000);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(50).IsRequired();
            b.Property(x => x.AssigneeUserId).HasMaxLength(450);
            b.Property(x => x.EstimateValue).HasMaxLength(20);
            b.HasOne<Team>()
                .WithMany()
                .HasForeignKey(x => x.TeamId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<StoryTask>(b =>
        {
            b.ToTable("story_tasks");
            b.HasKey(x => x.Id);
            b.Property(x => x.Title).HasMaxLength(400).IsRequired();
            b.Property(x => x.AssigneeUserId).HasMaxLength(450);
            b.HasIndex(x => x.StoryId);
            b.HasOne<Story>()
                .WithMany()
                .HasForeignKey(x => x.StoryId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PokerSession>(b =>
        {
            b.ToTable("poker_sessions");
            b.HasKey(x => x.Id);
            b.Property(x => x.State).HasConversion<string>().HasMaxLength(50).IsRequired();
            b.Property(x => x.CreatedByUserId).HasMaxLength(450).IsRequired();
            b.HasOne<Story>()
                .WithMany()
                .HasForeignKey(x => x.StoryId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PokerVote>(b =>
        {
            b.ToTable("poker_votes");
            b.HasKey(x => new { x.SessionId, x.UserId });
            b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
            b.Property(x => x.Value).HasMaxLength(20).IsRequired();
            b.HasOne<PokerSession>()
                .WithMany()
                .HasForeignKey(x => x.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}

