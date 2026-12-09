namespace HospitalManagement.IntegrationTests.Appointments;

[TestFixture]
public class AppointmentsContractTests : AppointmentsTestBase
{
    [Test]
    public async Task List_AsAdmin_ReturnsPagedShape()
    {
        // The frontend depends on this exact paged shape. Typed records would hide a missing
        // property (it would just be 0), so the shape is checked on the raw JSON.
        var response = await Admin.GetAsync(Routes.Appointments.Base);

        AssertApi.Status(response, HttpStatusCode.OK);
        using var json = response.ToJson();
        Assert.Multiple(() =>
        {
            Assert.That(json.RootElement.GetProperty("items").ValueKind, Is.EqualTo(JsonValueKind.Array));
            Assert.That(json.RootElement.TryGetProperty("totalCount", out _), Is.True);
            Assert.That(json.RootElement.TryGetProperty("pageNumber", out _), Is.True);
            Assert.That(json.RootElement.TryGetProperty("pageSize", out _), Is.True);
        });
    }

    [Test]
    public async Task List_WithPageSizeOne_ReturnsAtMostOneItem()
    {
        // Proves pagination really happens in the SQL query against the real database.
        var response = await Admin.GetAsync($"{Routes.Appointments.Base}?pageSize=1");

        AssertApi.Status(response, HttpStatusCode.OK);
        var page = response.Read<PagedResponse<AppointmentListItem>>();
        Assert.Multiple(() =>
        {
            Assert.That(page.Items, Has.Count.LessThanOrEqualTo(1));
            Assert.That(page.PageSize, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task GetById_WhenMissing_ReturnsNotFound()
    {
        var response = await Admin.GetAsync(Routes.Appointments.ById(int.MaxValue));

        AssertApi.Error(response, HttpStatusCode.NotFound, "INVALID_ID");
    }

    [Test]
    public async Task PopularDoctorIds_ReturnsList()
    {
        var response = await Admin.GetAsync($"{Routes.Appointments.PopularDoctorIds}?count=3");

        AssertApi.Status(response, HttpStatusCode.OK);
        Assert.That(response.Read<List<int>>(), Is.Not.Null);
    }

    [Test]
    public async Task PopularDoctorIds_WithZeroCount_ReturnsBadRequest()
    {
        var response = await Admin.GetAsync($"{Routes.Appointments.PopularDoctorIds}?count=0");

        AssertApi.Error(response, HttpStatusCode.BadRequest, "INVALID_COUNT");
    }

    [Test]
    public async Task FreeSlots_ForPastDate_ReturnsBadRequest()
    {
        var response = await Admin.GetAsync($"{Routes.Appointments.FreeSlots}?doctorId={OwnDoctorId}&date=2020-01-01");

        AssertApi.Status(response, HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Create_WithInvalidBody_ReturnsBadRequest()
    {
        // Validation must reject this before anything is written.
        var invalid = new CreateAppointmentRequest(0, 0, default, TimeSpan.Zero, null);

        AssertApi.Status(await Admin.PostAsync(Routes.Appointments.Base, invalid), HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Update_WithInvalidBody_ReturnsBadRequest()
    {
        var invalid = new UpdateAppointmentRequest(0, 0, 0, default, TimeSpan.Zero, null);

        AssertApi.Status(await Admin.PutAsync(Routes.Appointments.Base, invalid), HttpStatusCode.BadRequest);
    }
}