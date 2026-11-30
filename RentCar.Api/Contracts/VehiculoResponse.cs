namespace RentCar.Api.Contracts;

public sealed record VehiculoResponse(int Id, string? Placa, string? Marca, string Modelo, string? Color,
    int? Anio, decimal? PrecioPorDia, string Moneda);
