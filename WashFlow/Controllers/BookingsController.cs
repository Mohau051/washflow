using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WashFlow.Models;

namespace WashFlow.Controllers;

[Authorize]
public class BookingsController(Store db, UserManager<Member> users, Scheduler scheduler) : Controller
{
    string Me => users.GetUserId(User)!;
    bool Desk => Shop.Desk.Split(',').Any(User.IsInRole);
    IQueryable<Booking> Mine => db.Bookings.Where(b => b.CustomerId == Me);
    IQueryable<Booking> Accessible => Desk ? db.Bookings : Mine;

    public async Task<IActionResult> Index() =>
        View(await Mine.OrderBy(b => b.Cancelled || b.Stage == 6).ThenByDescending(b => b.Start).ToListAsync());

    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> Book(int packageId = 0, int id = 0, bool walkIn = false, DateTime? day = null, int? minute = null)
    {
        if (walkIn && !Desk) return Forbid();
        var today = Shop.Now.Date;
        var form = new RequestForm { Day = today, PackageId = packageId };
        if (id != 0)
        {
            if (User.Identity?.IsAuthenticated != true) return Challenge();
            var b = await Accessible.SingleOrDefaultAsync(x => x.Id == id);
            if (b == null || b.Cancelled || b.Stage != 0 || b.Payment != null) return NotFound();
            form = new RequestForm
            {
                Id = id,
                Revision = b.Revision,
                PackageId = b.PackageId,
                Day = b.Start.Date,
                Minute = (int)b.Start.TimeOfDay.TotalMinutes,
                Phone = b.Phone,
                Car = b.Car,
                Plate = b.Plate
            };
        }
        else if (day >= today && day <= today.AddDays(Shop.Days)) { form.Day = day.Value.Date; form.Minute = minute; }
        else if (Shop.Now.TimeOfDay >= TimeSpan.FromHours(16)) form.Day = today.AddDays(1);
        return await Form(form, walkIn);
    }

    async Task<IActionResult> Form(RequestForm form, bool walkIn)
    {
        ViewBag.WalkIn = walkIn;
        form.Packages = await db.Packages.OrderBy(p => p.Id).ToListAsync();
        var package = form.Packages.FirstOrDefault(p => p.Id == form.PackageId) ?? form.Packages.First();
        form.PackageId = package.Id;
        form.Slots = (await scheduler.Free(form.Day, package.Minutes, form.Id)).Keys.ToList();
        if (!walkIn && User.Identity?.IsAuthenticated == true)
            form.Vehicles = await db.Vehicles.Where(v => v.MemberId == Me).OrderBy(v => v.Car).ToListAsync();
        return View("Book", form);
    }

    [AllowAnonymous, HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Slots(DateTime day, int packageId, int id = 0)
    {
        var package = await db.Packages.FindAsync(packageId);
        if (package == null) return BadRequest();
        if (id != 0 && (User.Identity?.IsAuthenticated != true || !await Accessible.AnyAsync(b => b.Id == id))) return NotFound();
        return Json((await scheduler.Free(day, package.Minutes, id)).Keys);
    }

    [HttpPost]
    public async Task<IActionResult> Book(RequestForm form, bool counter = false)
    {
        if (counter && !Desk) return Forbid();
        var package = await db.Packages.FindAsync(form.PackageId);
        if (package == null) return BadRequest();
        if (counter && string.IsNullOrWhiteSpace(form.WalkIn)) ModelState.AddModelError("", "Enter the customer's name.");
        if (!ModelState.IsValid) return await Form(form, counter);
        Booking booking;
        if (form.Id == 0)
            booking = new Booking { CustomerId = counter ? null : Me, Customer = counter ? form.WalkIn! : (await users.GetUserAsync(User))!.FullName };
        else
        {
            var existing = await Accessible.SingleOrDefaultAsync(b => b.Id == form.Id);
            if (existing == null || existing.Cancelled || existing.Stage != 0 || existing.Payment != null) return NotFound();
            booking = existing;
        }
        if (booking.CustomerId != Me) form.SaveVehicle = false;
        var error = await scheduler.Save(form, booking, package);
        if (error != null)
        {
            ModelState.AddModelError("", error);
            return await Form(form, counter);
        }
        TempData["Notice"] = "Booking " + booking.Reference + " confirmed.";
        return booking.CustomerId == Me ? RedirectToAction(nameof(Index)) :
            RedirectToAction("Index", "Staff", new { day = booking.Start.ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id, int revision)
    {
        var b = await Accessible.Include(x => x.Blocks).SingleOrDefaultAsync(x => x.Id == id);
        if (b == null) return NotFound();
        if (b.Cancelled || b.Stage != 0 || b.Payment != null || b.Revision != revision)
            return Conflict("Booking changed. Refresh before cancelling.");
        b.Revision++;
        b.Cancelled = true;
        b.Blocks.Clear();
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Conflict("Refresh the booking and try again."); }
        TempData["Notice"] = "Booking cancelled.";
        return b.CustomerId == Me ? RedirectToAction(nameof(Index)) : RedirectToAction("Index", "Staff", new { day = b.Start.ToString("yyyy-MM-dd") });
    }

    public async Task<IActionResult> Garage() =>
        View(await db.Vehicles.Where(v => v.MemberId == Me).OrderBy(v => v.Car).ToListAsync());

    [HttpPost]
    public async Task<IActionResult> VehicleDetails([Bind("Id,Car,Plate,Phone")] Vehicle input)
    {
        if (!ModelState.IsValid || Vehicle.Normalize(input.Plate).Length < 2)
        {
            TempData["Notice"] = "Check your vehicle, registration and contact number.";
            return RedirectToAction(nameof(Garage));
        }
        var vehicle = input.Id == 0 ? new Vehicle { MemberId = Me } :
            await db.Vehicles.SingleOrDefaultAsync(v => v.Id == input.Id && v.MemberId == Me);
        if (vehicle == null) return NotFound();
        if (input.Id == 0) db.Vehicles.Add(vehicle);
        vehicle.Car = input.Car.Trim();
        vehicle.Plate = Vehicle.Normalize(input.Plate);
        vehicle.Phone = input.Phone;
        try { await db.SaveChangesAsync(); TempData["Notice"] = "Vehicle saved."; }
        catch (DbUpdateException) { TempData["Notice"] = "Could not save. Check for a duplicate registration."; }
        return RedirectToAction(nameof(Garage));
    }

    [HttpPost]
    public async Task<IActionResult> RemoveVehicle(int id)
    {
        await db.Vehicles.Where(v => v.Id == id && v.MemberId == Me).ExecuteDeleteAsync();
        return RedirectToAction(nameof(Garage));
    }

    public async Task<IActionResult> Receipt(int id)
    {
        var booking = await Accessible.SingleOrDefaultAsync(b => b.Id == id && b.Payment != null);
        return booking == null ? NotFound() : View(booking);
    }

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Progress() =>
        Json(await Mine.Select(b => new { b.Id, b.Revision }).OrderBy(b => b.Id).ToListAsync());
}
