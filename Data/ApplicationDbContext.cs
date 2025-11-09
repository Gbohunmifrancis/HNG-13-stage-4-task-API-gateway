using Microsoft.EntityFrameworkCore;
using NotificationGateway.Data.Models;

namespace NotificationGateway.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<NotificationRecord> NotificationRecords { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Create unique index on idempotency_key for idempotency
        modelBuilder.Entity<NotificationRecord>()
            .HasIndex(n => n.IdempotencyKey)
            .IsUnique();

        // Create index on user_id for faster lookups
        modelBuilder.Entity<NotificationRecord>()
            .HasIndex(n => n.UserId);

        // Create index on status for status tracking queries
        modelBuilder.Entity<NotificationRecord>()
            .HasIndex(n => n.Status);

        // Create index on correlation_id for tracking
        modelBuilder.Entity<NotificationRecord>()
            .HasIndex(n => n.CorrelationId);
    }
}
