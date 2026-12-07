using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PotholeAlert.Api.Models;

namespace PotholeAlert.Api.Data;

public class PotholeDbContext : DbContext
{
    public PotholeDbContext(DbContextOptions<PotholeDbContext> options) : base(options) { }

    public DbSet<Pothole> Potholes => Set<Pothole>();

    // NEW: tells EF Core to create and manage a table for ApiClient.
    public DbSet<ApiClient> ApiClients => Set<ApiClient>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Marks dates read from the database as UTC (SQL Server doesn't store that information).
        var utcConverter = new ValueConverter<DateTime, DateTime>(
            toDatabase => toDatabase,
            fromDatabase => DateTime.SpecifyKind(fromDatabase, DateTimeKind.Utc));

        modelBuilder.Entity<Pothole>(entity =>
        {
            entity.Property(p => p.Location).HasColumnType("geography").IsRequired();
            entity.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(p => p.CreatedAt).HasConversion(utcConverter);
            entity.Property(p => p.LastConfirmedAt).HasConversion(utcConverter);
        });

        // NEW: rules for the ApiClients table.
        modelBuilder.Entity<ApiClient>(entity =>
        {
            // A name is required and limited to 100 characters.
            entity.Property(c => c.Name).IsRequired().HasMaxLength(100);

            // A SHA-256 hash written in hex is always exactly 64 characters, so we cap the column there.
            entity.Property(c => c.KeyHash).IsRequired().HasMaxLength(64);

            // The prefix is short (we'll make it 12 characters), so 20 leaves room.
            entity.Property(c => c.KeyPrefix).IsRequired().HasMaxLength(20);

            entity.Property(c => c.CreatedAt).HasConversion(utcConverter);

            // A UNIQUE index on KeyHash does two jobs:
            //  1. Speed: every request looks a client up by hash, and an index makes that lookup fast.
            //  2. Safety: the database itself refuses two clients with the same hash.
            entity.HasIndex(c => c.KeyHash).IsUnique();
        });
    }
}