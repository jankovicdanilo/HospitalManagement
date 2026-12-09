namespace HospitalManagement.IntegrationTests.Appointments;

/// <summary>
/// Shared by the Appointments test classes: shortcuts to the clients and test data, helpers to
/// find a free slot and create an appointment, and automatic cleanup of everything created.
/// </summary>
public abstract class AppointmentsTestBase
{
    private readonly List<int> created = [];

    protected static ApiClient Anonymous => DeployedEnvironment.Appointments.Anonymous;
    protected static ApiClient Admin => DeployedEnvironment.Appointments.Admin;
    protected static ApiClient Doctor => DeployedEnvironment.Appointments.Doctor;

    protected static int OwnDoctorId => DeployedEnvironment.DoctorId;
    protected static int OtherDoctorId => DeployedEnvironment.Settings.OtherDoctorId;
    protected static int TestPatientId => DeployedEnvironment.Settings.TestPatientId;

    // Runs after every test, also when it failed, so no test data stays in the real database.
    [TearDown]
    public async Task DeleteCreatedAppointmentsAsync()
    {
        foreach (var id in created)
        {
            var response = await Admin.DeleteAsync(Routes.Appointments.ById(id));
            TestContext.Out.WriteLine($"Cleanup of appointment {id}: {(int)response.StatusCode}");
        }

        created.Clear();
    }

    protected static CreateAppointmentRequest NewRequest(
        int doctorId, DateTime start, TimeSpan duration, string notes = "integration test") =>
        new(TestPatientId, doctorId, start, duration, notes);

    /// <summary>Finds the first free slot of a doctor, starting one week from now, away from real bookings.</summary>
    protected static async Task<(DateTime Start, TimeSpan Duration)> FindFreeSlotAsync(int doctorId)
    {
        var firstDay = DateTime.UtcNow.Date.AddDays(7);

        for (var offset = 0; offset < 21; offset++)
        {
            var date = firstDay.AddDays(offset).ToString("yyyy-MM-dd");
            var response = await Admin.GetAsync($"{Routes.Appointments.FreeSlots}?doctorId={doctorId}&date={date}");

            if (!response.IsSuccess)
            {
                continue; // for example DOCTOR_NOT_AVAILABLE on a day off
            }

            var slots = response.Read<List<TimeSlot>>();
            if (slots.Count > 0)
            {
                return (slots[0].Start, slots[0].End - slots[0].Start);
            }
        }

        throw new InvalidOperationException($"Doctor {doctorId} has no free slot in the next three weeks.");
    }

    /// <summary>Creates an appointment as Admin and registers it for cleanup.</summary>
    protected async Task<int> CreateAppointmentAsync(int doctorId, DateTime start, TimeSpan duration)
    {
        var response = await Admin.PostAsync(Routes.Appointments.Base, NewRequest(doctorId, start, duration));
        AssertApi.Status(response, HttpStatusCode.OK);

        var id = response.Read<IdResponse>().Id;
        created.Add(id);
        return id;
    }

    /// <summary>For an appointment created by some other call that must be cleaned up too.</summary>
    protected void TrackForCleanup(int id) => created.Add(id);

    /// <summary>For an appointment a test already deleted itself.</summary>
    protected void Forget(int id) => created.Remove(id);
}