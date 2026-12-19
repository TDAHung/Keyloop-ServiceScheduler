using Microsoft.EntityFrameworkCore.Migrations;
using ServiceScheduler.Api.Models.Enums;

#nullable disable

namespace ServiceScheduler.Api.Data.Migrations;

public partial class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:appointment_status", "cancelled,confirmed,unknown")
            .Annotation("Npgsql:PostgresExtension:btree_gist", ",,");

        migrationBuilder.CreateTable(
            name: "customers",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                first_name = table.Column<string>(type: "text", nullable: false),
                last_name = table.Column<string>(type: "text", nullable: false),
                email = table.Column<string>(type: "text", nullable: false),
                phone = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_customers", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "dealerships",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                time_zone = table.Column<string>(type: "text", nullable: false),
                opens_at = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                closes_at = table.Column<TimeOnly>(type: "time without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_dealerships", x => x.id);
                table.CheckConstraint("ck_dealerships_opening_hours", "closes_at > opens_at");
            });

        migrationBuilder.CreateTable(
            name: "service_types",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "text", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                duration_minutes = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_service_types", x => x.id);
                table.CheckConstraint("ck_service_types_duration_positive", "duration_minutes > 0");
            });

        migrationBuilder.CreateTable(
            name: "vehicles",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                vin = table.Column<string>(type: "character varying(17)", maxLength: 17, nullable: false),
                make = table.Column<string>(type: "text", nullable: false),
                model = table.Column<string>(type: "text", nullable: false),
                year = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_vehicles", x => x.id);
                table.ForeignKey(
                    name: "fk_vehicles_customers_customer_id",
                    column: x => x.customer_id,
                    principalTable: "customers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "service_bays",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                dealership_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_service_bays", x => x.id);
                table.UniqueConstraint("ak_service_bays_dealership_id_id", x => new { x.dealership_id, x.id });
                table.ForeignKey(
                    name: "fk_service_bays_dealerships_dealership_id",
                    column: x => x.dealership_id,
                    principalTable: "dealerships",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "technicians",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                dealership_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_technicians", x => x.id);
                table.UniqueConstraint("ak_technicians_dealership_id_id", x => new { x.dealership_id, x.id });
                table.ForeignKey(
                    name: "fk_technicians_dealerships_dealership_id",
                    column: x => x.dealership_id,
                    principalTable: "dealerships",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "appointments",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                dealership_id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                service_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                technician_id = table.Column<Guid>(type: "uuid", nullable: false),
                service_bay_id = table.Column<Guid>(type: "uuid", nullable: false),
                start_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                end_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                status = table.Column<AppointmentStatus>(type: "appointment_status", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_appointments", x => x.id);
                table.CheckConstraint("ck_appointments_status_known", "status <> 'unknown'");
                table.CheckConstraint("ck_appointments_time_range", "end_utc > start_utc");
                table.ForeignKey(
                    name: "fk_appointments_customers_customer_id",
                    column: x => x.customer_id,
                    principalTable: "customers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_appointments_dealerships_dealership_id",
                    column: x => x.dealership_id,
                    principalTable: "dealerships",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_appointments_service_bays_dealership_id_service_bay_id",
                    columns: x => new { x.dealership_id, x.service_bay_id },
                    principalTable: "service_bays",
                    principalColumns: new[] { "dealership_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_appointments_service_types_service_type_id",
                    column: x => x.service_type_id,
                    principalTable: "service_types",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_appointments_technicians_dealership_id_technician_id",
                    columns: x => new { x.dealership_id, x.technician_id },
                    principalTable: "technicians",
                    principalColumns: new[] { "dealership_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_appointments_vehicles_vehicle_id",
                    column: x => x.vehicle_id,
                    principalTable: "vehicles",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "technician_skills",
            columns: table => new
            {
                technician_id = table.Column<Guid>(type: "uuid", nullable: false),
                service_type_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_technician_skills", x => new { x.technician_id, x.service_type_id });
                table.ForeignKey(
                    name: "fk_technician_skills_service_types_service_type_id",
                    column: x => x.service_type_id,
                    principalTable: "service_types",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_technician_skills_technicians_technician_id",
                    column: x => x.technician_id,
                    principalTable: "technicians",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "idempotency_records",
            columns: table => new
            {
                key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                request_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                appointment_id = table.Column<Guid>(type: "uuid", nullable: true),
                response_status = table.Column<int>(type: "integer", nullable: false),
                response_body = table.Column<string>(type: "jsonb", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                expires_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_idempotency_records", x => x.key);
                table.ForeignKey(
                    name: "fk_idempotency_records_appointments_appointment_id",
                    column: x => x.appointment_id,
                    principalTable: "appointments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_appointments_customer_id",
            table: "appointments",
            column: "customer_id");

        migrationBuilder.CreateIndex(
            name: "ix_appointments_dealership_id_service_bay_id",
            table: "appointments",
            columns: new[] { "dealership_id", "service_bay_id" });

        migrationBuilder.CreateIndex(
            name: "ix_appointments_dealership_id_technician_id",
            table: "appointments",
            columns: new[] { "dealership_id", "technician_id" });

        migrationBuilder.CreateIndex(
            name: "ix_appointments_dealership_start",
            table: "appointments",
            columns: new[] { "dealership_id", "start_utc" });

        migrationBuilder.CreateIndex(
            name: "ix_appointments_service_type_id",
            table: "appointments",
            column: "service_type_id");

        migrationBuilder.CreateIndex(
            name: "ix_appointments_vehicle_id",
            table: "appointments",
            column: "vehicle_id");

        migrationBuilder.CreateIndex(
            name: "ix_customers_email",
            table: "customers",
            column: "email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_idempotency_records_appointment_id",
            table: "idempotency_records",
            column: "appointment_id");

        migrationBuilder.CreateIndex(
            name: "ix_idempotency_records_expires",
            table: "idempotency_records",
            column: "expires_at_utc");

        migrationBuilder.CreateIndex(
            name: "ix_service_types_code",
            table: "service_types",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_technician_skills_service_type_id",
            table: "technician_skills",
            column: "service_type_id");

        migrationBuilder.CreateIndex(
            name: "ix_vehicles_customer_id",
            table: "vehicles",
            column: "customer_id");

        migrationBuilder.CreateIndex(
            name: "ix_vehicles_vin",
            table: "vehicles",
            column: "vin",
            unique: true);

        // EF Core cannot model exclusion constraints, so they are added with SQL.
        // Two confirmed appointments may not overlap for the same bay, technician or vehicle.
        // '[)' makes the range half-open, so back-to-back appointments are allowed.
        // A violation raises SQLSTATE 23P01 with the name of the constraint that was broken.
        migrationBuilder.Sql(
            """
            ALTER TABLE appointments
                ADD CONSTRAINT ex_appointments_bay_overlap
                    EXCLUDE USING gist (service_bay_id WITH =, tstzrange(start_utc, end_utc, '[)') WITH &&)
                    WHERE (status = 'confirmed'),
                ADD CONSTRAINT ex_appointments_technician_overlap
                    EXCLUDE USING gist (technician_id WITH =, tstzrange(start_utc, end_utc, '[)') WITH &&)
                    WHERE (status = 'confirmed'),
                ADD CONSTRAINT ex_appointments_vehicle_overlap
                    EXCLUDE USING gist (vehicle_id WITH =, tstzrange(start_utc, end_utc, '[)') WITH &&)
                    WHERE (status = 'confirmed');
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "idempotency_records");

        migrationBuilder.DropTable(
            name: "technician_skills");

        migrationBuilder.DropTable(
            name: "appointments");

        migrationBuilder.DropTable(
            name: "service_bays");

        migrationBuilder.DropTable(
            name: "service_types");

        migrationBuilder.DropTable(
            name: "technicians");

        migrationBuilder.DropTable(
            name: "vehicles");

        migrationBuilder.DropTable(
            name: "dealerships");

        migrationBuilder.DropTable(
            name: "customers");
    }
}
