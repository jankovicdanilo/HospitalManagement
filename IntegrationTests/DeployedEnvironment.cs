namespace HospitalManagement.IntegrationTests;

public sealed record LoginRequest(string Username, string Password);
public sealed record LoginResponse(string Username, string Email, string Role, int? DoctorId, string Token);

/// <summary>
/// Runs once before all tests. Reads the settings, builds one HTTP client per service and logs in
/// the Admin and Doctor test accounts, so tests only use the ready-made clients.
/// </summary>
[SetUpFixture]
public class DeployedEnvironment
{
    private static readonly List<HttpClient> httpClients = [];

    public static TestSettings Settings { get; private set; } = null!;
    public static ServiceClients Appointments { get; private set; } = null!;
    public static int DoctorId { get; private set; }

    [OneTimeSetUp]
    public async Task SetUpAsync()
    {
        Settings = TestSettings.Load();
        TestContext.Out.WriteLine($"Auth: {Settings.AuthUrl}");
        TestContext.Out.WriteLine($"Appointments: {Settings.AppointmentsUrl}");

        var auth = new ApiClient(CreateHttpClient(Settings.AuthUrl), "auth/anonymous", null);
        var admin = await LoginAsync(auth, Settings.Admin);
        var doctor = await LoginAsync(auth, Settings.Doctor);

        Appointments = new ServiceClients(CreateHttpClient(Settings.AppointmentsUrl), "appointments", admin.Token, doctor.Token);
        DoctorId = doctor.DoctorId ?? throw new InvalidOperationException("The test doctor account has no doctorId.");
    }

    [OneTimeTearDown]
    public void TearDown()
    {
        foreach (var client in httpClients)
        {
            client.Dispose();
        }

        httpClients.Clear();
    }

    private static HttpClient CreateHttpClient(string baseUrl)
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(30)
        };

        httpClients.Add(client);
        return client;
    }

    private static async Task<LoginResponse> LoginAsync(ApiClient auth, Credentials credentials)
    {
        var response = await auth.PostAsync(Routes.Login, new LoginRequest(credentials.Username, credentials.Password));

        if (!response.IsSuccess)
        {
            throw new InvalidOperationException(
                $"Login for '{credentials.Username}' failed with {(int)response.StatusCode}: {response.Body}");
        }

        TestContext.Out.WriteLine($"Logged in as '{credentials.Username}'");
        return response.Read<LoginResponse>();
    }
}