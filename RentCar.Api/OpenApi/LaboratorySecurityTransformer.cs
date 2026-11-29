using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using RentCar.Api.Authentication;

namespace RentCar.Api.OpenApi;

public sealed class LaboratorySecurityTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[LaboratoryAuthenticationHandler.SchemeName] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Header,
            Name = LaboratoryAuthenticationHandler.HeaderName,
            Description = "Identidad de laboratorio: ingresa 1 (Ana) o 2 (Luis)."
        };
        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(LaboratoryAuthenticationHandler.SchemeName, document)] = []
        });
        return Task.CompletedTask;
    }
}
