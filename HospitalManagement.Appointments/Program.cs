using FluentValidation;
using HospitalManagement.Appointments.Clients.Implementations;
using HospitalManagement.Appointments.Clients.Interfaces;
using HospitalManagement.Appointments.Data;
using HospitalManagement.Appointments.Models.DTOs.Appointment;
using HospitalManagement.Appointments.Repositories.Implementations;
using HospitalManagement.Appointments.Repositories.Interfaces;
using HospitalManagement.Appointments.Services.Background;
using HospitalManagement.Appointments.Services.Calculators.Implementations;
using HospitalManagement.Appointments.Services.Calculators.Interfaces;
using HospitalManagement.Appointments.Services.Implementations;
using HospitalManagement.Appointments.Services.Interfaces;
using HospitalManagement.Appointments.Services.Validations;
using HospitalManagement.Appointments.Settings;
using HospitalManagement.Shared.Extensions;
using HospitalManagement.Shared.Http;
using HospitalManagement.Shared.Security;
using HospitalManagement.Shared.Settings;
using HospitalManagement.Shared.Versioning;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using NLog;
using NLog.Web;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Polly;
using QuestPDF.Infrastructure;
using StackExchange.Redis;
using System.Text;

var logger = LogManager.Setup().LoadConfigurationFromFile("nlog.config").GetCurrentClassLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    Console.WriteLine($"OTLP endpoint: {builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] ?? "NOT SET"}");

    GlobalDiagnosticsContext.Set("appversion", AppVersion.Version);
    GlobalDiagnosticsContext.Set("appbuild", AppVersion.Build);

    builder.Logging.ClearProviders();
    builder.Host.UseNLog();

    builder.Services.AddDbContext<AppointmentDbContext>(options =>
        options.UseSqlServer(builder.Configuration.GetConnectionString("AppointmentDb")));

    // Repositories
    builder.Services.AddScoped<IAppointmentRepository, AppointmentRepository>();
    builder.Services.AddScoped<IAppointmentProcedureRepository, AppointmentProcedureRepository>();
    builder.Services.AddScoped<ITreatmentRepository, TreatmentRepository>();

    // Services
    builder.Services.AddScoped<IAppointmentService, AppointmentService>();
    builder.Services.AddScoped<IAppointmentProcedureService, AppointmentProcedureService>();
    builder.Services.AddScoped<ITreatmentService, TreatmentService>();
    builder.Services.AddScoped<IClaudeSummaryService, ClaudeSummaryService>();
    builder.Services.AddScoped<IAppointmentAccess,  AppointmentAccess>();

    // Validations
    builder.Services.AddScoped<IAppointmentValidation, AppointmentValidation>();
    builder.Services.AddScoped<IAppointmentProcedureValidation, AppointmentProcedureValidation>();
    builder.Services.AddScoped<ITreatmentValidation, TreatmentValidation>();

    // Calculators
    builder.Services.AddScoped<IAppointmentDiscountCalculator, AppointmentDiscountCalculator>();

    builder.Services.AddHttpContextAccessor();
    builder.Services.AddTransient<AuthTokenHandler>();

    // HTTP client for cross-service calls to QueryService
    builder.Services.AddHttpClient<IQueryServiceClient, QueryServiceClient>(client =>
    {
        client.BaseAddress = new Uri(builder.Configuration["QueryService:BaseUrl"]!);
    })
        .AddHttpMessageHandler<AuthTokenHandler>();

    // ---- OpenTelemetry ----
    var serviceName = builder.Configuration["OTEL_SERVICE_NAME"] ?? "appointments";

    builder.Logging.AddOpenTelemetry(logging =>
    {
        logging.IncludeFormattedMessage = true;
        logging.IncludeScopes = true;
    });

    var otel = builder.Services.AddOpenTelemetry()
        .ConfigureResource(r => r.AddService(serviceName))
        .WithTracing(t => t
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddEntityFrameworkCoreInstrumentation())
        .WithMetrics(m => m
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation());

    // Export only when an endpoint is configured, so running without a dashboard stays quiet.
    if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
    {
        otel.UseOtlpExporter();
    }

    // Background services
    builder.Services.AddHostedService<MissedAppointmentBackgroundService>();

    builder.Services.AddAutoMapper(typeof(Program));

    QuestPDF.Settings.License = LicenseType.Community;

    builder.Services.AddStackExchangeRedisCache(options =>
    {
        options.Configuration = builder.Configuration["Redis:ConnectionString"];
    });

    builder.Services.AddSingleton<IAsyncPolicy>(sp =>
    {
        var logger = sp.GetRequiredService<ILogger<Program>>();
        return Policy
                .Handle<RedisConnectionException>()
                .Or<RedisTimeoutException>()
                .CircuitBreakerAsync(
                exceptionsAllowedBeforeBreaking: 3,
                durationOfBreak: TimeSpan.FromSeconds(30),
                onBreak: (ex, breakDelay) => logger.LogWarning("Redis circuit opened for {Delay}s: {Message}", breakDelay.TotalSeconds, ex.Message),
                onReset: () => logger.LogInformation("Redis circuit closed, resuming normal calls"),
                onHalfOpen: () => logger.LogInformation("Redis circuit half-open, testing connection")
            );
    });

    // JWT settings
    var jwtSettings = new JwtSettings
    {
        Key = builder.Configuration["Jwt:Key"]!,
        Issuer = builder.Configuration["Jwt:Issuer"]!,
        Audience = builder.Configuration["Jwt:Audience"]!,
        ExpiryMinutes = int.Parse(builder.Configuration["Jwt:ExpiryMinutes"]!)
    };

    builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("Jwt"));
    builder.Services.Configure<DiscountSettings>(builder.Configuration.GetSection("DiscountSettings"));
    builder.Services.Configure<AppointmentSettings>(builder.Configuration.GetSection("AppointmentSettings"));

    // Configure JWT authentication
    builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.Events = new JwtBearerEvents
        {
            OnChallenge = async context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = 401;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new
                {
                    ErrorCode = "UNAUTHORIZED",
                    Message = "You must be logged in to access this resource"
                });
            },
            OnForbidden = ForbiddenHandler.HandleAsync
        };

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtSettings.Key))
        };
    });

    builder.Services.AddHospitalAuthorization();

    builder.Services.AddControllers()
        .AddJsonOptions(options =>
        {
            options.JsonSerializerOptions.Converters
                .Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        });

    builder.Services.AddValidatorsFromAssemblyContaining<Program>();

    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo { Title = "HospitalManagement AppointmentService", Version = AppVersion.Version });
        options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
            Scheme = "Bearer",
            BearerFormat = "JWT",
            In = Microsoft.OpenApi.Models.ParameterLocation.Header,
            Description = "Enter your JWT token here"
        });

        options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
        {
            {
                new Microsoft.OpenApi.Models.OpenApiSecurityScheme
                {
                    Reference = new Microsoft.OpenApi.Models.OpenApiReference
                    {
                        Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                },
                Array.Empty<string>()
            }
        });
    });

    builder.Services.AddFrontendCors(builder.Configuration);

    builder.Services.AddHealthChecks();

    var app = builder.Build();

    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AppointmentDbContext>();
        db.Database.Migrate();
    }

    app.UseCors("AllowFrontend");

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseHttpsRedirection();
    app.UseAuthentication();
    app.UseAuthorization();
    app.MapControllers();
    app.MapVersionEndpoint("appointments");
    app.MapHealthChecks("/health").AllowAnonymous();

    app.Run();
}
catch (Exception ex)
{
    logger.Error(ex, "Stopped program because of exception");
    throw;
}
finally
{
    LogManager.Shutdown();
}