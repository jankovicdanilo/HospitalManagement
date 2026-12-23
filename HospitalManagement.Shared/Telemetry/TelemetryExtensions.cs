using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace HospitalManagement.Shared.Telemetry
{
    public static class TelemetryExtensions
    {
        public static WebApplicationBuilder AddHmsTelemetry(
            this WebApplicationBuilder builder, 
            string defaultServiceName,
            Action<TelemetryOptions>? configure = null)
        {
            var section = builder.Configuration.GetSection(TelemetryOptions.SectionName);

            // Needed now (at registration time), so bind a copy by hand...
            var options = new TelemetryOptions();
            section.Bind(options);
            configure?.Invoke(options);

            // ...and register the same options for anything that injects IOptions<TelemetryOptions>.
            builder.Services.AddOptions<TelemetryOptions>()
                .Bind(section)
                .Configure(o => configure?.Invoke(o));

            if (!options.Enabled)
            {
                return builder;
            }

            // Precedence: standard OTEL_SERVICE_NAME > Telemetry:ServiceName > the name passed in.
            var serviceName = builder.Configuration["OTEL_SERVICE_NAME"]
                ?? options.ServiceName
                ?? defaultServiceName;

            builder.Logging.AddOpenTelemetry(logging =>
            {
                logging.IncludeFormattedMessage = true;
                logging.IncludeScopes = true;
            });

            var otel = builder.Services.AddOpenTelemetry()
                .ConfigureResource(r => r.AddService(serviceName));

            if (options.TracingEnabled)
            {
                otel.WithTracing(t => t
                    .AddAspNetCoreInstrumentation(o => o.Filter = TelemetryFilters.ShouldTrace)
                    .AddHttpClientInstrumentation()
                    .AddEntityFrameworkCoreInstrumentation());
            }

            if (options.MetricsEnabled)
            {
                otel.WithMetrics(m => m
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddMeter("Microsoft.AspNetCore.Hosting", "Microsoft.AspNetCore.Server.Kestrel",
                              "Microsoft.AspNetCore.Routing", "Microsoft.AspNetCore.Diagnostics",
                              "System.Net.Http", "System.Net.NameResolution"));
            }

            // Export only when an endpoint is configured, so local runs without a dashboard stay quiet.
            if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
            {
                otel.UseOtlpExporter();
            }

            return builder;
        }
    }
}
