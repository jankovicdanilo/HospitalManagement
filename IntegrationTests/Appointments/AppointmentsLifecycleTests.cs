using HospitalManagement.Shared.Models.Enums;

namespace HospitalManagement.IntegrationTests.Appointments;

[TestFixture]
public class AppointmentsLifecycleTests : AppointmentsTestBase
{
    [Test]
    public async Task Appointment_CanBeCreatedUpdatedCompletedAndDeleted()
    {
        var (start, duration) = await FindFreeSlotAsync(OwnDoctorId);

        // Create
        var id = await CreateAppointmentAsync(OwnDoctorId, start, duration);

        // Read: doctor and patient come from the Query service, so this proves that call works
        var get = await Admin.GetAsync(Routes.Appointments.ById(id));
        AssertApi.Status(get, HttpStatusCode.OK);
        var created = get.Read<AppointmentResponse>();
        Assert.Multiple(() =>
        {
            Assert.That(created.Status, Is.EqualTo(AppointmentStatus.Pending));
            Assert.That(created.Doctor, Is.Not.Null);
            Assert.That(created.Patient, Is.Not.Null);
        });

        // Update while pending
        var update = await Admin.PutAsync(Routes.Appointments.Base,
            new UpdateAppointmentRequest(id, TestPatientId, OwnDoctorId, start, duration, "updated by integration test"));
        AssertApi.Status(update, HttpStatusCode.OK);

        var updated = (await Admin.GetAsync(Routes.Appointments.ById(id))).Read<AppointmentResponse>();
        Assert.That(updated.Notes, Is.EqualTo("updated by integration test"));

        // Complete
        var status = await Admin.PatchAsync(Routes.Appointments.Status,
            new UpdateStatusRequest(id, AppointmentStatus.Completed));
        AssertApi.Status(status, HttpStatusCode.OK);

        // Only pending appointments can be updated
        var updateCompleted = await Admin.PutAsync(Routes.Appointments.Base,
            new UpdateAppointmentRequest(id, TestPatientId, OwnDoctorId, start, duration, "must be rejected"));
        AssertApi.Error(updateCompleted, HttpStatusCode.Conflict, "INVALID_STATUS");

        // Delete
        AssertApi.Status(await Admin.DeleteAsync(Routes.Appointments.ById(id)), HttpStatusCode.OK);
        Forget(id);

        AssertApi.Error(await Admin.GetAsync(Routes.Appointments.ById(id)), HttpStatusCode.NotFound, "INVALID_ID");
    }

    [Test]
    public async Task Create_ForTakenSlot_ReturnsConflict()
    {
        // Proves the double-booking rule works against real data.
        var (start, duration) = await FindFreeSlotAsync(OwnDoctorId);
        await CreateAppointmentAsync(OwnDoctorId, start, duration);

        var second = await Admin.PostAsync(Routes.Appointments.Base, NewRequest(OwnDoctorId, start, duration, "double booking"));

        AssertApi.Error(second, HttpStatusCode.Conflict, "DOCTOR_SLOT_TAKEN");
    }

    [Test]
    public async Task Doctor_CannotReadAnotherDoctorsAppointment()
    {
        // Proves the ownership rule with a real Doctor token.
        var (start, duration) = await FindFreeSlotAsync(OtherDoctorId);
        var id = await CreateAppointmentAsync(OtherDoctorId, start, duration);

        var response = await Doctor.GetAsync(Routes.Appointments.ById(id));

        AssertApi.Error(response, HttpStatusCode.Forbidden, "NOT_YOUR_APPOINTMENT");
    }

    [Test]
    public async Task Doctor_ListContainsOnlyOwnAppointments_EvenWhenAnotherDoctorIsRequested()
    {
        // The controller overwrites the doctorId filter for Doctors; this proves it end to end.
        var (ownStart, ownDuration) = await FindFreeSlotAsync(OwnDoctorId);
        var ownId = await CreateAppointmentAsync(OwnDoctorId, ownStart, ownDuration);

        var (otherStart, otherDuration) = await FindFreeSlotAsync(OtherDoctorId);
        var otherId = await CreateAppointmentAsync(OtherDoctorId, otherStart, otherDuration);

        // Both appointments belong to the same test patient, so the doctor filter is the only thing separating them
        var response = await Doctor.GetAsync(
            $"{Routes.Appointments.Base}?doctorId={OtherDoctorId}&patientId={TestPatientId}");

        AssertApi.Status(response, HttpStatusCode.OK);
        var items = response.Read<PagedResponse<AppointmentListItem>>().Items;
        Assert.Multiple(() =>
        {
            Assert.That(items.Select(i => i.Id), Has.Member(ownId));
            Assert.That(items.Select(i => i.Id), Does.Not.Contain(otherId));
            Assert.That(items.Select(i => i.DoctorId), Has.All.EqualTo(OwnDoctorId));
        });
    }

    [Test]
    public async Task Doctor_CannotCreateAppointmentForAnotherDoctor()
    {
        var (start, duration) = await FindFreeSlotAsync(OtherDoctorId);

        var response = await Doctor.PostAsync(Routes.Appointments.Base, NewRequest(OtherDoctorId, start, duration, "must be rejected"));

        // If the rule were broken an appointment exists now: register it for cleanup before asserting.
        if (response.IsSuccess)
        {
            TrackForCleanup(response.Read<IdResponse>().Id);
        }

        AssertApi.Status(response, HttpStatusCode.Forbidden);
    }
}