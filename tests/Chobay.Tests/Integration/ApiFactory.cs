using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Chobay.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Chobay.Tests.Integration;

/// <summary>
/// Chạy API thật trong bộ nhớ (TestServer) + SQL Server THẬT, database riêng "ChobayDB_Test"
/// (xoá và tạo lại mỗi lần chạy). Dùng DB thật vì EF InMemory không có transaction, unique index,
/// hay hành vi tranh chấp đồng thời – đúng những thứ cần kiểm chứng.
/// Cần biến môi trường DB_USER / DB_PASS như khi chạy API.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string TestJwtKey = "chobay-integration-test-key-0123456789-abcdefgh";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Db:Name", "ChobayDB_Test");
        builder.UseSetting("Jwt:Key", TestJwtKey);
        builder.UseSetting("RateLimit:LoginPerMinute", "100000");
    }

    public async Task InitializeAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ChobayDbContext>();
        await db.Database.EnsureDeletedAsync();
        await ApplyDbFirstSchemaAsync(db.Database.GetConnectionString()!);
        await DbSeeder.SeedAsync(db, DateTime.UtcNow);
    }

    private static async Task ApplyDbFirstSchemaAsync(string connectionString)
    {
        var sqlPath = FindDatabaseScriptPath("ChobayDB.sql");
        var sql = await File.ReadAllTextAsync(sqlPath, System.Text.Encoding.UTF8);
        sql = sql.Replace("N'ChobayDB'", "N'ChobayDB_Test'")
                 .Replace("[ChobayDB]", "[ChobayDB_Test]");

        var batches = Regex.Split(sql, @"^\s*GO\s*;?\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        var csb = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" };

        await using var conn = new SqlConnection(csb.ConnectionString);
        await conn.OpenAsync();
        foreach (var batch in batches)
        {
            var trimmed = batch.Trim();
            if (string.IsNullOrWhiteSpace(trimmed)) continue;

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = trimmed;
            await cmd.ExecuteNonQueryAsync();
        }
    }

    private static string FindDatabaseScriptPath(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "database", fileName);
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }

        throw new FileNotFoundException($"Không tìm thấy script DB-First '{fileName}' trong thư mục database/.");
    }

    Task IAsyncLifetime.DisposeAsync() => base.DisposeAsync().AsTask();

    public HttpClient Anonymous() => CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    /// <summary>Đăng nhập bằng tài khoản seed và trả về client đã gắn Bearer token.</summary>
    public async Task<HttpClient> LoginAs(string email, string password = DbSeeder.DefaultPassword)
    {
        var client = Anonymous();
        var res = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        res.EnsureSuccessStatusCode();
        var token = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Đọc/ghi DB trực tiếp để chuẩn bị dữ liệu và kiểm tra kết quả.</summary>
    public async Task<T> Db<T>(Func<ChobayDbContext, Task<T>> work)
    {
        using var scope = Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<ChobayDbContext>());
    }

    public Task Db(Func<ChobayDbContext, Task> work) => Db(async db => { await work(db); return 0; });
}

[CollectionDefinition("api")]
public class ApiCollection : ICollectionFixture<ApiFactory>;

public static class HttpAssert
{
    /// <summary>Đọc mã lỗi nghiệp vụ "code" trong ProblemDetails.</summary>
    public static async Task<string?> ProblemCode(HttpResponseMessage res)
    {
        var json = await res.Content.ReadFromJsonAsync<JsonElement>();
        return json.TryGetProperty("code", out var c) ? c.GetString() : null;
    }

    public static async Task<JsonElement> Json(HttpResponseMessage res) => await res.Content.ReadFromJsonAsync<JsonElement>();
}
