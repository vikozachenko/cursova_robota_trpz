using System.Globalization;
using System.Security.Claims;
using MicroMobility.Web;
using MicroMobility.Web.Data;
using MicroMobility.Web.Infrastructure;
using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MicroMobility.Web.Models;

// Числа та дати обробляємо в інваріантній культурі (крапка як десятковий роздільник у формах); показ — через Ui.*
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

// Утиліта: dotnet run -- --hash "Пароль123"  → друкує bcrypt-хеш (для встановлення паролів демо-користувачів)
if (args.Length >= 2 && args[0] == "--hash")
{
    Console.WriteLine(AuthService.HashPassword(args[1]));
    return;
}

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("MicroMobility");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException(
        "Не задано рядок підключення. Виконайте: dotnet user-secrets set \"ConnectionStrings:MicroMobility\" \"server=localhost;port=3306;database=micromobility_sharing_v2;user=micro_app;password=***\"");

builder.Services.AddDbContext<MicroMobilityContext>(o => o.UseMySQL(connectionString));
builder.Services.Configure<AppSettings>(builder.Configuration.GetSection("App"));
builder.Services.AddMemoryCache();

builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<ZoneService>();
builder.Services.AddScoped<TariffService>();
builder.Services.AddScoped<VehicleService>();
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<TripService>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddScoped<MaintenanceService>();
builder.Services.AddScoped<OperatorService>();
builder.Services.AddScoped<StatisticsService>();
builder.Services.AddHostedService<BookingExpiryService>();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.AccessDeniedPath = "/Account/AccessDenied";
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
        o.Cookie.Name = "mobi.auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        // Перевіряємо при кожному запиті, що акаунт існує, активний і роль не змінилась (блокування діє одразу).
        o.Events.OnValidatePrincipal = async ctx =>
        {
            var idText = ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            var role = ctx.Principal?.FindFirstValue(ClaimTypes.Role);
            var db = ctx.HttpContext.RequestServices.GetRequiredService<MicroMobilityContext>();
            bool valid = false;
            if (long.TryParse(idText, out var id))
            {
                var u = await db.Users.AsNoTracking().Where(x => x.UserId == id)
                    .Select(x => new { x.AccountStatus, RoleName = x.Role.RoleName }).FirstOrDefaultAsync();
                valid = u != null && u.AccountStatus == "active" && u.RoleName == role;
            }
            if (!valid)
            {
                ctx.RejectPrincipal();
                await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddControllersWithViews(o =>
{
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());           // CSRF-захист усіх POST-форм
    o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true; // обов'язковість задаємо явно ([Required])

    o.ModelBinderProviders.Insert(0, new StrictNumberBinderProvider());

    // Українські тексти помилок прив'язки моделі (порожнє або нечислове поле тощо) замість англійських за замовчуванням.
    var mb = o.ModelBindingMessageProvider;
    mb.SetValueMustNotBeNullAccessor(_ => "Заповніть це поле.");
    mb.SetMissingBindRequiredValueAccessor(n => $"Не передано значення «{n}».");
    mb.SetMissingKeyOrValueAccessor(() => "Потрібне значення.");
    mb.SetAttemptedValueIsInvalidAccessor((v, n) => $"Значення «{v}» некоректне для поля «{n}».");
    mb.SetUnknownValueIsInvalidAccessor(n => $"Некоректне значення поля «{n}».");
    mb.SetValueIsInvalidAccessor(v => $"Значення «{v}» некоректне.");
    mb.SetValueMustBeANumberAccessor(n => $"Поле «{n}» має бути числом.");
    mb.SetNonPropertyAttemptedValueIsInvalidAccessor(v => $"Значення «{v}» некоректне.");
    mb.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Некоректне значення.");
    mb.SetNonPropertyValueMustBeANumberAccessor(() => "Значення має бути числом.");
});

var app = builder.Build();

// Користувач ніколи не бачить стек викликів, шляхи до файлів і cookie: у всіх режимах показується зрозуміла сторінка помилки.
// Детальну сторінку розробника можна ввімкнути лише свідомо: "App:DetailedErrors": true у середовищі Development.
if (app.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("App:DetailedErrors"))
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
}
app.UseStatusCodePagesWithReExecute("/Home/Error", "?code={0}");

// Базові захисні заголовки: заборона вбудовування в чужі фрейми (clickjacking), заборона вгадування типу вмісту.
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "strict-origin-when-cross-origin";
    h["Content-Security-Policy"] = "frame-ancestors 'none'; base-uri 'self'; object-src 'none'";
    await next();
});

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
