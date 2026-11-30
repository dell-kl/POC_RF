using RentCar.Api.Models;

namespace RentCar.Api.Data;

public static class VehiculosIniciales
{
    // Datos constantes: EF los versiona mediante migraciones, sin depender del reloj.
    public static Vehiculo[] Crear() =>
    [
        Crear(1, "Toyota", "Corolla", "Blanco", 2024, 150000m),
        Crear(2, "Renault", "Logan", "Gris", 2023, 110000m),
        Crear(3, "Chevrolet", "Onix", "Negro", 2024, 130000m),
        Crear(4, "Kia", "Picanto", "Rojo", 2022, 95000m),
        Crear(5, "Mazda", "3", "Azul", 2024, 170000m),
        Crear(6, "Nissan", "Versa", "Plata", 2023, 140000m),
        Crear(7, "Hyundai", "Accent", "Blanco", 2022, 120000m),
        Crear(8, "Suzuki", "Swift", "Rojo", 2024, 125000m),
        Crear(9, "Volkswagen", "Polo", "Gris", 2023, 145000m),
        Crear(10, "Ford", "Escape", "Azul", 2024, 210000m)
    ];

    private static Vehiculo Crear(int id, string marca, string modelo, string color, int anio, decimal precio) => new()
    {
        Id = id, Placa = $"LAB{id:000}", Marca = marca, Modelo = modelo, Color = color,
        Anio = anio, PrecioPorDia = precio
    };
}
