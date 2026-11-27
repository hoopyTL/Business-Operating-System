using Microsoft.EntityFrameworkCore;
using QTKD.Api.Data;
using QTKD.Api.Data.Seed;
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

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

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
