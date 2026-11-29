using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Prescription.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialPrescriptionSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "prescription");

            migrationBuilder.CreateSequence(
                name: "prescription_folio_seq",
                schema: "prescription");

            migrationBuilder.CreateTable(
                name: "prescriptions",
                schema: "prescription",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    folio = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    record_id = table.Column<Guid>(type: "uuid", nullable: false),
                    patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    encounter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    author_specialty = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    author_license_code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    author_title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    patient_display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    patient_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    clinic_display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    general_instructions = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    issued_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_by_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cancelled_by_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    cancellation_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    duplicated_from_prescription_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cancel_duplicate_idempotency_key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_prescriptions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "prescription_audit_events",
                schema: "prescription",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    prescription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    actor_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    actor_role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    occurred_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    detail = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_prescription_audit_events", x => x.id);
                    table.ForeignKey(
                        name: "FK_prescription_audit_events_prescriptions_prescription_id",
                        column: x => x.prescription_id,
                        principalSchema: "prescription",
                        principalTable: "prescriptions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "prescription_items",
                schema: "prescription",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    prescription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    medication = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    dose = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    frequency = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    duration = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_prescription_items", x => x.id);
                    table.ForeignKey(
                        name: "FK_prescription_items_prescriptions_prescription_id",
                        column: x => x.prescription_id,
                        principalSchema: "prescription",
                        principalTable: "prescriptions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_prescription_audit_time",
                schema: "prescription",
                table: "prescription_audit_events",
                columns: new[] { "prescription_id", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_prescription_items_order",
                schema: "prescription",
                table: "prescription_items",
                columns: new[] { "prescription_id", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "ix_prescriptions_tenant_encounter",
                schema: "prescription",
                table: "prescriptions",
                columns: new[] { "tenant_id", "encounter_id" });

            migrationBuilder.CreateIndex(
                name: "ix_prescriptions_tenant_record_created",
                schema: "prescription",
                table: "prescriptions",
                columns: new[] { "tenant_id", "record_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ux_prescriptions_tenant_folio",
                schema: "prescription",
                table: "prescriptions",
                columns: new[] { "tenant_id", "folio" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_prescriptions_tenant_idempotency",
                schema: "prescription",
                table: "prescriptions",
                columns: new[] { "tenant_id", "cancel_duplicate_idempotency_key" },
                unique: true,
                filter: "cancel_duplicate_idempotency_key IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "prescription_audit_events",
                schema: "prescription");

            migrationBuilder.DropTable(
                name: "prescription_items",
                schema: "prescription");

            migrationBuilder.DropTable(
                name: "prescriptions",
                schema: "prescription");

            migrationBuilder.DropSequence(
                name: "prescription_folio_seq",
                schema: "prescription");
        }
    }
}
