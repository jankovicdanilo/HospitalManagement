namespace HospitalManagement.IntegrationTests.Appointments;

[TestFixture]
public class AppointmentsAccessTests : AppointmentsTestBase
{
    [Test]
    public async Task Health_ReturnsOk()
    {
        // Proves the service is running and reachable through the ingress and TLS.
        var response = await Anonymous.GetAsync(Routes.Appointments.Health);

        AssertApi.Status(response, HttpStatusCode.OK);
    }

    [Test]
    public async Task Version_ReturnsVersionInformation()
    {
        // Proves the deployed build reports its version (the versioning feature, end to end).
        var response = await Anonymous.GetAsync(Routes.Appointments.Version);

        AssertApi.Status(response, HttpStatusCode.OK);
        using var json = response.ToJson();
        Assert.That(json.RootElement.EnumerateObject().Select(p => p.Name), Has.Some.EqualTo("version").IgnoreCase);
    }

    [Test]
    public async Task List_WithoutToken_ReturnsUnauthorized()
    {
        // Proves the login-required fallback policy is active on the deployed service.
        var response = await Anonymous.GetAsync(Routes.Appointments.Base);

        AssertApi.Status(response, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task List_WithInvalidToken_ReturnsUnauthorized()
    {
        // Proves the token is really validated (shared key, issuer, audience), not just present.
        var client = DeployedEnvironment.Appointments.WithToken("invalid-token", "not-a-real-token");

        var response = await client.GetAsync(Routes.Appointments.Base);

        AssertApi.Status(response, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task List_AsAdmin_ReturnsOk()
    {
        // Proves a real Admin token from the Auth service is accepted, and the database is readable.
        AssertApi.Status(await Admin.GetAsync(Routes.Appointments.Base), HttpStatusCode.OK);
    }

    [Test]
    public async Task List_AsDoctor_ReturnsOk()
    {
        // Proves the doctorId claim of a real Doctor token is accepted by the ownership rules.
        AssertApi.Status(await Doctor.GetAsync(Routes.Appointments.Base), HttpStatusCode.OK);
    }

    [Test]
    public async Task StatsData_AsAdmin_ReturnsAppointmentRows()
    {
        // Proves the endpoint that Statistics depends on works for ReportsAccess and keeps its shape.
        var response = await Admin.GetAsync($"{Routes.Appointments.StatsData}?{LastThirtyDays()}");

        AssertApi.Status(response, HttpStatusCode.OK);
        using var json = response.ToJson();
        Assert.That(json.RootElement.ValueKind, Is.EqualTo(JsonValueKind.Array));

        foreach (var row in json.RootElement.EnumerateArray().Take(5))
        {
            Assert.Multiple(() =>
            {
                Assert.That(row.TryGetProperty("doctorId", out _), Is.True);
                Assert.That(row.TryGetProperty("status", out _), Is.True);
                Assert.That(row.TryGetProperty("totalCost", out _), Is.True);
            });
        }
    }

    [Test]
    public async Task StatsData_AsDoctor_ReturnsForbidden()
    {
        // Proves role enforcement with a real token: a Doctor is not allowed to read reports.
        var response = await Doctor.GetAsync($"{Routes.Appointments.StatsData}?{LastThirtyDays()}");

        AssertApi.Error(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    private static string LastThirtyDays()
    {
        var today = DateTime.UtcNow.Date;
        return $"from={today.AddDays(-30):yyyy-MM-dd}&to={today:yyyy-MM-dd}";
    }
}