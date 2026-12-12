using EShopService.Bundles.Application;
using EShopService.Bundles.Infrastructure;
using EShopService.Bundles.Infrastructure.Persistence.Seeders;
using EShopService.Bundles.Presentation.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddExceptionHandler<BundlesExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddApplicationHandlers();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await using var scope = app.Services.CreateAsyncScope();
    var seeder = scope.ServiceProvider.GetRequiredService<IBundlesDataSeeder>();
    await seeder.SeedAsync();
}

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.MapControllers();
app.Run();