global using System.Net;
global using System.Text.Json;
global using HospitalManagement.IntegrationTests.Configuration;
global using HospitalManagement.IntegrationTests.Infrastructure;

// Every test in this project is an integration test. Set once here, so it cannot be forgotten
// and these tests never run in the normal PR build (which filters with TestCategory!=Integration).
[assembly: Category("Integration")]