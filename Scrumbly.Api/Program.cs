using System.Text;
using System.Diagnostics;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Mvc;
using Scrumbly.Modules.PlanningPoker.Realtime;
using Scrumbly.Infrastructure;
using Scrumbly.Infrastructure.Data;
using Scrumbly.Modules.Identity;
using Scrumbly.Modules.Identity.Api;
using Scrumbly.Modules.Identity.Application;
using Scrumbly.Modules.PlanningPoker.Api;
using Scrumbly.Modules.Stories.Api;
using Scrumbly.Modules.Teams.Api;
using Scrumbly.Modules.Workspaces.Api;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(o =>
{
    o.SingleLine = true;
    o.TimestampFormat = "HH:mm:ss ";
});
builder.Logging.AddDebug();

builder.Services.AddControllers();
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = ctx =>
    {
        ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier;
    };
});

builder.Services.AddScrumblyInfrastructure(builder.Configuration);

builder.Services
    .AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = false;
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireDigit = true;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey))
{
    throw new InvalidOperationException("Missing Jwt:Key configuration.");
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromSeconds(30),
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = ctx =>
            {
                // SignalR can send the token via query string during WebSocket handshake.
                var accessToken = ctx.Request.Query["access_token"];
                var path = ctx.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/poker"))
                {
                    ctx.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()
            .WithOrigins(
                "http://localhost:4200",
                "http://localhost",
                "http://127.0.0.1",
                "http://localhost:8080",
                "http://127.0.0.1:8080"));
});

builder.Services.AddHttpLogging(o =>
{
    o.LoggingFields = Microsoft.AspNetCore.HttpLogging.HttpLoggingFields.RequestMethod
                      | Microsoft.AspNetCore.HttpLogging.HttpLoggingFields.RequestPath
                      | Microsoft.AspNetCore.HttpLogging.HttpLoggingFields.ResponseStatusCode
                      | Microsoft.AspNetCore.HttpLogging.HttpLoggingFields.Duration;
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSignalR(o =>
{
    // Makes hub invocation errors (e.g. HubException messages) visible to the client during development.
    o.EnableDetailedErrors = builder.Environment.IsDevelopment();
});

var app = builder.Build();

app.Use(async (ctx, next) =>
{
    // Ensure a correlation id is always returned to the client for support/debug.
    ctx.Response.OnStarting(() =>
    {
        ctx.Response.Headers["x-trace-id"] = ctx.TraceIdentifier;
        return Task.CompletedTask;
    });

    await next();
});

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

await AdminSeeder.SeedAsync(app.Services, app.Configuration, app.Logger);
await DefaultScrumMasterSeeder.SeedAsync(app.Services, app.Configuration, app.Logger);

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var feature = context.Features.Get<IExceptionHandlerFeature>();
        var ex = feature?.Error;
        if (ex is null)
        {
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            return;
        }

        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Scrumbly.Api.Exceptions");
        logger.LogError(ex, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);

        var isDev = context.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment();
        var pd = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "Unexpected error",
            Detail = isDev ? ex.Message : "An unexpected error occurred.",
            Instance = context.Request.Path,
            Type = "https://httpstatuses.com/500",
        };
        pd.Extensions["traceId"] = context.TraceIdentifier;
        if (isDev)
        {
            pd.Extensions["exception"] = ex.GetType().FullName;
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(pd);
    });
});

app.UseStatusCodePages(async statusContext =>
{
    var context = statusContext.HttpContext;

    // If the endpoint already wrote a body, don't overwrite it.
    if (context.Response.HasStarted) return;

    // For 401/403 we still want a clear payload (especially when called directly).
    var code = context.Response.StatusCode;
    if (code is < 400) return;

    var title = code switch
    {
        400 => "Bad request",
        401 => "Unauthorized",
        403 => "Forbidden",
        404 => "Not found",
        409 => "Conflict",
        _ => "Request failed"
    };

    var pd = new ProblemDetails
    {
        Status = code,
        Title = title,
        Detail = code switch
        {
            401 => "Missing or invalid access token.",
            403 => "You don't have permission to perform this action.",
            404 => "The requested resource was not found.",
            _ => null,
        },
        Instance = context.Request.Path,
        Type = $"https://httpstatuses.com/{code}",
    };
    pd.Extensions["traceId"] = context.TraceIdentifier;

    context.Response.ContentType = "application/problem+json";
    await context.Response.WriteAsJsonAsync(pd);
});

// Official .NET container images set DOTNET_RUNNING_IN_CONTAINER; Kestrel is HTTP-only behind nginx in Docker.
if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER")))
{
    app.UseHttpsRedirection();
}

app.UseCors();

app.UseHttpLogging();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapIdentityEndpoints();
app.MapWorkspacesEndpoints();
app.MapTeamsEndpoints();
app.MapStoriesEndpoints();
app.MapPlanningPokerEndpoints();
app.MapHub<PokerHub>("/hubs/poker");

app.Run();
