using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using RentCar.Api.Authentication;

namespace RentCar.Tests;

public sealed class RentCarFactory : WebApplicationFactory<Program>
{
    private readonly bool ownsDirectory;
    private readonly string environment;
    private readonly bool authenticationEnabled;
    public string DatabasePath { get; }

    public RentCarFactory(string? databasePath = null, string environment = "Testing",
        bool authenticationEnabled = true)
    {
        ownsDirectory = databasePath is null;
        DatabasePath = databasePath ?? Path.Combine(Path.GetTempPath(), "rentcar-tests",
            Guid.NewGuid().ToString("N"), "rentcar.db");
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        this.environment = environment;
        this.authenticationEnabled = authenticationEnabled;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:RentCar"] = $"Data Source={DatabasePath};Pooling=False",
                ["LaboratoryAuthentication:Enabled"] = authenticationEnabled.ToString(),
                ["Logging:LogLevel:Default"] = "Warning",
                ["Logging:LogLevel:Microsoft.AspNetCore"] = "Warning"
            }));
    }

    public HttpClient CreateClientFor(int clientId)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(LaboratoryAuthenticationHandler.HeaderName, clientId.ToString());
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && ownsDirectory && Directory.Exists(Path.GetDirectoryName(DatabasePath)))
            Directory.Delete(Path.GetDirectoryName(DatabasePath)!, recursive: true);
    }
}
