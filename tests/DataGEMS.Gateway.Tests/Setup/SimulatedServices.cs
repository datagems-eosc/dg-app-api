using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.AspNetCore.WebUtilities;
using Newtonsoft.Json.Linq;
using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace DataGEMS.Gateway.Tests.Setup
{
	public class SimulatedRequest
	{
		public HttpMethod Method { get; set; }
		public Uri Uri { get; set; }
		public HttpRequestMessage Message { get; set; }
		public String Body { get; set; }

		public String Url => this.Uri.GetLeftPart(UriPartial.Path);
		public override String ToString() => $"{this.Method} {this.Uri}";
	}

	/// <summary>
	/// Receives every call that the gateway makes to another service. Nothing leaves the computer: a call that has no answer here is refused and fails the test.
	/// The identity provider, Keycloak and the user profiler are part of every authenticated request, so they always have an answer.
	/// </summary>
	public class SimulatedServices : HttpMessageHandler
	{
		public const String IdpToken = "https://idp.invalid/token";
		public const String UserProfilerMe = "https://user-profiler.invalid/user/me";
		public const String DatasetSearch = "https://data-model-management.invalid/api/v1/dataset/search";

		private ConcurrentDictionary<String, Func<SimulatedRequest, HttpResponseMessage>> _answers;

		public SimulatedKeycloak Keycloak { get; private set; }
		public ConcurrentQueue<SimulatedRequest> Requests { get; private set; }
		public ConcurrentQueue<SimulatedRequest> Unexpected { get; private set; }

		public SimulatedServices()
		{
			this.Reset();
		}

		public void Reset()
		{
			this._answers = new ConcurrentDictionary<String, Func<SimulatedRequest, HttpResponseMessage>>();
			this.Keycloak = new SimulatedKeycloak();
			this.Requests = new ConcurrentQueue<SimulatedRequest>();
			this.Unexpected = new ConcurrentQueue<SimulatedRequest>();

			this.Answer(HttpMethod.Post, IdpToken, this.IssueToken);
			this.Answer(HttpMethod.Post, UserProfilerMe, HttpStatusCode.OK, "{}");
		}

		public void Answer(HttpMethod method, String url, HttpStatusCode status, String body)
		{
			this.Answer(method, url, x => Response(status, body));
		}

		public void Answer(HttpMethod method, String url, Func<SimulatedRequest, HttpResponseMessage> answer)
		{
			this._answers[$"{method} {url}"] = answer;
		}

		public void AnswerDatasets(params (Guid Id, String Name)[] datasets)
		{
			JArray items = new JArray(datasets.Select(x => new JObject()
			{
				["nodes"] = new JArray(new JObject()
				{
					["id"] = x.Id.ToString(),
					["labels"] = new JArray("sc:Dataset"),
					["properties"] = new JObject() { ["name"] = x.Name }
				}),
				["edges"] = new JArray()
			}));
			JObject body = new JObject() { ["code"] = 200, ["datasets"] = items, ["offset"] = 0, ["count"] = datasets.Length, ["total"] = datasets.Length };
			this.Answer(HttpMethod.Get, DatasetSearch, HttpStatusCode.OK, body.ToString());
		}

		public static HttpResponseMessage Response(HttpStatusCode status, String body = null)
		{
			return new HttpResponseMessage(status) { Content = new StringContent(body ?? String.Empty, Encoding.UTF8, "application/json") };
		}

		public static String ExchangedToken(TestUser user)
		{
			return $"exchanged-{user.Subject}";
		}

		private HttpResponseMessage IssueToken(SimulatedRequest request)
		{
			String subjectToken = QueryHelpers.ParseQuery(request.Body).TryGetValue("subject_token", out var value) ? value.ToString() : null;
			String token = subjectToken == null ? "client-token" : $"exchanged-{new JsonWebToken(subjectToken).Subject}";
			return Response(HttpStatusCode.OK, new JObject() { ["access_token"] = token, ["expires_in"] = 300 }.ToString());
		}

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage message, CancellationToken cancellationToken)
		{
			SimulatedRequest request = new SimulatedRequest()
			{
				Method = message.Method,
				Uri = message.RequestUri,
				Message = message,
				Body = message.Content == null ? null : await message.Content.ReadAsStringAsync(cancellationToken)
			};
			this.Requests.Enqueue(request);

			HttpResponseMessage response = null;
			if (this._answers.TryGetValue($"{request.Method} {request.Url}", out Func<SimulatedRequest, HttpResponseMessage> answer)) response = answer(request);
			else if (request.Url.StartsWith(SimulatedKeycloak.BaseUrl)) response = this.Keycloak.Answer(request);

			if (response == null)
			{
				this.Unexpected.Enqueue(request);
				throw new HttpRequestException($"The test has no answer for {request}");
			}
			return response;
		}
	}
}
