using Microsoft.EntityFrameworkCore;
using WashFlow.Models;

namespace WashFlow.Tests;

public class SchedulerTests : IDisposable
{
    readonly Store db = new(new DbContextOptionsBuilder<Store>().UseSqlite("Data Source=:memory:").Options);
    readonly Scheduler scheduler;
    readonly DateTime day = Shop.Now.Date.AddDays(1);
    readonly Package package = Package.Menu[1];

    public SchedulerTests()
    {
        db.Database.OpenConnection();
        db.Database.EnsureCreated();
        db.Packages.Add(package);
        db.SaveChanges();
        scheduler = new Scheduler(db);
    }

    public void Dispose() => db.Dispose();

    RequestForm Request(string plate, int minute = 480) => new()
    {
        Plate = plate,
        Day = day,
        Minute = minute,
        PackageId = package.Id,
        Car = "Sedan",
        Phone = "0821234567"
    };

    [Fact]
    public async Task OpeningAndClosingRespectPackageLength()
    {
        var slots = await scheduler.Free(day, 120);
        Assert.Equal(480, slots.Keys.Min());
        Assert.Equal(960, slots.Keys.Max());
        Assert.Empty(await scheduler.Free(day.AddDays(-2), 20));
        Assert.Empty(await scheduler.Free(day.AddDays(Shop.Days), 20));
    }

    [Fact]
    public async Task FullBaysExcludePartialOverlapsButAllowBackToBackBookings()
    {
        for (int n = 1; n <= Shop.Bays; n++)
            Assert.Null(await scheduler.Save(Request("CAR" + n), new Booking(), package));
        Assert.NotNull(await scheduler.Save(Request("NEW", 510), new Booking(), package));
        Assert.Null(await scheduler.Save(Request("NEW", 525), new Booking(), package));
    }

    [Fact]
    public async Task SamePlateCannotUseTwoBaysAtOnce()
    {
        Assert.Null(await scheduler.Save(Request("abc-123"), new Booking(), package));
        Assert.NotNull(await scheduler.Save(Request("ABC 123", 495), new Booking(), package));
        Assert.Single(db.Bookings);
    }

    [Fact]
    public async Task StaleRescheduleRollsBackAndPreservesOriginalReservation()
    {
        var booking = new Booking();
        Assert.Null(await scheduler.Save(Request("ABC123"), booking, package));
        db.ChangeTracker.Clear();
        var stale = Request("ABC123", 540);
        stale.Revision = 0;
        Assert.NotNull(await scheduler.Save(stale, await db.Bookings.SingleAsync(), package));
        Assert.Equal(day.AddHours(8), await db.Reservations.MinAsync(r => r.At));
        Assert.Equal(9, await db.Reservations.CountAsync());
    }

    [Fact]
    public async Task DatabaseRejectsConcurrentBayClaims()
    {
        Assert.Null(await scheduler.Save(Request("CAR1"), new Booking(), package));
        db.Bookings.Add(new Booking { Blocks = [new Reservation { Plate = "CAR2", At = day.AddHours(8), Bay = 1 }] });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public void SqlServerModelIncludesCollisionConstraints()
    {
        using var sql = new Store(new DbContextOptionsBuilder<Store>().UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=WashFlow").Options);
        var script = sql.Database.GenerateCreateScript();
        Assert.Contains("CREATE UNIQUE INDEX [IX_Reservations_At_Bay]", script);
        Assert.Contains("CREATE UNIQUE INDEX [IX_Reservations_At_Plate]", script);
    }
}
