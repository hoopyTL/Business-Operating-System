using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using QTKD.Api.Data;

namespace QTKD.IntegrationTests.Infrastructure;

// Khởi tạo WebApplicationFactory chạy trên môi trường Testing và kết nối riêng PostgreSQL qtkd_test
public sealed class QtkdWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string DefaultTestDatabaseName = "qtkd_test";
    private readonly string _testConnectionString;

    public QtkdWebApplicationFactory()
    {
        _testConnectionString = ResolveAndValidateTestConnectionString();
    }

    public string TestConnectionString => _testConnectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Chạy ở môi trường Testing để tắt auto-seed dữ liệu phát triển trong Program.cs
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _testConnectionString);

        builder.ConfigureServices(services =>
        {
            // Ghi đè cấu hình QtkdDbContext để đảm bảo 100% request dùng đúng database qtkd_test
            services.RemoveAll<DbContextOptions<QtkdDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<QtkdDbContext>>();
            services.AddDbContext<QtkdDbContext>(options =>
                options.UseNpgsql(_testConnectionString));
        });
    }

    public async Task InitializeAsync()
    {
        // Áp dụng đầy đủ migration lên database qtkd_test trước khi chạy bộ integration test
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
        await dbContext.Database.MigrateAsync();
        await ResetDatabaseAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
    }

    // Dọn sạch toàn bộ 5 bảng nghiệp vụ trên qtkd_test để mỗi test chạy độc lập hoàn toàn
    public async Task ResetDatabaseAsync()
    {
        EnsureSafeTestDatabase(_testConnectionString);

        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            TRUNCATE TABLE
                price_items,
                price_lists,
                contract_attachments,
                contracts,
                customers
            RESTART IDENTITY CASCADE;
            """);
    }

    // Mở một DbContext mới độc lập để kiểm chứng trực tiếp trạng thái dữ liệu trong PostgreSQL
    public async Task<TResult> QueryDbAsync<TResult>(Func<QtkdDbContext, Task<TResult>> query)
    {
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
        return await query(dbContext);
    }

    private static string ResolveAndValidateTestConnectionString()
    {
        // 1. Ưu tiên biến môi trường chuyên dụng cho test
        var fromEnv = Environment.GetEnvironmentVariable("QTKD_TEST_CONNECTION_STRING");
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            return EnsureSafeTestDatabase(fromEnv);
        }

        // 2. Đọc cấu hình từ user-secrets của QTKD.Api hoặc appsettings cục bộ rồi chuyển sang qtkd_test
        var config = new ConfigurationBuilder()
            .AddUserSecrets(typeof(Program).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();

        var explicitTestConnection = config.GetConnectionString("TestConnection");
        if (!string.IsNullOrWhiteSpace(explicitTestConnection))
        {
            return EnsureSafeTestDatabase(explicitTestConnection);
        }

        var defaultConnection = config.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(defaultConnection))
        {
            var rewritten = new NpgsqlConnectionStringBuilder(defaultConnection)
            {
                Database = DefaultTestDatabaseName
            };
            return EnsureSafeTestDatabase(rewritten.ConnectionString);
        }

        // 3. Dự phòng: đọc thông số PostgreSQL cục bộ từ tệp .env ở thư mục gốc repository
        var fromDotEnv = TryBuildConnectionStringFromDotEnv();
        if (!string.IsNullOrWhiteSpace(fromDotEnv))
        {
            return EnsureSafeTestDatabase(fromDotEnv);
        }

        throw new InvalidOperationException(
            "Test database connection string is not configured. " +
            "Set environment variable 'QTKD_TEST_CONNECTION_STRING' or configure 'ConnectionStrings:DefaultConnection' via dotnet user-secrets.");
    }

    // Chặn tuyệt đối nguy cơ chạy integration test hoặc TRUNCATE nhầm lên database phát triển qtkd_dev
    private static string EnsureSafeTestDatabase(string connectionString)
    {
        var csb = new NpgsqlConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(csb.Database) ||
            !csb.Database.EndsWith("_test", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Refusing to run integration tests against database '{csb.Database}'. " +
                "The target database name must end with '_test' (for example: qtkd_test).");
        }

        return csb.ConnectionString;
    }

    private static string? TryBuildConnectionStringFromDotEnv()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var envPath = Path.Combine(current.FullName, ".env");
            if (File.Exists(envPath))
            {
                var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var rawLine in File.ReadAllLines(envPath))
                {
                    var line = rawLine.Trim();
                    if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
                    {
                        continue;
                    }

                    var separatorIndex = line.IndexOf('=', StringComparison.Ordinal);
                    if (separatorIndex <= 0)
                    {
                        continue;
                    }

                    var key = line[..separatorIndex].Trim();
                    var value = line[(separatorIndex + 1)..].Trim().Trim('"', '\'');
                    values[key] = value;
                }

                if (values.TryGetValue("POSTGRES_USER", out var user) &&
                    values.TryGetValue("POSTGRES_PASSWORD", out var password) &&
                    !string.IsNullOrWhiteSpace(user) &&
                    !string.IsNullOrWhiteSpace(password))
                {
                    var port = values.TryGetValue("POSTGRES_PORT", out var rawPort) && int.TryParse(rawPort, out var parsedPort)
                        ? parsedPort
                        : 5432;

                    var csb = new NpgsqlConnectionStringBuilder
                    {
                        Host = "localhost",
                        Port = port,
                        Database = DefaultTestDatabaseName,
                        Username = user,
                        Password = password
                    };
                    return csb.ConnectionString;
                }
            }

            current = current.Parent;
        }

        return null;
    }
}
