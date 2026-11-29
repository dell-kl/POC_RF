using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RentCar.Api.Data;

namespace RentCar.Api.Authentication;

public sealed class LaboratoryAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IHostEnvironment environment,
    IConfiguration configuration,
    RentCarDbContext db) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Laboratory";
    public const string HeaderName = "X-Lab-Client-Id";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!(environment.IsEnvironment("Laboratory") || environment.IsEnvironment("Testing"))
            || !configuration.GetValue<bool>("LaboratoryAuthentication:Enabled"))
            return AuthenticateResult.NoResult();

        if (!Request.Headers.TryGetValue(HeaderName, out var values))
            return AuthenticateResult.NoResult();

        if (values.Count != 1
            || !int.TryParse(values[0], NumberStyles.None, CultureInfo.InvariantCulture, out var clientId)
            || clientId <= 0)
            return AuthenticateResult.Fail("Identidad de laboratorio inválida.");

        var client = await db.Clientes.AsNoTracking()
            .SingleOrDefaultAsync(client => client.Id == clientId, Context.RequestAborted);
        if (client is null)
            return AuthenticateResult.Fail("Cliente de laboratorio desconocido.");

        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, client.Id.ToString(CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Name, client.Nombre)
        ], SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }
}
