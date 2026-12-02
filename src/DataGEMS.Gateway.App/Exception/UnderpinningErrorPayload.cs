
namespace DataGEMS.Gateway.App.Exception
{
	/// <summary>
	/// Decides which response bodies of underpinning services are kept in a <see cref="DGUnderpinningException"/>,
	/// to be forwarded to the caller in the <c>causes</c> of the error response.
	/// </summary>
	/// <remarks>
	/// The bodies of all 4XX and 5XX responses are kept. The error handling middleware forwards a body only if it is
	/// a valid error object and never copies anything else.
	/// </remarks>
	public static class UnderpinningErrorPayload
	{
		/// <returns>The <paramref name="payload"/> for 4XX and 5XX responses with a non-empty body; otherwise <c>null</c>.</returns>
		public static String Forwardable(HttpResponseMessage response, String payload)
		{
			if (response == null || String.IsNullOrWhiteSpace(payload)) return null;
			int statusCode = (int)response.StatusCode;
			if (statusCode < 400 || statusCode > 599) return null;
			return payload;
		}
	}
}
