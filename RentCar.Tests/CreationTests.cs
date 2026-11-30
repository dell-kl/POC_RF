using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RentCar.Api.Contracts;
using RentCar.Api.Data;
using RentCar.Api.Models;

namespace RentCar.Tests;

public sealed class CreationTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Client_can_create_read_and_cancel_a_reservation(int clientId)
    {
        using var factory = new RentCarFactory();
        using var client = factory.CreateClientFor(clientId);
        using var otherClient = factory.CreateClientFor(clientId == 1 ? 2 : 1);
        using var response = await client.PostAsJsonAsync("/api/reservas", new
        {
            vehiculoId = 1, fechaInicio = "2027-01-10", fechaFin = "2027-01-13"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<ReservaResponse>(ReservationTests.JsonOptions);
        Assert.NotNull(created);
        Assert.True(created.Id > 10);
        Assert.Equal(clientId, created.ClienteId);
        Assert.Equal("Toyota Corolla (LAB001)", created.Vehiculo);
        Assert.Equal(1, created.VehiculoId);
        Assert.Equal(new DateOnly(2027, 1, 10), created.FechaInicio);
        Assert.Equal(new DateOnly(2027, 1, 13), created.FechaFin);
        Assert.Equal(EstadoReserva.Confirmada, created.Estado);
        Assert.NotNull(response.Headers.Location);
        Assert.Equal($"/api/reservas/{created.Id}", response.Headers.Location.AbsolutePath);
        Assert.Equal(created, await client.GetFromJsonAsync<ReservaResponse>(response.Headers.Location,
            ReservationTests.JsonOptions));

        var ownList = await client.GetFromJsonAsync<ReservaResponse[]>("/api/reservas", ReservationTests.JsonOptions);
        Assert.Equal(6, ownList!.Length);
        Assert.Contains(created, ownList);
        var otherList = await otherClient.GetFromJsonAsync<ReservaResponse[]>("/api/reservas", ReservationTests.JsonOptions);
        Assert.Equal(5, otherList!.Length);
        using var foreignDetail = await otherClient.GetAsync(response.Headers.Location);
        using var foreignCancel = await otherClient.PostAsync($"/api/reservas/{created.Id}/cancelacion", null);
        Assert.Equal(HttpStatusCode.NotFound, foreignDetail.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignCancel.StatusCode);

        using var cancel = await client.PostAsync($"/api/reservas/{created.Id}/cancelacion", null);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        var detail = await client.GetFromJsonAsync<ReservaResponse>(response.Headers.Location,
            ReservationTests.JsonOptions);
        Assert.Equal(created with { Estado = EstadoReserva.Cancelada }, detail);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RentCarDbContext>();
        Assert.Equal(11, await db.Reservas.CountAsync());
        Assert.Equal(EstadoReserva.Cancelada, (await db.Reservas.FindAsync(created.Id))!.Estado);
    }

    public static TheoryData<string> InvalidRequests => new()
    {
        "{}",
        "null",
        "{",
        "{\"vehiculoId\":1}",
        "{\"fechaInicio\":\"2027-01-10\",\"fechaFin\":\"2027-01-12\"}",
        "{\"vehiculoId\":null,\"fechaInicio\":\"2027-01-10\",\"fechaFin\":\"2027-01-12\"}",
        "{\"vehiculoId\":0,\"fechaInicio\":\"2027-01-10\",\"fechaFin\":\"2027-01-12\"}",
        "{\"vehiculoId\":-1,\"fechaInicio\":\"2027-01-10\",\"fechaFin\":\"2027-01-12\"}",
        "{\"vehiculoId\":1,\"fechaInicio\":null,\"fechaFin\":\"2027-01-12\"}",
        "{\"vehiculoId\":1,\"fechaInicio\":\"2027-01-10\",\"fechaFin\":null}",
        "{\"vehiculoId\":1,\"fechaFin\":\"2027-01-12\"}",
        "{\"vehiculoId\":1,\"fechaInicio\":\"2027-01-10\"}",
        "{\"vehiculoId\":1,\"fechaInicio\":\"fecha-invalida\",\"fechaFin\":\"2027-01-12\"}",
        "{\"vehiculoId\":1,\"fechaInicio\":\"2027-02-30\",\"fechaFin\":\"2027-03-02\"}",
        "{\"vehiculoId\":1,\"fechaInicio\":\"2027-01-12\",\"fechaFin\":\"2027-01-10\"}",
        "{\"vehiculoId\":999,\"fechaInicio\":\"2027-01-10\",\"fechaFin\":\"2027-01-12\"}",
        "{\"vehiculoId\":2147483648,\"fechaInicio\":\"2027-01-10\",\"fechaFin\":\"2027-01-12\"}",
        "{\"vehiculoId\":\"abc\",\"fechaInicio\":\"2027-01-10\",\"fechaFin\":\"2027-01-12\"}",
        "{\"vehiculo\":\"Auto antiguo\",\"fechaInicio\":\"2027-01-10\",\"fechaFin\":\"2027-01-12\"}"
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task Invalid_creation_returns_validation_errors_and_does_not_write(string json)
    {
        using var factory = new RentCarFactory();
        using var client = factory.CreateClientFor(1);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync("/api/reservas", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
        Assert.NotEmpty(problem.GetProperty("errors").EnumerateObject());
        using var scope = factory.Services.CreateScope();
        Assert.Equal(10, await scope.ServiceProvider.GetRequiredService<RentCarDbContext>().Reservas.CountAsync());
    }

    [Fact]
    public async Task Creation_accepts_same_day_dates()
    {
        using var factory = new RentCarFactory();
        using var client = factory.CreateClientFor(1);
        using var response = await client.PostAsJsonAsync("/api/reservas", new
        {
            vehiculoId = 10, fechaInicio = "2027-01-10", fechaFin = "2027-01-10"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<ReservaResponse>(ReservationTests.JsonOptions);
        Assert.Equal(10, created!.VehiculoId);
        Assert.Equal(created.FechaInicio, created.FechaFin);
    }

    [Fact]
    public async Task Creation_cannot_override_owner_id_or_initial_state()
    {
        using var factory = new RentCarFactory();
        using var client = factory.CreateClientFor(1);
        var original = await client.GetFromJsonAsync<ReservaResponse>("/api/reservas/1", ReservationTests.JsonOptions);
        using var response = await client.PostAsJsonAsync("/api/reservas?clienteId=2", new
        {
            id = 1, clienteId = 2, estado = "Cancelada", vehiculo = "Texto no autorizado", vehiculoId = 1,
            fechaInicio = "2027-01-10", fechaFin = "2027-01-13"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<ReservaResponse>(ReservationTests.JsonOptions);
        Assert.True(created!.Id > 10);
        Assert.Equal(1, created.ClienteId);
        Assert.Equal("Toyota Corolla (LAB001)", created.Vehiculo);
        Assert.Equal(EstadoReserva.Confirmada, created.Estado);
        Assert.Equal(original, await client.GetFromJsonAsync<ReservaResponse>("/api/reservas/1", ReservationTests.JsonOptions));
    }

    [Fact]
    public async Task Created_reservations_and_their_cancellation_survive_restart_and_seed()
    {
        var directory = Path.Combine(Path.GetTempPath(), "rentcar-tests", Guid.NewGuid().ToString("N"));
        var databasePath = Path.Combine(directory, "rentcar.db");
        try
        {
            ReservaResponse created;
            using (var firstHost = new RentCarFactory(databasePath))
            using (var client = firstHost.CreateClientFor(1))
            {
                using var response = await client.PostAsJsonAsync("/api/reservas", new
                {
                    vehiculoId = 1, fechaInicio = "2027-01-10", fechaFin = "2027-01-13"
                });
                Assert.Equal(HttpStatusCode.Created, response.StatusCode);
                created = (await response.Content.ReadFromJsonAsync<ReservaResponse>(ReservationTests.JsonOptions))!;
            }

            using (var secondHost = new RentCarFactory(databasePath))
            using (var client = secondHost.CreateClientFor(1))
            {
                Assert.Equal(created, await client.GetFromJsonAsync<ReservaResponse>($"/api/reservas/{created.Id}",
                    ReservationTests.JsonOptions));
                using var cancel = await client.PostAsync($"/api/reservas/{created.Id}/cancelacion", null);
                Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
            }

            using (var thirdHost = new RentCarFactory(databasePath))
            using (var client = thirdHost.CreateClientFor(1))
            {
                Assert.Equal(created with { Estado = EstadoReserva.Cancelada },
                    await client.GetFromJsonAsync<ReservaResponse>($"/api/reservas/{created.Id}", ReservationTests.JsonOptions));
                using var scope = thirdHost.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<RentCarDbContext>();
                await DatabaseInitializer.InitializeAsync(db);
                Assert.Equal(2, await db.Clientes.CountAsync());
                Assert.Equal(11, await db.Reservas.CountAsync());
            }
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
}
