namespace HospitalManagement.IntegrationTests.Infrastructure;

/// <summary>The clients for one service: anonymous, Admin and Doctor.</summary>
public sealed class ServiceClients
{
    private readonly HttpClient http;
    private readonly string service;

    public ServiceClients(HttpClient http, string service, string adminToken, string doctorToken)
    {
        this.http = http;
        this.service = service;

        Anonymous = WithToken("anonymous", null);
        Admin = WithToken("admin", adminToken);
        Doctor = WithToken("doctor", doctorToken);
    }

    public ApiClient Anonymous { get; }
    public ApiClient Admin { get; }
    public ApiClient Doctor { get; }

    public ApiClient WithToken(string role, string? token) => new(http, $"{service}/{role}", token);
}