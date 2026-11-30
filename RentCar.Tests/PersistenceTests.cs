using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RentCar.Api.Contracts;
using RentCar.Api.Data;
using RentCar.Api.Models;

namespace RentCar.Tests;

public sealed class PersistenceTests
{
    [Fact]
    public async Task Migrations_and_seed_are_idempotent_and_preserve_cancellations_after_restart()
    {
        var directory = Path.Combine(Path.GetTempPath(), "rentcar-tests", Guid.NewGuid().ToString("N"));
        var databasePath = Path.Combine(directory, "rentcar.db");
        try
        {
            using (var firstHost = new RentCarFactory(databasePath))
            using (var client = firstHost.CreateClientFor(1))
            {
                using var response = await client.PostAsync("/api/reservas/1/cancelacion", null);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            }

            using (var secondHost = new RentCarFactory(databasePath))
            using (var client = secondHost.CreateClientFor(1))
            {
                var detail = await client.GetFromJsonAsync<ReservaResponse>("/api/reservas/1",
                    ReservationTests.JsonOptions);
                Assert.Equal(EstadoReserva.Cancelada, detail!.Estado);
                using var scope = secondHost.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<RentCarDbContext>();
                await DatabaseInitializer.InitializeAsync(db);
                Assert.Equal(2, await db.Clientes.CountAsync());
                Assert.Equal(10, await db.Reservas.CountAsync());
                Assert.Equal(10, await db.Vehiculos.CountAsync());
                Assert.Equal(2, (await db.Database.GetAppliedMigrationsAsync()).Count());
                Assert.Equal(Enumerable.Range(1, 10), await db.Reservas.OrderBy(r => r.Id)
                    .Select(r => r.VehiculoId).ToListAsync());
                Assert.Empty(await db.Database.GetPendingMigrationsAsync());
                Assert.False(db.Database.HasPendingModelChanges());
                Assert.Equal(EstadoReserva.Cancelada, (await db.Reservas.FindAsync(1))!.Estado);
            }
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Independent_hosts_do_not_share_database_or_cancellation_state()
    {
        using var first = new RentCarFactory();
        using var second = new RentCarFactory();
        using var firstClient = first.CreateClientFor(1);
        using var secondClient = second.CreateClientFor(1);
        Assert.NotEqual(first.DatabasePath, second.DatabasePath);
        using var response = await firstClient.PostAsync("/api/reservas/1/cancelacion", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var other = await secondClient.GetFromJsonAsync<ReservaResponse>("/api/reservas/1",
            ReservationTests.JsonOptions);
        Assert.Equal(EstadoReserva.Confirmada, other!.Estado);
    }
}
