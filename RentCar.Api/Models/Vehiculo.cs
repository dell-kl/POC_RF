namespace RentCar.Api.Models;

public sealed class Vehiculo
{
    public int Id { get; set; }
    // Los datos desconocidos de vehículos migrados permanecen nulos.
    public string? Placa { get; set; }
    public string? Marca { get; set; }
    public required string Modelo { get; set; }
    public string? Color { get; set; }
    public int? Anio { get; set; }
    public decimal? PrecioPorDia { get; set; }
}
