using Microsoft.AspNetCore.WebUtilities;
using Newtonsoft.Json.Linq;
using System.Net;

namespace DataGEMS.Gateway.Tests.Setup
{
	/// <summary>
	/// Keeps the grants in memory the way Keycloak does: /ctx-grant/{user or user group}/{dataset or collection}, where the last level holds the roles.
	/// </summary>
	public class SimulatedKeycloak
	{
		public static readonly String BaseUrl = TestConfiguration.Resolve("%{AAIBaseUrl}%");

		private class Group
		{
			public String Id { get; } = Guid.NewGuid().ToString();
			public String Name { get; set; }
			public String Type { get; set; }
			public Group Parent { get; set; }
			public List<Group> Children { get; } = new List<Group>();
			public HashSet<String> Roles { get; } = new HashSet<String>();
			public HashSet<String> Members { get; } = new HashSet<String>();
			public String Path => $"{this.Parent?.Path}/{this.Name}";
		}

		private readonly Object _lock = new Object();
		private readonly Group _root = new Group() { Name = "ctx-grant" };

		/// <summary>
		/// Gives the user roles on one dataset.
		/// Nothing is sent: it sets what the simulated Keycloak answers when the gateway reads the grants, with GET users/{subject}/groups and GET groups/{id}/children.
		/// Call it before the first request of the user, because the gateway caches the grants. A second call adds roles.
		/// </summary>
		/// <param name="user">The user who gets the roles</param>
		/// <param name="datasetId">The dataset. This doesn't create it: use <see cref="SimulatedServices.AnswerDatasets"/> if the gateway reads it</param>
		/// <param name="roles">Roles on the dataset, such as dg_ds-browse. Not roles of the user, such as dg_user</param>
		/// <example>this.Keycloak.GrantDataset(user, id, "dg_ds-browse");</example>
		public void GrantDataset(TestUser user, Guid datasetId, params String[] roles)
		{
			this.Grant(user.Subject, "usr", user, datasetId, "ds", roles);
		}

		/// <summary>
		/// Gives the user roles on one collection.
		/// Nothing is sent: it sets what the simulated Keycloak answers to GET users/{subject}/groups and GET groups/{id}/children.
		/// Call it before the first request of the user, because the gateway caches the grants. A second call adds roles.
		/// </summary>
		/// <param name="user">The user who gets the roles</param>
		/// <param name="collectionId">The collection, such as from AddCollectionAsync</param>
		/// <param name="roles">Roles on the collection, such as dg_col-browse</param>
		public void GrantCollection(TestUser user, Guid collectionId, params String[] roles)
		{
			this.Grant(user.Subject, "usr", user, collectionId, "col", roles);
		}

		/// <summary>
		/// Gives roles on one collection to a user group, and adds the user to that group. The user has the access only as its member.
		/// Nothing is sent: it sets what the simulated Keycloak answers to GET users/{subject}/groups and GET groups/{id}/children.
		/// Call it before the first request of the user, because the gateway caches the grants.
		/// </summary>
		/// <param name="member">The user who becomes a member</param>
		/// <param name="group">The name of the group. It is added if it doesn't exist yet</param>
		/// <param name="collectionId">The collection, such as from AddCollectionAsync</param>
		/// <param name="roles">Roles on the collection, such as dg_col-browse</param>
		public void GrantCollectionThroughGroup(TestUser member, String group, Guid collectionId, params String[] roles)
		{
			this.Grant(group, "grp", member, collectionId, "col", roles);
		}

		/// <summary>
		/// Adds a user group without any grants.
		/// Nothing is sent: it sets what the simulated Keycloak answers to GET groups/{id}, GET groups/{id}/children and GET users/{subject}/groups.
		/// Call it before the first request of its members, because the gateway caches their groups.
		/// </summary>
		/// <param name="name">The name of the group</param>
		/// <param name="members">The users in the group, or none</param>
		/// <returns>The id of the group, as used in the addresses of the gateway, such as /api/principal/group/{id}/context-grants</returns>
		public String AddUserGroup(String name, params TestUser[] members)
		{
			lock (this._lock)
			{
				Group group = this.Ensure(this._root, name, "grp");
				group.Members.UnionWith(members.Select(x => x.Subject));
				return group.Id;
			}
		}

		private void Grant(String principal, String principalType, TestUser member, Guid targetId, String targetType, String[] roles)
		{
			lock (this._lock)
			{
				Group principalGroup = this.Ensure(this._root, principal, principalType);
				principalGroup.Members.Add(member.Subject);
				this.Ensure(principalGroup, targetId.ToString(), targetType).Roles.UnionWith(roles);
			}
		}

