using Calliqo.Api.Infrastructure.Authentication;
using Microsoft.EntityFrameworkCore;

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
    }
}