using RentCar.Api.Models;

namespace RentCar.Api.Contracts;

public sealed record ReservaResponse(
    int Id, int ClienteId, string Vehiculo, DateOnly FechaInicio, DateOnly FechaFin, EstadoReserva Estado,
    int VehiculoId);
