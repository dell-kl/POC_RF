using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RentCar.Api.Data;
using RentCar.Api.Models;

namespace RentCar.Tests;

public sealed class MigrationTests
{
    [Fact]
    public async Task Upgrade_preserves_legacy_reservations_and_backfills_all_vehicle_references()
    {
        using var storage = new RentCarFactory();
        var options = new DbContextOptionsBuilder<RentCarDbContext>()
            .UseSqlite($"Data Source={storage.DatabasePath};Pooling=False;Foreign Keys=True").Options;
        await using var db = new RentCarDbContext(options);
        await db.GetService<IMigrator>().MigrateAsync("20261129003429_InitialCreate");
        await db.Database.ExecuteSqlRawAsync("INSERT INTO Clientes (Id, Nombre) VALUES (1, 'Cliente histórico')");
        for (var id = 1; id <= 10; id++)
        {
            var description = $"Vehículo de prueba {id:00}";
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO Reservas (Id, ClienteId, Vehiculo, FechaInicio, FechaFin, Estado)
                VALUES ({id}, 1, {description}, '2026-11-01', '2026-11-03', 'Cancelada')
                """);
        }
        // Dos reservas del mismo vehículo, con texto que requiere parámetros SQL seguros.
        var historical = "Auto de O'Connor – histórico";
        for (var id = 11; id <= 12; id++)
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO Reservas (Id, ClienteId, Vehiculo, FechaInicio, FechaFin, Estado)
                VALUES ({id}, 1, {historical}, '2027-02-10', '2027-02-13', 'Completada')
                """);

        await DatabaseInitializer.InitializeAsync(db);
        await DatabaseInitializer.InitializeAsync(db);
        Assert.Equal(2, (await db.Database.GetAppliedMigrationsAsync()).Count());
        Assert.Equal(12, await db.Reservas.CountAsync());
        Assert.Equal(11, await db.Vehiculos.CountAsync());
        Assert.Equal("Cliente histórico", (await db.Clientes.FindAsync(1))!.Nombre);
        var reservations = await db.Reservas.OrderBy(r => r.Id).ToListAsync();
        Assert.All(reservations.Take(10), r =>
        {
            Assert.Equal(r.Id, r.VehiculoId);
            Assert.Equal($"Vehículo de prueba {r.Id:00}", r.Vehiculo);
            Assert.Equal(EstadoReserva.Cancelada, r.Estado);
            Assert.Equal(new DateOnly(2026, 11, 1), r.FechaInicio);
            Assert.Equal(new DateOnly(2026, 11, 3), r.FechaFin);
            Assert.Equal(1, r.ClienteId);
        });
        var legacyVehicle = await db.Vehiculos.SingleAsync(v => v.Id > 10);
        Assert.Equal(historical, legacyVehicle.Modelo);
        Assert.Null(legacyVehicle.Placa);
        Assert.Null(legacyVehicle.Marca);
        Assert.Null(legacyVehicle.Color);
        Assert.Null(legacyVehicle.Anio);
        Assert.Null(legacyVehicle.PrecioPorDia);
        Assert.All(reservations.Skip(10), r =>
        {
            Assert.Equal(legacyVehicle.Id, r.VehiculoId);
            Assert.Equal(historical, r.Vehiculo);
            Assert.Equal(EstadoReserva.Completada, r.Estado);
            Assert.Equal(new DateOnly(2027, 2, 10), r.FechaInicio);
            Assert.Equal(new DateOnly(2027, 2, 13), r.FechaFin);
        });
        await db.Database.OpenConnectionAsync();
        using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "PRAGMA foreign_key_check";
        await using var reader = await command.ExecuteReaderAsync();
        Assert.False(await reader.ReadAsync());
    }
}
