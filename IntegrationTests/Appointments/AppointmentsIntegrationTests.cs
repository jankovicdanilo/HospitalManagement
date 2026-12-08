using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace HospitalManagement.IntegrationTests.Appointments
{
    public class AppointmentsIntegrationTests
    {
        private const string HealthPath = "appointments/health";
        private const string VersionPath = "appointments/version";
        private const string AppointmentListPath = "appointments/api/appointment";      // assumption
        private const string StatsDataPath = "appointments/api/appointment/stats-data";

        [Test]
        public async Task Health_ReturnsOk()
        {
            // Proves the service is running and reachable through the ingress and TLS.
            var response = await SendAsync(HealthPath, token: null);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        [Test]
        public async Task Version_ReturnsVersionInformation()
        {
            // Proves the deployed build reports its version (the versioning feature, end to end).
            var response = await SendAsync(VersionPath, token: null);
            var body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using var json = JsonDocument.Parse(body);
            Assert.That(json.RootElement.EnumerateObject().Select(p => p.Name),
                Has.Some.EqualTo("version").IgnoreCase);
        }

        [Test]
        public async Task AppointmentList_WithoutToken_ReturnsUnauthorized()
        {
            // Proves the login-required fallback policy is active on the deployed service.
            var response = await SendAsync(AppointmentListPath, token: null);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task AppointmentList_WithInvalidToken_ReturnsUnauthorized()
        {
            // Proves the token is really validated (shared key, issuer, audience), not just present.
            var response = await SendAsync(AppointmentListPath, token: "not-a-real-token");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task AppointmentList_AsAdmin_ReturnsOk()
        {
            // Proves a real Admin token from the Auth service is accepted by Appointments,
            // and that the service can read its database.
            var response = await SendAsync(AppointmentListPath, DeployedEnvironment.AdminToken);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        [Test]
        public async Task AppointmentList_AsDoctor_ReturnsOk()
        {
            // Proves the doctorId claim in a real Doctor token is accepted by the ownership rules.
            var response = await SendAsync(AppointmentListPath, DeployedEnvironment.DoctorToken);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        [Test]
        public async Task StatsData_AsAdmin_ReturnsAppointmentRows()
        {
            // Proves the endpoint that Statistics depends on works for ReportsAccess and returns the agreed shape.
            var (from, to) = LastThirtyDays();
            var response = await SendAsync($"{StatsDataPath}?from={from}&to={to}", DeployedEnvironment.AdminToken);
            var body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using var json = JsonDocument.Parse(body);
            Assert.That(json.RootElement.ValueKind, Is.EqualTo(JsonValueKind.Array));

            foreach (var row in json.RootElement.EnumerateArray().Take(5))
            {
                Assert.That(row.TryGetProperty("doctorId", out _), Is.True);
                Assert.That(row.TryGetProperty("status", out _), Is.True);
                Assert.That(row.TryGetProperty("totalCost", out _), Is.True);
            }
        }

        [Test]
        public async Task StatsData_AsDoctor_ReturnsForbidden()
        {
            // Proves role enforcement with a real token: a Doctor is not allowed to read reports.
            var (from, to) = LastThirtyDays();
            var response = await SendAsync($"{StatsDataPath}?from={from}&to={to}", DeployedEnvironment.DoctorToken);
            var body = await response.Content.ReadAsStringAsync();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            using var json = JsonDocument.Parse(body);
            Assert.That(json.RootElement.GetProperty("errorCode").GetString(), Is.EqualTo("FORBIDDEN"));
        }

        private static async Task<HttpResponseMessage> SendAsync(string path, string? token)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            if (token is not null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            var response = await DeployedEnvironment.HttpClient.SendAsync(request);
            TestContext.Out.WriteLine($"GET {path} (token: {(token is null ? "none" : "yes")}) -> {(int)response.StatusCode}");
            return response;
        }

        private static (string From, string To) LastThirtyDays()
        {
            var today = DateTime.UtcNow.Date;
            return (today.AddDays(-30).ToString("yyyy-MM-dd"), today.ToString("yyyy-MM-dd"));
        }
    }
}
