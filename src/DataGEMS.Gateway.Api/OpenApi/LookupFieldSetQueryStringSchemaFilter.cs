using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using System.Reflection;

namespace DataGEMS.Gateway.Api.OpenApi
{
	public class LookupFieldSetQueryStringSchemaFilter : IParameterFilter
	{
		public void Apply(OpenApiParameter parameter, ParameterFilterContext context)
		{
			Boolean isLookupSubClass = context.ParameterInfo.ParameterType.IsSubclassOf(typeof(Cite.Tools.FieldSet.IFieldSet)) || context.ParameterInfo.ParameterType == typeof(Cite.Tools.FieldSet.IFieldSet);
			if (parameter.In != ParameterLocation.Query ||
				context.ParameterInfo is null ||
				!isLookupSubClass)
				return;

			LookupFieldSetQueryStringOpenApiAttribute attribute = context.ParameterInfo.GetCustomAttribute<LookupFieldSetQueryStringOpenApiAttribute>();
			if (attribute != null)
			{
				parameter.Name = "f";
				parameter.Description = attribute.Description;
				parameter.Required = attribute.Required;
				parameter.Example = new OpenApiString("f=id&f=name&f=foo.id&f=foo.br.id");
			}
		}
	}

	[AttributeUsage(AttributeTargets.Parameter)]
	public sealed class LookupFieldSetQueryStringOpenApiAttribute : Attribute
	{
		public String Description { get; set; } = "The fields to include in the response model";
		public Boolean Required { get; set; }
	}
}
