using DataGEMS.Gateway.Tests.Setup;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class StorageTests : GatewayTest
	{
		private const int Forbidden = 101;
		private const int UploadRestricted = 109;
		private const int NotFound = 113;
		private const String Upload = "/api/storage/upload/dataset";

		public StorageTests(GatewayFixture gateway) : base(gateway) { }

		[Fact]
		public async Task Uploaded_file_is_stored()
		{
			String path = (String)Assert.Single(await ReadAsync(await this.PostFileAsync(new TestUser("dg_dataset-uploader"), Upload, "weather.csv", "city,rain"), HttpStatusCode.OK));

			Assert.EndsWith("weather.csv", path);
			String stored = Assert.Single(Directory.GetFiles(this.Storage, "weather.csv", SearchOption.AllDirectories));
			Assert.Equal("city,rain", await File.ReadAllTextAsync(stored));
		}

		[Fact]
		public async Task Upload_without_the_required_role_is_refused()
		{
			await ReadErrorAsync(await this.PostFileAsync(new TestUser("dg_user"), Upload, "refused-user.csv", "city,rain"), HttpStatusCode.Forbidden, Forbidden);

			Assert.Empty(this.Stored("refused-user.*"));
		}

		[Theory]
		[InlineData("refused-file.exe")]
		[InlineData("refused-file.csv.exe")]
		[InlineData("refused-file")]
		public async Task File_with_an_extension_that_is_not_allowed_is_refused(String fileName)
		{
			TestUser user = new TestUser("dg_dataset-uploader");
			JToken allowed = await ReadAsync(await this.GetAsync(user, "/api/storage/upload/allowed-extension"), HttpStatusCode.OK);
			Assert.Contains(".csv", allowed.Select(x => (String)x));
			Assert.DoesNotContain(".exe", allowed.Select(x => (String)x));

			await ReadErrorAsync(await this.PostFileAsync(user, Upload, fileName, "city,rain"), HttpStatusCode.BadRequest, UploadRestricted);

			Assert.Empty(this.Stored("refused-file*"));
		}

		[Fact]
		public async Task Folders_in_the_name_of_a_file_are_ignored()
		{
			await ReadAsync(await this.PostFileAsync(new TestUser("dg_dataset-uploader"), Upload, "../../../outside.csv", "city,rain"), HttpStatusCode.OK);

			Assert.Single(this.Stored("outside.csv"));
		}

		[Fact]
		public async Task User_with_a_grant_can_browse_and_download_the_files()
		{
			TestUser user = new TestUser("dg_user");
			Guid datasetId = Guid.NewGuid();
			this.Keycloak.GrantDataset(user, datasetId, "dg_ds-download");
			Guid fileId = await this.AnswerDatasetWithFileAsync(datasetId);

			JToken file = await ReadAsync(await this.GetAsync(user, $"/api/storage/browse/dataset/{datasetId}?nodeId={fileId}"), HttpStatusCode.OK);
			Assert.Equal("rain.csv", (String)file["name"]);

			HttpResponseMessage download = await this.GetAsync(user, $"/api/storage/download/dataset/{datasetId}/file-object/{fileId}");
			Assert.Equal(HttpStatusCode.OK, download.StatusCode);
			Assert.Equal("text/csv", download.Content.Headers.ContentType.MediaType);
			Assert.Equal("city,rain", await download.Content.ReadAsStringAsync());

			await ReadErrorAsync(await this.GetAsync(user, $"/api/storage/download/dataset/{datasetId}/file-object/{Guid.NewGuid()}"), HttpStatusCode.NotFound, NotFound);
		}

		[Fact]
		public async Task Grant_to_browse_the_dataset_gives_no_access_to_its_files()
		{
			TestUser user = new TestUser("dg_user");
			Guid datasetId = Guid.NewGuid();
			this.Keycloak.GrantDataset(user, datasetId, "dg_ds-browse", "dg_ds-search");
			this.Keycloak.GrantDataset(user, Guid.NewGuid(), "dg_ds-download");
			Guid fileId = await this.AnswerDatasetWithFileAsync(datasetId);

			await ReadErrorAsync(await this.GetAsync(user, $"/api/storage/browse/dataset/{datasetId}"), HttpStatusCode.Forbidden, Forbidden);
			await ReadErrorAsync(await this.GetAsync(user, $"/api/storage/download/dataset/{datasetId}/file-object/{fileId}"), HttpStatusCode.Forbidden, Forbidden);
		}

		private async Task<Guid> AnswerDatasetWithFileAsync(Guid datasetId)
		{
			Guid fileId = Guid.NewGuid();
			String path = Path.Combine(this.Storage, datasetId.ToString(), "rain.csv");
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			await File.WriteAllTextAsync(path, "city,rain");
			JObject file = SimulatedServices.Node(fileId, new JObject() { ["contentUrl"] = path, ["name"] = "rain.csv", ["encodingFormat"] = "text/csv" }, "cr:FileObject");
			this.Services.AnswerDatasetProfiles(SimulatedServices.Dataset(datasetId, "Weather", files: file));
			return fileId;
		}

		private String[] Stored(String pattern)
		{
			return Directory.Exists(this.Storage) ? Directory.GetFiles(this.Storage, pattern, SearchOption.AllDirectories) : [];
		}
	}
}
