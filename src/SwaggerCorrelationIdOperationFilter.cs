using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace AspNetCoreAIObservability;

public sealed class SwaggerCorrelationIdOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        operation.Parameters ??= new List<OpenApiParameter>();

        operation.Parameters.Add(new OpenApiParameter
        {
            Name = "X-Correlation-Id",
            In = ParameterLocation.Header,
            Required = false,
            Schema = new OpenApiSchema { Type = "string" },
            Description = "Correlation ID propagated through traces, logs, and metrics."
        });

        operation.Responses ??= new OpenApiResponses();
        operation.Responses.Add("503", new OpenApiResponse
        {
            Description = "Provider unreachable. Results in tagged error metrics and alert."
        });
    }
}