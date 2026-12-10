using System.Globalization;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using MedCenter.Authorization;
using MedCenter.Data;
using MedCenter.Hubs;
using MedCenter.Middleware;
using MedCenter.Models;
using MedCenter.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.WebEncoders;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

var ruCulture = new CultureInfo("ru-RU");
CultureInfo.DefaultThreadCurrentCulture = ruCulture;
CultureInfo.DefaultThreadCurrentUICulture = ruCulture;

// HTML-энкодер: кириллицу выводим как есть, угловые скобки по-прежнему экранируются
builder.Services.Configure<WebEncoderOptions>(options =>
{
    options.TextEncoderSettings = new TextEncoderSettings(
        UnicodeRanges.BasicLatin, UnicodeRanges.Cyrillic);
});

// ── База данных (EF Core + SQLite, миграции одной командой) ──────────────────
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("Default") ?? "Data Source=medcenter.db"));

// ── Identity: cookie-аутентификация для Razor Pages ─────────────────────────
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        // Требования ТЗ: минимум 6 символов, обязательная цифра
        options.Password.RequiredLength = 6;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireNonAlphanumeric = false;

        // Блокировка после 5 неудачных попыток на 15 минут
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedAccount = false;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<RussianIdentityErrorDescriber>()
    .AddClaimsPrincipalFactory<AppUserClaimsPrincipalFactory>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;

    // Для AJAX-запросов не отдаём HTML-редирект, а возвращаем 401/403,
    // чтобы JavaScript показал понятное сообщение.
    options.Events.OnRedirectToLogin = context =>
    {
        if (IsAjaxRequest(context.Request) ||
            context.Request.Path.StartsWithSegments("/hubs"))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };

    options.Events.OnRedirectToAccessDenied = context =>
    {
        if (IsAjaxRequest(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
});

// Блокировка пользователя должна инвалидировать его cookie в течение минуты
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.FromMinutes(1);
});

// ── JWT: вторая схема аутентификации для REST API ──────────────────────────
var jwtKey = builder.Configuration["Jwt:Key"]
             ?? throw new InvalidOperationException("Не задан Jwt:Key в appsettings.json");
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "MedCenter";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "MedCenterApi";

builder.Services
    .AddAuthentication()
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.Zero,
            RoleClaimType = ClaimTypes.Role,
            NameClaimType = ClaimTypes.NameIdentifier
        };

        options.Events = new JwtBearerEvents
        {
            OnChallenge = async context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/problem+json";
                await context.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status401Unauthorized,
                    Title = "Требуется JWT-токен",
                    Detail = "Передайте заголовок Authorization: Bearer <token>"
                }, options: new System.Text.Json.JsonSerializerOptions(
                    System.Text.Json.JsonSerializerDefaults.Web),
                    contentType: "application/problem+json");
            }
        };
    });

// ── Политики авторизации (resource-based) ──────────────────────────────────
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("CanManageAppointment", policy =>
        policy.Requirements.Add(new AppointmentOwnerRequirement()));
});
builder.Services.AddScoped<IAuthorizationHandler, AppointmentOwnerHandler>();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, AppAuthorizationResultHandler>();

// ── Прикладные сервисы ──────────────────────────────────────────────────────
builder.Services.AddScoped<AppointmentManager>();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddSingleton<PresenceTracker>();
builder.Services.AddSignalR();

// ── MVC + Razor Pages ───────────────────────────────────────────────────────
// Глобальный антифоргери-фильтр для POST-запросов MVC.
// Razor Pages валидируют токен автоматически.
// API-контроллеры помечены [IgnoreAntiforgeryToken], т.к. защищены JWT.
builder.Services
    .AddControllers(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()))
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddRazorPages();

builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");

// ── Swagger с поддержкой JWT ────────────────────────────────────────────────
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "MedCenter API",
        Version = "v1",
        Description = "REST API медицинского центра: записи на приём, v1 и v2."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Вставьте JWT, полученный в POST /api/auth/login"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });

    var xmlPath = Path.Combine(AppContext.BaseDirectory, "MedCenter.xml");
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }
});

var app = builder.Build();

// ── Пайплайн ────────────────────────────────────────────────────────────────
app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "MedCenter API v1");
    options.RoutePrefix = "swagger";
});

app.UseExceptionHandler("/Error");
app.UseStatusCodePagesWithReExecute("/Error/{0}");
app.UseSecurityHeaders();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();
app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notifications");

// Миграции + seed (идемпотентно, данные в коде, не в миграции)
await DbSeeder.InitializeAsync(app.Services);

app.Run();

static bool IsAjaxRequest(HttpRequest request)
{
    return string.Equals(
        request.Headers["X-Requested-With"], "XMLHttpRequest",
        StringComparison.OrdinalIgnoreCase);
}
