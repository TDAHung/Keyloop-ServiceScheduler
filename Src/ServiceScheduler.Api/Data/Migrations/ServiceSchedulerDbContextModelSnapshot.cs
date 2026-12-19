using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using ServiceScheduler.Api.Models.Enums;

#nullable disable

namespace ServiceScheduler.Api.Data.Migrations;

[DbContext(typeof(ServiceSchedulerDbContext))]
partial class ServiceSchedulerDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasAnnotation("ProductVersion", "10.0.16")
            .HasAnnotation("Relational:MaxIdentifierLength", 63);

        NpgsqlModelBuilderExtensions.HasPostgresEnum(modelBuilder, "appointment_status", ["cancelled", "confirmed", "unknown"]);
        NpgsqlModelBuilderExtensions.HasPostgresExtension(modelBuilder, "btree_gist");
        NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);

        modelBuilder.Entity("ServiceScheduler.Api.Models.Appointment", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id");

                b.Property<DateTimeOffset>("CreatedAtUtc")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("created_at_utc")
                    .HasDefaultValueSql("now()");

                b.Property<Guid>("CustomerId")
                    .HasColumnType("uuid")
                    .HasColumnName("customer_id");

                b.Property<Guid>("DealershipId")
                    .HasColumnType("uuid")
                    .HasColumnName("dealership_id");

                b.Property<DateTimeOffset>("EndUtc")
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("end_utc");

                b.Property<Guid>("ServiceBayId")
                    .HasColumnType("uuid")
                    .HasColumnName("service_bay_id");

                b.Property<Guid>("ServiceTypeId")
                    .HasColumnType("uuid")
                    .HasColumnName("service_type_id");

                b.Property<DateTimeOffset>("StartUtc")
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("start_utc");

                b.Property<AppointmentStatus>("Status")
                    .HasColumnType("appointment_status")
                    .HasColumnName("status");

                b.Property<Guid>("TechnicianId")
                    .HasColumnType("uuid")
                    .HasColumnName("technician_id");

                b.Property<Guid>("VehicleId")
                    .HasColumnType("uuid")
                    .HasColumnName("vehicle_id");

                b.HasKey("Id")
                    .HasName("pk_appointments");

                b.HasIndex("CustomerId")
                    .HasDatabaseName("ix_appointments_customer_id");

                b.HasIndex("ServiceTypeId")
                    .HasDatabaseName("ix_appointments_service_type_id");

                b.HasIndex("VehicleId")
                    .HasDatabaseName("ix_appointments_vehicle_id");

                b.HasIndex("DealershipId", "ServiceBayId")
                    .HasDatabaseName("ix_appointments_dealership_id_service_bay_id");

                b.HasIndex("DealershipId", "StartUtc")
                    .HasDatabaseName("ix_appointments_dealership_start");

                b.HasIndex("DealershipId", "TechnicianId")
                    .HasDatabaseName("ix_appointments_dealership_id_technician_id");

                b.ToTable("appointments", null, t =>
                    {
                        t.HasCheckConstraint("ck_appointments_status_known", "status <> 'unknown'");

                        t.HasCheckConstraint("ck_appointments_time_range", "end_utc > start_utc");
                    });
            });

        modelBuilder.Entity("ServiceScheduler.Api.Models.Customer", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id");

                b.Property<string>("Email")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("email");

                b.Property<string>("FirstName")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("first_name");

                b.Property<string>("LastName")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("last_name");

                b.Property<string>("Phone")
                    .HasColumnType("text")
                    .HasColumnName("phone");

                b.HasKey("Id")
                    .HasName("pk_customers");

                b.HasIndex("Email")
                    .IsUnique()
                    .HasDatabaseName("ix_customers_email");

                b.ToTable("customers", (string)null);
            });

        modelBuilder.Entity("ServiceScheduler.Api.Models.Dealership", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id");

                b.Property<TimeOnly>("ClosesAt")
                    .HasColumnType("time without time zone")
                    .HasColumnName("closes_at");

                b.Property<string>("Name")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("name");

                b.Property<TimeOnly>("OpensAt")
                    .HasColumnType("time without time zone")
                    .HasColumnName("opens_at");

                b.Property<string>("TimeZone")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("time_zone");

                b.HasKey("Id")
                    .HasName("pk_dealerships");

                b.ToTable("dealerships", null, t =>
                    {
                        t.HasCheckConstraint("ck_dealerships_opening_hours", "closes_at > opens_at");
                    });
            });

        modelBuilder.Entity("ServiceScheduler.Api.Models.IdempotencyRecord", b =>
            {
                b.Property<string>("Key")
                    .HasMaxLength(64)
                    .HasColumnType("character varying(64)")
                    .HasColumnName("key");

                b.Property<Guid?>("AppointmentId")
                    .HasColumnType("uuid")
                    .HasColumnName("appointment_id");

                b.Property<DateTimeOffset>("CreatedAtUtc")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("created_at_utc")
                    .HasDefaultValueSql("now()");

                b.Property<DateTimeOffset>("ExpiresAtUtc")
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("expires_at_utc");

                b.Property<byte[]>("RequestHash")
                    .IsRequired()
                    .HasColumnType("bytea")
                    .HasColumnName("request_hash");

                b.Property<string>("ResponseBody")
                    .IsRequired()
                    .HasColumnType("jsonb")
                    .HasColumnName("response_body");

                b.Property<int>("ResponseStatus")
                    .HasColumnType("integer")
                    .HasColumnName("response_status");

                b.HasKey("Key")
                    .HasName("pk_idempotency_records");

                b.HasIndex("AppointmentId")
                    .HasDatabaseName("ix_idempotency_records_appointment_id");

                b.HasIndex("ExpiresAtUtc")
                    .HasDatabaseName("ix_idempotency_records_expires");

                b.ToTable("idempotency_records", (string)null);
            });

        modelBuilder.Entity("ServiceScheduler.Api.Models.ServiceBay", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id");

                b.Property<Guid>("DealershipId")
                    .HasColumnType("uuid")
                    .HasColumnName("dealership_id");

                b.Property<bool>("IsActive")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("boolean")
                    .HasDefaultValue(true)
                    .HasColumnName("is_active");

                b.Property<string>("Name")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("name");

                b.HasKey("Id")
                    .HasName("pk_service_bays");

                b.HasAlternateKey("DealershipId", "Id")
                    .HasName("ak_service_bays_dealership_id_id");

                b.ToTable("service_bays", (string)null);
            });

        modelBuilder.Entity("ServiceScheduler.Api.Models.ServiceType", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id");

                b.Property<string>("Code")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("code");

                b.Property<int>("DurationMinutes")
                    .HasColumnType("integer")
                    .HasColumnName("duration_minutes");

                b.Property<string>("Name")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("name");

                b.HasKey("Id")
                    .HasName("pk_service_types");

                b.HasIndex("Code")
                    .IsUnique()
                    .HasDatabaseName("ix_service_types_code");

                b.ToTable("service_types", null, t =>
                    {
                        t.HasCheckConstraint("ck_service_types_duration_positive", "duration_minutes > 0");
                    });
            });

        modelBuilder.Entity("ServiceScheduler.Api.Models.Technician", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id");

                b.Property<Guid>("DealershipId")
                    .HasColumnType("uuid")
                    .HasColumnName("dealership_id");

                b.Property<bool>("IsActive")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("boolean")
                    .HasDefaultValue(true)
                    .HasColumnName("is_active");

                b.Property<string>("Name")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("name");

                b.HasKey("Id")
                    .HasName("pk_technicians");

                b.HasAlternateKey("DealershipId", "Id")
                    .HasName("ak_technicians_dealership_id_id");

                b.ToTable("technicians", (string)null);
            });

        modelBuilder.Entity("ServiceScheduler.Api.Models.TechnicianSkill", b =>
            {
                b.Property<Guid>("TechnicianId")
                    .HasColumnType("uuid")
                    .HasColumnName("technician_id");

                b.Property<Guid>("ServiceTypeId")
                    .HasColumnType("uuid")
                    .HasColumnName("service_type_id");

                b.HasKey("TechnicianId", "ServiceTypeId")
                    .HasName("pk_technician_skills");

                b.HasIndex("ServiceTypeId")
                    .HasDatabaseName("ix_technician_skills_service_type_id");

                b.ToTable("technician_skills", (string)null);
            });

        modelBuilder.Entity("ServiceScheduler.Api.Models.Vehicle", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id");

                b.Property<Guid>("CustomerId")
                    .HasColumnType("uuid")
                    .HasColumnName("customer_id");

                b.Property<string>("Make")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("make");

                b.Property<string>("Model")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("model");

                b.Property<string>("Vin")
                    .IsRequired()
                    .HasMaxLength(17)
                    .HasColumnType("character varying(17)")
                    .HasColumnName("vin");

                b.Property<int>("Year")
                    .HasColumnType("integer")
                    .HasColumnName("year");

                b.HasKey("Id")
                    .HasName("pk_vehicles");

                b.HasIndex("CustomerId")
                    .HasDatabaseName("ix_vehicles_customer_id");

                b.HasIndex("Vin")
                    .IsUnique()
                    .HasDatabaseName("ix_vehicles_vin");

                b.ToTable("vehicles", (string)null);
            });

        modelBuilder.Entity("ServiceScheduler.Api.Models.Appointment", b =>
            {
                b.HasOne("ServiceScheduler.Api.Models.Customer", "Customer")
                    .WithMany()
                    .HasForeignKey("CustomerId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_appointments_customers_customer_id");

                b.HasOne("ServiceScheduler.Api.Models.Dealership", "Dealership")
                    .WithMany()
                    .HasForeignKey("DealershipId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_appointments_dealerships_dealership_id");

                b.HasOne("ServiceScheduler.Api.Models.ServiceType", "ServiceType")
                    .WithMany()
                    .HasForeignKey("ServiceTypeId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_appointments_service_types_service_type_id");

                b.HasOne("ServiceScheduler.Api.Models.Vehicle", "Vehicle")
                    .WithMany()
                    .HasForeignKey("VehicleId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_appointments_vehicles_vehicle_id");

                b.HasOne("ServiceScheduler.Api.Models.ServiceBay", "ServiceBay")
                    .WithMany()
                    .HasForeignKey("DealershipId", "ServiceBayId")
                    .HasPrincipalKey("DealershipId", "Id")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_appointments_service_bays_dealership_id_service_bay_id");

                b.HasOne("ServiceScheduler.Api.Models.Technician", "Technician")
                    .WithMany()
                    .HasForeignKey("DealershipId", "TechnicianId")
                    .HasPrincipalKey("DealershipId", "Id")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_appointments_technicians_dealership_id_technician_id");

                b.Navigation("Customer");

                b.Navigation("Dealership");

                b.Navigation("ServiceBay");

                b.Navigation("ServiceType");

                b.Navigation("Technician");

                b.Navigation("Vehicle");
            });

        modelBuilder.Entity("ServiceScheduler.Api.Models.IdempotencyRecord", b =>
            {
                b.HasOne("ServiceScheduler.Api.Models.Appointment", "Appointment")
                    .WithMany()
                    .HasForeignKey("AppointmentId")
                    .OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("fk_idempotency_records_appointments_appointment_id");

                b.Navigation("Appointment");
            });

        modelBuilder.Entity("ServiceScheduler.Api.Models.ServiceBay", b =>
            {
                b.HasOne("ServiceScheduler.Api.Models.Dealership", "Dealership")
                    .WithMany("ServiceBays")
                    .HasForeignKey("DealershipId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_service_bays_dealerships_dealership_id");

                b.Navigation("Dealership");
            });

        modelBuilder.Entity("ServiceScheduler.Api.Models.Technician", b =>
            {
                b.HasOne("ServiceScheduler.Api.Models.Dealership", "Dealership")
                    .WithMany("Technicians")
                    .HasForeignKey("DealershipId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_technicians_dealerships_dealership_id");

                b.Navigation("Dealership");
            });

        modelBuilder.Entity("ServiceScheduler.Api.Models.TechnicianSkill", b =>
            {
                b.HasOne("ServiceScheduler.Api.Models.ServiceType", "ServiceType")
                    .WithMany()
                    .HasForeignKey("ServiceTypeId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_technician_skills_service_types_service_type_id");

                b.HasOne("ServiceScheduler.Api.Models.Technician", "Technician")
                    .WithMany("Skills")
                    .HasForeignKey("TechnicianId")
                    .OnDelete(DeleteBehavior.Cascade)
                    .IsRequired()
                    .HasConstraintName("fk_technician_skills_technicians_technician_id");

                b.Navigation("ServiceType");

                b.Navigation("Technician");
            });

        modelBuilder.Entity("ServiceScheduler.Api.Models.Vehicle", b =>
            {
                b.HasOne("ServiceScheduler.Api.Models.Customer", "Customer")
                    .WithMany("Vehicles")
                    .HasForeignKey("CustomerId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .IsRequired()
                    .HasConstraintName("fk_vehicles_customers_customer_id");

                b.Navigation("Customer");
            });

        modelBuilder.Entity("ServiceScheduler.Api.Models.Customer", b =>
            {
                b.Navigation("Vehicles");
            });

        modelBuilder.Entity("ServiceScheduler.Api.Models.Dealership", b =>
            {
                b.Navigation("ServiceBays");

                b.Navigation("Technicians");
            });

        modelBuilder.Entity("ServiceScheduler.Api.Models.Technician", b =>
            {
                b.Navigation("Skills");
            });
    }
}
