namespace HospitalManagement.IntegrationTests.Infrastructure;

public static class AssertApi
{
    public static void Status(ApiResponse response, HttpStatusCode expected) =>
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"Response body: {response.Body}");

    /// <summary>Checks the status and the errorCode of the API's error body together.</summary>
    public static void Error(ApiResponse response, HttpStatusCode expected, string errorCode)
    {
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(expected), $"Response body: {response.Body}");
            Assert.That(response.ErrorCode, Is.EqualTo(errorCode), $"Response body: {response.Body}");
        });
    }
}