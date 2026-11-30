using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using RentCar.Api.Authentication;
using RentCar.Api.Data;
using RentCar.Api.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
// OpenAPI utiliza las opciones HTTP; mantener el mismo contrato que MVC.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<LaboratorySecurityTransformer>();
    options.AddSchemaTransformer((schema, context, _) =>
    {
        // El generador puede omitir "type" para enums; hacerlo explícito para los clientes.
        if (context.JsonTypeInfo.Type == typeof(RentCar.Api.Models.EstadoReserva))
            schema.Type = Microsoft.OpenApi.JsonSchemaType.String;
        return Task.CompletedTask;
    });
});
builder.Services.AddProblemDetails();
builder.Services.AddDbContext<RentCarDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("RentCar")
        ?? throw new InvalidOperationException("Falta ConnectionStrings:RentCar.")));
builder.Services.AddAuthentication(LaboratoryAuthenticationHandler.SchemeName)
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions,
        LaboratoryAuthenticationHandler>(LaboratoryAuthenticationHandler.SchemeName, _ => { });
builder.Services.AddAuthorization(options =>
{
    var clientPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireClaim(System.Security.Claims.ClaimTypes.NameIdentifier)
        .Build();
    options.DefaultPolicy = clientPolicy;
    options.FallbackPolicy = clientPolicy;
});

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsEnvironment("Laboratory") || app.Environment.IsEnvironment("Testing"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await DatabaseInitializer.InitializeAsync(scope.ServiceProvider.GetRequiredService<RentCarDbContext>());
    // La documentación debe poder cargar antes de seleccionar la identidad en Authorize.
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(options =>
    {
        options.RoutePrefix = "swagger";
        options.DocumentTitle = "RentCar — API de reservas";
        options.SwaggerEndpoint("/openapi/v1.json", "RentCar v1");
    });
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();

// Permite iniciar la API real desde WebApplicationFactory.
public partial class Program;
