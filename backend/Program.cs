
using HumanitarianCrisis.Api.Data;
using HumanitarianCrisis.Api.Demo;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Register services
builder.Services.AddControllers();
builder.Services.AddOpenApi();

var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "DefaultConnection is not configured.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));


var app = builder.Build();

if (app.Configuration.GetValue<bool>("DemoMode"))
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
    app.MapTriageDemo();
}

// Configure OpenAPI and Swagger UI
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/openapi/v1.json",
            "Humanitarian Crisis API v1"
        );

        options.RoutePrefix = "swagger";
    });
}

if (!app.Configuration.GetValue<bool>("DemoMode"))
    app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
