using System.ComponentModel.DataAnnotations;

namespace RentCar.Api.Contracts;

public sealed class CrearReservaRequest : IValidatableObject
{
    [Required(ErrorMessage = "El identificador del vehículo es obligatorio.")]
    [Range(1, int.MaxValue, ErrorMessage = "El identificador del vehículo debe ser positivo.")]
    public int? VehiculoId { get; init; }

    [Required(ErrorMessage = "La fecha de inicio es obligatoria.")]
    public DateOnly? FechaInicio { get; init; }

    [Required(ErrorMessage = "La fecha de fin es obligatoria.")]
    public DateOnly? FechaFin { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FechaInicio.HasValue && FechaFin.HasValue && FechaFin < FechaInicio)
            yield return new ValidationResult("La fecha de fin debe ser igual o posterior a la de inicio.",
                [nameof(FechaFin)]);
    }
}
