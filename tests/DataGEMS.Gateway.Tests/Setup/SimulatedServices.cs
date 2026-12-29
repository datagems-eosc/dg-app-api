using DataGEMS.Gateway.App.Common;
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
		public static readonly String IdpToken = TestConfiguration.Resolve("%{IdpClientAccessTokenUrl}%");
		public static readonly String UserProfilerMe = TestConfiguration.Resolve("%{UserProfilerBaseUrl}%user/me");
		public static readonly String DataModelManagement = TestConfiguration.Resolve("%{DataModelManagementBaseUrl}%api/v1");
		public static readonly String DatasetSearch = $"{DataModelManagement}/dataset/search";
		public static readonly String Airflow = TestConfiguration.Resolve("%{AirflowBaseUrl}%api/v2/dags");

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
			this.AnswerDatasetProfiles(datasets.Select(x => Dataset(x.Id, x.Name)).ToArray());
		}

		/// <summary>
		/// The datasets that the user may see in Data Model Management. Like there, a request for certain ids gets only those.
		/// </summary>
		public void AnswerDatasetProfiles(params JObject[] datasets)
		{
			this.Answer(HttpMethod.Get, DatasetSearch, request =>
			{
				List<String> ids = QueryHelpers.ParseQuery(request.Uri.Query).TryGetValue("nodeIds", out var value) ? value.ToList() : null;
				JArray items = new JArray(datasets.Where(x => ids == null || ids.Contains((String)x["nodes"][0]["id"])));
				return Json(new JObject() { ["code"] = 200, ["datasets"] = items, ["offset"] = 0, ["count"] = items.Count, ["total"] = items.Count });
			});
		}

		public static JObject Dataset(Guid id, String name, String status = "ready", params JObject[] files)
		{
			JObject dataset = Node(id, new JObject() { ["name"] = name, ["status"] = status }, "sc:Dataset");
			return new JObject()
			{
				["nodes"] = new JArray(new JObject[] { dataset }.Concat(files)),
				["edges"] = new JArray(files.Select(x => new JObject() { ["from"] = id.ToString(), ["to"] = x["id"], ["labels"] = new JArray("distribution") }))
			};
		}

		public static JObject Node(Guid id, JObject properties, params String[] labels)
		{
			return new JObject() { ["id"] = id.ToString(), ["labels"] = new JArray(labels), ["properties"] = properties };
		}

		/// <summary>
		/// Answers like an Airflow that has one workflow of each kind, with the name of the kind as its id.
		/// </summary>
		public void AnswerWorkflows()
		{
			//the gateway keeps the token between the tests, so most of them don't see this request
			this.Answer(HttpMethod.Post, TestConfiguration.Resolve("%{AirflowBaseUrl}%auth/token"), HttpStatusCode.Created, new JObject() { ["access_token"] = "airflow-token" }.ToString());
			this.Answer(HttpMethod.Get, Airflow, request =>
			{
				JArray workflows = new JArray(QueryHelpers.ParseQuery(request.Uri.Query)["tags"].Select(x => new JObject()
				{
					["dag_id"] = x,
					["dag_display_name"] = x,
					["tags"] = new JArray(new JObject() { ["name"] = x, ["dag_id"] = x })
				}));
				return Json(new JObject() { ["dags"] = workflows, ["total_entries"] = workflows.Count });
			});
			foreach (String kind in Enum.GetNames<WorkflowDefinitionKind>())
			{
				this.Answer(HttpMethod.Post, $"{Airflow}/{kind}/dagRuns", x => Json(new JObject() { ["dag_run_id"] = Guid.NewGuid().ToString(), ["dag_id"] = kind, ["state"] = "queued" }));
			}
		}

		/// <summary>
		/// The workflows that the gateway started, in their order, with the values that it sent.
		/// </summary>
		public List<(String Kind, JToken Values)> StartedWorkflows()
		{
			return this.Requests
				.Where(x => x.Method == HttpMethod.Post && x.Url.StartsWith(Airflow) && x.Url.EndsWith("/dagRuns"))
				.Select(x => (x.Url.Substring(Airflow.Length + 1).Split('/')[0], JObject.Parse(x.Body)["conf"]))
				.ToList();
		}

		public static HttpResponseMessage Response(HttpStatusCode status, String body = null)
		{
			return new HttpResponseMessage(status) { Content = new StringContent(body ?? String.Empty, Encoding.UTF8, "application/json") };
		}

		public static HttpResponseMessage Json(JToken body)
		{
			return Response(HttpStatusCode.OK, body.ToString());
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
