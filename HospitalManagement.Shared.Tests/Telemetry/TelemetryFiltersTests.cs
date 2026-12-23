using HospitalManagement.Shared.Telemetry;
using Microsoft.AspNetCore.Http;
using NUnit.Framework;

namespace HospitalManagement.Shared.Tests.Telemetry
{
    [TestFixture]
    public class TelemetryFiltersTests
    {
        [TestCase("/health", false)]
        [TestCase("/health/live", false)]
        [TestCase("/HEALTH", false)]
        [TestCase("/api/appointments", true)]
        [TestCase("/api/health", true)]
        [TestCase("/healthcheck", true)]
        [TestCase("/", true)]
        public void ShouldTrace_ByPath_ReturnsExpected(string path, bool expected)
        {
            Assert.That(TelemetryFilters.ShouldTrace(new PathString(path)), Is.EqualTo(expected));
        }

        [Test]
        public void ShouldTrace_HttpContext_UserRequestPath()
        {
            var context = new DefaultHttpContext();
            context.Request.Path = "/health";

            Assert.That(TelemetryFilters.ShouldTrace(context), Is.False);
        }
    }
}
