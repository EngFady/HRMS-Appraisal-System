using emp_demo5.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Cookies;
using emp_demo5.Models;
// --- ADD THESE USING STATEMENTS ---
//using emp_demo5.Authorization;
using Microsoft.AspNetCore.Authorization;
using emp_demo5.Services;
// --- END OF NEW USING STATEMENTS ---


var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("OracleConnection");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseOracle(connectionString, b => {
        b.MigrationsAssembly("emp_demo5");
    }));

builder.Services.AddControllersWithViews();

builder.Services.AddScoped<AppraisalDeadlineFilter>();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<AppraisalDeadlineFilter>();
});


builder.Services.AddScoped<EmployeeService>();  

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "UserLoginCookie";
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(2);
        options.SlidingExpiration = true;
    });

// --- NEW AUTHORIZATION POLICY REGISTRATION ---
// Register the custom authorization handler as a singleton service.
builder.Services.AddSingleton<IAuthorizationHandler, ControllerAccessHandler>();
builder.Services.AddScoped<emp_demo5.Services.EmployeeService>();


// Configure the authorization services and define the new dynamic policy.
builder.Services.AddAuthorization(options =>
{
    // This policy, "HasControllerAccess", will now be available to use in [Authorize] attributes.
    // It uses our custom requirement and handler to check claims dynamically.
    options.AddPolicy("HasControllerAccess", policy =>
        policy.AddRequirements(new ControllerAccessRequirement()));
});
// --- END OF NEW REGISTRATION ---

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// Critical: Authentication must be configured before Authorization.
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "admin",
    pattern: "Admin",
    defaults: new { controller = "Admin", action = "Index" });


app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}");

app.Run();
