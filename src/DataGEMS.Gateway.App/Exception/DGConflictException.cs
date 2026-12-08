namespace DataGEMS.Gateway.App.Exception
{
	public class DGConflictException : System.Exception
	{
		public int Code { get; set; }

		public DGConflictException() : base() { }
		public DGConflictException(int code) : this() { this.Code = code; }
		public DGConflictException(String message) : base(message) { }
		public DGConflictException(int code, String message) : this(message) { this.Code = code; }
		public DGConflictException(String message, System.Exception innerException) : base(message, innerException) { }
		public DGConflictException(int code, String message, System.Exception innerException) : this(message, innerException) { this.Code = code; }
	}
}
