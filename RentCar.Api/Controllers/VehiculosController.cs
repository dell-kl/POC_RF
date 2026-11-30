using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RentCar.Api.Contracts;
using RentCar.Api.Data;
using RentCar.Api.Models;

namespace RentCar.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/vehiculos")]
[Produces("application/json")]
public sealed class VehiculosController(RentCarDbContext db) : ControllerBase
{
    [HttpPost]
    [EndpointSummary("Registrar un vehículo para arriendo")]
    [EndpointDescription("Registra placa única, marca, modelo, color, año y precio por día en COP (máximo dos decimales). Usa el ID devuelto como vehiculoId al reservar.")]
    [ProducesResponseType<VehiculoResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<VehiculoResponse>> Registrar(RegistrarVehiculoRequest request,
        CancellationToken cancellationToken)
    {
        var placa = request.Placa.ToUpperInvariant();
        if (await db.Vehiculos.AnyAsync(vehiculo => vehiculo.Placa == placa, cancellationToken))
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "La placa ya está registrada.");

        var vehiculo = new Vehiculo
        {
            Placa = placa, Marca = request.Marca.Trim(), Modelo = request.Modelo.Trim(),
            Color = request.Color.Trim(), Anio = request.Anio, PrecioPorDia = request.PrecioPorDia
        };
        db.Vehiculos.Add(vehiculo);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
        {
            // El índice único también protege registros concurrentes de la misma placa.
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "La placa ya está registrada.");
        }

        return StatusCode(StatusCodes.Status201Created, new VehiculoResponse(vehiculo.Id, vehiculo.Placa,
            vehiculo.Marca, vehiculo.Modelo, vehiculo.Color, vehiculo.Anio, vehiculo.PrecioPorDia, "COP"));
    }
}
