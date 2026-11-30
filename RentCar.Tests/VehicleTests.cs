using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RentCar.Api.Contracts;
using RentCar.Api.Data;

namespace RentCar.Tests;

public sealed class VehicleTests
{
    private static Dictionary<string, object?> ValidRequest() => new()
    {
        ["placa"] = "abc-123", ["marca"] = " Toyota ", ["modelo"] = " Corolla ",
        ["color"] = " Blanco ", ["anio"] = 2024, ["precioPorDia"] = 123456.78m
    };

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Registered_vehicle_and_exact_price_survive_restart_and_can_be_reserved(int clientId)
    {
        using var storage = new RentCarFactory();
        VehiculoResponse vehicle;
        using (var first = new RentCarFactory(storage.DatabasePath))
        using (var client = first.CreateClientFor(clientId))
        {
            using var response = await client.PostAsJsonAsync("/api/vehiculos", ValidRequest());
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            vehicle = (await response.Content.ReadFromJsonAsync<VehiculoResponse>())!;
            Assert.True(vehicle.Id > 10);
            Assert.Equal("ABC-123", vehicle.Placa);
            Assert.Equal("Toyota", vehicle.Marca);
            Assert.Equal("Corolla", vehicle.Modelo);
            Assert.Equal("Blanco", vehicle.Color);
            Assert.Equal(2024, vehicle.Anio);
            Assert.Equal(123456.78m, vehicle.PrecioPorDia);
            Assert.Equal("COP", vehicle.Moneda);
        }

        using var second = new RentCarFactory(storage.DatabasePath);
        using var restartedClient = second.CreateClientFor(clientId);
        using var scope = second.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RentCarDbContext>();
        var persisted = await db.Vehiculos.FindAsync(vehicle.Id);
        Assert.Equal(vehicle.PrecioPorDia, persisted!.PrecioPorDia);
        Assert.Equal(vehicle.Placa, persisted.Placa);
        Assert.Equal(11, await db.Vehiculos.CountAsync());
        using var reservation = await restartedClient.PostAsJsonAsync("/api/reservas", new
        {
            vehiculoId = vehicle.Id, fechaInicio = "2027-01-10", fechaFin = "2027-01-12"
        });
        Assert.Equal(HttpStatusCode.Created, reservation.StatusCode);
        var created = (await reservation.Content.ReadFromJsonAsync<ReservaResponse>(ReservationTests.JsonOptions))!;
        Assert.Equal(vehicle.Id, created.VehiculoId);
        Assert.Equal("Toyota Corolla (ABC-123)", created.Vehiculo);
        Assert.Equal(clientId, created.ClienteId);
    }

    public static TheoryData<string, object?> InvalidFields => new()
    {
        { "placa", null }, { "placa", "  " }, { "placa", "AB" }, { "placa", "ABC 123" },
        { "placa", "ABCDEFGHIJKLM" }, { "marca", " " }, { "marca", new string('A', 41) },
        { "modelo", null }, { "modelo", new string('A', 81) }, { "color", " " },
        { "color", new string('A', 41) }, { "anio", null }, { "anio", 1885 }, { "anio", 2101 },
        { "precioPorDia", null }, { "precioPorDia", 0m }, { "precioPorDia", -1m },
        { "precioPorDia", 100000000m }, { "precioPorDia", 1.001m }
    };

    [Theory]
    [MemberData(nameof(InvalidFields))]
    public async Task Invalid_vehicle_does_not_write(string field, object? value)
    {
        using var factory = new RentCarFactory();
        using var client = factory.CreateClientFor(1);
        var request = ValidRequest();
        request[field] = value;
        using var response = await client.PostAsJsonAsync("/api/vehiculos", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEmpty(problem.GetProperty("errors").EnumerateObject());
        using var scope = factory.Services.CreateScope();
        Assert.Equal(10, await scope.ServiceProvider.GetRequiredService<RentCarDbContext>().Vehiculos.CountAsync());
    }

    [Fact]
    public async Task Duplicate_plate_is_case_insensitive_and_rejected_without_writing()
    {
        using var factory = new RentCarFactory();
        using var client = factory.CreateClientFor(1);
        var request = ValidRequest();
        request["placa"] = "lab001";
        using var response = await client.PostAsJsonAsync("/api/vehiculos", request);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RentCarDbContext>();
        Assert.Equal(10, await db.Vehiculos.CountAsync());
        var exception = await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync(
            "INSERT INTO Vehiculos (Placa, Modelo) VALUES ('lab001', 'Duplicado')"));
        Assert.Equal(2067, exception.SqliteExtendedErrorCode);
    }

    [Fact]
    public async Task Seed_has_ten_complete_vehicles_and_database_enforces_reservation_foreign_key()
    {
        using var factory = new RentCarFactory();
        using var client = factory.CreateClientFor(1);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RentCarDbContext>();
        var vehicles = await db.Vehiculos.OrderBy(v => v.Id).ToListAsync();
        Assert.Equal(Enumerable.Range(1, 10), vehicles.Select(v => v.Id));
        Assert.All(vehicles, v =>
        {
            Assert.False(string.IsNullOrWhiteSpace(v.Placa));
            Assert.False(string.IsNullOrWhiteSpace(v.Marca));
            Assert.False(string.IsNullOrWhiteSpace(v.Modelo));
            Assert.False(string.IsNullOrWhiteSpace(v.Color));
            Assert.InRange(v.Anio!.Value, 1886, 2100);
            Assert.True(v.PrecioPorDia > 0);
        });
        var exception = await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync(
            "UPDATE Reservas SET VehiculoId = 999 WHERE Id = 1"));
        Assert.Equal(787, exception.SqliteExtendedErrorCode);
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync(
            "DELETE FROM Vehiculos WHERE Id = 1"));
    }
}
