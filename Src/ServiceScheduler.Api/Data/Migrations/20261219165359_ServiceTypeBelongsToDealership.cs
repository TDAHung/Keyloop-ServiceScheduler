using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ServiceScheduler.Api.Data.Migrations
{
    /// <summary>A service type now belongs to one dealership. Existing rows are kept: a service type stays with the
    /// first dealership that uses it, and every other dealership that uses it gets its own copy.</summary>
    public partial class ServiceTypeBelongsToDealership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_appointments_service_types_service_type_id",
                table: "appointments");

            migrationBuilder.DropIndex(
                name: "ix_service_types_code",
                table: "service_types");

            migrationBuilder.DropIndex(
                name: "ix_appointments_service_type_id",
                table: "appointments");

            // Added as optional first, filled from the existing data below, and only then made required.
            migrationBuilder.AddColumn<Guid>(
                name: "dealership_id",
                table: "service_types",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql(
                """
                -- Which dealerships use each service type today: through a technician's skill or an appointment.
                CREATE TEMP TABLE service_type_use AS
                SELECT s.service_type_id, t.dealership_id
                FROM technician_skills s
                JOIN technicians t ON t.id = s.technician_id
                UNION
                SELECT a.service_type_id, a.dealership_id
                FROM appointments a;

                -- The first dealership that uses a service type keeps the existing row and its ID.
                UPDATE service_types st
                SET dealership_id = first_use.dealership_id
                FROM (
                    SELECT DISTINCT ON (service_type_id) service_type_id, dealership_id
                    FROM service_type_use
                    ORDER BY service_type_id, dealership_id
                ) first_use
                WHERE st.id = first_use.service_type_id;

                -- Every other dealership that uses it gets its own copy, with a new ID.
                CREATE TEMP TABLE service_type_copy AS
                SELECT u.service_type_id AS old_id, u.dealership_id, gen_random_uuid() AS new_id
                FROM service_type_use u
                JOIN service_types st ON st.id = u.service_type_id
                WHERE u.dealership_id <> st.dealership_id;

                INSERT INTO service_types (id, dealership_id, code, name, duration_minutes)
                SELECT c.new_id, c.dealership_id, st.code, st.name, st.duration_minutes
                FROM service_type_copy c
                JOIN service_types st ON st.id = c.old_id;

                -- The skills and appointments of those dealerships now point at their own copy.
                UPDATE technician_skills s
                SET service_type_id = c.new_id
                FROM service_type_copy c, technicians t
                WHERE t.id = s.technician_id
                  AND s.service_type_id = c.old_id
                  AND t.dealership_id = c.dealership_id;

                UPDATE appointments a
                SET service_type_id = c.new_id
                FROM service_type_copy c
                WHERE a.service_type_id = c.old_id
                  AND a.dealership_id = c.dealership_id;

                -- A service type that no technician has as a skill and no appointment uses has no dealership to go to.
                DELETE FROM service_types WHERE dealership_id IS NULL;

                DROP TABLE service_type_copy;
                DROP TABLE service_type_use;
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "dealership_id",
                table: "service_types",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "ak_service_types_dealership_id_id",
                table: "service_types",
                columns: new[] { "dealership_id", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_service_types_dealership_id_code",
                table: "service_types",
                columns: new[] { "dealership_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_appointments_dealership_id_service_type_id",
                table: "appointments",
                columns: new[] { "dealership_id", "service_type_id" });

            migrationBuilder.AddForeignKey(
                name: "fk_appointments_service_types_dealership_id_service_type_id",
                table: "appointments",
                columns: new[] { "dealership_id", "service_type_id" },
                principalTable: "service_types",
                principalColumns: new[] { "dealership_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_service_types_dealerships_dealership_id",
                table: "service_types",
                column: "dealership_id",
                principalTable: "dealerships",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_appointments_service_types_dealership_id_service_type_id",
                table: "appointments");

            migrationBuilder.DropForeignKey(
                name: "fk_service_types_dealerships_dealership_id",
                table: "service_types");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_service_types_dealership_id_id",
                table: "service_types");

            migrationBuilder.DropIndex(
                name: "ix_service_types_dealership_id_code",
                table: "service_types");

            migrationBuilder.DropIndex(
                name: "ix_appointments_dealership_id_service_type_id",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "dealership_id",
                table: "service_types");

            // Codes were unique across all dealerships before. Copies keep their rows but get a suffix on the code.
            migrationBuilder.Sql(
                """
                UPDATE service_types st
                SET code = left(st.code, 41) || '_' || left(st.id::text, 8)
                FROM (
                    SELECT id, row_number() OVER (PARTITION BY code ORDER BY id) AS copy_number
                    FROM service_types
                ) numbered
                WHERE numbered.id = st.id
                  AND numbered.copy_number > 1;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_service_types_code",
                table: "service_types",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_appointments_service_type_id",
                table: "appointments",
                column: "service_type_id");

            migrationBuilder.AddForeignKey(
                name: "fk_appointments_service_types_service_type_id",
                table: "appointments",
                column: "service_type_id",
                principalTable: "service_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
