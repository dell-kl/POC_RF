using Microsoft.EntityFrameworkCore;
using RentCar.Api.Models;

namespace RentCar.Api.Data;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(RentCarDbContext db, CancellationToken cancellationToken = default)
    {
        await db.Database.MigrateAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var clientIds = await db.Clientes.Where(client => client.Id == 1 || client.Id == 2)
            .Select(client => client.Id).ToListAsync(cancellationToken);
        if (!clientIds.Contains(1))
            db.Clientes.Add(new Cliente { Id = 1, Nombre = "Ana Laboratorio" });
        if (!clientIds.Contains(2))
            db.Clientes.Add(new Cliente { Id = 2, Nombre = "Luis Laboratorio" });
        await db.SaveChangesAsync(cancellationToken);

        // Leer solo los IDs del seed; las reservas creadas por RF-04 se conservan intactas.
        var reservationIds = await db.Reservas.Where(reserva => reserva.Id >= 1 && reserva.Id <= 10)
            .Select(reserva => reserva.Id).ToListAsync(cancellationToken);
        EstadoReserva[] states =
        [
            EstadoReserva.Confirmada, EstadoReserva.EnCurso, EstadoReserva.Completada,
            EstadoReserva.Cancelada, EstadoReserva.Confirmada
        ];
        for (var id = 1; id <= 10; id++)
        {
            if (reservationIds.Contains(id))
                continue;
            var start = new DateOnly(2026, 11, 1).AddDays(id);
            db.Reservas.Add(new Reserva
            {
                Id = id,
                ClienteId = id <= 5 ? 1 : 2,
                VehiculoId = id,
                Vehiculo = $"Vehículo de prueba {id:00}",
                FechaInicio = start,
                FechaFin = start.AddDays(3),
                Estado = states[(id - 1) % states.Length]
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
