using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using RentCar.Api.Authentication;
using RentCar.Api.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
// OpenAPI utiliza las opciones HTTP; mantener el mismo contrato que MVC.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddOpenApi(options => options.AddSchemaTransformer((schema, context, _) =>
{
    // El generador puede omitir "type" para enums; hacerlo explícito para los clientes.
    if (context.JsonTypeInfo.Type == typeof(RentCar.Api.Models.EstadoReserva))
        schema.Type = Microsoft.OpenApi.JsonSchemaType.String;
    return Task.CompletedTask;
}));
builder.Services.AddProblemDetails();
builder.Services.AddDbContext<RentCarDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("RentCar")
        ?? throw new InvalidOperationException("Falta ConnectionStrings:RentCar.")));
builder.Services.AddAuthentication(LaboratoryAuthenticationHandler.SchemeName)
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions,
        LaboratoryAuthenticationHandler>(LaboratoryAuthenticationHandler.SchemeName, _ => { });
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireClaim(System.Security.Claims.ClaimTypes.NameIdentifier)
        .Build();
});

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsEnvironment("Laboratory") || app.Environment.IsEnvironment("Testing"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await DatabaseInitializer.InitializeAsync(scope.ServiceProvider.GetRequiredService<RentCarDbContext>());
    app.MapOpenApi();
}

app.MapControllers();
app.Run();

// Permite iniciar la API real desde WebApplicationFactory.
public partial class Program;
