using DataGEMS.Gateway.Tests.Setup;
using Newtonsoft.Json.Linq;
using System.Net;
using System.Text;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class MalformedRequestTests : GatewayTest
	{
		private const int ModelValidation = 102;
		private const int UnsupportedAction = 103;
		private const int InvalidValue = 111;
		private const int NotFound = 113;
		private const String Id = "3d0a8a5e-5d0c-4d5c-9c7e-0a7d1c1b2f10";

		public MalformedRequestTests(GatewayFixture gateway) : base(gateway) { }

		[Theory]
		[InlineData("")]
		[InlineData("null")]
		[InlineData("[]")]
		[InlineData("\"text\"")]
		[InlineData("{\"name\":")]
		public async Task Body_that_is_not_an_object_is_refused(String body)
		{
			foreach (String url in new String[] { "collection/persist", "dataset/query", "search/cross-dataset", "workflow-process/onboard" })
			{
				await ReadErrorAsync(await this.PostTextAsync(url, body, "application/json"), HttpStatusCode.BadRequest, ModelValidation);
			}
		}

		[Fact]
		public async Task Body_of_another_content_type_is_refused()
		{
			await ReadErrorAsync(await this.PostTextAsync("collection/persist", "{\"code\":\"code\",\"name\":\"Name\"}", "text/plain"), HttpStatusCode.UnsupportedMediaType, ModelValidation);
		}

		[Theory]
		[InlineData("collection/persist", "{'id':'text','code':'code','name':'Name'}", "id")]
		[InlineData("collection/persist", "{'code':'code','name':{}}", "name")]
		[InlineData("collection/query", "{'order':{'items':[null]}}", "order.items")]
		[InlineData("dataset/query", "{'ids':['text']}", "ids[0]")]
		[InlineData("dataset/query", "{'ids':[null]}", "ids[0]")]
		[InlineData("dataset/query", "{'state':'text'}", "state")]
		[InlineData("dataset/query", "{'publishedFrom':'yesterday'}", "publishedFrom")]
		[InlineData("dataset/query", "{'minSizeBytes':'big'}", "minSizeBytes")]
		[InlineData("conversation/query", "{'isActive':['text']}", "isActive[0]")]
		[InlineData("workflow/definition/query", "{'kinds':['text']}", "kinds[0]")]
		public async Task Value_of_another_type_is_refused_and_named(String url, String body, String field)
		{
			JToken error = await ReadErrorAsync(await this.PostAsync(new TestUser("dg_admin"), $"/api/{url}", JObject.Parse(body)), HttpStatusCode.BadRequest, ModelValidation);

			Assert.All(error["context"]["errors"], x => Assert.Equal(field, (String)x["field"]));
		}

		[Theory]
		[InlineData("collection/text?f=id", "id")]
		[InlineData("dataset/text?f=id", "id")]
		[InlineData("conversation/text?f=id", "id")]
		[InlineData("user/text?f=id", "id")]
		[InlineData($"search/dataset/{Id}/recommend?n=text&f=id", "n")]
		[InlineData("workflow/definition/example/execution/run/taskinstance/step/logs/text?f=event", "tryNumber")]
		public async Task Value_of_another_type_in_the_address_is_refused_and_named(String url, String field)
		{
			JToken error = await ReadErrorAsync(await this.GetAsync(new TestUser("dg_admin"), $"/api/{url}"), HttpStatusCode.BadRequest, ModelValidation);

			Assert.Equal(field, (String)Assert.Single(error["context"]["errors"])["field"]);
		}

		[Theory]
		[InlineData(0)]
		[InlineData(-1)]
		public async Task Number_of_recommendations_has_to_be_positive(int count)
		{
			await ReadErrorAsync(await this.GetAsync(new TestUser("dg_admin"), $"/api/search/dataset/{Id}/recommend?n={count}&f=id"), HttpStatusCode.BadRequest, InvalidValue);
		}

		[Fact]
		public async Task Unknown_address_and_method_are_reported_in_the_common_error_format()
		{
			TestUser user = new TestUser("dg_user");

			await ReadErrorAsync(await this.GetAsync(user, "/api/unknown"), HttpStatusCode.NotFound, NotFound);
			await ReadErrorAsync(await this.SendAsync(user.Token(), HttpMethod.Put, "/api/collection/persist"), HttpStatusCode.MethodNotAllowed, UnsupportedAction);
		}

		[Fact]
		public async Task Unknown_fields_are_ignored()
		{
			TestUser user = new TestUser("dg_user");
			JObject model = new JObject() { ["code"] = "code", ["name"] = "Name", ["unknown"] = 1 };

			JToken collection = await ReadAsync(await this.PostAsync(user, "/api/collection/persist?f=name&f=unknown", model), HttpStatusCode.OK);

			Assert.Equal(new String[] { "name" }, ((JObject)collection).Properties().Select(x => x.Name));
		}

		private Task<HttpResponseMessage> PostTextAsync(String url, String body, String contentType)
		{
			return this.SendAsync(new TestUser("dg_admin").Token(), HttpMethod.Post, $"/api/{url}", new StringContent(body, Encoding.UTF8, contentType));
		}
	}
}
