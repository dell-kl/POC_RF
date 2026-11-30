using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using RentCar.Api.Authentication;

namespace RentCar.Tests;

public sealed class SwaggerTests
{
    [Theory]
    [InlineData("Laboratory")]
    [InlineData("Testing")]
    public async Task Documentation_loads_anonymously_and_describes_how_to_authenticate_operations(string environment)
    {
        using var factory = new RentCarFactory(environment: environment);
        using var client = factory.CreateClient();

        using var page = await client.GetAsync("/swagger");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal("text/html", page.Content.Headers.ContentType?.MediaType);
        Assert.Contains("swagger-ui", await page.Content.ReadAsStringAsync());

        using var script = await client.GetAsync("/swagger/swagger-ui-bundle.js");
        Assert.Equal(HttpStatusCode.OK, script.StatusCode);
        Assert.Contains("SwaggerUIBundle", await script.Content.ReadAsStringAsync());
        using var stylesheet = await client.GetAsync("/swagger/swagger-ui.css");
        Assert.Equal(HttpStatusCode.OK, stylesheet.StatusCode);
        Assert.Contains("/openapi/v1.json", await client.GetStringAsync("/swagger/index.js"));

        var contract = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var scheme = contract.GetProperty("components").GetProperty("securitySchemes")
            .GetProperty(LaboratoryAuthenticationHandler.SchemeName);
        Assert.Equal("apiKey", scheme.GetProperty("type").GetString());
        Assert.Equal("header", scheme.GetProperty("in").GetString());
        Assert.Equal(LaboratoryAuthenticationHandler.HeaderName, scheme.GetProperty("name").GetString());
        var requirement = Assert.Single(contract.GetProperty("security").EnumerateArray());
        Assert.Empty(requirement.GetProperty(LaboratoryAuthenticationHandler.SchemeName).EnumerateArray());

        var paths = contract.GetProperty("paths");
        Assert.Equal(4, paths.EnumerateObject().Count());
        var registration = paths.GetProperty("/api/vehiculos").GetProperty("post");
        foreach (var status in new[] { "201", "400", "401", "409" })
            Assert.True(registration.GetProperty("responses").TryGetProperty(status, out _));
        var creation = paths.GetProperty("/api/reservas").GetProperty("post");
        Assert.True(creation.GetProperty("requestBody").GetProperty("required").GetBoolean());
        Assert.True(creation.GetProperty("responses").TryGetProperty("201", out _));
        Assert.True(creation.GetProperty("responses").TryGetProperty("400", out _));
        Assert.True(creation.GetProperty("responses").TryGetProperty("401", out _));
        foreach (var operation in AuthenticationTests.Operations)
        {
            var method = (string)operation[0];
            var path = (string)operation[1];
            Assert.True(paths.GetProperty(path.Replace("/1", "/{id}"))
                .TryGetProperty(method.ToLowerInvariant(), out _));

            using var anonymousRequest = new HttpRequestMessage(new HttpMethod(method), path);
            using var unauthorized = await client.SendAsync(anonymousRequest);
            Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

            // Emula el encabezado que Swagger UI obtiene del esquema API key y de Authorize.
            using var authorizedRequest = new HttpRequestMessage(new HttpMethod(method), path);
            authorizedRequest.Headers.Add(scheme.GetProperty("name").GetString()!, "1");
            var isCreation = method == "POST" && path == "/api/reservas";
            if (isCreation)
                authorizedRequest.Content = JsonContent.Create(new
                {
                    vehiculoId = 1, fechaInicio = "2027-01-10", fechaFin = "2027-01-12"
                });
            var isRegistration = path == "/api/vehiculos";
            if (isRegistration)
                authorizedRequest.Content = JsonContent.Create(new
                {
                    placa = "SWG123", marca = "Toyota", modelo = "Corolla", color = "Blanco",
                    anio = 2024, precioPorDia = 150000m
                });
            using var authorized = await client.SendAsync(authorizedRequest);
            Assert.Equal(isCreation || isRegistration ? HttpStatusCode.Created : HttpStatusCode.OK, authorized.StatusCode);
        }
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task Documentation_is_not_exposed_outside_laboratory_environments(string environment)
    {
        using var factory = new RentCarFactory(environment: environment);
        using var client = factory.CreateClient();
        foreach (var path in new[] { "/swagger", "/swagger/index.html", "/swagger/swagger-ui-bundle.js", "/openapi/v1.json" })
        {
            using var response = await client.GetAsync(path);
            // La política fallback también protege las rutas no registradas.
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }
}
