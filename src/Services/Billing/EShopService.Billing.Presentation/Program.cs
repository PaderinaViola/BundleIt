using System.Diagnostics;
using System.Text.Json.Serialization;
using EShopService.Billing.Application;
using EShopService.Billing.Domain.Exceptions;
using EShopService.Billing.Infrastructure;
using EShopService.Billing.Presentation.Contracts;
using EShopService.Billing.Presentation.Middleware;
using Microsoft.AspNetCore.Mvc;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var problem = new ProblemDetails
        {
            Type = "https://bundleit.local/errors/validation.contract_violation",
            Title = "Request validation failed",
            Status = StatusCodes.Status400BadRequest,
            Detail = "The request body does not conform to the API contract.",
            Instance = context.HttpContext.Request.Path,
            Extensions =
            {
                ["errorCode"] = "validation.contract_violation",
                ["traceId"] = Activity.Current?.TraceId.ToHexString() ?? ActivityTraceId.CreateRandom().ToHexString()
            }
        };
        var result = new BadRequestObjectResult(problem);
        result.ContentTypes.Add("application/problem+json");
        return result;
    };
});
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddApplication();
builder.Services.AddBillingInfrastructure(builder.Configuration);
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddProblemDetails();

var app = builder.Build();

await app.Services.ApplyBillingMigrationsAsync();

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health/live");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.Run();

public partial class Program { }


