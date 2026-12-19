using Calliqo.Api.Infrastructure.Persistence;
using Calliqo.Api.Infrastructure.Observability;
using Calliqo.Api.Infrastructure.Authentication;
using Calliqo.Api.Modules.Organizations.Application;
using Calliqo.Api.Modules.Organizations.Contracts;
using Calliqo.Api.Modules.Organizations.Endpoints;
using FluentValidation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

builder.AddCalliqoObservability();
builder.Services.AddCalliqoAuthentication(builder.Configuration);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Extensions["traceId"] =
            Activity.Current?.TraceId.ToString()
            ?? context.HttpContext.TraceIdentifier;
    };
});
builder.Services.AddDbContext<CalliqoDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("Calliqo")
        ?? throw new InvalidOperationException(
            "Connection string 'Calliqo' is not configured.")));
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseReadinessHealthCheck>(
        "database",
        tags: ["ready"],
        timeout: TimeSpan.FromSeconds(5));
builder.Services.AddScoped<OrganizationOnboarding>();
builder.Services.AddScoped<
    IValidator<CreateOrganizationRequest>,
    CreateOrganizationRequestValidator>();
    
builder.Services.AddScoped<TeamSettings>();

builder.Services.AddScoped<
    IValidator<RenameTeamRequest>,
    RenameTeamRequestValidator>();

var app = builder.Build();
app.UseCalliqoRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapCalliqoLogout();

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

var api = app.MapGroup("/api/v1")
    .WithGroupName("v1");

api.MapOrganizationEndpoints();

app.MapGet("/auth/login", () =>
    Results.Challenge(
        new AuthenticationProperties
        {
            RedirectUri = "/",
            IsPersistent = false,
            AllowRefresh = false
        },
        authenticationSchemes: [AuthenticationExtensions.Auth0Scheme]))
    .AllowAnonymous()
    .ExcludeFromDescription();

api.MapGet("/auth/session", (HttpContext context) =>
{
    var emailVerified = bool.TryParse(
        context.User.FindFirst("email_verified")?.Value,
        out var verified) && verified;

    return Results.Ok(new
    {
        authenticated = true,
        emailVerified,
        userId = context.User.FindFirst(CalliqoClaimTypes.UserId)?.Value
    });
})
.RequireAuthorization()
.WithName("GetCurrentSessionV1");

api.MapGet("/weatherforecast", () =>
{
    var forecast = Enumerable.Range(1, 5).Select(index =>
        new WeatherForecast
        (
            DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            Random.Shared.Next(-20, 55),
            summaries[Random.Shared.Next(summaries.Length)]
        ))
        .ToArray();
    return forecast;
})
.WithName("GetWeatherForecastV1");

//Observability Health Checks //
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
});

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

app.Run();

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}

public partial class Program { }
