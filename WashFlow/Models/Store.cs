using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace WashFlow.Models;

public static class Shop
{
    public const int Bays = 3;
    public const int Days = 30;
    static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("South Africa Standard Time");
    public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zone);
    public static string Money(decimal amount) => "R" + amount.ToString(amount == decimal.Truncate(amount) ? "#,0" : "#,0.00", System.Globalization.CultureInfo.InvariantCulture);
    public static readonly string[] Steps = ["Booked", "Checked in", "Washing", "Drying", "Quality check", "Ready for collection", "Collected"];
    public static readonly string[] Roles = ["Employee", "Receptionist", "Manager", "Owner"];
    public static readonly string[] Methods = ["Cash", "Card", "EFT"];
    public const string Team = "Owner,Manager,Receptionist,Employee";
    public const string Desk = "Owner,Manager,Receptionist";
    public const string Management = "Owner,Manager";
}

public class Member : IdentityUser
{
    [MaxLength(80)] public string FullName { get; set; } = "";
}

public class Package
{
    public int Id { get; set; }
    [MaxLength(60)] public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Icon { get; set; } = "";
    public int Minutes { get; set; }
    public decimal Price { get; set; }
    public static Package[] Menu => [
        new() { Name="Exterior Wash", Icon="droplet", Minutes=20, Price=70, Description="Foam wash, wheel clean and a hand-dried finish." },
        new() { Name="Full House", Icon="car-front", Minutes=45, Price=150, Description="Exterior wash, interior vacuum, dash care and tyre shine." },
        new() { Name="Wash & Polish", Icon="stars", Minutes=60, Price=250, Description="A thorough exterior wash and a protective hand polish." },
        new() { Name="Interior Cleaning", Icon="water", Minutes=25, Price=80, Description="Vacuumed seats and carpets, clean glass and a fresh dashboard." },
        new() { Name="Engine Cleaning", Icon="speedometer2", Minutes=30, Price=120, Description="Careful degreasing and detailing of the engine bay." },
        new() { Name="Premium Valet", Icon="shield-check", Minutes=120, Price=650, Description="Deep interior clean, upholstery care, exterior wash and polish." }
    ];
}

public class Booking
{
    public int Id { get; set; }
    public string? CustomerId { get; set; }
    [MaxLength(80)] public string Customer { get; set; } = "";
    [MaxLength(24)] public string Phone { get; set; } = "";
    [MaxLength(60)] public string Car { get; set; } = "";
    [MaxLength(16)] public string Plate { get; set; } = "";
    public int PackageId { get; set; }
    public string Service { get; set; } = "";
    public int Minutes { get; set; }
    public decimal Price { get; set; }
    public DateTime Start { get; set; }
    public int Bay { get; set; }
    public int Stage { get; set; }
    public bool Cancelled { get; set; }
    public string Status => Cancelled ? "Cancelled" : Shop.Steps[Stage];
    public string Reference => $"WF-{Id:00000}";
    public string? StaffId { get; set; }
    public string? Payment { get; set; }
    public DateTime? PaidAt { get; set; }
    [ConcurrencyCheck] public int Revision { get; set; }
    public List<Reservation> Blocks { get; set; } = [];
}

// A unique row per five minutes makes overlap checks atomic across app instances.
public class Reservation
{
    public int BookingId { get; set; }
    public DateTime At { get; set; }
    public int Bay { get; set; }
    [MaxLength(16)] public string Plate { get; set; } = "";
}

public class Expense
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    [Required, MaxLength(100)] public string Item { get; set; } = "";
    [Range(typeof(decimal), "0.01", "9999999")] public decimal Amount { get; set; }
}

public class Supply
{
    public int Id { get; set; }
    [Required, MaxLength(60)] public string Name { get; set; } = "";
    [Range(0, 1000000)] public int Quantity { get; set; }
    [Range(0, 1000000)] public int Minimum { get; set; }
    [ConcurrencyCheck] public int Revision { get; set; }
}

public class Store(DbContextOptions<Store> options) : IdentityDbContext<Member>(options)
{
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Package> Packages => Set<Package>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Supply> Supplies => Set<Supply>();
    public DbSet<Expense> Expenses => Set<Expense>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<Reservation>().HasKey(r => new { r.BookingId, r.At });
        model.Entity<Reservation>().HasIndex(r => new { r.At, r.Bay }).IsUnique();
        model.Entity<Reservation>().HasIndex(r => new { r.At, r.Plate }).IsUnique();
        model.Entity<Vehicle>().HasIndex(v => new { v.MemberId, v.Plate }).IsUnique();
        model.Entity<Booking>().HasIndex(b => b.Bay).IsUnique().HasFilter("[Stage] >= 1 AND [Stage] <= 4");
        model.Entity<Booking>().HasIndex(b => b.Start);
        model.Entity<Booking>().HasIndex(b => b.CustomerId);
        model.Entity<Booking>().Property(b => b.Price).HasPrecision(12, 2);
        model.Entity<Package>().Property(b => b.Price).HasPrecision(12, 2);
        model.Entity<Expense>().Property(b => b.Amount).HasPrecision(12, 2);
    }
}
