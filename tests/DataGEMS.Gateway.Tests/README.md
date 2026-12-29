# Gateway tests

These tests start the real gateway inside the test process and send requests to it. They need no access to a deployed environment and no settings of your own.

## Run them

You need the .NET SDK 8 or later, and Docker, which must be running. From the root of the repository:

```console
dotnet test tests/DataGEMS.Gateway.Tests
```

To run some of them:

```console
dotnet test tests/DataGEMS.Gateway.Tests --filter "FullyQualifiedName~CollectionTests"
```

The first run also downloads PostgreSQL. In Visual Studio, open `DataGEMS.Gateway.Tests.csproj` directly: it isn't part of `src/DataGEMS.Gateway.sln`, because the Docker image is built from that solution with only the `src` folder.

## What is real and what is simulated

| Part | In the tests |
| --- | --- |
| Gateway | Real, with its own configuration files. `Configuration/env.Test.json` fills in the values that differ per environment |
| Database | A temporary PostgreSQL in Docker, created with the scripts in `db/` and removed at the end |
| Tokens | Signed with a key made for each run, and checked by the gateway as usual |
| Permissions | The real `permissions.json`. A test chooses the roles of the user and the grants in Keycloak |
| Other services | Simulated. No call leaves the computer, and a call that the test has no answer for makes it fail |

The simulated answers show what the gateway expects from the other services, not what they really return.

## Add a test

Add it to the class of its subject, or create a class that extends `GatewayTest`:

```csharp
[Fact]
public async Task User_with_a_grant_can_read_the_dataset()
{
	TestUser user = new TestUser("dg_user");
	Guid id = Guid.NewGuid();
	this.Keycloak.GrantDataset(user, id, "dg_ds-browse");
	this.Services.AnswerDatasets((id, "Weather"));

	JToken dataset = await ReadAsync(await this.GetAsync(user, $"/api/dataset/{id}?f=id&f=name"), HttpStatusCode.OK);

	Assert.Equal("Weather", (String)dataset["name"]);
}
```

- **Use a new user and new ids in every test.** The database keeps its data until the end of the run, and the gateway caches the grants of a user.
- **Give the grants before the first request of the user,** for the same reason.
- **Answer the calls to other services** with `this.Services.Answer(...)`. The identity provider, Keycloak and the user profiler already have answers. `AnswerDatasets` gives the datasets that the user may see, and `AnswerWorkflows` simulates Airflow; `StartedWorkflows` then returns what the gateway started.
- **Test the refused caller too,** not only the one who is allowed. `EndpointTests` already checks that every endpoint needs a token, also a new one. If a new endpoint is limited to a role, add it to the list there.
- **Test invalid input** with a row in `ValidationTests`: a valid body, and the changes that make it invalid. A new validation rule needs a change there.
- **Check that the test can fail:** break the behavior in the gateway once and see it fail.
- **Use only invented data.** This repository is public.

A new `%{Name}%` value in the configuration of the gateway needs an invented value in `Configuration/env.Test.json`.
