using System.Globalization;
using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RentCar.Api.Contracts;
using RentCar.Api.Data;
using RentCar.Api.Models;

namespace RentCar.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/reservas")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class ReservasController(RentCarDbContext db) : ControllerBase
{
    private static readonly Expression<Func<Reserva, ReservaResponse>> Proyeccion = reserva =>
        new ReservaResponse(reserva.Id, reserva.ClienteId, reserva.Vehiculo,
            reserva.FechaInicio, reserva.FechaFin, reserva.Estado, reserva.VehiculoId);

    private int ClienteId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);

    private IQueryable<Reserva> MisReservas => db.Reservas.AsNoTracking()
        .Where(reserva => reserva.ClienteId == ClienteId);

    [HttpGet]
    [EndpointSummary("Consultar mis reservas")]
    [EndpointDescription("Devuelve las reservas del cliente autenticado ordenadas por identificador; una lista vacía si no tiene reservas.")]
    [ProducesResponseType<IReadOnlyList<ReservaResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ReservaResponse>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await MisReservas.OrderBy(reserva => reserva.Id).Select(Proyeccion)
            .ToListAsync(cancellationToken));
    }

    [HttpGet("{id:int}")]
    [EndpointSummary("Consultar el detalle de una reserva")]
    [EndpointDescription("El identificador debe pertenecer al cliente autenticado. Reservas ajenas e inexistentes devuelven 404.")]
    [ProducesResponseType<ReservaResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReservaResponse>> Detalle(int id, CancellationToken cancellationToken)
    {
        var reserva = await MisReservas.Where(reserva => reserva.Id == id).Select(Proyeccion)
            .SingleOrDefaultAsync(cancellationToken);
        return reserva is null ? NotFound() : Ok(reserva);
    }

    
    [HttpPost]
    [EndpointSummary("Reservar un vehículo")]
    [EndpointDescription("Indica vehiculoId de un auto registrado y fechas yyyy-MM-dd. Hay diez autos iniciales con IDs 1–10; Registrar vehículo devuelve nuevos IDs. El servidor asigna cliente, identificador y estado Confirmada.")]
    [ProducesResponseType<ReservaResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ReservaResponse>> Crear(CrearReservaRequest request, CancellationToken cancellationToken)
    {
        var vehiculo = await db.Vehiculos.AsNoTracking()
            .SingleOrDefaultAsync(vehiculo => vehiculo.Id == request.VehiculoId, cancellationToken);
        if (vehiculo is null)
        {
            ModelState.AddModelError(nameof(request.VehiculoId), "El vehículo indicado no está registrado.");
            return ValidationProblem(ModelState);
        }

        // POC (RF-04): se valida que el vehículo exista, pero no su disponibilidad para las fechas solicitadas.
        // Dos clientes pueden reservar el mismo vehículo en períodos superpuestos, incluso con una reserva activa.
        // Falta definir qué estados bloquean la disponibilidad, los límites de fechas y cómo evitar reservas concurrentes.
        var reserva = new Reserva
        {
            ClienteId = ClienteId,
            VehiculoId = vehiculo.Id,
            Vehiculo = vehiculo.Placa is null ? vehiculo.Modelo : $"{vehiculo.Marca} {vehiculo.Modelo} ({vehiculo.Placa})",
            FechaInicio = request.FechaInicio!.Value,
            FechaFin = request.FechaFin!.Value,
            Estado = EstadoReserva.Confirmada
        };
        db.Reservas.Add(reserva);
        await db.SaveChangesAsync(cancellationToken);

        var response = new ReservaResponse(reserva.Id, reserva.ClienteId, reserva.Vehiculo,
            reserva.FechaInicio, reserva.FechaFin, reserva.Estado, reserva.VehiculoId);
        return CreatedAtAction(nameof(Detalle), new { id = reserva.Id }, response);
    }

    // broken authentitcation
    
    [HttpPost("{id:int}/cancelacion")]
    [EndpointSummary("Cancelar mi reserva")]
    [EndpointDescription("Actualiza el estado a Cancelada desde cualquiera de los estados definidos. Repetir la cancelación devuelve el mismo resultado.")]
    [ProducesResponseType<ReservaResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReservaResponse>> Cancelar(int id, CancellationToken cancellationToken)
    {
        // POC (RF-03): se verifica la propiedad, pero no el estado actual de la reserva antes de cancelarla.
        // El UPDATE permite cancelar reservas Confirmada, EnCurso o Completada; repetir una cancelación mantiene Cancelada.
        // Falta definir las transiciones permitidas y el comportamiento ante una cancelación repetida.
        // El UPDATE verifica propietario e identificador y confirma la escritura antes del éxito.
        var updated = await MisReservas.Where(reserva => reserva.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(reserva => reserva.Estado, EstadoReserva.Cancelada),
                cancellationToken);
        return updated == 0 ? NotFound() : await Detalle(id, cancellationToken);
    }
}
    