using DataGEMS.Gateway.App.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.IO.Pipelines;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Xunit;

namespace DataGEMS.Gateway.Tests.Setup
{
	/// <summary>
	/// Base of all the tests. The tests run one at a time, each with new simulated services. The database keeps its data for the whole run, so use new ids.
	/// </summary>
	[Collection(GatewayCollection.Name)]
	public abstract class GatewayTest : IAsyncLifetime
	{
		//the error codes of the gateway, for ReadErrorAsync. Written out and not read from errors.json, so that a test fails when a code changes: clients rely on them
		protected const int SystemError = 100;
		protected const int Forbidden = 101;
		protected const int ModelValidation = 102;
		protected const int UnsupportedAction = 103;
		protected const int UnderpinningService = 104;
		protected const int HashConflict = 107;
		protected const int UploadRestricted = 109;
		protected const int InvalidValue = 111;
		protected const int NotFound = 113;
		protected const int Unauthorized = 114;
		protected const int IncompatibleResponse = 115;
		protected const int ProcessConflict = 116;

		private readonly GatewayFixture _gateway;

		/// <summary>
		/// The simulated services behind the gateway. Use it to set what they answer, and to check what the gateway sent to them. Each test starts with new ones.
		/// </summary>
		protected SimulatedServices Services => this._gateway.Simulated;

		/// <summary>
		/// The simulated Keycloak. Use it to give users access to datasets and collections, and to add user groups.
		/// </summary>
		protected SimulatedKeycloak Keycloak => this._gateway.Simulated.Keycloak;

		/// <summary>
		/// The temporary folder in which the gateway keeps its files, such as uploads and query results. All the tests share it, and it may not exist yet.
		/// </summary>
		protected String Storage => this._gateway.Storage;

		protected GatewayTest(GatewayFixture gateway)
		{
			this._gateway = gateway;
		}

		public Task InitializeAsync()
		{
			this.Services.Reset();
			return Task.CompletedTask;
		}

		public Task DisposeAsync()
		{
			Assert.True(this.Services.Unexpected.IsEmpty, $"The gateway made calls that the test has no answer for: {String.Join(", ", this.Services.Unexpected)}");
			return Task.CompletedTask;
		}

		/// <summary>
		/// Sends a GET request to the gateway with a given token, for tests of the token itself, such as an expired one.
		/// </summary>
		/// <param name="token">The token to send, or null to send none</param>
		/// <param name="url">The path in the gateway with its query string, such as /api/dataset/{id}?f=name</param>
		/// <returns>The response of the gateway. Use <see cref="ReadAsync"/> to check its status and get its JSON, or <see cref="ReadErrorAsync"/> if you expect an error</returns>
		protected Task<HttpResponseMessage> GetAsync(String token, String url)
		{
			return this.SendAsync(token, HttpMethod.Get, url);
		}

		/// <summary>
		/// Sends a GET request to the gateway, with the token of that user.
		/// If the gateway needs other services for it (Data Model Management, the recommender, packaging and so on), first set what they answer,
		/// with <see cref="SimulatedServices.AnswerDatasets"/> and <see cref="SimulatedServices.Answer(HttpMethod, String, HttpStatusCode, String)"/>.
		/// They are simulated, so a call without an answer fails the test.
		/// </summary>
		/// <param name="user">The user who makes the request. Their roles and grants decide what they may do</param>
		/// <param name="url">The path in the gateway with its query string, such as /api/dataset/{id}?f=name</param>
		/// <returns>The response of the gateway. Use <see cref="ReadAsync"/> to check its status and get its JSON, or <see cref="ReadErrorAsync"/> if you expect an error</returns>
		protected Task<HttpResponseMessage> GetAsync(TestUser user, String url)
		{
			return this.SendAsync(user.Token(), HttpMethod.Get, url);
		}

