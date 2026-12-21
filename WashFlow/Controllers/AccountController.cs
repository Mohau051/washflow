using System.ComponentModel.DataAnnotations;
using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WashFlow.Models;

namespace WashFlow.Controllers;

public class Credentials
{
    [MaxLength(80)] public string? Name { get; set; }
    [Required, EmailAddress, MaxLength(200)] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    public string? ReturnUrl { get; set; }
}

public class AccountController(UserManager<Member> users, SignInManager<Member> auth,
    IWebHostEnvironment env, Store db) : Controller
{
    bool Local => env.IsDevelopment() && Request.HttpContext.Connection.RemoteIpAddress is IPAddress ip && IPAddress.IsLoopback(ip);
    async Task<bool> CanSetup() => Local && !(await users.GetUsersInRoleAsync("Owner")).Any();

    [HttpGet]
    public async Task<IActionResult> Login(string? returnUrl)
    {
        ViewBag.Setup = await CanSetup();
        return View("Form", new Credentials { ReturnUrl = returnUrl });
    }

    [HttpPost]
    public async Task<IActionResult> Login(Credentials input)
    {
        if (ModelState.IsValid)
        {
            var result = await auth.PasswordSignInAsync(input.Email, input.Password, false, true);
            if (result.Succeeded) return Next(input);
            ModelState.AddModelError("", "Sign-in failed. Check your details or try again later.");
        }
        ViewBag.Setup = await CanSetup();
        return View("Form", input);
    }

    IActionResult Next(Credentials input) => Url.IsLocalUrl(input.ReturnUrl)
        ? LocalRedirect(input.ReturnUrl!) : RedirectToAction("Index", "Bookings");

    [HttpGet]
    public IActionResult Register(string? returnUrl) => View("Form", new Credentials { ReturnUrl = returnUrl });

    [HttpPost]
    public Task<IActionResult> Register(Credentials input) => Create(input, false);

    [HttpGet]
    public async Task<IActionResult> Setup() => await CanSetup() ? View("Form", new Credentials()) : NotFound();

    [HttpPost]
    public async Task<IActionResult> Setup(Credentials input)
    {
        if (!await CanSetup()) return NotFound();
        return await Create(input, true);
    }

    async Task<IActionResult> Create(Credentials input, bool owner)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) ModelState.AddModelError("", "Enter your name.");
        if (!ModelState.IsValid) return View("Form", input);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        if (owner && !await CanSetup()) return NotFound();
        var member = new Member { FullName = input.Name!, UserName = input.Email, Email = input.Email };
        var result = await users.CreateAsync(member, input.Password);
        if (result.Succeeded && owner) result = await users.AddToRoleAsync(member, "Owner");
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
            return View("Form", input);
        }
        await tx.CommitAsync();
        await auth.SignInAsync(member, false);
        return owner ? RedirectToAction("Index", "Staff") : Next(input);
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await auth.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    public IActionResult Denied() => StatusCode(403, "This page requires staff access.");
}
