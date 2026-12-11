using System.Text.Json.Serialization;

namespace HospitalManagement.IntegrationTests.Infrastructure;

internal static class ApiJson
{
    // Reading accepts enums as names or numbers, whichever the API sends.
    public static readonly JsonSerializerOptions ForReading = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    // Writing sends enums as numbers, which the API accepts with or without a string enum converter.
    public static readonly JsonSerializerOptions ForWriting = new(JsonSerializerDefaults.Web);
}