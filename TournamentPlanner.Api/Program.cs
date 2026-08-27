using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Events;
using TournamentPlanner.Api.Middleware;
using TournamentPlanner.Api.Services;
using TournamentPlanner.Application;
using TournamentPlanner.Application.Common.Interfaces;
using TournamentPlanner.DataModeling;
using TournamentPlanner.Domain.Constant;
using TournamentPlanner.Identity;
using TournamentPlanner.Identity.Authorization.AuthorizationRequirement;
using TournamentPlanner.Infrastructure;

Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
            .Enrich.FromLogContext()
            .WriteTo.Console()
            .CreateBootstrapLogger();


try
{
    Log.Information("Starting Up...");

    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) =>
    {
        configuration.ReadFrom.Configuration(context.Configuration)
                     .ReadFrom.Services(services)
                     .Enrich.FromLogContext()
                     .WriteTo.Console();
    });

    // Add services to the container.

    // In production the Angular bundle is served by this same host, so the
    // browser never makes a cross-origin call and CORS is not needed. It is only
    // wired up when origins are configured, which is what the local `ng serve`
    // setup on :4200 relies on (see appsettings.Development.json).
    var allowedOrigins = builder.Configuration
        .GetSection("Cors:AllowedOrigins")
        .Get<string[]>() ?? Array.Empty<string>();

    if (allowedOrigins.Length > 0)
    {
        builder.Services.AddCors(options =>
        {
            options.AddPolicy("AllowConfiguredOrigins",
                policy =>
                {
                    policy.WithOrigins(allowedOrigins)
                          .AllowAnyHeader()
                          .AllowAnyMethod()
                          .AllowCredentials();
                });
        });
    }

    // A managed host (Render, Cloud Run, Fly...) terminates TLS at its edge and
    // forwards plain HTTP to the container. Reading X-Forwarded-Proto is what
    // lets the app know the original request was HTTPS, which in turn makes it
    // emit Secure cookies and stops UseHttpsRedirection from looping.
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        // The proxy is the platform's and its address is not known in advance,
        // so trust the immediate upstream hop.
        options.KnownNetworks.Clear();
        options.KnownProxies.Clear();
    });

    builder.Services.AddControllers();
    var configuration = builder.Configuration;
    // Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();

    //** Authorization policy config
    builder.Services.AddAuthorization(options =>
    {
        foreach (var domainPolicy in Policy.GetAllPolicy())
        {
            options.AddPolicy(domainPolicy, policy => policy.AddRequirements(new PermissionRequirement(domainPolicy)));
        }
    });
    //** Authorization policy config


    try
    {

        builder.Services.AddScoped<ICurrentUser, CurrentUser>();
        builder.Services.AddInfrastructureServices(configuration);
        builder.Services.AddIdentityServices(configuration);
        builder.Services.AddApplicationServices();

        //** Application cookie config
        // Cal this after adding identity where default authentication scheme is being set
        builder.Services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.HttpOnly = true;
            // The app and the API share one origin, so Lax is enough. It also
            // avoids SameSite=None, which Safari and Firefox block as a
            // third-party cookie.
            options.Cookie.SameSite = SameSiteMode.Lax;
            // Always Secure in production. SameAsRequest locally so plain-HTTP
            // development still works.
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;

            options.Events = new CookieAuthenticationEvents
            {
                OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                },
                OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;

                }
            };
        });
        //** Application cookie config
    }
    catch (Exception ex)
    {
        Log.Error(ex, "An error occurred while configuring services.");
        throw;
    }

    var app = builder.Build();

    // Opt-in, and only applies migrations that already exist in the assembly.
    // Convenient for a single-instance hobby deployment; turn it off and migrate
    // as a separate step if this ever runs more than one instance, so two
    // containers cannot race each other.
    if (app.Configuration.GetValue<bool>("RunMigrationsOnStartup"))
    {
        Log.Information("RunMigrationsOnStartup enabled - applying migrations.");
        using var scope = app.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<TournamentPlannerDataContext>();
        await dbContext.Database.MigrateAsync();
        Log.Information("Migrations applied.");
    }

    // Must run before anything that inspects the scheme or the client address.
    app.UseForwardedHeaders();

    // Registered at the front so it also covers authentication, authorization and
    // static file handling rather than controllers alone.
    app.UseMiddleware<ExceptionHandlingMiddleware>();

    //serilog config
    app.UseSerilogRequestLogging(option =>
    {
        option.MessageTemplate = "HTTP {RequestMethod} {RequestPath} ({UserId}) responded {StatusCode} in {Elapsed:0.0000}ms";
    });

    // Configure the HTTP request pipeline.
    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI();

        // Development only. Behind a TLS-terminating proxy the container is
        // reached over plain HTTP, so redirecting here would bounce the browser
        // between the edge and the app forever. The platform already forces
        // HTTPS at its edge.
        app.UseHttpsRedirection();
    }

    // Serve the compiled Angular bundle from wwwroot.
    app.UseDefaultFiles();
    app.UseStaticFiles();

    if (allowedOrigins.Length > 0)
    {
        app.UseCors("AllowConfiguredOrigins");
    }

    app.UseAuthentication();
    app.UseAuthorization();

    app.MapControllers();

    // Cheap liveness probe for the hosting platform. Deliberately does not touch
    // the database, so it reports whether the process is up rather than whether
    // Neon happens to be awake.
    app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

    // Angular routes on the client, so a deep link such as /tp/add-tournament is
    // not a file on disk and has to be answered with index.html. /api is excluded
    // so an unknown endpoint returns a real 404 instead of a page of HTML that
    // HttpClient cannot parse.
    app.MapFallback(async context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var indexPath = Path.Combine(app.Environment.WebRootPath ?? "wwwroot", "index.html");

        if (!File.Exists(indexPath))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        context.Response.ContentType = "text/html";
        await context.Response.SendFileAsync(indexPath);
    });

    app.Run();
}
catch (System.Exception ex)
{
    Log.Fatal(ex, "Host terminated unexpectedly");
    return 1;

}
finally
{
    Log.Information("Shutting down.");
    Log.CloseAndFlush();
}
return 0;
