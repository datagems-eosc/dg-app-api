using DataGEMS.Gateway.Tests.Setup;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using System.Net;
using System.Text.RegularExpressions;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class EndpointTests : GatewayTest
	{
		private const int Forbidden = 101;
		private const int Unauthorized = 114;
		private const String Id = "3d0a8a5e-5d0c-4d5c-9c7e-0a7d1c1b2f10";

		//a new endpoint that anyone may call without a token has to be added here
		private static readonly String[] Public = ["GET api/version-info/current"];

		public EndpointTests(GatewayFixture gateway) : base(gateway) { }

		[Fact]
		public async Task Every_endpoint_except_the_public_ones_refuses_a_request_without_a_token()
		{
			List<(String Method, String Route)> endpoints = await this.InServicesAsync(services => Task.FromResult(services.GetRequiredService<EndpointDataSource>().Endpoints
				.OfType<RouteEndpoint>()
				.Where(x => x.Metadata.GetMetadata<ControllerActionDescriptor>() != null)
				.SelectMany(x => x.Metadata.GetMetadata<HttpMethodMetadata>().HttpMethods.Select(y => (y, x.RoutePattern.RawText)))
				.ToList()));
			Assert.True(endpoints.Count > 100, $"Only {endpoints.Count} endpoints were found");
			Assert.All(Public, x => Assert.Contains(x, endpoints.Select(y => $"{y.Method} {y.Route}")));

			List<String> accepted = new List<String>();
			foreach ((String method, String route) in endpoints)
			{
				String url = Regex.Replace(route, "{([^}]+)}", x => x.Groups[1].Value is "lines" or "tryNumber" ? "1" : Id);
				HttpResponseMessage response = await this.SendAsync(null, new HttpMethod(method), $"/{url}");
				if (response.StatusCode == HttpStatusCode.Unauthorized) await ReadErrorAsync(response, HttpStatusCode.Unauthorized, Unauthorized);
				else accepted.Add($"{method} {route}");
			}

			Assert.Equal(Public, accepted);
		}

		[Theory]
		[InlineData("POST", "conversation/query", "{'project':{'fields':['id']}}")]
		[InlineData("POST", "conversation/dataset/query", "{'project':{'fields':['id']}}")]
		[InlineData("POST", "conversation/message/query", "{'project':{'fields':['id']}}")]
		[InlineData("POST", "user/query", "{'project':{'fields':['id']}}")]
		[InlineData("GET", $"user/{Id}?f=id", null)]
		[InlineData("POST", "workflow/definition/query", "{'project':{'fields':['id']}}")]
		[InlineData("GET", "workflow/definition/example?f=id", null)]
		[InlineData("POST", "workflow/execution/query", "{'project':{'fields':['id']},'page':{'offset':0,'size':10},'order':{'items':['-start']}}")]
		[InlineData("GET", "workflow/definition/example/execution/run?f=id", null)]
		[InlineData("GET", "workflow/definition/example/execution/run/task/step?f=id", null)]
		[InlineData("GET", "workflow/definition/example/execution/run/taskinstance/step/logs/1?f=event", null)]
		[InlineData("POST", "workflow/rerun?f=id", "{'workflowId':'example','workflowExecutionId':'run','taskIds':['step']}")]
		[InlineData("GET", "workflow-process/config", null)]
		[InlineData("POST", "workflow-process/onboard?f=id", "{'name':'Weather','description':'Weather','license':'MIT','headline':'Weather','keywords':['rain'],'fieldOfScience':['OTHER'],'datePublished':'2026-01-01','country':['GR'],'dataLocations':[{'kind':1,'location':'https://data.invalid/weather.csv'}]}")]
		[InlineData("POST", "workflow-process/profile?f=id", $"{{'id':'{Id}','dataStoreKind':0}}")]
		[InlineData("POST", "workflow-process/linking_report?f=id", $"{{'id':'{Id}'}}")]
		[InlineData("POST", "workflow-process/package?f=id", $"{{'id':'{Id}'}}")]
		[InlineData("POST", "workflow-process/recommendation-register?f=id", $"{{'id':'{Id}'}}")]
		[InlineData("POST", "workflow-process/cdd-ingest?f=id", $"{{'id':'{Id}'}}")]
		[InlineData("POST", "workflow-process/step/persist", Step)]
		[InlineData("POST", "workflow-process/step/finalize-onboarding", $"{{'workflowProcessStep':{Step},'profiling':{{'id':'{Id}','dataStoreKind':0}}}}")]
		[InlineData("POST", "workflow-process/step/finalize-profiling", Finalize)]
		[InlineData("POST", "workflow-process/step/finalize-linking-report", Finalize)]
		[InlineData("POST", "workflow-process/step/finalize-packaging", Finalize)]
		[InlineData("POST", "workflow-process/step/finalize-recommendation", Finalize)]
		[InlineData("POST", "workflow-process/step/finalize-cdd-ingestion", Finalize)]
		[InlineData("POST", "workflow-process/step/finalize-metadata-update", $"{{'workflowProcessStep':{Step},'datasetId':'{Id}','metadata':{{'name':'Weather'}}}}")]
		[InlineData("GET", $"principal/user/{Id}/context-grants", null)]
		[InlineData("GET", $"principal/user/{Id}/context-grants/collection?id={Id}", null)]
		[InlineData("GET", $"principal/user/{Id}/context-grants/dataset?id={Id}", null)]
		[InlineData("GET", $"principal/group/{Id}/context-grants", null)]
		[InlineData("GET", $"principal/group/{Id}/context-grants/collection?id={Id}", null)]
		[InlineData("GET", $"principal/group/{Id}/context-grants/dataset?id={Id}", null)]
		public async Task User_without_the_required_role_is_refused(String method, String url, String body)
		{
			TestUser user = new TestUser("dg_user");

			HttpResponseMessage response = method == "GET" ? await this.GetAsync(user, $"/api/{url}") : await this.PostAsync(user, $"/api/{url}", JObject.Parse(body));

			await ReadErrorAsync(response, HttpStatusCode.Forbidden, Forbidden);
			Assert.Empty(this.Services.StartedWorkflows());
		}

		private const String Step = $"{{'id':'{Id}','processId':'{Id}','stepId':'{Id}','status':2,'workflowTaskInstanceDetails':'done'}}";
		private const String Finalize = $"{{'workflowProcessStep':{Step},'datasetId':'{Id}'}}";
	}
}
