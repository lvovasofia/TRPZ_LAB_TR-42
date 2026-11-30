
using EnergyAccounting.Api.Services;
using EnergyAccounting.Api.Endpoints;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using EnergyAccounting.Api.Storage;
using EnergyAccounting.Api.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

// T4 (#20): дані зберігаються в SQLite. Той самий файл бази використовує
// dotnet ef (AppDbContextFactory), шлях задано в Data/DatabasePath.cs.
// AddDbContext реєструє контекст як Scoped — один на HTTP-запит.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(DatabasePath.ConnectionString()));

// Сховище отримує контекст через конструктор, тому теж Scoped.
// Сервіси, що використовують сховище, переведено зі Singleton на Scoped:
// Singleton не може залежати від Scoped-сервісу
// («Cannot consume scoped service from singleton»).
builder.Services.AddScoped<IStorage, SqliteStorage>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<RecipeService>();
builder.Services.AddScoped<ScheduleService>();
builder.Services.AddScoped<IShoppingIngredientSource>(
    sp => sp.GetRequiredService<ScheduleService>());

// Не працює з даними, стан не зберігає — може лишатися Singleton.
builder.Services.AddSingleton<ShoppingListService>();


builder.Services
    .AddAuthentication(
        CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login.html";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;

options.Events.OnValidatePrincipal = context =>
{
    var auth = context.HttpContext.RequestServices
        .GetRequiredService<AuthService>();

    var userId = context.Principal?
        .FindFirst(ClaimTypes.NameIdentifier)?.Value;

    if (!Guid.TryParse(userId, out var id) ||
        !auth.UserExists(id))
    {
        context.RejectPrincipal();
    }

    return Task.CompletedTask;
};


        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = 401;
            return Task.CompletedTask;
        };

        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = 403;
            return Task.CompletedTask;
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();


app.UseDefaultFiles();
app.UseStaticFiles();


app.UseAuthentication();
app.UseAuthorization();


app.MapAuthEndpoints();
app.MapShoppingListEndpoints();
app.MapRecipeEndpoints();
app.MapScheduleEndpoints();

app.Run();
public partial class Program { }
