using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RentCar.Api.Contracts;
using RentCar.Api.Data;
using RentCar.Api.Models;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace RentCar.Tests;

public sealed class ReservationTests
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task OpenApi_describes_the_same_string_states_returned_by_the_api()
    {
        using var factory = new RentCarFactory();
        using var client = factory.CreateClientFor(1);
        var contract = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var state = contract.GetProperty("components").GetProperty("schemas").GetProperty("EstadoReserva");
        Assert.Equal("string", state.GetProperty("type").GetString());
        Assert.Equal(new[] { "Confirmada", "En curso", "Completada", "Cancelada" },
            state.GetProperty("enum").EnumerateArray().Select(value => value.GetString()));
    }

    [Theory]
    [InlineData(1, 1, 5)]
    [InlineData(2, 6, 10)]
    public async Task List_returns_only_authenticated_clients_reservations(int clientId, int firstId, int lastId)
    {
        using var factory = new RentCarFactory();
        using var client = factory.CreateClientFor(clientId);

        var reservations = await client.GetFromJsonAsync<ReservaResponse[]>("/api/reservas", JsonOptions);

        Assert.NotNull(reservations);
        Assert.Equal(Enumerable.Range(firstId, lastId - firstId + 1), reservations.Select(item => item.Id));
        Assert.All(reservations, item => Assert.Equal(clientId, item.ClienteId));
        Assert.Contains(reservations, item => item.Estado == EstadoReserva.Confirmada);
        Assert.Contains(reservations, item => item.Estado == EstadoReserva.EnCurso);
        Assert.Contains(reservations, item => item.Estado == EstadoReserva.Completada);
        Assert.Contains(reservations, item => item.Estado == EstadoReserva.Cancelada);
    }

    [Theory]
    [InlineData(1, "Confirmada")]
    [InlineData(2, "En curso")]
    [InlineData(3, "Completada")]
    [InlineData(4, "Cancelada")]
    public async Task Detail_includes_complete_contract_and_readable_state(int id, string state)
    {
        using var factory = new RentCarFactory();
        using var client = factory.CreateClientFor(1);
        using var response = await client.GetAsync($"/api/reservas/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(id, detail.GetProperty("id").GetInt32());
        Assert.Equal(id, detail.GetProperty("vehiculoId").GetInt32());
        Assert.Equal(1, detail.GetProperty("clienteId").GetInt32());
        Assert.Equal($"Vehículo de prueba {id:00}", detail.GetProperty("vehiculo").GetString());
        Assert.Equal(new DateOnly(2026, 11, 1).AddDays(id).ToString("yyyy-MM-dd"),
            detail.GetProperty("fechaInicio").GetString());
        Assert.Equal(new DateOnly(2026, 11, 1).AddDays(id + 3).ToString("yyyy-MM-dd"),
            detail.GetProperty("fechaFin").GetString());
        Assert.Equal(state, detail.GetProperty("estado").GetString());
    }

    [Theory]
    [InlineData(1, 6)]
    [InlineData(2, 1)]
    [InlineData(1, 999)]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    public async Task Foreign_or_missing_reservations_cannot_be_read_or_cancelled(int clientId, int id)
    {
        using var factory = new RentCarFactory();
        using var client = factory.CreateClientFor(clientId);
        using var beforeScope = factory.Services.CreateScope();
        var before = await beforeScope.ServiceProvider.GetRequiredService<RentCarDbContext>().Reservas
            .AsNoTracking().SingleOrDefaultAsync(reserva => reserva.Id == id);

        using var detail = await client.GetAsync($"/api/reservas/{id}");
        using var cancel = await client.PostAsync($"/api/reservas/{id}/cancelacion", null);

        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, cancel.StatusCode);
        using var afterScope = factory.Services.CreateScope();
        var after = await afterScope.ServiceProvider.GetRequiredService<RentCarDbContext>().Reservas
            .AsNoTracking().SingleOrDefaultAsync(reserva => reserva.Id == id);
        Assert.Equal(before?.Estado, after?.Estado);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    public async Task Every_successful_cancellation_is_persisted_and_idempotent(int id)
    {
        using var factory = new RentCarFactory();
        using var client = factory.CreateClientFor(id <= 5 ? 1 : 2);
        var before = await client.GetFromJsonAsync<ReservaResponse>($"/api/reservas/{id}", JsonOptions);
        Assert.NotNull(before);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var response = await client.PostAsync($"/api/reservas/{id}/cancelacion", null);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var cancelled = await response.Content.ReadFromJsonAsync<ReservaResponse>(JsonOptions);
            Assert.Equal(before with { Estado = EstadoReserva.Cancelada }, cancelled);
            var detail = await client.GetFromJsonAsync<ReservaResponse>($"/api/reservas/{id}", JsonOptions);
            Assert.Equal(cancelled, detail);
            var list = await client.GetFromJsonAsync<ReservaResponse[]>("/api/reservas", JsonOptions);
            Assert.Equal(cancelled, Assert.Single(list!, item => item.Id == id));
            using var scope = factory.Services.CreateScope();
            var persisted = await scope.ServiceProvider.GetRequiredService<RentCarDbContext>()
                .Reservas.AsNoTracking().SingleAsync(item => item.Id == id);
            Assert.Equal(EstadoReserva.Cancelada, persisted.Estado);
        }

        using var finalScope = factory.Services.CreateScope();
        var db = finalScope.ServiceProvider.GetRequiredService<RentCarDbContext>();
        Assert.Equal(10, await db.Reservas.CountAsync());
        Assert.Equal(id is 4 or 9 ? 1 : 2,
            await db.Reservas.CountAsync(item => item.Id != id && item.Estado == EstadoReserva.Cancelada));
    }

    [Fact]
    public async Task Client_with_no_reservations_receives_empty_list()
    {
        using var factory = new RentCarFactory();
        using var client = factory.CreateClientFor(1);
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<RentCarDbContext>().Reservas
                .Where(item => item.ClienteId == 1).ExecuteDeleteAsync();
        }

        var list = await client.GetFromJsonAsync<ReservaResponse[]>("/api/reservas", JsonOptions);
        Assert.NotNull(list);
        Assert.Empty(list);
    }

    [Fact]
    public async Task Client_identity_cannot_be_overridden_by_query_or_body()
    {
        using var factory = new RentCarFactory();
        using var client = factory.CreateClientFor(1);
        var list = await client.GetFromJsonAsync<ReservaResponse[]>("/api/reservas?clienteId=2", JsonOptions);
        Assert.All(list!, item => Assert.Equal(1, item.ClienteId));

        using var response = await client.PostAsJsonAsync("/api/reservas/6/cancelacion?clienteId=2",
            new { clienteId = 2 });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var owner = factory.CreateClientFor(2);
        var detail = await owner.GetFromJsonAsync<ReservaResponse>("/api/reservas/6", JsonOptions);
        Assert.Equal(EstadoReserva.Confirmada, detail!.Estado);
    }
}
