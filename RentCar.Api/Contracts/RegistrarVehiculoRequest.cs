using System.ComponentModel.DataAnnotations;

namespace RentCar.Api.Contracts;

public sealed class RegistrarVehiculoRequest : IValidatableObject
{
    [Required]
    [RegularExpression("^[A-Za-z0-9-]{3,12}$", ErrorMessage = "La placa debe tener de 3 a 12 letras, números o guiones, sin espacios.")]
    public string Placa { get; init; } = string.Empty;

    [Required, StringLength(40)]
    public string Marca { get; init; } = string.Empty;

    [Required, StringLength(80)]
    public string Modelo { get; init; } = string.Empty;

    [Required, StringLength(40)]
    public string Color { get; init; } = string.Empty;

    [Required, Range(1886, 2100)]
    public int? Anio { get; init; }

    [Required, Range(typeof(decimal), "0.01", "99999999.99")]
    public decimal? PrecioPorDia { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (PrecioPorDia.HasValue && decimal.Round(PrecioPorDia.Value, 2) != PrecioPorDia.Value)
            yield return new ValidationResult("El precio por día admite hasta dos decimales.", [nameof(PrecioPorDia)]);
    }
}
