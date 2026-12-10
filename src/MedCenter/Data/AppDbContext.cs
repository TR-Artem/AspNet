using MedCenter.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MedCenter.Data;

/// <summary>
/// Контекст базы данных. Наследуется от IdentityDbContext, поэтому
/// таблицы пользователей и ролей создаются вместе с таблицами предметной области.
/// </summary>
public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Specialty> Specialties => Set<Specialty>();
    public DbSet<DoctorProfile> DoctorProfiles => Set<DoctorProfile>();
    public DbSet<DoctorSpecialty> DoctorSpecialties => Set<DoctorSpecialty>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Schedule> Schedules => Set<Schedule>();
    public DbSet<TimeSlot> TimeSlots => Set<TimeSlot>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<MedicalService> MedicalServices => Set<MedicalService>();
    public DbSet<AppointmentService> AppointmentServices => Set<AppointmentService>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // ── Пользователь ────────────────────────────────────────────────────
        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.FullName).HasMaxLength(120).IsRequired();
            entity.Property(u => u.Phone).HasMaxLength(20);
            entity.HasIndex(u => u.Email);
        });

        // ── Специальности ───────────────────────────────────────────────────
        builder.Entity<Specialty>(entity =>
        {
            entity.Property(s => s.Name).HasMaxLength(100).IsRequired();
            entity.Property(s => s.Description).HasMaxLength(500);
            entity.HasIndex(s => s.Name).IsUnique();
        });

        // ── Кабинеты ────────────────────────────────────────────────────────
        builder.Entity<Room>(entity =>
        {
            entity.Property(r => r.Number).HasMaxLength(10).IsRequired();
            entity.Property(r => r.Name).HasMaxLength(100);
            entity.HasIndex(r => r.Number).IsUnique();
        });

        // ── Профиль врача ───────────────────────────────────────────────────
        builder.Entity<DoctorProfile>(entity =>
        {
            entity.Property(d => d.Bio).HasMaxLength(1000);

            // 1:1 с пользователем, каскадное удаление задаётся через Fluent API
            entity.HasOne(d => d.User)
                .WithOne(u => u.DoctorProfile)
                .HasForeignKey<DoctorProfile>(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(d => d.UserId).IsUnique();
        });

        // ── M:N «врач — специальность» с составным первичным ключом ─────────
        builder.Entity<DoctorSpecialty>(entity =>
        {
            entity.HasKey(ds => new { ds.DoctorProfileId, ds.SpecialtyId });

            entity.HasOne(ds => ds.DoctorProfile)
                .WithMany(d => d.Specialties)
                .HasForeignKey(ds => ds.DoctorProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(ds => ds.Specialty)
                .WithMany(s => s.Doctors)
                .HasForeignKey(ds => ds.SpecialtyId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ── Расписание ──────────────────────────────────────────────────────
        builder.Entity<Schedule>(entity =>
        {
            entity.HasOne(s => s.DoctorProfile)
                .WithMany(d => d.Schedules)
                .HasForeignKey(s => s.DoctorProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(s => s.Room)
                .WithMany(r => r.Schedules)
                .HasForeignKey(s => s.RoomId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(s => new { s.DoctorProfileId, s.Date }).IsUnique();
        });

        // ── Слоты ───────────────────────────────────────────────────────────
        builder.Entity<TimeSlot>(entity =>
        {
            entity.HasOne(t => t.Schedule)
                .WithMany(s => s.Slots)
                .HasForeignKey(t => t.ScheduleId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(t => t.DoctorProfile)
                .WithMany(d => d.TimeSlots)
                .HasForeignKey(t => t.DoctorProfileId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(t => t.Room)
                .WithMany(r => r.TimeSlots)
                .HasForeignKey(t => t.RoomId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(t => new { t.DoctorProfileId, t.StartAt }).IsUnique();
            entity.HasIndex(t => new { t.DoctorProfileId, t.StartAt, t.IsBooked });
        });

        // ── Записи ──────────────────────────────────────────────────────────
        builder.Entity<Appointment>(entity =>
        {
            entity.Property(a => a.Complaint).HasMaxLength(1000);

            entity.HasOne(a => a.Patient)
                .WithMany(u => u.Appointments)
                .HasForeignKey(a => a.PatientId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(a => a.TimeSlot)
                .WithMany(t => t.Appointments)
                .HasForeignKey(a => a.TimeSlotId)
                .OnDelete(DeleteBehavior.Cascade);

            // Защита от гонки: на один слот может быть только одна активная запись.
            // Отменённые/завершённые записи остаются в истории и не попадают в индекс.
            entity.HasIndex(a => a.TimeSlotId)
                .IsUnique()
                .HasFilter("\"Status\" IN (0, 1)")
                .HasDatabaseName("IX_Appointments_ActiveSlot");

            // Индекс для фильтрации по статусу
            entity.HasIndex(a => a.Status);
            // Индекс для сортировки списков по дате создания
            entity.HasIndex(a => a.CreatedAt);
            entity.HasIndex(a => new { a.PatientId, a.CreatedAt });
        });

        // ── Услуги и M:N «запись — услуга» ──────────────────────────────────
        builder.Entity<MedicalService>(entity =>
        {
            entity.Property(m => m.Name).HasMaxLength(120).IsRequired();

            // Точность decimal задаётся через Fluent API, а не атрибутом
            entity.Property(m => m.Price).HasPrecision(10, 2);

            entity.HasIndex(m => m.Name).IsUnique();
        });

        builder.Entity<AppointmentService>(entity =>
        {
            entity.HasKey(x => new { x.AppointmentId, x.MedicalServiceId });

            entity.Property(x => x.UnitPrice).HasPrecision(10, 2);

            entity.HasOne(x => x.Appointment)
                .WithMany(a => a.Services)
                .HasForeignKey(x => x.AppointmentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.MedicalService)
                .WithMany(m => m.Appointments)
                .HasForeignKey(x => x.MedicalServiceId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
