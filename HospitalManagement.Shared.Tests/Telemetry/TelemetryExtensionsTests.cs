using HospitalManagement.Shared.Telemetry;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace HospitalManagement.Shared.Tests.Telemetry
{
    [TestFixture]
    [NonParallelizable]
    public class TelemetryExtensionsTests
    {
        private static readonly string[] EnvVars =
    {
        "OTEL_SERVICE_NAME", "OTEL_EXPORTER_OTLP_ENDPOINT", "OTEL_EXPORTER_OTLP_PROTOCOL",
        "Telemetry__Enabled", "Telemetry__ServiceName", "Telemetry__TracingEnabled", "Telemetry__MetricsEnabled"
    };

        private readonly Dictionary<string, string?> _saved = new();

        [SetUp]
        public void SetUp()
        {
            // WebApplication.CreateBuilder reads real environment variables, so isolate the tests from the machine.
            foreach (var name in EnvVars)
            {
                _saved[name] = Environment.GetEnvironmentVariable(name);
                Environment.SetEnvironmentVariable(name, null);
            }
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var (name, value) in _saved)
            {
                Environment.SetEnvironmentVariable(name, value);
            }
        }

        private static WebApplicationBuilder CreateBuilder(Dictionary<string, string?>? settings = null)
        {
            var builder = WebApplication.CreateBuilder();
            if (settings != null)
            {
                builder.Configuration.AddInMemoryCollection(settings);
            }
            return builder;
        }

        private static string? ServiceNameOf(IServiceProvider services)
        {
            var tracer = services.GetRequiredService<TracerProvider>();
            return tracer.GetResource().Attributes
                .FirstOrDefault(a => a.Key == "service.name").Value as string;
        }

        // ---- the on/off switch ----

        [Test]
        public void AddHmsTelemetry_ByDefault_RegistersTracingAndMetrics()
        {
            var builder = CreateBuilder();
            builder.AddHmsTelemetry("appointments");

            using var app = builder.Build();

            Assert.That(app.Services.GetService<TracerProvider>(), Is.Not.Null);
            Assert.That(app.Services.GetService<MeterProvider>(), Is.Not.Null);
        }

        [Test]
        public void AddHmsTelemetry_WhenDisabledInConfiguration_RegistersNothing()
        {
            var builder = CreateBuilder(new() { ["Telemetry:Enabled"] = "false" });
            builder.AddHmsTelemetry("appointments");

            using var app = builder.Build();

            Assert.That(app.Services.GetService<TracerProvider>(), Is.Null);
            Assert.That(app.Services.GetService<MeterProvider>(), Is.Null);
        }

        [Test]
        public void AddHmsTelemetry_WhenDisabledByCallback_RegistersNothing()
        {
            var builder = CreateBuilder();
            builder.AddHmsTelemetry("appointments", o => o.Enabled = false);

            using var app = builder.Build();

            Assert.That(app.Services.GetService<TracerProvider>(), Is.Null);
        }

        [Test]
        public void AddHmsTelemetry_WithTracingDisabled_RegistersOnlyMetrics()
        {
            var builder = CreateBuilder(new() { ["Telemetry:TracingEnabled"] = "false" });
            builder.AddHmsTelemetry("appointments");

            using var app = builder.Build();

            Assert.That(app.Services.GetService<TracerProvider>(), Is.Null);
            Assert.That(app.Services.GetService<MeterProvider>(), Is.Not.Null);
        }

        [Test]
        public void AddHmsTelemetry_WithMetricsDisabled_RegistersOnlyTracing()
        {
            var builder = CreateBuilder(new() { ["Telemetry:MetricsEnabled"] = "false" });
            builder.AddHmsTelemetry("appointments");

            using var app = builder.Build();

            Assert.That(app.Services.GetService<TracerProvider>(), Is.Not.Null);
            Assert.That(app.Services.GetService<MeterProvider>(), Is.Null);
        }

        // ---- service name precedence: OTEL_SERVICE_NAME > Telemetry:ServiceName > argument ----

        [Test]
        public void ServiceName_WithNothingConfigured_UsesTheArgument()
        {
            var builder = CreateBuilder();
            builder.AddHmsTelemetry("appointments");

            using var app = builder.Build();

            Assert.That(ServiceNameOf(app.Services), Is.EqualTo("appointments"));
        }

        [Test]
        public void ServiceName_WithOptionsValue_BeatsTheArgument()
        {
            var builder = CreateBuilder(new() { ["Telemetry:ServiceName"] = "from-options" });
            builder.AddHmsTelemetry("appointments");

            using var app = builder.Build();

            Assert.That(ServiceNameOf(app.Services), Is.EqualTo("from-options"));
        }

        [Test]
        public void ServiceName_WithStandardEnvSetting_BeatsOptionsAndArgument()
        {
            var builder = CreateBuilder(new()
            {
                ["OTEL_SERVICE_NAME"] = "from-env",
                ["Telemetry:ServiceName"] = "from-options"
            });
            builder.AddHmsTelemetry("appointments");

            using var app = builder.Build();

            Assert.That(ServiceNameOf(app.Services), Is.EqualTo("from-env"));
        }

        // ---- options and exporter wiring ----

        [Test]
        public void Options_AreAvailableThroughDependencyInjection()
        {
            var builder = CreateBuilder(new() { ["Telemetry:ServiceName"] = "from-options" });
            builder.AddHmsTelemetry("appointments");

            using var app = builder.Build();
            var options = app.Services.GetRequiredService<IOptions<TelemetryOptions>>().Value;

            Assert.That(options.ServiceName, Is.EqualTo("from-options"));
            Assert.That(options.Enabled, Is.True);
        }

        [Test]
        public void AddHmsTelemetry_WithEndpointConfigured_StillBuildsAndResolvesProviders()
        {
            // A smoke test: with an endpoint the OTLP exporter is wired up. Nothing listens there, and that must not break startup.
            var builder = CreateBuilder(new()
            {
                ["OTEL_EXPORTER_OTLP_ENDPOINT"] = "http://localhost:4318",
                ["OTEL_EXPORTER_OTLP_PROTOCOL"] = "http/protobuf"
            });
            builder.AddHmsTelemetry("appointments");

            using var app = builder.Build();

            Assert.DoesNotThrow(() => app.Services.GetRequiredService<TracerProvider>());
            Assert.DoesNotThrow(() => app.Services.GetRequiredService<MeterProvider>());
        }
    }
}
