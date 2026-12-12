using Calliqo.Api.Infrastructure.Authentication;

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
    }
}