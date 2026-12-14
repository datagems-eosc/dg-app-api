using Cite.Tools.Auth.Claims;
using Cite.Tools.Common.Extensions;
using Cite.Tools.Data.Query;
using Cite.WebTools.CurrentPrincipal;
using DataGEMS.Gateway.App.Common.Auth;
using DataGEMS.Gateway.App.ErrorCode;
using DataGEMS.Gateway.App.Exception;
using DataGEMS.Gateway.App.Query;
using DataGEMS.Gateway.App.Service.AAI;

namespace DataGEMS.Gateway.App.Authorization
{
	public class AuthorizationContentResolver : IAuthorizationContentResolver
	{
		private readonly ICurrentPrincipalResolverService _currentPrincipalResolverService;
		private readonly IAuthorizationService _authorizationService;
		private readonly ClaimExtractor _extractor;
		private readonly IPermissionPolicyService _permissionPolicyService;
		private readonly QueryFactory _queryFactory;
		private readonly IAAIService _aaiService;
		private readonly ErrorThesaurus _errors;

		public AuthorizationContentResolver(
			ICurrentPrincipalResolverService currentPrincipalResolverService,
			IAuthorizationService authorizationService,
			IPermissionPolicyService permissionPolicyService,
			IAAIService aaiService,
			QueryFactory queryFactory,
			ClaimExtractor extractor,
			ErrorThesaurus errors)
		{
			this._currentPrincipalResolverService = currentPrincipalResolverService;
			this._authorizationService = authorizationService;
			this._permissionPolicyService = permissionPolicyService;
			this._queryFactory = queryFactory;
			this._aaiService = aaiService;
			this._extractor = extractor;
			this._errors = errors;
		}

		public Boolean HasAuthenticated()
		{
			return this._currentPrincipalResolverService.CurrentPrincipal() != null;
		}

		public String CurrentUser()
		{
			String currentUser = this._extractor.SubjectString(this._currentPrincipalResolverService.CurrentPrincipal());
			return currentUser;
		}

		public async Task<Guid?> CurrentUserId()
		{
			String currentUser = this.CurrentUser();
			if (String.IsNullOrEmpty(currentUser)) return null;
			Guid userId = await this._queryFactory.Query<UserQuery>().IdpSubjectIds(currentUser).DisableTracking().FirstAsync(x=> x.Id);
			if(userId == default(Guid)) return null;
			return userId;
		}

		public async Task<String> SubjectIdOfCurrentUser()
		{
			Guid? currentUserId = await this.CurrentUserId();
			return await this.SubjectIdOfUserId(currentUserId);
		}

		public async Task<String> SubjectIdOfUserId(Guid? userId)
		{
			if(!userId.HasValue) return null;
			String subjectId = await this._queryFactory.Query<UserQuery>().Ids(userId.Value).DisableTracking().FirstAsync(x => x.IdpSubjectId);
			if (String.IsNullOrEmpty(subjectId)) return null;
			return subjectId;
		}

		public async Task<String> SubjectIdOfUserIdentifier(String userIdentifier)
		{
			if (String.IsNullOrEmpty(userIdentifier)) return null;
			String subjectId = null;
			if (Guid.TryParse(userIdentifier, out Guid userId))
			{
				subjectId = await this._queryFactory.Query<UserQuery>().Ids(userId).DisableTracking().FirstAsync(x => x.IdpSubjectId);
				if (!String.IsNullOrEmpty(subjectId)) return subjectId;
			}
			if(String.IsNullOrEmpty(subjectId))
			{
				subjectId = await this._queryFactory.Query<UserQuery>().IdpSubjectIds(userIdentifier).DisableTracking().FirstAsync(x => x.IdpSubjectId);
			}
			if (String.IsNullOrEmpty(subjectId)) return null;
			return subjectId;
		}

		public async Task<Guid?> SubjectIdOfCurrentUserAsGuid()
		{
			string subjectId = await this.SubjectIdOfCurrentUser();
			if (string.IsNullOrEmpty(subjectId)) return null;
			if (Guid.TryParse(subjectId, out Guid subjectIdAsGuid)) return subjectIdAsGuid;
			throw new DGApplicationException(this._errors.InvalidValue.Code, string.Format(this._errors.InvalidValue.Message, nameof(subjectId)));
		}

		public async Task<Boolean> HasPermission(params String[] permissions)
		{
			return await this._authorizationService.Authorize(permissions);
		}

		public ISet<String> PermissionsOfContextRoles(IEnumerable<String> roles)
		{
			return this._permissionPolicyService.PermissionsOfContext(roles);
		}

		public async Task<HashSet<String>> ContextRolesForCollectionOfUser(Guid collectionId)
		{
			String subjectId = await this.SubjectIdOfCurrentUser();
			if (String.IsNullOrEmpty(subjectId)) return new HashSet<string>();

			return await this.ContextRolesForCollectionOfUser(subjectId, collectionId);
		}

