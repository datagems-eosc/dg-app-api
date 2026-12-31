using DataGEMS.Gateway.App.Exception;
using Microsoft.AspNetCore.Mvc.Filters;

namespace DataGEMS.Gateway.Api.Validation
{
	public class FormValidationFilter : ActionFilterAttribute
	{
		public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
		{
			HttpRequest request = context.HttpContext.Request;
			if (!request.HasFormContentType) throw new DGValidationException("No File was provided");

			try
			{
				await request.ReadFormAsync();
			}
			//GOTCHA: a form that is cut off throws a plain IOException. Failures of our own disk have another HResult and must stay a system error
			catch (System.Exception ex) when (ex is InvalidDataException || (ex.GetType() == typeof(IOException) && ex.HResult == new IOException().HResult))
			{
				throw new DGValidationException("The uploaded form is not valid", ex);
			}

			await next();
		}
	}
}
