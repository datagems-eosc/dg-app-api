using DataGEMS.Gateway.Api.Exception;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using System.Net.Mime;

namespace DataGEMS.Gateway.Api.OpenApi
{
	public class ErrorResponsesOperationFilter : IOperationFilter
	{
		public void Apply(OpenApiOperation operation, OperationFilterContext context)
		{
			Dictionary<String, String> errors = operation.Responses
				.Where(x => int.Parse(x.Key) >= 400)
				.ToDictionary(x => x.Key, x => x.Value.Description);

			foreach (String statusCode in errors.Keys) operation.Responses.Remove(statusCode);

			IEnumerable<String> lines = errors.OrderBy(x => x.Key).Select(x => $"- **{x.Key}**: {x.Value}");

			operation.Responses["default"] = new OpenApiResponse
			{
				Description = "Error response. Possible status codes:\n\n" + String.Join("\n", lines),
				Content = new Dictionary<String, OpenApiMediaType>
				{
					[MediaTypeNames.Application.Json] = new OpenApiMediaType
					{
						Schema = context.SchemaGenerator.GenerateSchema(typeof(ErrorHandlingMiddleware.ErrorResponse), context.SchemaRepository)
					}
				}
			};
		}
	}
}
