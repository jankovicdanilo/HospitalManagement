namespace HospitalManagement.IntegrationTests.Infrastructure;

public sealed record ErrorBody(string? Message, string? ErrorCode);

/// <summary>A response whose body has already been read, so tests never deal with streams.</summary>
public sealed class ApiResponse
{
    public ApiResponse(HttpStatusCode statusCode, string body)
    {
        StatusCode = statusCode;
        Body = body;
    }

    public HttpStatusCode StatusCode { get; }
    public string Body { get; }
    public bool IsSuccess => (int)StatusCode is >= 200 and < 300;

    /// <summary>The errorCode of the API's error body, or null when there is none.</summary>
    public string? ErrorCode
    {
        get
        {
            try
            {
                return JsonSerializer.Deserialize<ErrorBody>(Body, ApiJson.ForReading)?.ErrorCode;
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }

    public T Read<T>() =>
        JsonSerializer.Deserialize<T>(Body, ApiJson.ForReading)
        ?? throw new InvalidOperationException($"The response body is empty or null. Body: {Body}");

    /// <summary>For checks on the raw shape, for example that a property exists. Dispose it.</summary>
    public JsonDocument ToJson() => JsonDocument.Parse(Body);
}