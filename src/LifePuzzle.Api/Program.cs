using System.Reflection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using LifePuzzle.Api.Authentication;
using LifePuzzle.Api.Endpoints;
using LifePuzzle.Api.Extensions;
using LifePuzzle.Api.Realtime;
using LifePuzzle.Application;
using LifePuzzle.Application.Common;
using LifePuzzle.Infrastructure;
using LifePuzzle.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddEnvironmentConsoleFormat(builder.Environment);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddEndpoints(Assembly.GetExecutingAssembly());

builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddConfiguredCors(builder.Configuration);
builder.Services.AddRealtime();
builder.Services.AddFirebaseAuthentication(builder.Configuration);
builder.Services.AddSingleton(
    builder.Configuration.GetSection(HouseholdOptions.SectionName).Get<HouseholdOptions>() ?? new HouseholdOptions());

builder.Services.AddCors(options => {
    options.AddDefaultPolicy(policy => {
        policy.WithOrigins("http://localhost:5173", "https://life-puzzle-fe.vercel.app")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// Cloud Run terminates HTTPS in front of the app; trust its forwarded scheme and client IP.
// Its proxy addresses are not fixed, so no known networks/proxies are configured.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    // The frontend generates its types from this document: non-nullable C# properties must be
    // required and non-nullable there, or every field becomes optional/nullable in TypeScript.
    options.SupportNonNullableReferenceTypes();
    options.NonNullableReferenceTypesAsRequired();

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "A Firebase ID token for the signed-in user.",
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = [],
    });
});

var app = builder.Build();

app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await dbContext.Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseCors(CorsExtensions.FrontendPolicy);
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapEndpoints();
app.MapRealtime();

app.Run();

public partial class Program
{
}
