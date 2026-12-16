using Chobay.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

// Razor Pages = "client" của Web API. Trang Razor KHÔNG truy cập DB, mọi dữ liệu đi qua API bằng HttpClient.
builder.Services.AddRazorPages(o =>
{
    o.Conventions.AuthorizeFolder("/Cart");
    o.Conventions.AuthorizeFolder("/Orders");
    o.Conventions.AuthorizeFolder("/Seller");
    o.Conventions.AuthorizeFolder("/Admin");
});

// Đăng nhập: Web gọi API lấy JWT rồi cất JWT trong cookie xác thực của chính Web
// (cookie HttpOnly + được mã hoá bởi Data Protection → JavaScript không đọc được, an toàn hơn localStorage).
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.AccessDeniedPath = "/Account/AccessDenied";
        o.Cookie.HttpOnly = true;
        o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        o.Cookie.SameSite = SameSiteMode.Lax;
    });
builder.Services.AddAuthorization();

builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<BearerTokenHandler>();
builder.Services.AddHttpClient<ChobayApiClient>(c =>
        c.BaseAddress = new Uri(builder.Configuration["Api:BaseUrl"] ?? "https://localhost:7267/"))
    .AddHttpMessageHandler<BearerTokenHandler>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStatusCodePagesWithReExecute("/Error", "?statusCode={0}");
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets();
app.MapGet("/uploads/listings/{fileName}", async (string fileName, ChobayApiClient api, HttpContext ctx, CancellationToken ct) =>
{
    var file = await api.GetUploadedListingImageAsync(fileName, ct);
    if (file is null) return Results.NotFound();
    ctx.Response.Headers.Append("X-Content-Type-Options", "nosniff");
    ctx.Response.Headers.Append("Cache-Control", "public, max-age=86400");
    return Results.File(file.Value.Bytes, file.Value.ContentType);
});
app.MapRazorPages().WithStaticAssets();

app.Run();
