using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WashFlow.Models;

namespace WashFlow.Controllers;

[Authorize(Roles = Shop.Team)]
public class StaffController(Store db, UserManager<Member> users) : Controller
{
    async Task<List<Member>> Crew()
    {
        var result = new List<Member>();
        foreach (var role in Shop.Roles) result.AddRange(await users.GetUsersInRoleAsync(role));
        return result;
    }

    public async Task<IActionResult> Index(DateTime? day)
    {
        var date = day?.Date ?? Shop.Now.Date;
        if (date >= DateTime.MaxValue.Date) return BadRequest();
        ViewBag.Day = date;
        ViewBag.Crew = await Crew();
        return View(await db.Bookings.Where(b => b.Start >= date && b.Start < date.AddDays(1))
            .OrderBy(b => b.Cancelled).ThenBy(b => b.Start).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Update(int id, int revision, string actionName, string? staffId, string? method)
    {
        var b = await db.Bookings.FindAsync(id);
        if (b == null || b.Cancelled) return NotFound();
        if (revision != b.Revision) return Conflict("The booking has changed. Refresh the schedule.");
        var desk = Shop.Desk.Split(',').Any(User.IsInRole);
        switch (actionName)
        {
            case "assign" when desk && b.Stage < 6:
                if (staffId != null && !(await Crew()).Any(m => m.Id == staffId)) return BadRequest();
                b.StaffId = staffId;
                break;
            case "next" when b.Stage < 6:
                if (!desk && b.StaffId != users.GetUserId(User)) return Forbid();
                if (b.Stage == 5 && b.Payment == null) TempData["Notice"] = "Record payment before collection.";
                else if (b.Start.Date != Shop.Now.Date && b.Stage == 0) TempData["Notice"] = "Check-in is available on the booking date.";
                else if (b.Stage == 0 && await db.Bookings.AnyAsync(other => other.Bay == b.Bay && other.Stage > 0 && other.Stage < 5))
                    TempData["Notice"] = "That bay is still in use.";
                else b.Stage++;
                break;
            case "pay" when desk && b.Payment == null && b.Stage > 0:
                if (method == null || !Shop.Methods.Contains(method)) return BadRequest();
                b.Payment = method;
                b.PaidAt = Shop.Now;
                break;
            default: return BadRequest();
        }
        b.Revision++;
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Conflict("The booking or bay changed. Refresh the schedule."); }
        return RedirectToAction(nameof(Index), new { day = b.Start.ToString("yyyy-MM-dd") });
    }

    [Authorize(Roles = Shop.Management)]
    public async Task<IActionResult> Manage()
    {
        ViewBag.Crew = await Crew();
        ViewBag.Packages = await db.Packages.OrderBy(p => p.Id).ToListAsync();
        return View(await db.Supplies.OrderBy(s => s.Name).ToListAsync());
    }

    [HttpPost, Authorize(Roles = "Owner")]
    public async Task<IActionResult> Role(string email, string role)
    {
        if (!ModelState.IsValid || !(Shop.Roles.Take(3).Contains(role) || role == "Customer")) return BadRequest();
        var member = await users.FindByEmailAsync(email);
        if (member == null || await users.IsInRoleAsync(member, "Owner"))
            TempData["Notice"] = "Choose an existing account other than the owner.";
        else
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            var old = await users.GetRolesAsync(member);
            if (!(await users.RemoveFromRolesAsync(member, old)).Succeeded ||
                (role != "Customer" && !(await users.AddToRoleAsync(member, role)).Succeeded) ||
                !(await users.UpdateSecurityStampAsync(member)).Succeeded)
                return Conflict("Could not change access. Please retry.");
            await tx.CommitAsync();
            TempData["Notice"] = "Access updated. Ask the user to sign in again.";
        }
        return RedirectToAction(nameof(Manage));
    }

    [HttpPost, Authorize(Roles = Shop.Management)]
    public async Task<IActionResult> Stock(Supply input)
    {
        if (!ModelState.IsValid) return BadRequest();
        if (input.Id == 0) db.Supplies.Add(input);
        else
        {
            var item = await db.Supplies.FindAsync(input.Id);
            if (item == null) return NotFound();
            if (item.Revision != input.Revision) return Conflict("Stock changed. Refresh before editing.");
            item.Name = input.Name;
            item.Quantity = input.Quantity;
            item.Minimum = input.Minimum;
            item.Revision++;
        }
        await db.SaveChangesAsync();
        TempData["Notice"] = "Stock saved.";
        return RedirectToAction(nameof(Manage));
    }

    [HttpPost, Authorize(Roles = Shop.Management)]
    public async Task<IActionResult> Price(int id, decimal price, int minutes)
    {
        if (!ModelState.IsValid || price <= 0 || price > 100000 || price != decimal.Round(price, 2) ||
            minutes < 5 || minutes > 240 || minutes % 5 != 0) return BadRequest();
        var p = await db.Packages.FindAsync(id);
        if (p == null) return NotFound();
        p.Price = price;
        p.Minutes = minutes;
        await db.SaveChangesAsync();
        TempData["Notice"] = "Service updated for new and rescheduled bookings.";
        return RedirectToAction(nameof(Manage));
    }

    [Authorize(Roles = Shop.Management)]
    public async Task<IActionResult> Finance(DateTime? day, bool monthly = false)
    {
        var date = day?.Date ?? Shop.Now.Date;
        if (date >= DateTime.MaxValue.Date) return BadRequest();
        ViewBag.Day = date;
        if (date > Shop.Now.Date) return BadRequest();
        var start = monthly ? new DateTime(date.Year, date.Month, 1) : date;
        var end = monthly ? start.AddMonths(1) : start.AddDays(1);
        ViewBag.Monthly = monthly;
        ViewBag.Expenses = await db.Expenses.Where(e => e.Date >= start && e.Date < end).OrderByDescending(e => e.Date).ToListAsync();
        return View(await db.Bookings.Where(b => b.PaidAt >= start && b.PaidAt < end).OrderByDescending(b => b.PaidAt).ToListAsync());
    }

    [HttpPost, Authorize(Roles = Shop.Management)]
    public async Task<IActionResult> Cost([Bind("Item,Amount,Date")] Expense expense)
    {
        if (!ModelState.IsValid || expense.Date == default || expense.Date > Shop.Now.Date ||
            expense.Amount != decimal.Round(expense.Amount, 2)) return BadRequest();
        expense.Date = expense.Date.Date;
        db.Expenses.Add(expense);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Finance), new { day = expense.Date.ToString("yyyy-MM-dd") });
    }
}
