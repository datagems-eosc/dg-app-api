
using DataGEMS.Gateway.App.Common;

namespace DataGEMS.Gateway.App.Exception
{
	/// <summary>
	/// An underpinning service responded successfully, but its response could not be read into the model the gateway expects.
	/// This points to an incompatibility between the contract the gateway expects and the response the service returned,
	/// not to a failure of the service itself, which is reported with <see cref="DGUnderpinningException"/>.
	/// </summary>
	/// <remarks>
	/// The response content is not kept in the exception, as it may contain internal information. Log it where the exception is raised.
	/// </remarks>
	public class DGIncompatibleResponseException : System.Exception
	{
		public int Code { get; set; }

		public UnderpinningServiceType? ErrorSource { get; set; }
		public String CorrelationId { get; set; }

		public DGIncompatibleResponseException() : base() { }
		public DGIncompatibleResponseException(int code) : this() { this.Code = code; }
		public DGIncompatibleResponseException(String message) : base(message) { }
		public DGIncompatibleResponseException(int code, String message) : this(message) { this.Code = code; }
		public DGIncompatibleResponseException(int code, String message, UnderpinningServiceType? errorSource, String correlationId = null) : this(code, message)
		{
			this.ErrorSource = errorSource;
			this.CorrelationId = correlationId;
		}
		public DGIncompatibleResponseException(int code, String message, UnderpinningServiceType? errorSource, String correlationId, System.Exception innerException) : base(message, innerException)
		{
			this.Code = code;
			this.ErrorSource = errorSource;
			this.CorrelationId = correlationId;
		}
	}
}