		/// <summary>
		/// Sends a POST request to the gateway, with the token of that user.
		/// If the gateway needs other services for it (Data Model Management, the recommender, packaging and so on), first set what they answer,
		/// with <see cref="SimulatedServices.AnswerDatasets"/> and <see cref="SimulatedServices.Answer(HttpMethod, String, HttpStatusCode, String)"/>.
		/// They are simulated, so a call without an answer fails the test.
		/// </summary>
		/// <param name="user">The user who makes the request. Their roles and grants decide what they may do</param>
		/// <param name="url">The path in the gateway, such as /api/dataset/query</param>
		/// <param name="body">The JSON to send, or null to send no body</param>
		/// <returns>The response of the gateway. Use <see cref="ReadAsync"/> to check its status and get its JSON, or <see cref="ReadErrorAsync"/> if you expect an error</returns>
		protected Task<HttpResponseMessage> PostAsync(TestUser user, String url, JToken body = null)
		{
			return this.SendAsync(user.Token(), HttpMethod.Post, url, body == null ? null : new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json"));
		}

		/// <summary>
		/// Uploads one text file to the gateway as a form (multipart/form-data, in the field "file"), with the token of that user.
		/// </summary>
		/// <param name="user">The user who makes the request</param>
		/// <param name="url">The path in the gateway, such as /api/storage/upload/dataset</param>
		/// <param name="fileName">The name of the file, such as weather.csv. The gateway checks its extension</param>
		/// <param name="text">The content of the file</param>
		/// <returns>The response of the gateway, for <see cref="ReadAsync"/> or <see cref="ReadErrorAsync"/></returns>
		protected Task<HttpResponseMessage> PostFileAsync(TestUser user, String url, String fileName, String text)
		{
			return this.SendAsync(user.Token(), HttpMethod.Post, url, new MultipartFormDataContent() { { new StringContent(text), "file", fileName } });
		}

		/// <summary>
		/// Sends a DELETE request to the gateway, with the token of that user. As with <see cref="GetAsync(TestUser, String)"/>, first set what the other services answer.
		/// </summary>
		/// <param name="user">The user who makes the request. Their roles and grants decide what they may do</param>
		/// <param name="url">The path in the gateway, such as /api/collection/{id}</param>
		/// <returns>The response of the gateway, for <see cref="ReadAsync"/> or <see cref="ReadErrorAsync"/></returns>
		protected Task<HttpResponseMessage> DeleteAsync(TestUser user, String url)
		{
			return this.SendAsync(user.Token(), HttpMethod.Delete, url);
		}

		/// <summary>
		/// Sends any request to the gateway. Use it only for what the other methods can't do, such as another method or a body that isn't JSON.
		/// </summary>
		/// <param name="token">The token to send, such as user.Token(), or null to send none</param>
		/// <param name="method">The method of the request, such as PUT</param>
		/// <param name="url">The path in the gateway with its query string</param>
		/// <param name="content">The body with its content type, or null to send none</param>
		/// <returns>The response of the gateway, for <see cref="ReadAsync"/> or <see cref="ReadErrorAsync"/></returns>
		protected async Task<HttpResponseMessage> SendAsync(String token, HttpMethod method, String url, HttpContent content = null)
		{
			HttpRequestMessage request = new HttpRequestMessage(method, url) { Content = content };
			if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
			return await this._gateway.CreateClient().SendAsync(request);
		}

		/// <summary>
		/// Sends a POST request whose body fails while the gateway reads it. The test server has no limits of its own, so this simulates what the real web server throws.
		/// </summary>
		/// <param name="user">The user who makes the request</param>
		/// <param name="url">The path in the gateway, such as /api/dataset/query</param>
		/// <param name="contentType">The content type of the body, such as application/json</param>
		/// <param name="exception">What reading the body throws</param>
		/// <returns>The response of the gateway, for <see cref="ReadErrorAsync"/></returns>
		protected async Task<HttpResponseMessage> PostUnreadableAsync(TestUser user, String url, String contentType, Exception exception)
		{
			Pipe body = new Pipe();
			body.Writer.Complete(exception);
			//an HttpClient would throw the exception itself, instead of passing it on to the gateway
			HttpContext context = await this._gateway.Server.SendAsync(x =>
			{
				x.Request.Method = HttpMethods.Post;
				x.Request.Path = url;
				x.Request.Headers.Authorization = $"Bearer {user.Token()}";
				x.Request.ContentType = contentType;
				x.Request.ContentLength = 1;
				x.Request.Body = body.Reader.AsStream();
			});
			return new HttpResponseMessage((HttpStatusCode)context.Response.StatusCode) { Content = new StreamContent(context.Response.Body) };
		}

		/// <summary>
		/// The part of a query that says which fields to return: Fields("id", "name") gives {"fields":["id","name"]}.
		/// A POST query takes it as its project. A GET request has them in its address instead: ?f=id&amp;f=name.
		/// </summary>
		/// <example>new JObject() { ["project"] = Fields("id", "name") }</example>
		protected static JObject Fields(params String[] fields)
		{
			return new JObject() { ["fields"] = new JArray(fields) };
		}

		/// <summary>
		/// Checks that the gateway responded with the expected status, and returns the JSON of the response. With another status the test fails and shows the body.
		/// </summary>
		/// <param name="response">The response of the gateway, from GetAsync or PostAsync</param>
		/// <param name="expected">The status that the response must have</param>
		/// <returns>The body as JSON, so that result["name"] gives the value of name. Null if the body is empty</returns>
		protected static async Task<JToken> ReadAsync(HttpResponseMessage response, HttpStatusCode expected)
		{
			String content = await response.Content.ReadAsStringAsync();
			Assert.True(response.StatusCode == expected, $"Expected {(int)expected} but got {(int)response.StatusCode}: {content}");
			return String.IsNullOrEmpty(content) ? null : JToken.Parse(content);
		}

		/// <summary>
		/// Checks that the gateway refused or failed the request as expected: the status, the error code and the common format, with a source, a message and a correlation id.
		/// </summary>
		/// <param name="response">The response of the gateway, such as from GetAsync or PostAsync</param>
		/// <param name="expected">The status that the response must have, such as 403</param>
		/// <param name="code">The error code that the body must have. Use a name of this class, such as <see cref="Forbidden"/></param>
		/// <returns>The error as JSON, to check more of it, such as error["message"]</returns>
		/// <example>await ReadErrorAsync(await this.GetAsync(user, url), HttpStatusCode.Forbidden, Forbidden);</example>
		protected static async Task<JToken> ReadErrorAsync(HttpResponseMessage response, HttpStatusCode expected, int code)
		{
			JToken error = await ReadAsync(response, expected);
			Assert.Equal("dg-app-api", (String)error["source"]);
			Assert.Equal(code, (int)error["code"]);
			Assert.False(String.IsNullOrEmpty((String)error["message"]));
			Assert.False(String.IsNullOrEmpty((String)error["correlationId"]));
			return error;
		}

		/// <summary>
		/// Runs code with the services that are registered inside the gateway, not the simulated ones. For what neither the API nor the database can show.
		/// </summary>
		/// <param name="action">Receives the service provider, for example to call GetRequiredService</param>
		/// <returns>What the action returns</returns>
		protected async Task<T> InServicesAsync<T>(Func<IServiceProvider, Task<T>> action)
		{
			using IServiceScope scope = this._gateway.Services.CreateScope();
			return await action(scope.ServiceProvider);
		}

		/// <summary>
		/// Runs code on the temporary database of the gateway, to prepare or check what the API can't. The data stays until the end of the run, so filter by the ids of the test.
		/// </summary>
		/// <param name="action">Receives the database context. Call SaveChangesAsync to store a change</param>
		/// <returns>What the action returns</returns>
		/// <example>await this.InDatabaseAsync(db => db.Conversations.AnyAsync(x => x.Id == id))</example>
		protected Task<T> InDatabaseAsync<T>(Func<AppDbContext, Task<T>> action)
		{
			return this.InServicesAsync(x => action(x.GetRequiredService<AppDbContext>()));
		}

		/// <summary>
		/// Sends the first request of the user (GET /api/principal/me), with which the gateway stores them.
		/// Give the grants of the user before it, because the gateway caches them.
		/// </summary>
		/// <param name="user">The user to store</param>
		/// <returns>The id of the user in the gateway. It isn't the subject id, which is user.Subject</returns>
		protected async Task<Guid> RegisterAsync(TestUser user)
		{
			await ReadAsync(await this.GetAsync(user, "/api/principal/me"), HttpStatusCode.OK);
			return await this.InDatabaseAsync(db => db.Users.Where(x => x.IdpSubjectId == user.Subject).Select(x => x.Id).SingleAsync());
		}

		/// <summary>
		/// Adds a collection without datasets directly to the database. Nobody has a grant on it: use <see cref="SimulatedKeycloak.GrantCollection"/>.
		/// </summary>
		/// <param name="name">The name of the collection</param>
		/// <returns>The id of the collection</returns>
		protected Task<Guid> AddCollectionAsync(String name = "Collection")
		{
			return this.InDatabaseAsync(async db =>
			{
				Collection collection = new Collection() { Id = Guid.NewGuid(), Code = "code", Name = name };
				db.Collections.Add(collection);
				await db.SaveChangesAsync();
				return collection.Id;
			});
		}
	}
}
