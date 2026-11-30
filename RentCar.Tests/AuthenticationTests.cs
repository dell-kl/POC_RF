using System.Net;
using RentCar.Api.Authentication;

namespace RentCar.Tests;

public sealed class AuthenticationTests
{
    public static TheoryData<string, string> Operations => new()
    {
        { "GET", "/api/reservas" },
        { "GET", "/api/reservas/1" },
        { "POST", "/api/reservas/1/cancelacion" },
        { "POST", "/api/reservas" },
        { "POST", "/api/vehiculos" }
    };

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task Every_operation_requires_an_authenticated_client(string method, string path)
    {
        using var factory = new RentCarFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("999")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("1,2")]
    [InlineData("2147483648")]
    [InlineData("")]
    public async Task Invalid_identities_are_rejected_on_every_operation(string identity)
    {
        using var factory = new RentCarFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.TryAddWithoutValidation(LaboratoryAuthenticationHandler.HeaderName, identity);

        foreach (var operation in Operations)
        {
            using var request = new HttpRequestMessage(new HttpMethod((string)operation[0]), (string)operation[1]);
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task Multiple_identity_headers_are_rejected()
    {
        using var factory = new RentCarFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(LaboratoryAuthenticationHandler.HeaderName, new[] { "1", "2" });
        using var response = await client.GetAsync("/api/reservas");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("Production", true)]
    [InlineData("Development", true)]
    [InlineData("Testing", false)]
    [InlineData("Laboratory", false)]
    public async Task Lab_identity_requires_allowed_environment_and_explicit_enablement(string environment, bool enabled)
    {
        using var factory = new RentCarFactory(environment: environment, authenticationEnabled: enabled);
        using var client = factory.CreateClientFor(1);
        foreach (var operation in Operations)
        {
            using var request = new HttpRequestMessage(new HttpMethod((string)operation[0]), (string)operation[1]);
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }
}
