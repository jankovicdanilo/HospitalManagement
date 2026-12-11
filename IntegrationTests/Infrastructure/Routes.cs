namespace HospitalManagement.IntegrationTests.Infrastructure;

/// <summary>Paths inside each service. The service address comes from the settings.</summary>
public static class Routes
{
    public const string Login = "api/auth/login";

    public static class Appointments
    {
        public const string Health = "health";
        public const string Version = "version";
        public const string Base = "api/appointment";
        public const string FreeSlots = Base + "/free-slots";
        public const string Status = Base + "/status";
        public const string StatsData = Base + "/stats-data";
        public const string PopularDoctorIds = Base + "/doctors/popular-ids";

        public static string ById(int id) => $"{Base}/{id}";
    }
}