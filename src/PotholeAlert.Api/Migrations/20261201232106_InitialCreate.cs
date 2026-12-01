using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

namespace PotholeAlert.Api.Migrations;

/// <inheritdoc />
public partial class _20261201232106_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Potholes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Location = table.Column<Point>(type: "geography", nullable: false),
                HeadingDegrees = table.Column<double>(type: "float", nullable: true),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                ConfirmCount = table.Column<int>(type: "int", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                LastConfirmedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Potholes", x => x.Id);
            });

        // Create a spatial index on the Location column.
        // This is what makes "find potholes near this point" queries fast.
        // GEOGRAPHY_AUTO_GRID lets SQL Server choose the index's grid settings itself.
        // The table's primary key (PK_Potholes above) is already a clustered index,
        // which SQL Server requires before it allows a spatial index.
        migrationBuilder.Sql(
            "CREATE SPATIAL INDEX IX_Potholes_Location ON Potholes (Location) USING GEOGRAPHY_AUTO_GRID;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Potholes");
    }
}
