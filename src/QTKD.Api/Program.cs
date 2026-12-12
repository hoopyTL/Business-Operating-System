using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QTKD.Api.Common;
using QTKD.Api.Data;
using QTKD.Api.Data.Seed;
using QTKD.Api.Middleware;
using QTKD.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Database connection string 'ConnectionStrings:DefaultConnection' is not configured. " +
        "Configure it via dotnet user-secrets, appsettings.Local.json, or environment variable ConnectionStrings__DefaultConnection.");
}

builder.Services.AddDbContext<QtkdDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IContractService, ContractService>();
builder.Services.AddScoped<IPricingService, PricingService>();

builder.Services.AddControllers();
// Chuẩn hóa lỗi binding/validation tự động của ASP.NET Core về cùng định dạng ApiErrorResponse
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        // Gom toàn bộ lỗi từng trường từ ModelState
        var details = context.ModelState
            .Where(entry => entry.Value?.Errors.Count > 0)
            .SelectMany(entry =>
            {
                var field = string.IsNullOrWhiteSpace(entry.Key)
                    ? "request"
                    : entry.Key.TrimStart('$', '.');
                return entry.Value!.Errors.Select(err => new ApiErrorDetail(
                    field,
                    string.IsNullOrWhiteSpace(err.ErrorMessage)
                        ? "Invalid request value."
                        : err.ErrorMessage));
            })
            .ToList();

        var response = ApiErrorResponse.Create(
            "VALIDATION_ERROR",
            "One or more request validation errors occurred.",
            context.HttpContext.TraceIdentifier,
            details);

        return new BadRequestObjectResult(response);
    };
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Đặt middleware xử lý lỗi tập trung
app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    if (!EF.IsDesignTime)
    {
        using var scope = app.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
        await QtkdDbSeeder.SeedAsync(dbContext);
    }
}

app.UseAuthorization();

app.MapControllers();

app.Run();

// Cho phép WebApplicationFactory<Program> khởi tạo ứng dụng trong QTKD.IntegrationTests
public partial class Program;
