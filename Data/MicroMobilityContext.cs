using System.Text.RegularExpressions;
using MicroMobility.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MicroMobility.Web.Data;

/// <summary>
/// Контекст БД micromobility_sharing_v2 (Database First: класи відповідають фактичній схемі з SQL-дампу).
/// Назви колонок отримуються з назв властивостей у snake_case. Міграції та EnsureCreated НЕ використовуються.
/// </summary>
public class MicroMobilityContext : DbContext
{
    public MicroMobilityContext(DbContextOptions<MicroMobilityContext> options) : base(options) { }

    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<VehicleType> VehicleTypes => Set<VehicleType>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Tariff> Tariffs => Set<Tariff>();
    public DbSet<Zone> Zones => Set<Zone>();
    public DbSet<Trip> Trips => Set<Trip>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Maintenance> Maintenances => Set<Maintenance>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    private static string Snake(string s) => Regex.Replace(s, "(?<!^)([A-Z])", "_$1").ToLowerInvariant();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Role>(e => { e.ToTable("ROLE"); e.HasKey(x => x.RoleId); });
        b.Entity<User>(e =>
        {
            e.ToTable("USER"); e.HasKey(x => x.UserId);
            e.HasOne(x => x.Role).WithMany(r => r.Users).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<VehicleType>(e => { e.ToTable("VEHICLE_TYPE"); e.HasKey(x => x.TypeId); });
        b.Entity<Vehicle>(e =>
        {
            e.ToTable("VEHICLE"); e.HasKey(x => x.VehicleId);
            e.Property(x => x.Latitude).HasColumnType("decimal(9,6)");
            e.Property(x => x.Longitude).HasColumnType("decimal(9,6)");
            e.HasOne(x => x.VehicleType).WithMany(t => t.Vehicles).HasForeignKey(x => x.TypeId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Booking>(e =>
        {
            e.ToTable("BOOKING"); e.HasKey(x => x.BookingId);
            e.HasOne(x => x.User).WithMany(u => u.Bookings).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Vehicle).WithMany(v => v.Bookings).HasForeignKey(x => x.VehicleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.CancelledBy).WithMany().HasForeignKey(x => x.CancelledByUserId).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Tariff>(e =>
        {
            e.ToTable("TARIFF"); e.HasKey(x => x.TariffId);
            e.Property(x => x.StartPrice).HasColumnType("decimal(10,2)");
            e.Property(x => x.PricePerUnit).HasColumnType("decimal(10,2)");
        });
        b.Entity<Zone>(e => { e.ToTable("ZONE"); e.HasKey(x => x.ZoneId); });
        b.Entity<Trip>(e =>
        {
            e.ToTable("TRIP"); e.HasKey(x => x.TripId);
            e.Property(x => x.StartLatitude).HasColumnType("decimal(9,6)");
            e.Property(x => x.StartLongitude).HasColumnType("decimal(9,6)");
            e.Property(x => x.EndLatitude).HasColumnType("decimal(9,6)");
            e.Property(x => x.EndLongitude).HasColumnType("decimal(9,6)");
            e.Property(x => x.TotalCost).HasColumnType("decimal(10,2)");
            e.HasOne(x => x.Booking).WithOne(bk => bk.Trip).HasForeignKey<Trip>(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Tariff).WithMany(t => t.Trips).HasForeignKey(x => x.TariffId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.StartZone).WithMany().HasForeignKey(x => x.StartZoneId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.EndZone).WithMany().HasForeignKey(x => x.EndZoneId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.EndedBy).WithMany().HasForeignKey(x => x.EndedByUserId).IsRequired(false).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Payment>(e =>
        {
            e.ToTable("PAYMENT"); e.HasKey(x => x.PaymentId);
            e.Property(x => x.Amount).HasColumnType("decimal(10,2)");
            e.HasOne(x => x.Trip).WithMany(t => t.Payments).HasForeignKey(x => x.TripId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Maintenance>(e =>
        {
            e.ToTable("MAINTENANCE"); e.HasKey(x => x.MaintenanceId);
            e.HasOne(x => x.Vehicle).WithMany(v => v.Maintenances).HasForeignKey(x => x.VehicleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.User).WithMany(u => u.Maintenances).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<AuditLog>(e =>
        {
            e.ToTable("AUDIT_LOG"); e.HasKey(x => x.AuditId);
            e.HasOne(x => x.User).WithMany(u => u.AuditLogs).HasForeignKey(x => x.UserId).IsRequired(false).OnDelete(DeleteBehavior.SetNull);
        });

        foreach (var et in b.Model.GetEntityTypes())
            foreach (var p in et.GetProperties())
                p.SetColumnName(Snake(p.Name));
    }
}