		private Group Ensure(Group parent, String name, String type)
		{
			Group group = parent.Children.FirstOrDefault(x => x.Name == name);
			if (group != null) return group;
			group = new Group() { Name = name, Type = type, Parent = parent };
			parent.Children.Add(group);
			return group;
		}

		/// <summary>
		/// Answers a request of the gateway to Keycloak, or returns null if it isn't simulated. Only SimulatedServices calls it.
		/// </summary>
		public HttpResponseMessage Answer(SimulatedRequest request)
		{
			lock (this._lock)
			{
				String[] path = request.Url.Substring(BaseUrl.Length).Split('/');
				String call = $"{request.Method} {path[0]}{(path.Length > 2 ? $"/{path[2]}" : String.Empty)}";
				Group group = path[0] == "groups" && path.Length > 1 ? this.All().FirstOrDefault(x => x.Id == path[1]) : null;
				if (path[0] == "groups" && path.Length > 1 && group == null) return SimulatedServices.Response(HttpStatusCode.NotFound);

				switch (call)
				{
					case "GET groups" when group != null: return SimulatedServices.Json(ToJson(group));
					case "GET groups": return SimulatedServices.Json(this.Search(request));
					case "GET groups/children": return SimulatedServices.Json(Page(request, group.Children));
					case "GET roles": return SimulatedServices.Json(new JObject() { ["id"] = path[1], ["name"] = path[1] });
					case "GET users/groups": return SimulatedServices.Json(Page(request, this.All().Where(x => x.Members.Contains(path[1]))));
					case "POST groups/children":
						{
							JObject body = JObject.Parse(request.Body);
							Group created = this.Ensure(group, (String)body["name"], (String)body["attributes"]?["target-type"]?[0]);
							HttpResponseMessage response = SimulatedServices.Response(HttpStatusCode.Created);
							response.Headers.Location = new Uri($"{BaseUrl}groups/{created.Id}");
							return response;
						}
					case "POST groups/role-mappings":
						{
							group.Roles.UnionWith(JArray.Parse(request.Body).Select(x => (String)x["name"]));
							return SimulatedServices.Response(HttpStatusCode.NoContent);
						}
					case "DELETE groups/role-mappings":
						{
							group.Roles.ExceptWith(JArray.Parse(request.Body).Select(x => (String)x["name"]));
							return SimulatedServices.Response(HttpStatusCode.NoContent);
						}
					case "PUT users/groups":
						{
							this.All().Single(x => x.Id == path[3]).Members.Add(path[1]);
							return SimulatedServices.Response(HttpStatusCode.NoContent);
						}
					case "DELETE groups":
						{
							group.Parent.Children.Remove(group);
							return SimulatedServices.Response(HttpStatusCode.NoContent);
						}
					default: return null;
				}
			}
		}

		private IEnumerable<Group> All()
		{
			return new Group[] { this._root }.Concat(this._root.Children).Concat(this._root.Children.SelectMany(x => x.Children));
		}

		//like Keycloak, returns the matching groups inside the groups above them
		private JArray Search(SimulatedRequest request)
		{
			String search = Query(request, "search");
			if (search == null || this._root.Name.Contains(search)) return new JArray(ToJson(this._root));

			JObject root = ToJson(this._root);
			foreach (Group principal in this._root.Children)
			{
				JObject item = ToJson(principal);
				foreach (Group target in principal.Children.Where(x => x.Name.Contains(search))) ((JArray)item["subGroups"]).Add(ToJson(target));
				if (principal.Name.Contains(search) || item["subGroups"].Any()) ((JArray)root["subGroups"]).Add(item);
			}
			return root["subGroups"].Any() ? new JArray(root) : new JArray();
		}

		private static JArray Page(SimulatedRequest request, IEnumerable<Group> groups)
		{
			return new JArray(groups.Skip(int.Parse(Query(request, "first"))).Take(int.Parse(Query(request, "max"))).Select(ToJson));
		}

		private static String Query(SimulatedRequest request, String name)
		{
			return QueryHelpers.ParseQuery(request.Uri.Query).TryGetValue(name, out var value) ? value.ToString() : null;
		}

		private static JObject ToJson(Group group)
		{
			return new JObject()
			{
				["id"] = group.Id,
				["name"] = group.Name,
				["path"] = group.Path,
				["subGroupCount"] = group.Children.Count,
				["subGroups"] = new JArray(),
				["realmRoles"] = new JArray(group.Roles),
				["attributes"] = group.Type == null ? new JObject() : new JObject() { ["target-type"] = new JArray(group.Type) }
			};
		}
	}
}
