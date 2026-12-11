using Microsoft.Extensions.Configuration;

namespace HospitalManagement.IntegrationTests.Configuration;

public sealed class Credentials
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

/// <summary>
/// Settings for a run against the deployed system. They come from testsettings.json (optional, local)
/// and from environment variables with the HMS_ prefix, for example HMS_Admin__Username.
/// Environment variables win, so the pipeline needs no file.
/// </summary>
public sealed class TestSettings
{
    public string AuthUrl { get; set; } = "https://hospital-management.duckdns.org/auth";
    public string AppointmentsUrl { get; set; } = "https://hospital-management.duckdns.org/appointments";
    public Credentials Admin { get; set; } = new();
    public Credentials Doctor { get; set; } = new();
    public int TestPatientId { get; set; }
    public int OtherDoctorId { get; set; }

    public static TestSettings Load()
    {
        var settings = new ConfigurationBuilder()
            .AddUserSecrets<DeployedEnvironment>(optional: true)   // local: your machine only
            .AddEnvironmentVariables(prefix: "HMS_")               // pipeline
            .Build()
            .Get<TestSettings>() ?? new TestSettings();

        settings.Validate();
        return settings;
    }

    // A missing value must fail the run: skipping would let a misconfigured pipeline look green.
    private void Validate()
    {
        var missing = new List<string>();

        if (string.IsNullOrWhiteSpace(AuthUrl)) missing.Add("AuthUrl");
        if (string.IsNullOrWhiteSpace(AppointmentsUrl)) missing.Add("AppointmentsUrl");
        if (string.IsNullOrWhiteSpace(Admin.Username)) missing.Add("Admin:Username");
        if (string.IsNullOrWhiteSpace(Admin.Password)) missing.Add("Admin:Password");
        if (string.IsNullOrWhiteSpace(Doctor.Username)) missing.Add("Doctor:Username");
        if (string.IsNullOrWhiteSpace(Doctor.Password)) missing.Add("Doctor:Password");
        if (TestPatientId <= 0) missing.Add("TestPatientId");
        if (OtherDoctorId <= 0) missing.Add("OtherDoctorId");

        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                $"Missing test settings: {string.Join(", ", missing)}. " +
                "Set them in testsettings.json or as HMS_ environment variables (HMS_Admin__Username).");
        }
    }
}