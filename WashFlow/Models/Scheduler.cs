using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace WashFlow.Models;

public class RequestForm
{
    public int Id { get; set; }
    public bool SaveVehicle { get; set; }
    public int Revision { get; set; }
    public int PackageId { get; set; }
    public DateTime Day { get; set; }
    [Required] public int? Minute { get; set; }
    [Required, MaxLength(60)] public string Car { get; set; } = "";
    [Required, RegularExpression(@"[a-zA-Z0-9 -]{2,16}", ErrorMessage = "Use 2–16 letters, numbers, spaces or hyphens for the registration.")]
    public string Plate { get; set; } = "";
    [Required, RegularExpression(@"\+?[0-9]{9,15}", ErrorMessage = "Enter 9–15 digits, optionally starting with +.")]
    public string Phone { get; set; } = "";
    [MaxLength(80)] public string? WalkIn { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public List<Package> Packages { get; set; } = [];
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public List<int> Slots { get; set; } = [];
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public List<Vehicle> Vehicles { get; set; } = [];
}

public class Scheduler(Store db)
{
    public async Task<Dictionary<int, int>> Free(DateTime day, int minutes, int except = 0)
    {
        var now = Shop.Now;
        var result = new Dictionary<int, int>();
        if (day != day.Date || day < now.Date || day > now.Date.AddDays(Shop.Days)) return result;
        var busy = await db.Reservations.Where(r => r.At >= day && r.At < day.AddDays(1) && r.BookingId != except).ToListAsync();
        for (var m = 480; m + minutes <= 1080; m += 15)
        {
            var start = day.AddMinutes(m);
            if (start <= now) continue;
            var bay = Enumerable.Range(1, Shop.Bays).FirstOrDefault(n =>
                !busy.Any(r => r.Bay == n && r.At >= start && r.At < start.AddMinutes(minutes)));
            if (bay != 0) result[m] = bay;
        }
        return result;
    }

    public async Task<string?> Save(RequestForm form, Booking booking, Package package)
    {
        var free = await Free(form.Day, package.Minutes, booking.Id);
        if (!free.TryGetValue(form.Minute ?? -1, out var bay)) return "Choose an available future time.";
        var plate = Vehicle.Normalize(form.Plate);
        if (plate.Length < 2) return "Enter a valid registration.";
        var start = form.Day.AddMinutes(form.Minute!.Value);
        if (await db.Reservations.AnyAsync(r => r.Plate == plate && r.BookingId != booking.Id &&
            r.At >= start && r.At < start.AddMinutes(package.Minutes)))
            return "This vehicle already has a booking at that time.";

        await using var transaction = await db.Database.BeginTransactionAsync();
        if (booking.Id != 0)
        {
            await db.Reservations.Where(r => r.BookingId == booking.Id).ExecuteDeleteAsync();
            db.Entry(booking).Property(b => b.Revision).OriginalValue = form.Revision;
        }
        else db.Bookings.Add(booking);
        if (form.SaveVehicle && booking.CustomerId != null)
        {
            var vehicle = await db.Vehicles.SingleOrDefaultAsync(v => v.MemberId == booking.CustomerId && v.Plate == plate);
            if (vehicle == null) db.Vehicles.Add(new Vehicle { MemberId = booking.CustomerId, Car = form.Car.Trim(), Plate = plate, Phone = form.Phone });
            else { vehicle.Car = form.Car.Trim(); vehicle.Phone = form.Phone; }
        }
        booking.Revision++;
        booking.Start = start;
        booking.Plate = plate;
        booking.Car = form.Car.Trim();
        booking.Phone = form.Phone;
        booking.Bay = bay;
        booking.Price = package.Price;
        booking.Service = package.Name;
        booking.PackageId = package.Id;
        booking.Minutes = package.Minutes;
        for (int offset = 0; offset < package.Minutes; offset += 5)
            booking.Blocks.Add(new Reservation { At = start.AddMinutes(offset), Bay = bay, Plate = plate });
        try
        {
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return null;
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            db.ChangeTracker.Clear();
            return "The booking or availability changed. Refresh and try again.";
        }
    }
}
