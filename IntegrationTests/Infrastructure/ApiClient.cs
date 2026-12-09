using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace HospitalManagement.IntegrationTests.Infrastructure;

/// <summary>An HttpClient bound to one user (or none), so tests read as Admin.GetAsync(...).</summary>
public sealed class ApiClient
{
    private readonly HttpClient http;
    private readonly string role;
    private readonly string? token;

    public ApiClient(HttpClient http, string role, string? token)
    {
        this.http = http;
        this.role = role;
        this.token = token;
    }

    public Task<ApiResponse> GetAsync(string path) => SendAsync(HttpMethod.Get, path);
    public Task<ApiResponse> DeleteAsync(string path) => SendAsync(HttpMethod.Delete, path);
    public Task<ApiResponse> PostAsync(string path, object body) => SendAsync(HttpMethod.Post, path, body);
    public Task<ApiResponse> PutAsync(string path, object body) => SendAsync(HttpMethod.Put, path, body);
    public Task<ApiResponse> PatchAsync(string path, object body) => SendAsync(HttpMethod.Patch, path, body);

    private async Task<ApiResponse> SendAsync(HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: ApiJson.ForWriting);
        }

        using var response = await http.SendAsync(request);
        var content = await response.Content.ReadAsStringAsync();

        TestContext.Out.WriteLine($"[{role}] {method} {path} -> {(int)response.StatusCode}");
        return new ApiResponse(response.StatusCode, content);
    }
}