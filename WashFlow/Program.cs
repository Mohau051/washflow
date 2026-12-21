using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WashFlow.Models;

var builder = WebApplication.CreateBuilder(args);
var provider = builder.Configuration["DatabaseProvider"] ?? (OperatingSystem.IsWindows() ? "SqlServer" : "Sqlite");
var connection = builder.Configuration.GetConnectionString(provider) ?? throw new InvalidOperationException("Missing connection string.");
builder.Services.AddDbContext<Store>(options =>
{
    if (provider == "SqlServer") options.UseSqlServer(connection);
    else if (provider == "Sqlite") options.UseSqlite(connection);
    else throw new InvalidOperationException("Choose SqlServer or Sqlite.");
});
builder.Services.AddIdentity<Member, IdentityRole>(o =>
{
    o.User.RequireUniqueEmail = true;
    o.Password.RequiredLength = 8;
    o.Lockout.MaxFailedAccessAttempts = 5;
}).AddEntityFrameworkStores<Store>().AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/Denied";
});
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
builder.Services.AddControllersWithViews(o => o.Filters.Add<AutoValidateAntiforgeryTokenAttribute>());
builder.Services.AddScoped<Scheduler>();
var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<Store>();
    await db.Database.EnsureCreatedAsync();
    if (!await db.Packages.AnyAsync())
    {
        db.AddRange(Package.Menu);
        await db.SaveChangesAsync();
    }
    var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    foreach (var name in Shop.Roles)
        if (!await roles.RoleExistsAsync(name)) await roles.CreateAsync(new IdentityRole(name));
}
if (!app.Environment.IsDevelopment()) app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.Run();
