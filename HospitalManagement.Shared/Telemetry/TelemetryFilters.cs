using Microsoft.AspNetCore.Http;

namespace HospitalManagement.Shared.Telemetry
{
    public static class TelemetryFilters
    {
        public static bool ShouldTrace(HttpContext context) => ShouldTrace(context.Request.Path);

        public static bool ShouldTrace(PathString path) => !path.StartsWithSegments("/health");
    }
}
