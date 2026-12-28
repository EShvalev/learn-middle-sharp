using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace EventApi.Presentation.OpenApi
{
    // Применяет требование безопасности (замок) только на методы с [Authorize]
    internal sealed class AuthorizeOperationTransformer : IOpenApiOperationTransformer
    {
        public Task TransformAsync(
            OpenApiOperation operation,
            OpenApiOperationTransformerContext context,
            CancellationToken cancellationToken)
        {
            var metadata = context.Description.ActionDescriptor.EndpointMetadata;

            var hasAuthorize = metadata.OfType<IAuthorizeData>().Any();
            var hasAllowAnonymous = metadata.OfType<IAllowAnonymous>().Any();

            if (hasAuthorize && !hasAllowAnonymous)
            {
                operation.Security ??= [];
                operation.Security.Add(new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference(JwtBearerDefaults.AuthenticationScheme, context.Document)] = []
                });
            }

            return Task.CompletedTask;
        }
    }
}
