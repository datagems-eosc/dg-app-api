
namespace DataGEMS.Gateway.App.ErrorCode
{
	public class ErrorThesaurus
	{
		public ErrorDescription Forbidden { get; set; }
		public ErrorDescription SystemError { get; set; }
		public ErrorDescription ModelValidation { get; set; }
		public ErrorDescription UnsupportedAction { get; set; }
		public ErrorDescription UnderpinningService { get; set; }
		public ErrorDescription TokenExchange { get; set; }
		public ErrorDescription UserSync { get; set; }
		public ErrorDescription HashConflict { get; set; }
		public ErrorDescription ImmutableItem { get; set; }
		public ErrorDescription UploadRestricted { get; set; }
		public ErrorDescription UnauthorizedToken { get; set; }
		public ErrorDescription InvalidValue { get; set; }
		public ErrorDescription UserIdNotFound { get; set; }
		public ErrorDescription NotFound { get; set; }
		public ErrorDescription Unauthorized { get; set; }
		public ErrorDescription IncompatibleResponse { get; set; }
		public ErrorDescription ProcessConflict { get; set; }
	}
}
