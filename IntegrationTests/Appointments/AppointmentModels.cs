using HospitalManagement.Shared.Models.Enums;

namespace HospitalManagement.IntegrationTests.Appointments;

public sealed record CreateAppointmentRequest(
    int PatientId, int DoctorId, DateTime DateTime, TimeSpan Duration, string? Notes);

public sealed record UpdateAppointmentRequest(
    int Id, int PatientId, int DoctorId, DateTime DateTime, TimeSpan Duration, string? Notes);

public sealed record UpdateStatusRequest(int Id, AppointmentStatus Status);

public sealed record IdResponse(int Id);

public sealed record TimeSlot(DateTime Start, DateTime End);

public sealed record AppointmentResponse(
    int Id, AppointmentStatus Status, string? Notes, JsonElement? Doctor, JsonElement? Patient);

public sealed record AppointmentListItem(int Id, int DoctorId, int PatientId, AppointmentStatus Status);

public sealed record PagedResponse<T>(List<T> Items, int TotalCount, int PageNumber, int PageSize);