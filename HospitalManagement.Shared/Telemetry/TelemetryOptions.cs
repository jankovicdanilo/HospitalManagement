using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HospitalManagement.Shared.Telemetry
{
    public sealed class TelemetryOptions
    {
        public const string SectionName = "Telemetry";

        public bool Enabled { get; set; } = true;
        public string? ServiceName { get; set; }
        public bool TracingEnabled { get; set; } = true;
        public bool MetricsEnabled { get; set; } = true;
    }
}
