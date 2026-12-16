using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Chobay.Api.Auth;
using Chobay.Api.Controllers;
using Chobay.Api.Data;
using Chobay.Api.Infrastructure;
using Chobay.Api.Services;
using Chobay.Domain.Users;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.OData;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OData.Edm;
using Microsoft.OData.ModelBuilder;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---------------------------------------------------------------- Database
// Chuỗi kết nối dựng từ biến môi trường DB_USER / DB_PASS (không ghi mật khẩu vào appsettings).
builder.Services.AddDbContext<ChobayDbContext>(o => o.UseSqlServer(BuildConnectionString(config)));

// ---------------------------------------------------------------- Auth (JWT)
builder.Services.Configure<JwtOptions>(config.GetSection("Jwt"));
var jwt = config.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (jwt.Key.Length < 32)
    throw new InvalidOperationException("Thiếu Jwt:Key (>= 32 ký tự). Chạy scripts/setup-dev.ps1 hoặc xem README.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // giữ nguyên tên claim "sub", "perm"... như trong token
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            NameClaimType = ChobayClaims.Name,
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<OrderMaintenanceService>();
if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddHostedService<OrderMaintenanceBackgroundService>();
}

// ---------------------------------------------------------------- Rate limiting (chống dò mật khẩu)
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = config.GetValue("RateLimit:LoginPerMinute", 10),
            Window = TimeSpan.FromMinutes(1),
        }));
});

// ---------------------------------------------------------------- MVC, OData, CSV, lỗi, OpenAPI
builder.Services
    .AddControllers(o => o.OutputFormatters.Add(new CsvSalesReportOutputFormatter()))
    // Enum ra/vào JSON dạng chữ ("Paid", "MockPayPal") cho dễ đọc thay vì số.
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .AddOData(opt => opt
        .Select()
        .Filter()
        .OrderBy()
        .Count()
        .SetMaxTop(50)
        .AddRouteComponents("odata", BuildODataModel()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ChobayExceptionHandler>();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // /openapi/v1.json
    await DbSeeder.MigrateAndSeedAsync(app.Services);
}

app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

static string BuildConnectionString(IConfiguration config)
{
    var explicitCs = config.GetConnectionString("Chobay");
    if (!string.IsNullOrWhiteSpace(explicitCs)) return explicitCs;

    return new SqlConnectionStringBuilder
    {
        DataSource = config["Db:Server"] ?? "localhost",
        InitialCatalog = config["Db:Name"] ?? "ChobayDB",
        UserID = config["DB_USER"] ?? throw new InvalidOperationException("Thiếu biến môi trường DB_USER"),
        Password = config["DB_PASS"] ?? throw new InvalidOperationException("Thiếu biến môi trường DB_PASS"),
        TrustServerCertificate = true,
    }.ConnectionString;
}

static IEdmModel BuildODataModel()
{
    var odata = new ODataConventionModelBuilder();
    odata.EntitySet<ListingODataDto>("Listings");
    return odata.GetEdmModel();
}

/// <summary>Cho phép WebApplicationFactory&lt;Program&gt; trong project test truy cập.</summary>
public partial class Program;
