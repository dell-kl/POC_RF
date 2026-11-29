using System.Diagnostics;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RentCar.Api.Controllers;
using RentCar.Api.Data;
using Xunit.Abstractions;

namespace RentCar.Tests;

public sealed class PerformanceTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task At_least_95_of_100_sequential_queries_complete_under_500_ms(bool detail)
    {
        using var factory = new RentCarFactory();
        using var ana = factory.CreateClientFor(1);
        using var luis = factory.CreateClientFor(2);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<RentCarDbContext>();
            Assert.Equal(10, await db.Reservas.CountAsync());
        }

        // Arranque/migraciones fuera de la ventana. Dos consultas de calentamiento por escenario.
        foreach (var client in new[] { ana, luis })
        {
            using var warmup = await client.GetAsync(detail
                ? client == ana ? "/api/reservas/1" : "/api/reservas/6"
                : "/api/reservas");
            warmup.EnsureSuccessStatusCode();
        }

        var timings = new List<double>(100);
        for (var i = 0; i < 100; i++)
        {
            var id = i % 10 + 1;
            var client = id <= 5 ? ana : luis;
            var path = detail ? $"/api/reservas/{id}" : "/api/reservas";
            var stopwatch = Stopwatch.StartNew();
            using var response = await client.GetAsync(path);
            await response.Content.ReadAsByteArrayAsync();
            stopwatch.Stop();
            timings.Add(stopwatch.Elapsed.TotalMilliseconds);
            response.EnsureSuccessStatusCode();
            if (detail)
            {
                var reservation = await response.Content.ReadFromJsonAsync<ReservaResponse>(ReservationTests.JsonOptions);
                Assert.Equal(id, reservation!.Id);
            }
            else
            {
                var reservations = await response.Content.ReadFromJsonAsync<ReservaResponse[]>(ReservationTests.JsonOptions);
                Assert.Equal(5, reservations!.Length);
            }
        }

        timings.Sort();
        var fast = timings.Count(ms => ms < 500);
        output.WriteLine($"RNF-02 {(detail ? "detalle" : "listado")}: n=100; reservas=10; " +
            $"<500ms={fast}/100; p95={timings[94]:F2}ms; max={timings[^1]:F2}ms; " +
            $"media={timings.Average():F2}ms.");
        Assert.True(fast >= 95, $"Solo {fast}/100 consultas respondieron en menos de 500 ms.");
    }
}
