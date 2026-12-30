using DataGEMS.Gateway.App.Common;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;
using Newtonsoft.Json.Linq;
using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace DataGEMS.Gateway.Tests.Setup
{
	/// <summary>
	/// A request that the gateway sent to another service.
	/// </summary>
	public class SimulatedRequest
	{
		public HttpMethod Method { get; set; }
		/// <summary>
		/// The full address with its query string. Use Uri.Query to check the query.
		/// </summary>
		public Uri Uri { get; set; }
		/// <summary>
		/// The original request, for example to check its headers.
		/// </summary>
		public HttpRequestMessage Message { get; set; }
		/// <summary>
		/// The body as text, or null if there was none.
		/// </summary>
		public String Body { get; set; }

		/// <summary>
		/// The address without the query string, to compare with an address such as <see cref="SimulatedServices.DatasetSearch"/>.
		/// </summary>
		public String Url => this.Uri.GetLeftPart(UriPartial.Path);
		public override String ToString() => $"{this.Method} {this.Uri}";
	}

	/// <summary>
	/// Receives every call that the gateway makes to another service. Nothing leaves the computer: a call that has no answer here is refused and fails the test.
	/// The identity provider, Keycloak and the user profiler are part of every authenticated request, so they always have an answer.
	/// </summary>
	public class SimulatedServices : HttpMessageHandler
	{
		//addresses that the gateway calls, with the invented hosts of env.Test.json
		/// <summary>The identity provider: gives the gateway its tokens. It always has an answer.</summary>
		public static readonly String IdpToken = TestConfiguration.Resolve("%{IdpClientAccessTokenUrl}%");
		/// <summary>The user profiler: the profile of the user. Only its POST always has an answer.</summary>
		public static readonly String UserProfilerMe = TestConfiguration.Resolve("%{UserProfilerBaseUrl}%user/me");
		/// <summary>Data Model Management and its task orchestrator: the start of their addresses, to add a path to.</summary>
		public static readonly String DataModelManagement = TestConfiguration.Resolve("%{DataModelManagementBaseUrl}%api/v1");
		/// <summary>Data Model Management: finds and reads datasets (GET). AnswerDatasets answers it.</summary>
		public static readonly String DatasetSearch = $"{DataModelManagement}/dataset/search";
		/// <summary>The task orchestrator: recommends datasets that are similar to one (POST).</summary>
		public static readonly String DatasetRecommendation = $"{DataModelManagement}/dataset-recsys/recommend";
		/// <summary>In-data exploration: answers a question with the data of datasets (GET).</summary>
		public static readonly String InDataExploration = TestConfiguration.Resolve("%{InDataExplorationBaseUrl}%explore");
		/// <summary>Airflow: its workflows (DAGs). AnswerWorkflows answers it.</summary>
		public static readonly String Airflow = TestConfiguration.Resolve("%{AirflowBaseUrl}%api/v2/dags");

		//constants, because [InlineData] takes nothing else
		/// <summary>The task orchestrator: searches across datasets (POST). Still contains %{Name}%, for [InlineData]: call TestConfiguration.Resolve on it before using it.</summary>
		public const String CrossDatasetSearchTemplate = "%{DataModelManagementBaseUrl}%api/v1/cross-dataset-discovery/search";
		/// <summary>The task orchestrator: suggests clearer queries (POST). Still contains %{Name}%, for [InlineData]: call TestConfiguration.Resolve on it before using it.</summary>
		public const String QueryDisambiguationTemplate = "%{DataModelManagementBaseUrl}%api/v1/query-disambiguation";
		/// <summary>Intent disambiguation: finds what the user wants to do (POST). Still contains %{Name}%, for [InlineData]: call TestConfiguration.Resolve on it before using it.</summary>
		public const String IntentTemplate = "%{IntentDisambiguationBaseUrl}%api/v1/intent";
		/// <summary>The query recommender: suggests next queries (POST). Still contains %{Name}%, for [InlineData]: call TestConfiguration.Resolve on it before using it.</summary>
		public const String QueryRecommendationTemplate = "%{QueryRecommenderBaseUrl}%api/v1/recommend-next-queries";
		/// <summary>Dataset packaging: recommends packages of datasets (POST). Still contains %{Name}%, for [InlineData]: call TestConfiguration.Resolve on it before using it.</summary>
		public const String PackageRecommendationTemplate = "%{DatasetPackagingBaseUrl}%recommend/";

		private ConcurrentDictionary<String, Func<SimulatedRequest, HttpResponseMessage>> _answers;

		public SimulatedKeycloak Keycloak { get; private set; }

		/// <summary>
		/// Every request that the gateway sent to another service in this test, in their order. Clear it to check only what comes after.
		/// </summary>
		/// <example>Assert.DoesNotContain(this.Services.Requests, x => x.Url == SimulatedServices.DatasetSearch);</example>
		public ConcurrentQueue<SimulatedRequest> Requests { get; private set; }

		/// <summary>
		/// The requests that had no answer. If any are left at the end, the test fails.
		/// </summary>
		public ConcurrentQueue<SimulatedRequest> Unexpected { get; private set; }

		public SimulatedServices()
		{
			this.Reset();
		}

		/// <summary>
		/// Forgets the answers, grants and requests. It runs before each test, so a test doesn't call it.
		/// </summary>
		public void Reset()
		{
			this._answers = new ConcurrentDictionary<String, Func<SimulatedRequest, HttpResponseMessage>>();
			this.Keycloak = new SimulatedKeycloak();
			this.Requests = new ConcurrentQueue<SimulatedRequest>();
			this.Unexpected = new ConcurrentQueue<SimulatedRequest>();

			this.Answer(HttpMethod.Post, IdpToken, this.IssueToken);
			this.Answer(HttpMethod.Post, UserProfilerMe, HttpStatusCode.OK, "{}");
		}

		/// <summary>
		/// Simulates one endpoint of another service, the one that you give with the method and the address: when the gateway calls it, it gets this answer.
		/// Nothing is sent now: the answer is kept until the gateway makes that call. Use an address of this class, or one from TestConfiguration.Resolve.
		/// A second answer for the same method and address replaces the first.
		/// </summary>
		/// <param name="method">The method that the gateway uses, such as POST</param>
		/// <param name="url">The full address that the gateway calls, without the query string</param>
		/// <param name="status">The status that the service returns, such as 200, or 500 to simulate a failure</param>
		/// <param name="body">The body that the service returns, usually JSON</param>
		/// <example>
		/// Data Model Management fails when the gateway searches for datasets (GET api/v1/dataset/search):
		/// <code>this.Services.Answer(HttpMethod.Get, SimulatedServices.DatasetSearch, HttpStatusCode.InternalServerError, "");</code>
		/// </example>
		public void Answer(HttpMethod method, String url, HttpStatusCode status, String body)
		{
			this.Answer(method, url, x => Response(status, body));
		}

		/// <summary>
		/// Like the other Answer, it simulates the endpoint that you give with the method and the address, but the answer is made when the gateway calls.
		/// Use it when the answer depends on the request, or to throw an exception as if the service were unreachable.
		/// </summary>
		/// <param name="method">The method that the gateway uses, such as POST</param>
		/// <param name="url">The full address that the gateway calls, without the query string</param>
		/// <param name="answer">Receives the request of the gateway and returns the response of the service</param>
		/// <example>
		/// Data Model Management can't be reached:
		/// <code>this.Services.Answer(HttpMethod.Get, SimulatedServices.DatasetSearch, x => throw new HttpRequestException("unreachable"));</code>
		/// </example>
		public void Answer(HttpMethod method, String url, Func<SimulatedRequest, HttpResponseMessage> answer)
		{
			this._answers[$"{method} {url}"] = answer;
		}

		/// <summary>
		/// Sets the datasets that Data Model Management has, each with an id, a name and the status "ready". The gateway finds them when it searches for datasets.
		/// Simulates GET api/v1/dataset/search of Data Model Management. It returns them to every user, and a second call replaces the first.
		/// Use AnswerDatasetProfiles for datasets with another status or more properties.
		/// </summary>
		/// <param name="datasets">The id and the name of each dataset. The names are invented</param>
		public void AnswerDatasets(params (Guid Id, String Name)[] datasets)
		{
			this.AnswerDatasetProfiles(datasets.Select(x => Dataset(x.Id, x.Name)).ToArray());
		}

		/// <summary>
		/// Like <see cref="AnswerDatasets"/>, but with datasets that you build yourself. Simulates the same call, GET api/v1/dataset/search of Data Model Management.
		/// Like there, a request for certain ids gets only those, a request without a count gets at most 25, and a count over 100 or an offset that isn't a multiple of the count is refused.
		/// The datasets keep the order in which you give them.
		/// </summary>
		/// <param name="datasets">The datasets, made with <see cref="Dataset"/> and changed where needed</param>
		/// <example>this.Services.AnswerDatasetProfiles(SimulatedServices.Dataset(id, "Weather", "loaded"));</example>
		public void AnswerDatasetProfiles(params JObject[] datasets)
		{
			this.Answer(HttpMethod.Get, DatasetSearch, request =>
			{
				Dictionary<String, StringValues> query = QueryHelpers.ParseQuery(request.Uri.Query);
				int offset = query.TryGetValue("offset", out StringValues offsetValue) ? int.Parse(offsetValue) : 0;
				int count = query.TryGetValue("count", out StringValues countValue) ? int.Parse(countValue) : 25;
				if (offset < 0 || count < 1 || count > 100) return Response(HttpStatusCode.UnprocessableEntity);
				if (offset % count != 0) return Response(HttpStatusCode.BadRequest);

				HashSet<String> ids = query.TryGetValue("nodeIds", out StringValues idValues) ? idValues.ToHashSet() : null;
				List<JObject> matching = datasets.Where(x => ids == null || ids.Contains((String)x["nodes"][0]["id"])).ToList();
				JArray items = new JArray(matching.Skip(offset).Take(count));
				return Json(new JObject() { ["code"] = 200, ["datasets"] = items, ["offset"] = offset, ["count"] = items.Count, ["total"] = matching.Count });
			});
		}

		/// <summary>
		/// Builds a dataset the way Data Model Management returns it, for <see cref="AnswerDatasetProfiles"/>. It only builds the JSON: it sets no answer.
		/// </summary>
		/// <param name="id">The id of the dataset</param>
		/// <param name="name">An invented name</param>
		/// <param name="status">The status in Data Model Management, such as ready or loaded</param>
		/// <param name="files">The files of the dataset, each made with <see cref="Node"/></param>
		/// <returns>The nodes and edges of the dataset. Its own properties are in ["nodes"][0]["properties"]</returns>
		public static JObject Dataset(Guid id, String name, String status = "ready", params JObject[] files)
		{
			JObject dataset = Node(id, new JObject() { ["name"] = name, ["status"] = status }, "sc:Dataset");
			return new JObject()
			{
				["nodes"] = new JArray(new JObject[] { dataset }.Concat(files)),
				["edges"] = new JArray(files.Select(x => new JObject() { ["from"] = id.ToString(), ["to"] = x["id"], ["labels"] = new JArray("distribution") }))
			};
		}

		/// <summary>
		/// Builds one node of a graph, as in the answers of Data Model Management and in analytical patterns.
		/// </summary>
		/// <param name="id">The id of the node</param>
		/// <param name="properties">The values of the node, such as its name</param>
		/// <param name="labels">What the node is, such as sc:Dataset</param>
		public static JObject Node(Guid id, JObject properties, params String[] labels)
		{
			return new JObject() { ["id"] = id.ToString(), ["labels"] = new JArray(labels), ["properties"] = properties };
		}

		/// <summary>
		/// Answers like an Airflow that has one workflow of each kind, with the name of the kind as its id. Every workflow can be started, but none runs.
		/// Simulates POST auth/token, GET api/v2/dags and POST api/v2/dags/{kind}/dagRuns. To let one fail, call this first and then Answer for its address.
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
		/// The workflows that the gateway tried to start in Airflow, in their order, also when Airflow answered with an error.
		/// </summary>
		/// <returns>The kind of each workflow, such as DatasetProfiling, and the values that the gateway sent with it (conf)</returns>
		public List<(String Kind, JToken Values)> StartedWorkflows()
		{
			return this.Requests
				.Where(x => x.Method == HttpMethod.Post && x.Url.StartsWith(Airflow) && x.Url.EndsWith("/dagRuns"))
				.Select(x => (x.Url.Substring(Airflow.Length + 1).Split('/')[0], JObject.Parse(x.Body)["conf"]))
				.ToList();
		}

		/// <summary>
		/// Builds the response of a service, for the Answer that takes a function.
		/// </summary>
		/// <param name="status">The status that the service returns</param>
		/// <param name="body">The body, or null for an empty one</param>
		public static HttpResponseMessage Response(HttpStatusCode status, String body = null)
		{
			return new HttpResponseMessage(status) { Content = new StringContent(body ?? String.Empty, Encoding.UTF8, "application/json") };
		}

		/// <summary>
		/// Builds a successful response (200) with this JSON, for the Answer that takes a function.
		/// </summary>
		/// <example>this.Services.Answer(HttpMethod.Post, url, x => SimulatedServices.Json(new JObject() { ["job_id"] = jobId }));</example>
		public static HttpResponseMessage Json(JToken body)
		{
			return Response(HttpStatusCode.OK, body.ToString());
		}

		/// <summary>
		/// The token that the simulated identity provider gives the gateway in exchange for the token of the user. Use it to check that the gateway called a service for that user.
		/// </summary>
		/// <example>Assert.Equal($"Bearer {SimulatedServices.ExchangedToken(user)}", request.Message.Headers.Authorization.ToString());</example>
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
