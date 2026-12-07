using Microsoft.EntityFrameworkCore;

// provides ValueConverter, a small object that converts a value on its way
// into and out of the database.
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using PotholeAlert.Api.Models;

namespace PotholeAlert.Api.Data;

public class PotholeDbContext : DbContext
{
    public PotholeDbContext(DbContextOptions<PotholeDbContext> options) : base(options)
    {
    }

    public DbSet<Pothole> Potholes => Set<Pothole>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        //  a converter that runs whenever a DateTime moves between C# and SQL Server.
        //  - Going TO the database (first lambda): leave the value exactly as it is.
        //  - Coming FROM the database (second lambda): stamp the value as UTC.
        //    SpecifyKind changes only the label ("this is UTC"); it does not change the time itself.
        // This is correct because we always store UTC (we always write DateTime.UtcNow).
        var utcConverter = new ValueConverter<DateTime, DateTime>(
            toDatabase => toDatabase,
            fromDatabase => DateTime.SpecifyKind(fromDatabase, DateTimeKind.Utc));

        modelBuilder.Entity<Pothole>(entity =>
        {
            // The Location column must be the SQL Server "geography" type and may not be empty.
            entity.Property(p => p.Location)
                  .HasColumnType("geography")
                  .IsRequired();

            // Save the status as readable text ("Confirmed") instead of a number.
            entity.Property(p => p.Status)
                  .HasConversion<string>()
                  .HasMaxLength(20);

            // NEW: apply the UTC converter to both date columns.
            entity.Property(p => p.CreatedAt).HasConversion(utcConverter);
            entity.Property(p => p.LastConfirmedAt).HasConversion(utcConverter);
        });
    }
}