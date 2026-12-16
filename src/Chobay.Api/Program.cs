using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Chobay.Api.Auth;
using Chobay.Api.Data;
using Chobay.Api.Infrastructure;
using Chobay.Api.Services;
using Chobay.Api.DTOs;
using Chobay.Api.Repositories;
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

// ---------------------------------------------------------------- Database (DB-First qua ConnectionStrings:MyCnn)
builder.Services.AddDbContext<ChobayDbContext>(o => o.UseSqlServer(BuildConnectionString(config)));

// ---------------------------------------------------------------- Auth (JWT) & VietQR
builder.Services.Configure<VietQrOptions>(config.GetSection("VietQr"));
builder.Services.Configure<JwtOptions>(config.GetSection("Jwt"));
var jwt = config.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (jwt.Key.Length < 32)
    throw new InvalidOperationException("Thiếu Jwt:Key (>= 32 ký tự). Cấu hình trong appsettings.json hoặc user-secrets.");
ChobayClaims.Configure(jwt.Claims);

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
            NameClaimType = jwt.Claims.Name,
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IListingImageStorage, LocalListingImageStorage>();
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

// ---- Repository Layer
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<IAddressRepository, AddressRepository>();
builder.Services.AddScoped<IListingRepository, ListingRepository>();
builder.Services.AddScoped<ICartRepository, CartRepository>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IPaymentRepository, PaymentRepository>();
builder.Services.AddScoped<IFeedbackRepository, FeedbackRepository>();

// ---- Service Layer
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IListingService, ListingService>();
builder.Services.AddScoped<IAddressService, AddressService>();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<ICheckoutService, CheckoutService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IFeedbackService, FeedbackService>();
builder.Services.AddScoped<IOrderMaintenanceService, OrderMaintenanceService>();
builder.Services.AddScoped<IAdminService, AdminService>();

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
    // Enum ra/vào JSON dạng chữ ("Paid", "VietQr") cho dễ đọc thay vì số.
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
app.UseMiddleware<DomainExceptionMiddleware>();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // /openapi/v1.json
}

app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<LockedUserMiddleware>();
app.UseAuthorization();
app.MapControllers();

app.Run();

static string BuildConnectionString(IConfiguration config)
{
    var rawCnn = config.GetConnectionString("MyCnn");
    if (string.IsNullOrWhiteSpace(rawCnn))
        throw new InvalidOperationException("Thiếu ConnectionStrings:MyCnn trong appsettings.json.");

    var csb = new SqlConnectionStringBuilder(rawCnn);
    if (!csb.IntegratedSecurity)
    {
        if (string.IsNullOrWhiteSpace(csb.UserID) || csb.UserID == "YOUR_DB_USER")
            csb.UserID = config["DB_USER"] ?? throw new InvalidOperationException("Chưa cấu hình User Id trong ConnectionStrings:MyCnn hoặc biến môi trường DB_USER.");
        if (string.IsNullOrWhiteSpace(csb.Password) || csb.Password == "YOUR_DB_PASS")
            csb.Password = config["DB_PASS"] ?? throw new InvalidOperationException("Chưa cấu hình Password trong ConnectionStrings:MyCnn hoặc biến môi trường DB_PASS.");
    }

    // Cho phép ApiFactory (project test) ghi đè Db:Name = "ChobayDB_Test".
    var dbNameOverride = config["Db:Name"];
    if (!string.IsNullOrWhiteSpace(dbNameOverride))
        csb.InitialCatalog = dbNameOverride;

    return csb.ConnectionString;
}

static IEdmModel BuildODataModel()
{
    var odata = new ODataConventionModelBuilder();
    odata.EntitySet<ListingODataDto>("Listings");
    return odata.GetEdmModel();
}

/// <summary>Cho phép WebApplicationFactory&lt;Program&gt; trong project test truy cập.</summary>
public partial class Program;
