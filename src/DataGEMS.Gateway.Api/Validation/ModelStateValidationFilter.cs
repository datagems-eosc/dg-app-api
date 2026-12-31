using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc;
using DataGEMS.Gateway.App.Exception;

namespace DataGEMS.Gateway.Api.Validation
{
	public class ModelStateValidationFilter : TypeFilterAttribute
	{
		public ModelStateValidationFilter(params String[] sensitiveKeys) : base(typeof(ModelStateValidationFilterImpl))
		{
			Arguments = new Object[] { sensitiveKeys };
		}

		private class ModelStateValidationFilterImpl : IAsyncActionFilter, IOrderedFilter
		{
			public int Order { get; set; }
			private readonly String[] _sensitiveKeys;

			public ModelStateValidationFilterImpl(String[] sensitiveKeys)
			{
				this._sensitiveKeys = sensitiveKeys;
			}

			public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
			{
				foreach (KeyValuePair<String, Object> argument in context.ActionArguments)
				{
					Boolean isEmptyId = argument.Value is Guid id && id == Guid.Empty;
					Boolean containsEmptyId = argument.Value is IEnumerable<Guid> ids && ids.Contains(Guid.Empty);
					if (isEmptyId || containsEmptyId) context.ModelState.AddModelError(argument.Key, "The value is not valid.");
				}

				if (context.ModelState.IsValid)
				{
					var resultContext = await next();
					return;
				}

				List<KeyValuePair<string, List<string>>> errors = context.ModelState
					.Where(x => x.Value.Errors.Count > 0)
					.Select(x => new KeyValuePair<string, List<string>>(
						x.Key,
						(this._sensitiveKeys == null || !this._sensitiveKeys.Contains(x.Key)) ? x.Value.Errors.Select(y => String.IsNullOrWhiteSpace(y.ErrorMessage) ? "The value is not valid." : y.ErrorMessage).ToList() : null)).ToList();

				throw new DGValidationException("The request is not valid.", errors);
			}
		}
	}
}
