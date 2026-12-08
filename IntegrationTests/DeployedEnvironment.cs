using System.Net.Http.Json;
using System.Text.Json;


/* 
 <summary>
 Shared setup for tests that run against the deployed system. NUnit runs it once before every
 fixture in this namespace and below. It reads the address and the two test accounts from
 environment variables and logs both accounts in.
 </summary> 
*/

namespace HospitalManagement.IntegrationTests
{
    [SetUpFixture]
    public class DeployedEnvironment
    {
        private const string DefaultBaseUrl = "https://hospital-management.duckdns.org";

        public static HttpClient HttpClient { get; private set; } = null!;
        public static string AdminToken { get; private set; } = string.Empty;
        public static string DoctorToken { get; private set; } = string.Empty;
        public static int DoctorId { get; private set; }

        [OneTimeSetUp]
        public async Task SetUpAsync()
        {
            var baseUrl = Environment.GetEnvironmentVariable("HMS_BASE_URL") ?? DefaultBaseUrl;
            HttpClient = new HttpClient { BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"), Timeout = TimeSpan.FromSeconds(30) };
            TestContext.Out.WriteLine($"Running integration tests against {baseUrl}");

            var (adminToken, _) = await LoginAsync("HMS_ADMIN_USERNAME", "HMS_ADMIN_PASSWORD");
            var (doctorToken, doctorId) = await LoginAsync("HMS_DOCTOR_USERNAME", "HMS_DOCTOR_PASSWORD");

            AdminToken = adminToken;
            DoctorToken = doctorToken;
            DoctorId = doctorId ?? throw new InvalidOperationException("The test doctor account has no doctorId.");
        }

        [OneTimeTearDown]
        public void TearDown() => HttpClient.Dispose();

        private static async Task<(string Token, int? DoctorId)> LoginAsync(string usernameVariable, string passwordVariable)
        {
            var username = Required(usernameVariable);
            var password = Required(passwordVariable);

            var response = await HttpClient.PostAsJsonAsync("auth/api/auth/login", new { username, password });
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"Login for '{username}' failed with {(int)response.StatusCode}: {body}");
            }

            using var json = JsonDocument.Parse(body);
            var token = json.RootElement.GetProperty("token").GetString() ?? throw new InvalidOperationException("Login response has no token");

            int? doctorId = json.RootElement.TryGetProperty("doctorId", out var id) && id.ValueKind == JsonValueKind.Number
                ? id.GetInt32()
                : null;

            TestContext.Out.WriteLine($"Logged in as '{username}'");
            return (token, doctorId);
        }

        private static string Required(string name) =>
            Environment.GetEnvironmentVariable(name)
            ?? throw new InvalidOperationException($"The environment variable {name} is not set.");
    }
}