		public async Task<HashSet<String>> ContextRolesForCollectionOfUser(String subjectId, Guid collectionId)
		{
			Dictionary<Guid, HashSet<String>> rolesByCollection= await this.ContextRolesForCollectionOfUser(subjectId, [collectionId]);
			if(rolesByCollection == null || !rolesByCollection.ContainsKey(collectionId)) return Enumerable.Empty<String>().ToHashSet();
			return rolesByCollection[collectionId];
		}

		public async Task<Dictionary<Guid, HashSet<String>>> ContextRolesForCollectionOfUser(IEnumerable<Guid> collectionIds)
		{
			String subjectId = await this.SubjectIdOfCurrentUser();
			if (String.IsNullOrEmpty(subjectId)) return new Dictionary<Guid, HashSet<string>>();

			return await this.ContextRolesForCollectionOfUser(subjectId, collectionIds);
		}

		public async Task<Dictionary<Guid, HashSet<String>>> ContextRolesForCollectionOfUser(String subjectId, IEnumerable<Guid> collectionIds)
		{
			if (collectionIds == null || !collectionIds.Any()) return new Dictionary<Guid, HashSet<string>>();

			HashSet<Guid> collectionIdsMap = collectionIds.ToHashSet();

			List<ContextGrant> grants = await this._aaiService.LookupUserContextGrants(subjectId);
			Dictionary<Guid, HashSet<String>> rolesByCollection = grants
				.Where(x => x.TargetType == ContextGrant.TargetKind.Collection && collectionIdsMap.Contains(x.TargetId))
				.ToDictionaryOfList(x => x.TargetId)
				.ToDictionary(x => x.Key, x => x.Value.Select(y => y.Role).ToHashSet());
			return rolesByCollection;
		}

		public async Task<HashSet<String>> ContextRolesForCollectionOfUserGroup(String groupId, Guid collectionId)
		{
			Dictionary<Guid, HashSet<String>> rolesByCollection = await this.ContextRolesForCollectionOfUserGroup(groupId, [collectionId]);
			if (rolesByCollection == null || !rolesByCollection.ContainsKey(collectionId)) return Enumerable.Empty<String>().ToHashSet();
			return rolesByCollection[collectionId];
		}

		public async Task<Dictionary<Guid, HashSet<String>>> ContextRolesForCollectionOfUserGroup(String groupId, IEnumerable<Guid> collectionIds)
		{
			if (collectionIds == null || !collectionIds.Any()) return new Dictionary<Guid, HashSet<string>>();

			HashSet<Guid> collectionIdsMap = collectionIds.ToHashSet();

			List<ContextGrant> grants = await this._aaiService.LookupUserGroupContextGrants(groupId);
			Dictionary<Guid, HashSet<String>> rolesByCollection = grants
				.Where(x => x.TargetType == ContextGrant.TargetKind.Collection && collectionIdsMap.Contains(x.TargetId))
				.ToDictionaryOfList(x => x.TargetId)
				.ToDictionary(x => x.Key, x => x.Value.Select(y => y.Role).ToHashSet());
			return rolesByCollection;
		}

		public async Task<HashSet<String>> EffectiveContextRolesForDatasetOfUser(Guid datasetId)
		{
			Dictionary<Guid, HashSet<String>> rolesByDataset = await this.EffectiveContextRolesForDatasetOfUser([datasetId]);
			if (rolesByDataset == null || !rolesByDataset.ContainsKey(datasetId)) return Enumerable.Empty<String>().ToHashSet();
			return rolesByDataset[datasetId];
		}

		public async Task<Dictionary<Guid, HashSet<String>>> EffectiveContextRolesForDatasetOfUser(IEnumerable<Guid> datasetIds)
		{
			String subjectId = await this.SubjectIdOfCurrentUser();
			if (String.IsNullOrEmpty(subjectId)) return new Dictionary<Guid, HashSet<string>>();

			return await this.EffectiveContextRolesForDatasetOfUser(subjectId, datasetIds);
		}

		public async Task<Dictionary<Guid, HashSet<String>>> EffectiveContextRolesForDatasetOfUser(String subjectId, IEnumerable<Guid> datasetIds)
		{
			if (datasetIds == null || !datasetIds.Any()) return new Dictionary<Guid, HashSet<string>>();

			HashSet<Guid> datasetIdsMap = datasetIds.ToHashSet();
			List<ContextGrant> grants = await this._aaiService.LookupUserContextGrants(subjectId);
			Dictionary<Guid, HashSet<String>> rolesByDataset = grants
				.Where(x => x.TargetType == ContextGrant.TargetKind.Dataset && datasetIdsMap.Contains(x.TargetId))
				.ToDictionaryOfList(x => x.TargetId)
				.ToDictionary(x => x.Key, x => x.Value.Select(y => y.Role).ToHashSet());

			return rolesByDataset;
		}

