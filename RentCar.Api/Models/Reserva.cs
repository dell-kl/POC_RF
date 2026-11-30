using System.Text.Json.Serialization;

namespace RentCar.Api.Models;

public enum EstadoReserva
{
    Confirmada,
    [JsonStringEnumMemberName("En curso")]
    EnCurso,
    Completada,
    Cancelada
}

public sealed class Reserva
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    public int VehiculoId { get; set; }
    // Descripción histórica: no se sobrescribe al migrar ni al cambiar datos del auto.
    public required string Vehiculo { get; set; }
    public DateOnly FechaInicio { get; set; }
    public DateOnly FechaFin { get; set; }
    public EstadoReserva Estado { get; set; }
}
