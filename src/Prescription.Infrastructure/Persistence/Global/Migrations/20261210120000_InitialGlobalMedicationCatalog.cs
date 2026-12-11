using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Prescription.Infrastructure.Persistence.Global;

#nullable disable

namespace Prescription.Infrastructure.Persistence.Global.Migrations;

[DbContext(typeof(GlobalMedicationCatalogDbContext))]
[Migration("20261210120000_InitialGlobalMedicationCatalog")]
public partial class InitialGlobalMedicationCatalog : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "prescription_global");

        migrationBuilder.CreateTable(
            name: "medications",
            schema: "prescription_global",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                generic_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                commercial_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                presentation = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                administration_route = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                suggested_dose = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                suggested_frequency = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                suggested_duration = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                active = table.Column<bool>(type: "boolean", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_medications", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_global_medications_display_name",
            schema: "prescription_global",
            table: "medications",
            column: "display_name");

        migrationBuilder.CreateIndex(
            name: "ix_global_medications_generic_name",
            schema: "prescription_global",
            table: "medications",
            column: "generic_name");

        migrationBuilder.CreateIndex(
            name: "uq_global_medications_code",
            schema: "prescription_global",
            table: "medications",
            column: "code",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "medications",
            schema: "prescription_global");
    }
}
