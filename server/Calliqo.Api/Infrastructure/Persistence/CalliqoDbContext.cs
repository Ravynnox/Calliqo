using Calliqo.Api.Infrastructure.Authentication;
using Calliqo.Api.Modules.Organizations.Domain;
using Microsoft.EntityFrameworkCore;
using Calliqo.Api.Modules.Identity.Domain;

namespace Calliqo.Api.Infrastructure.Persistence;

public sealed class CalliqoDbContext : DbContext
{
    public CalliqoDbContext(DbContextOptions<CalliqoDbContext> options)
        : base(options)
    {
    }

    public DbSet<PersistenceProbe> PersistenceProbes =>
        Set<PersistenceProbe>();

    public DbSet<AuthenticationSession> AuthenticationSessions =>
        Set<AuthenticationSession>();

    public DbSet<ApplicationUser> Users =>
        Set<ApplicationUser>();

    public DbSet<Organization> Organizations =>
    Set<Organization>();

    public DbSet<OrganizationMembership> OrganizationMemberships =>
        Set<OrganizationMembership>();

    public DbSet<Team> Teams =>
        Set<Team>();

    public DbSet<TeamMembership> TeamMemberships =>
        Set<TeamMembership>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var probe = modelBuilder.Entity<PersistenceProbe>();

        probe.ToTable("persistence_probes", "infrastructure");
        probe.HasKey(x => x.Id);
        probe.Property(x => x.Id).HasColumnName("id");
        probe.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone");

        var session = modelBuilder.Entity<AuthenticationSession>();

        session.ToTable(
            "authentication_sessions",
            "identity",
            table => table.HasCheckConstraint(
                "ck_authentication_sessions_expiry",
                "expires_at_utc > created_at_utc"));

        session.HasKey(x => x.SessionKeyHash);

        session.Property(x => x.SessionKeyHash)
            .HasColumnName("session_key_hash")
            .HasMaxLength(64)
            .IsRequired();

        session.Property(x => x.ProtectedTicket)
            .HasColumnName("protected_ticket")
            .HasColumnType("bytea")
            .IsRequired();

        session.Property(x => x.Issuer)
            .HasColumnName("issuer")
            .HasMaxLength(512)
            .IsRequired();

        session.Property(x => x.Subject)
            .HasColumnName("subject")
            .HasMaxLength(255)
            .IsRequired();

        session.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone");

        session.Property(x => x.ExpiresAtUtc)
            .HasColumnName("expires_at_utc")
            .HasColumnType("timestamp with time zone");

        session.HasIndex(x => x.ExpiresAtUtc);
        session.HasIndex(x => new { x.Issuer, x.Subject });

        var user = modelBuilder.Entity<ApplicationUser>();

        user.ToTable("users", "identity");

        user.HasKey(x => x.Id);

        user.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        user.Property(x => x.Issuer)
            .HasColumnName("issuer")
            .HasMaxLength(512)
            .IsRequired();

        user.Property(x => x.Subject)
            .HasColumnName("subject")
            .HasMaxLength(255)
            .IsRequired();

        user.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone");

        user.Property(x => x.IsDisabled)
            .HasColumnName("is_disabled")
            .HasDefaultValue(false);

        user.Property(x => x.SessionVersion)
            .HasColumnName("session_version")
            .HasDefaultValue(0L);

        user.HasIndex(x => new { x.Issuer, x.Subject })
            .IsUnique()
            .HasDatabaseName("ux_users_issuer_subject");

        var organization = modelBuilder.Entity<Organization>();

        organization.ToTable("organizations", "organizations");

        organization.HasKey(x => x.Id);

        organization.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        organization.Property(x => x.Name)
            .HasColumnName("name")
            .HasMaxLength(120)
            .IsRequired();

        organization.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone");


        var organizationMembership =
            modelBuilder.Entity<OrganizationMembership>();

        organizationMembership.ToTable(
            "organization_memberships",
            "organizations",
            table => table.HasCheckConstraint(
                "ck_organization_memberships_role",
                "role IN ('Owner', 'Administrator', 'Member')"));

        organizationMembership.HasKey(x => new
        {
            x.OrganizationId,
            x.UserId
        });

        organizationMembership.Property(x => x.OrganizationId)
            .HasColumnName("organization_id");

        organizationMembership.Property(x => x.UserId)
            .HasColumnName("user_id");

        organizationMembership.Property(x => x.Role)
            .HasColumnName("role")
            .HasConversion<string>()
            .HasMaxLength(24)
            .IsRequired();

        organizationMembership.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone");

        organizationMembership.HasOne<Organization>()
            .WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        organizationMembership.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);


        var team = modelBuilder.Entity<Team>();

        team.ToTable("teams", "organizations");

        team.HasKey(x => x.Id);

        team.Property(x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        team.Property(x => x.OrganizationId)
            .HasColumnName("organization_id");

        team.Property(x => x.Name)
            .HasColumnName("name")
            .HasMaxLength(120)
            .IsRequired();

        team.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone");

        team.HasAlternateKey(x => new
        {
            x.OrganizationId,
            x.Id
        });

        team.HasOne<Organization>()
            .WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);


        var teamMembership = modelBuilder.Entity<TeamMembership>();

        teamMembership.ToTable(
            "team_memberships",
            "organizations",
            table => table.HasCheckConstraint(
                "ck_team_memberships_role",
                "role IN ('Owner', 'Coach', 'Viewer')"));

        teamMembership.HasKey(x => new
        {
            x.TeamId,
            x.UserId
        });

        teamMembership.Property(x => x.OrganizationId)
            .HasColumnName("organization_id");

        teamMembership.Property(x => x.TeamId)
            .HasColumnName("team_id");

        teamMembership.Property(x => x.UserId)
            .HasColumnName("user_id");

        teamMembership.Property(x => x.Role)
            .HasColumnName("role")
            .HasConversion<string>()
            .HasMaxLength(24)
            .IsRequired();

        teamMembership.Property(x => x.CreatedAtUtc)
            .HasColumnName("created_at_utc")
            .HasColumnType("timestamp with time zone");

        teamMembership.HasIndex(x => x.UserId);

        teamMembership.HasOne<Team>()
            .WithMany()
            .HasForeignKey(x => new
            {
                x.OrganizationId,
                x.TeamId
            })
            .HasPrincipalKey(x => new
            {
                x.OrganizationId,
                x.Id
            })
            .OnDelete(DeleteBehavior.Restrict);

        teamMembership.HasOne<OrganizationMembership>()
            .WithMany()
            .HasForeignKey(x => new
            {
                x.OrganizationId,
                x.UserId
            })
            .OnDelete(DeleteBehavior.Restrict);
    }
}