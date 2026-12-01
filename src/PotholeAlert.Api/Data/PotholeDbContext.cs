using Microsoft.EntityFrameworkCore; // DbContext, DbSet, and ModelBuilder all live here.
using PotholeAlert.Api.Models; // Pothole and PotholeStatus classes live here.

namespace PotholeAlert.Api.Data;

public class  PotholeDbContext : DbContext
{
    /*
     * Constructor: run when the context is created.
     * "options" carries the setting, such as which DB to use and the connection string.
     * ": base(options)" passes the settingss up to the DbContext we inherit from.
     */
    public PotholeDbContext(DbContextOptions<PotholeDbContext> options) : base(options)
    {

    }

    /*
     * Declares that the DB has a table of pothole objects.
     * EF names the table after this property, so the table will be called "Potholes".
     * "set<Pothole>()" asks EF for that table.
     */
    public DbSet<Pothole> Potholes => Set<Pothole>();

    // EF calls this once, when it first builds its picture of the DB.
    // Here we describe things EF cannot gues from the C# classes alone.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // configure the columns of the pothole entity.
        modelBuilder.Entity<Pothole>(entity =>
        {
            // The Location column must be the SQL Server "geography" type, and it may not be empty
            // "p => p.Location" means "for a pothole p, the property p.Location is the one we are configuring"
            entity.Property(p => p.Location)
                .HasColumnType("geography")
                .IsRequired();

            /*
             * Save the status as readable text ("Confirmed") instead of a number (1).
             * HasMaxLength(20) means "the text can be at most 20 characters long".
             */
            entity.Property(p => p.Status)
                .HasConversion<string>()
                .HasMaxLength(20);
        });
    }
}