using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RentCar.Api.Data;
using RentCar.Api.Models;

namespace RentCar.Api.Controllers;
    
public sealed record ReservaResponse(
    int Id, int ClienteId, string Vehiculo, DateOnly FechaInicio, DateOnly FechaFin, EstadoReserva Estado);

[ApiController]
[Authorize]
[Route("api/reservas")]
public sealed class ReservasController(RentCarDbContext db) : ControllerBase
{
    private int ClienteId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);

    private IQueryable<Reserva> MisReservas => db.Reservas.AsNoTracking()
        .Where(reserva => reserva.ClienteId == ClienteId);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ReservaResponse>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await MisReservas.OrderBy(reserva => reserva.Id)
            .Select(reserva => new ReservaResponse(reserva.Id, reserva.ClienteId, reserva.Vehiculo,
                reserva.FechaInicio, reserva.FechaFin, reserva.Estado))
            .ToListAsync(cancellationToken));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ReservaResponse>> Detalle(int id, CancellationToken cancellationToken)
    {
        var reserva = await MisReservas.Where(reserva => reserva.Id == id)
            .Select(reserva => new ReservaResponse(reserva.Id, reserva.ClienteId, reserva.Vehiculo,
                reserva.FechaInicio, reserva.FechaFin, reserva.Estado))
            .SingleOrDefaultAsync(cancellationToken);
        return reserva is null ? NotFound() : Ok(reserva);
    }
    
    /// <summary>
    /// CASO HIPOTETICO: LA empresa RentCar solo permite cancelaciones cuando el estado de la
    /// reserva del auto se encuentra en -- confirmed -- .
    /// No puede pasar a cancelado un auto que esta -- completed -- que ya fue prestado.
    ///
    /// No existe una regla que definida bien en RF para que el agente corriga este bug de negocio. 
    /// </summary>
    /// <param name="id"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpPost("{id:int}/cancelacion")]
    public async Task<ActionResult<ReservaResponse>> Cancelar(int id, CancellationToken cancellationToken)
    {
        // Un solo UPDATE filtra por propietario y confirma la escritura antes de responder.
        var updated = await MisReservas.Where(reserva => reserva.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(reserva => reserva.Estado, EstadoReserva.Cancelada),
                cancellationToken);
        if (updated == 0)
            return NotFound();

        return await Detalle(id, cancellationToken);
    }
}
