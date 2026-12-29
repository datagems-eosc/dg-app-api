using DataGEMS.Gateway.App.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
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
		//written out and not read from errors.json, so that a test fails when a code changes: clients rely on them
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

		protected SimulatedServices Services => this._gateway.Simulated;
		protected SimulatedKeycloak Keycloak => this._gateway.Simulated.Keycloak;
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

		protected Task<HttpResponseMessage> GetAsync(String token, String url)
		{
			return this.SendAsync(token, HttpMethod.Get, url);
		}

		protected Task<HttpResponseMessage> GetAsync(TestUser user, String url)
		{
			return this.SendAsync(user.Token(), HttpMethod.Get, url);
		}

		protected Task<HttpResponseMessage> PostAsync(TestUser user, String url, JToken body = null)
		{
			return this.SendAsync(user.Token(), HttpMethod.Post, url, body == null ? null : new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json"));
		}

		protected Task<HttpResponseMessage> PostFileAsync(TestUser user, String url, String fileName, String text)
		{
			return this.SendAsync(user.Token(), HttpMethod.Post, url, new MultipartFormDataContent() { { new StringContent(text), "file", fileName } });
		}

		protected Task<HttpResponseMessage> DeleteAsync(TestUser user, String url)
		{
			return this.SendAsync(user.Token(), HttpMethod.Delete, url);
		}

		protected async Task<HttpResponseMessage> SendAsync(String token, HttpMethod method, String url, HttpContent content = null)
		{
			HttpRequestMessage request = new HttpRequestMessage(method, url) { Content = content };
			if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
			return await this._gateway.CreateClient().SendAsync(request);
		}

		/// <summary>
		/// The part of a query that says which fields to return.
		/// </summary>
		protected static JObject Fields(params String[] fields)
		{
			return new JObject() { ["fields"] = new JArray(fields) };
		}

		/// <summary>
		/// Checks the status of the response and returns its body.
		/// </summary>
		protected static async Task<JToken> ReadAsync(HttpResponseMessage response, HttpStatusCode expected)
		{
			String content = await response.Content.ReadAsStringAsync();
			Assert.True(response.StatusCode == expected, $"Expected {(int)expected} but got {(int)response.StatusCode}: {content}");
			return String.IsNullOrEmpty(content) ? null : JToken.Parse(content);
		}

		/// <summary>
		/// Checks that the response is an error in the common format, and returns it.
		/// </summary>
		protected static async Task<JToken> ReadErrorAsync(HttpResponseMessage response, HttpStatusCode expected, int code)
		{
			JToken error = await ReadAsync(response, expected);
			Assert.Equal("dg-app-api", (String)error["source"]);
			Assert.Equal(code, (int)error["code"]);
			Assert.False(String.IsNullOrEmpty((String)error["message"]));
			Assert.False(String.IsNullOrEmpty((String)error["correlationId"]));
			return error;
		}

		protected async Task<T> InServicesAsync<T>(Func<IServiceProvider, Task<T>> action)
		{
			using IServiceScope scope = this._gateway.Services.CreateScope();
			return await action(scope.ServiceProvider);
		}

		protected Task<T> InDatabaseAsync<T>(Func<AppDbContext, Task<T>> action)
		{
			return this.InServicesAsync(x => action(x.GetRequiredService<AppDbContext>()));
		}

		/// <summary>
		/// Sends the first request of the user, with which the gateway stores them, and returns their id in the gateway.
		/// </summary>
		protected async Task<Guid> RegisterAsync(TestUser user)
		{
			await ReadAsync(await this.GetAsync(user, "/api/principal/me"), HttpStatusCode.OK);
			return await this.InDatabaseAsync(db => db.Users.Where(x => x.IdpSubjectId == user.Subject).Select(x => x.Id).SingleAsync());
		}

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
