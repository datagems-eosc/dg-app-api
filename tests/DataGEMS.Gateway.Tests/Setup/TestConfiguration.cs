using Newtonsoft.Json.Linq;
using System.Text.RegularExpressions;

namespace DataGEMS.Gateway.Tests.Setup
{
	/// <summary>
	/// The values of env.Test.json, with which the gateway runs in the tests.
	/// </summary>
	public static class TestConfiguration
	{
		private static readonly JObject Values = JObject.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Configuration", "env.Test.json")));

		/// <summary>
		/// Replaces each %{Name}% with its value, like the gateway does in its own configuration files.
		/// </summary>
		public static String Resolve(String text)
		{
			return Regex.Replace(text, @"%\{(.+?)\}%", x => (String)Values[x.Groups[1].Value] ?? throw new ArgumentException($"{x.Value} is not in env.Test.json"));
		}
	}
}
