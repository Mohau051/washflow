using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WashFlow.Models;

namespace WashFlow.Controllers;

public class HomeController(Store db) : Controller
{
    public async Task<IActionResult> Index() =>
        View(await db.Packages.AsNoTracking().OrderBy(p => p.Id).ToListAsync());
}
