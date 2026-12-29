using DotNet.Testcontainers.Builders;
using Npgsql;
using Testcontainers.PostgreSql;

namespace DataGEMS.Gateway.Tests.Setup
{
	public class TestDatabase : IAsyncDisposable
	{
		private const String Image = "postgres:19.0-alpine";

		private PostgreSqlContainer _container;

		public String ConnectionString { get; private set; }

		public async Task StartAsync()
		{
			try
			{
				this._container = new PostgreSqlBuilder(Image).Build();
				await this._container.StartAsync();
			}
			catch (DockerUnavailableException ex)
			{
				throw new InvalidOperationException("Docker isn't running. The tests need it for their temporary database: start Docker and run them again.", ex);
			}

			this.ConnectionString = this._container.GetConnectionString();
			await this.ApplyScriptsAsync();
		}

		private async Task ApplyScriptsAsync()
		{
			List<String> scripts = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "db"), "*.sql").OrderBy(x => Path.GetFileName(x), StringComparer.Ordinal).ToList();
			foreach (String script in scripts)
			{
				//GOTCHA: the first script changes the settings of its session, so each script gets a new one
				await using NpgsqlConnection connection = new NpgsqlConnection($"{this.ConnectionString};Pooling=false");
				await connection.OpenAsync();
				await using NpgsqlCommand command = new NpgsqlCommand(await File.ReadAllTextAsync(script), connection);
				try { await command.ExecuteNonQueryAsync(); }
				catch (PostgresException ex) { throw new InvalidOperationException($"The database script {Path.GetFileName(script)} failed: {ex.MessageText}", ex); }
			}
		}

		public async ValueTask DisposeAsync()
		{
			if (this._container != null) await this._container.DisposeAsync();
		}
	}
}
