using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Prescription.Infrastructure.Persistence.Migrations;

public partial class AddMedicationCatalogIdToItems : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "medication_catalog_id",
            schema: "prescription",
            table: "prescription_items",
            type: "uuid",
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "medication_catalog_id",
            schema: "prescription",
            table: "prescription_items");
    }
}
