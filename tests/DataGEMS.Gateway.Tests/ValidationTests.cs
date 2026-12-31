using DataGEMS.Gateway.Tests.Setup;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class ValidationTests : GatewayTest
	{
		private const String Id = "3d0a8a5e-5d0c-4d5c-9c7e-0a7d1c1b2f10";
		private const String EmptyId = "00000000-0000-0000-0000-000000000000";
		private const String IdAndEmptyId = $"['{Id}','{EmptyId}']";
		private const String Paging = "page: {'offset':0,'size':10}";
		private const String NewAndExistingConversation = $"conversationOptions: {{'conversationId':'{Id}','autoCreateConversation':true}} > conversationOptions.autoCreateConversation";
		private const String EmptyConversation = $"conversationOptions: {{'conversationId':'{EmptyId}'}} > conversationOptions.conversationId";
		private const String Query = "{'project':{'fields':['id']}}";
		private const String Metadata = "'name':'Weather','description':'Weather','license':'MIT','headline':'Weather','keywords':['rain'],'fieldOfScience':['OTHER'],'country':['GR']";
		private const String Step = $"{{'id':'{Id}','processId':'{Id}','stepId':'{Id}','status':2}}";
		private const String Finalize = $"{{'workflowProcessStep':{Step},'datasetId':'{Id}'}}";

		public ValidationTests(GatewayFixture gateway) : base(gateway) { }

		/// <summary>
		/// Each change makes the valid body invalid: "field" removes a field and "field: value" sets it.
		/// The error has to name that field and no other one, unless the change ends with "> field".
		/// </summary>
		[Theory]
		[InlineData("collection/persist", "{'code':'code','name':'Name'}", "code", "code: ''", "name", "name: ''", $"id: '{EmptyId}'")]
		[InlineData("collection/persist/deep", "{'code':'code','name':'Name'}", "code", "name", $"id: '{EmptyId}'", $"datasets: {IdAndEmptyId}")]
		[InlineData("collection/patch/dataset", $"{{'id':'{Id}','datasets':[]}}", "id", $"datasets: {IdAndEmptyId}")]
		[InlineData("collection/query", Query, "ids: []", "excludedIds: []", "datasetIds: []", "contextRoles: []", "permissions: []", "contextRoleSubjectId: 'someone'", Paging, $"ids: {IdAndEmptyId}", $"excludedIds: {IdAndEmptyId}", $"datasetIds: {IdAndEmptyId}")]
		[InlineData("conversation/me/persist", "{'name':'Name'}", "name", "eTag: 'version'", $"id: '{Id}' > eTag", $"id: '{EmptyId}'")]
		[InlineData("conversation/me/persist/deep", $"{{'name':'Name','conversationDatasets':[{{'datasetId':'{Id}'}}]}}", "name", "eTag: 'version'", $"id: '{Id}' > eTag", "conversationDatasets[0].datasetId", $"conversationDatasets[0].conversationId: '{Id}'", "conversationDatasets[0].eTag: 'version'", $"conversationDatasets[0].id: '{Id}' > conversationDatasets[0].eTag", "conversationDatasets: [null]", $"conversationDatasets: [{{'datasetId':'{Id}'}},null]", $"id: '{EmptyId}'", $"conversationDatasets[0].id: '{EmptyId}'", $"conversationDatasets[0].conversationId: '{EmptyId}'")]
		[InlineData("conversation/me/patch/dataset", $"{{'id':'{Id}','eTag':'version'}}", "id", "eTag", "conversationDatasets: [null]", $"conversationDatasets: [{{'datasetId':'{Id}'}},null]")]
		[InlineData("conversation/query", Query, "excludedIds: []", "isActive: []", Paging, $"ids: {IdAndEmptyId}", $"userIds: {IdAndEmptyId}", $"excludedIds: {IdAndEmptyId}")]
		[InlineData("conversation/me/query", Query, "excludedIds: []", "isActive: []", Paging, $"ids: {IdAndEmptyId}", $"excludedIds: {IdAndEmptyId}")]
		[InlineData("conversation/dataset/query", Query, "ids: []", "excludedIds: []", "conversationIds: []", "datasetIds: []", "isActive: []", Paging, $"ids: {IdAndEmptyId}", $"excludedIds: {IdAndEmptyId}", $"conversationIds: {IdAndEmptyId}", $"datasetIds: {IdAndEmptyId}")]
		[InlineData("conversation/dataset/me/query", Query, "ids: []", "excludedIds: []", "conversationIds: []", "datasetIds: []", "isActive: []", Paging, $"ids: {IdAndEmptyId}", $"excludedIds: {IdAndEmptyId}", $"conversationIds: {IdAndEmptyId}", $"datasetIds: {IdAndEmptyId}")]
		[InlineData("conversation/message/query", Query, "ids: []", "excludedIds: []", "conversationIds: []", "kinds: []", Paging, $"ids: {IdAndEmptyId}", $"excludedIds: {IdAndEmptyId}", $"conversationIds: {IdAndEmptyId}")]
		[InlineData("conversation/message/me/query", Query, "ids: []", "excludedIds: []", "conversationIds: []", "kinds: []", Paging, $"ids: {IdAndEmptyId}", $"excludedIds: {IdAndEmptyId}", $"conversationIds: {IdAndEmptyId}")]
		[InlineData("dataset/query", "{'publishedFrom':'2026-01-01','publishedTo':'2026-01-01','minSizeBytes':5,'maxSizeBytes':5,'page':{'offset':0,'size':100},'order':{'items':['name']},'project':{'fields':['id']}}", "ids: []", "excludedIds: []", "collectionIds: []", "mimeTypes: []", "fieldsOfScience: []", "publishedFrom: '2026-01-02'", "minSizeBytes: -1", "minSizeBytes: 6", "page.size: 101 > page", "order > page", $"ids: {IdAndEmptyId}", $"excludedIds: {IdAndEmptyId}", $"collectionIds: {IdAndEmptyId}")]
		[InlineData("dataset/query", Query, "maxSizeBytes: -1")]
		[InlineData("dataset/linking/refinement", $"{{'id1':'{Id}','id2':'{Id}'}}", "id1", "id2", "keywordContribution: -1", "headlineContribution: -1", "descriptionContribution: -1", "pairSimilarityThreshold: -1", "pairSimilarityThreshold: 101")]
		[InlineData("pilot/mathe/recommend/videos", "{'questionId':7,'question':'What is a derivative?','recommendedMaterialsCount':1}", "questionId", "question", "recommendedMaterialsCount: 0", NewAndExistingConversation, EmptyConversation)]
		[InlineData("pilot/mathe/recommend/documents", "{'questionId':7,'question':'What is a derivative?','recommendedMaterialsCount':1}", "questionId", "question", "recommendedMaterialsCount: 0", NewAndExistingConversation, EmptyConversation)]
		[InlineData("pilot/language/linguistic-features", "{'query':'rain'}", "query", "datasetIds: []", "includedFeatures: [999]", NewAndExistingConversation, EmptyConversation, $"datasetIds: {IdAndEmptyId}")]
		[InlineData("principal/context-grants/query", "{}", $"datasetIds: {IdAndEmptyId}", $"collectionIds: {IdAndEmptyId}")]
		[InlineData("search/cross-dataset", "{'query':'rain'}", "query", "query: ''", "resultCount: 0", "datasetIds: []", "collectionIds: []", NewAndExistingConversation, EmptyConversation, $"datasetIds: {IdAndEmptyId}", $"collectionIds: {IdAndEmptyId}")]
		[InlineData("search/in-data-explore", $"{{'query':'rain','datasetIds':['{Id}']}}", "query", "datasetIds", "datasetIds: []", NewAndExistingConversation, EmptyConversation, $"datasetIds: {IdAndEmptyId}")]
		[InlineData("search/disambiguate-intent", "{'query':'rain','context':{'history':['1','2','3','4','5']}}", "query", "query: ''", "context.history: ['1','2','3','4','5','6'] > history", $"context.datasetIds: {IdAndEmptyId} > datasetIds", NewAndExistingConversation, EmptyConversation)]
		[InlineData("search/disambiguate-query", $"{{'query':'rain','datasetIds':['{Id}']}}", "query", "datasetIds", "datasetIds: []", NewAndExistingConversation, EmptyConversation, $"datasetIds: {IdAndEmptyId}")]
		[InlineData("search/document/keywords", $"{{'datasetId':'{Id}','fileObjectIds':['{Id}'],'candidateKeywords':['rain']}}", "datasetId", "fileObjectIds", "fileObjectIds: []", "candidateKeywords", "candidateKeywords: []", "topResultsReturned: 0", NewAndExistingConversation, EmptyConversation, $"fileObjectIds: {IdAndEmptyId}")]
		[InlineData("search/recommend", "{'query':'rain'}", "query", NewAndExistingConversation, EmptyConversation)]
		[InlineData("search/package/recommend", $"{{'packagesCount':1,'datasetsPerPackage':1,'datasetIds':['{Id}']}}", "packagesCount: 0", "datasetsPerPackage: 0", "datasetsPerPackage: 2", $"datasetIds: {IdAndEmptyId}")]
		[InlineData("search/ad-hoc/evaluate", $"{{'query':'SELECT 1','arguments':[{{'argName':'table','datasetId':'{Id}','fileObjectId':'{Id}'}}]}}", "query", "arguments", "arguments: []", "arguments[0].argName", "arguments[0].datasetId", "arguments[0].fileObjectId", "arguments: [null]", $"arguments: [{{'argName':'table','datasetId':'{Id}','fileObjectId':'{Id}'}},null]", $"arguments[0].databaseConnectionId: '{EmptyId}'")]
		[InlineData("search/ad-hoc/query", Query, "excludedIds: []", "isActive: []", Paging, $"ids: {IdAndEmptyId}", $"userIds: {IdAndEmptyId}", $"excludedIds: {IdAndEmptyId}")]
		[InlineData("user/query", Query, "ids: []", "excludedIds: []", "idpSubjectIds: []", Paging, $"ids: {IdAndEmptyId}", $"excludedIds: {IdAndEmptyId}")]
		[InlineData("user/group/query", Query, "ids: []", "excludedIds: []", "semantics: []", Paging, "order: {'items':['id']}")]
		[InlineData("user/profile/me/persist", "{'affiliation':'Test University','dateOfBirth':'2000-01-01','location':{'city':'Athens','country':'GR'}}", "affiliation", "dateOfBirth: '2999-01-01'", "location.city", "location.country")]
		[InlineData("user/profile/me/orcid/persist", "{'id':'0000-0002-1825-0097'}", "id")]
		[InlineData("user/settings/persist", "{'key':'key','value':'value'}", "key", "value", "eTag: 'version'", $"id: '{Id}' > eTag", $"id: '{EmptyId}'")]
		[InlineData("user/settings/favorites/dataset/persist", $"{{'datasetId':'{Id}'}}", "datasetId", $"datasetId: '{EmptyId}'")]
		[InlineData("workflow/definition/query", Query, "kinds: []", "runState: []", Paging)]
		[InlineData("workflow/execution/query", "{'page':{'offset':0,'size':10},'order':{'items':['-start']},'project':{'fields':['id']}}", "workflowIds: []", "runType: []", "state: []", "page", "order > page")]
		[InlineData("workflow/rerun", "{'workflowId':'example','workflowExecutionId':'run','taskIds':['step']}", "workflowId", "workflowExecutionId", "taskIds", "taskIds: []")]
		[InlineData("workflow-process/query", Query, $"ids: {IdAndEmptyId}", $"excludedIds: {IdAndEmptyId}", $"userIds: {IdAndEmptyId}", $"datasetIds: {IdAndEmptyId}")]
		[InlineData("workflow-process/step/query", Query, $"ids: {IdAndEmptyId}", $"excludedIds: {IdAndEmptyId}", $"processIds: {IdAndEmptyId}")]
		[InlineData("workflow-process/onboard", $"{{{Metadata},'datePublished':'2026-01-01','dataLocations':[{{'kind':1,'location':'https://data.invalid/weather.csv'}}]}}", $"id: '{Id}'", "name", "description", "license", "headline", "keywords", "keywords: []", "fieldOfScience", "fieldOfScience: []", "country", "country: []", "country: ['GR','IT']", "datePublished", "dataLocations", "dataLocations: []", "dataLocations[0].location", "dataLocations[0].location: 'weather.csv'", "dataLocations[0].location: 'ftp://data.invalid/weather.csv'", "dataLocations[0].kind: 2 > dataLocations[0].location", "dataLocations[0]: {'kind':4,'location':'not an id'} > dataLocations[0].location", $"dataLocations[0]: {{'kind':4,'location':'{Id}'}} > dataLocations[0].location", "dataLocations: [null]", "dataLocations: [{'kind':1,'location':'https://data.invalid/weather.csv'},null]", $"id: '{EmptyId}'")]
		[InlineData("workflow-process/update-metadata", $"{{'id':'{Id}',{Metadata},'url':'https://data.invalid'}}", "id", "name", "description", "license", "headline", "keywords", "keywords: []", "fieldOfScience", "fieldOfScience: []", "country", "country: ['GR','IT']", "url: 'data'", "url: 'javascript:alert(1)'")]
		[InlineData("workflow-process/profile", $"{{'id':'{Id}','dataStoreKind':0}}", "id", "dataStoreKind")]
		[InlineData("workflow-process/package", $"{{'id':'{Id}'}}", "id")]
		[InlineData("workflow-process/recommendation-register", $"{{'id':'{Id}'}}", "id")]
		[InlineData("workflow-process/cdd-ingest", $"{{'id':'{Id}'}}", "id")]
		[InlineData("workflow-process/step/persist", Step, "id", "processId", "stepId", "status")]
		[InlineData("workflow-process/step/finalize-onboarding", $"{{'workflowProcessStep':{Step},'profiling':{{'id':'{Id}','dataStoreKind':0}}}}", "workflowProcessStep", "workflowProcessStep.id", "profiling", "profiling.id")]
		[InlineData("workflow-process/step/finalize-profiling", Finalize, "workflowProcessStep", "workflowProcessStep.id", "datasetId")]
		[InlineData("workflow-process/step/finalize-linking-report", Finalize, "workflowProcessStep", "workflowProcessStep.id", "datasetId")]
		[InlineData("workflow-process/step/finalize-packaging", Finalize, "workflowProcessStep", "workflowProcessStep.id", "datasetId")]
		[InlineData("workflow-process/step/finalize-recommendation", Finalize, "workflowProcessStep", "workflowProcessStep.id", "datasetId")]
		[InlineData("workflow-process/step/finalize-cdd-ingestion", Finalize, "workflowProcessStep", "workflowProcessStep.id", "datasetId")]
		[InlineData("workflow-process/step/finalize-metadata-update", $"{{'workflowProcessStep':{Step},'datasetId':'{Id}','metadata':{{'name':'Weather'}}}}", "workflowProcessStep", "workflowProcessStep.id", "datasetId", "metadata")]
		public async Task Invalid_value_is_refused_and_named(String url, String validBody, params String[] changes)
		{
			TestUser user = new TestUser("dg_admin", "dg_system");
			foreach (String change in changes)
			{
				(JObject body, String field) = Change(validBody, change);

				JToken error = await ReadErrorAsync(await this.PostAsync(user, $"/api/{url}", body), HttpStatusCode.BadRequest, ModelValidation);

				String refused = String.Join(", ", error["context"]["errors"].Select(x => (String)x["field"]).Distinct());
				Assert.True(field.Equals(refused, StringComparison.OrdinalIgnoreCase), $"After the change \"{change}\" the error names \"{refused}\"");
			}
			Assert.Empty(this.Services.StartedWorkflows());
		}

		[Theory]
		[InlineData("GET", $"collection/{EmptyId}?f=id", "id")]
		[InlineData("DELETE", $"collection/{EmptyId}", "id")]
		[InlineData("POST", $"collection/{Id}/dataset/{EmptyId}?f=id", "datasetId")]
		[InlineData("POST", $"conversation/dataset/me/{Id}/{EmptyId}?f=id", "datasetId")]
		[InlineData("POST", $"principal/context-grants/user/{Id}/dataset/{EmptyId}/role/dg_ds-browse", "datasetId")]
		[InlineData("GET", $"principal/me/context-grants/collection?id={Id}&id={EmptyId}", "id")]
		[InlineData("GET", $"principal/context-grants/dataset?id={EmptyId}", "id")]
		[InlineData("GET", $"storage/browse/dataset/{Id}?nodeId={EmptyId}", "nodeId")]
		public async Task Empty_id_in_the_address_is_refused_and_named(String method, String url, String field)
		{
			JToken error = await ReadErrorAsync(await this.SendAsync(new TestUser("dg_admin").Token(), new HttpMethod(method), $"/api/{url}"), HttpStatusCode.BadRequest, ModelValidation);

			Assert.Equal(field, (String)Assert.Single(error["context"]["errors"])["field"]);
		}

		[Theory]
		[InlineData(0)]
		[InlineData(-1)]
		public async Task Number_of_recommendations_has_to_be_positive(int count)
		{
			await ReadErrorAsync(await this.GetAsync(new TestUser("dg_admin"), $"/api/search/dataset/{Id}/recommend?n={count}&f=id"), HttpStatusCode.BadRequest, InvalidValue);
		}

		[Theory]
		[InlineData("collection/persist", "{'code':'code','name':'Name'}", "code", 50)]
		[InlineData("collection/persist", "{'code':'code','name':'Name'}", "name", 250)]
		[InlineData("collection/persist/deep", "{'code':'code','name':'Name'}", "code", 50)]
		[InlineData("collection/persist/deep", "{'code':'code','name':'Name'}", "name", 250)]
		[InlineData("conversation/me/persist", "{'name':'Name'}", "name", 300)]
		[InlineData("conversation/me/persist/deep", "{'name':'Name'}", "name", 300)]
		[InlineData("user/settings/persist", "{'key':'key','value':'value'}", "key", 250)]
		public async Task Text_is_accepted_up_to_its_maximum_length(String url, String validBody, String field, int length)
		{
			TestUser user = new TestUser("dg_user");
			JObject body = JObject.Parse(validBody);

			body[field] = new String('x', length);
			await ReadAsync(await this.PostAsync(user, $"/api/{url}?f=id", body), HttpStatusCode.OK);

			body[field] = new String('x', length + 1);
			JToken error = await ReadErrorAsync(await this.PostAsync(user, $"/api/{url}?f=id", body), HttpStatusCode.BadRequest, ModelValidation);
			Assert.Equal(field, (String)Assert.Single(error["context"]["errors"])["field"], true);
		}

		private static (JObject Body, String Field) Change(String validBody, String change)
		{
			String[] parts = change.Split(" > ");
			String[] assignment = parts[0].Split(": ", 2);
			String path = assignment[0];
			JObject body = JObject.Parse(validBody);
			if (assignment.Length == 1) body.SelectToken(path, true).Parent.Remove();
			else if (body.SelectToken(path) is JToken current) current.Replace(JToken.Parse(assignment[1]));
			else
			{
				int dot = path.LastIndexOf('.');
				JToken parent = dot < 0 ? body : body.SelectToken(path.Substring(0, dot), true);
				parent[path.Substring(dot + 1)] = JToken.Parse(assignment[1]);
			}
			return (body, parts.Last() == parts[0] ? path : parts.Last());
		}
	}
}