		public async Task<Dictionary<Guid, HashSet<String>>> EffectiveContextRolesForDatasetOfUserGroup(String groupId, IEnumerable<Guid> datasetIds)
		{
			if (datasetIds == null || !datasetIds.Any()) return new Dictionary<Guid, HashSet<string>>();

			HashSet<Guid> datasetIdsMap = datasetIds.ToHashSet();
			List<ContextGrant> grants = await this._aaiService.LookupUserGroupContextGrants(groupId);
			Dictionary<Guid, HashSet<String>> rolesByDataset = grants
				.Where(x => x.TargetType == ContextGrant.TargetKind.Dataset && datasetIdsMap.Contains(x.TargetId))
				.ToDictionaryOfList(x => x.TargetId)
				.ToDictionary(x => x.Key, x => x.Value.Select(y => y.Role).ToHashSet());

			return rolesByDataset;
		}

		public async Task<List<String>> ContextRolesOf()
		{
			String subjectId = await this.SubjectIdOfCurrentUser();
			if (String.IsNullOrEmpty(subjectId)) return Enumerable.Empty<String>().ToList();

			List<ContextGrant> grants = await this._aaiService.LookupUserContextGrants(subjectId);
			List<String> accesses = grants.Select(x => x.Role).Distinct().ToList();

			return accesses;
		}

		public async Task<List<Guid>> ContextAffiliatedCollections(String permission)
		{
			String subjectId = await this.SubjectIdOfCurrentUser();
			if (String.IsNullOrEmpty(subjectId)) return Enumerable.Empty<Guid>().ToList();

			ISet<String> contextRolesWithPermission = this._permissionPolicyService.ContextRolesHaving(permission);
			if(contextRolesWithPermission == null || contextRolesWithPermission.Count==0) return Enumerable.Empty<Guid>().ToList();

			List<ContextGrant> grants = await this._aaiService.LookupUserContextGrants(subjectId);
			List<Guid> collectionIds = grants.Where(x => x.TargetType == ContextGrant.TargetKind.Collection && contextRolesWithPermission.Contains(x.Role)).Select(x => x.TargetId).Distinct().ToList();

			return collectionIds;
		}

		public async Task<List<Guid>> EffectiveContextAffiliatedDatasets(String permission)
		{
			String subjectId = await this.SubjectIdOfCurrentUser();
			if (String.IsNullOrEmpty(subjectId)) return Enumerable.Empty<Guid>().ToList();

			ISet<String> contextRolesWithPermission = this._permissionPolicyService.ContextRolesHaving(permission);
			if (contextRolesWithPermission == null || contextRolesWithPermission.Count == 0) return Enumerable.Empty<Guid>().ToList();

			List<ContextGrant> grants = await this._aaiService.LookupUserContextGrants(subjectId);
			List<Guid> datasetIds = grants.Where(x => x.TargetType == ContextGrant.TargetKind.Dataset && contextRolesWithPermission.Contains(x.Role)).Select(x => x.TargetId).Distinct().ToList();

			return datasetIds;
		}

		public async Task<Boolean> HasPermissionOnAllDatasets(String permission, IEnumerable<Guid> datasetIds)
		{
			if (datasetIds == null) return false;
			HashSet<Guid> requested = datasetIds.ToHashSet();
			if (requested.Count == 0) return false;

			if (await this.HasPermission(permission)) return true;

			List<Guid> allowed = await this.EffectiveContextAffiliatedDatasets(permission);
			return requested.IsSubsetOf(allowed);
		}

		public async Task<List<DatasetContextGrants>> RetrieveAllDatasetContextGrants(IEnumerable<Guid> datasetIds)
		{
			if (datasetIds == null || !datasetIds.Any()) return [];
			return await this._aaiService.LookupDatasetContextGrants(datasetIds);
		}

		public async Task<List<DatasetContextGrants>> RetrieveEffectiveDatasetContextGrants(IEnumerable<Guid> datasetIds, string permission)
		{
			if (datasetIds == null) return [];
			HashSet<Guid> datasetIdsMap = datasetIds.ToHashSet();
			if (datasetIdsMap.Count == 0) return [];
			ISet<string> contextRolesWithPermission = this._permissionPolicyService.ContextRolesHaving(permission);
			if (contextRolesWithPermission == null || contextRolesWithPermission.Count == 0) return [];

			Dictionary<Guid, HashSet<string>> rolesByDataset = await this.EffectiveContextRolesForDatasetOfUser(datasetIdsMap);
			HashSet<Guid> manageableDatasetIds = rolesByDataset.Where(x => datasetIdsMap.Contains(x.Key) && x.Value != null && x.Value.Any(role => contextRolesWithPermission.Contains(role))).Select(x => x.Key).ToHashSet();
			if (manageableDatasetIds.Count == 0) return [];

			return await this.RetrieveAllDatasetContextGrants(manageableDatasetIds);
		}
	}
}
