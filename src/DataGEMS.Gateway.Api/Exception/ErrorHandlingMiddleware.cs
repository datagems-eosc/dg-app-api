using DataGEMS.Gateway.App.Common;
using DataGEMS.Gateway.App.ErrorCode;
using DataGEMS.Gateway.App.Exception;
using DataGEMS.Gateway.App.LogTracking;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Net;

namespace DataGEMS.Gateway.Api.Exception
{
	public class ErrorHandlingMiddleware
	{
		private static readonly String[] ForwardedErrorProperties = { "source", "code", "visibility", "message", "context", "correlationId" };
		private static readonly JsonSerializerSettings SerializerSettings = new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore };

		private readonly RequestDelegate _next;
		private readonly ErrorThesaurus _errors;
		private readonly ErrorResponseConfig _config;
		private readonly ILogger<ErrorHandlingMiddleware> _logger;

		public ErrorHandlingMiddleware(
			RequestDelegate next,
			ErrorThesaurus errors,
			ErrorResponseConfig config,
			ILogger<ErrorHandlingMiddleware> logger)
		{
			this._next = next;
			this._errors = errors;
			this._config = config;
			this._logger = logger;
		}

		public async Task Invoke(HttpContext context, LogCorrelationScope logCorrelationScope)
		{
			try
			{
				await this._next(context);
			}
			catch (System.Exception ex)
			{
				await this.HandleAsync(context, logCorrelationScope, ex);
			}
		}

		private async Task HandleAsync(HttpContext context, LogCorrelationScope logCorrelationScope, System.Exception exception)
		{
			HandledException handled = this.HandleException(context, logCorrelationScope, exception);

			this._logger.Log(handled.Level, exception, "returning code {code} and payload {seralization}", handled.StatusCode, handled.Message);

			context.Response.ContentType = "application/json";
			context.Response.StatusCode = (int)handled.StatusCode;
			await context.Response.WriteAsync(handled.Message);
		}

		protected virtual HandledException HandleException(HttpContext context, LogCorrelationScope logCorrelationScope, System.Exception exception)
		{
			HttpStatusCode statusCode;
			ErrorResponse result;
			LogLevel logLevel;
			String correlationId = logCorrelationScope.CorrelationId;

			if (exception is DGNotFoundException notFound)
			{
				logLevel = LogLevel.Debug;
				statusCode = HttpStatusCode.NotFound;
				result = this.Build(CodeOr(notFound.Code, this._errors.NotFound), ErrorVisibility.User, notFound.Message, correlationId);
			}
			else if (exception is DGForbiddenException forbidden)
			{
				logLevel = LogLevel.Debug;
				statusCode = HttpStatusCode.Forbidden;
				result = this.Build(CodeOr(forbidden.Code, this._errors.Forbidden), ErrorVisibility.User, forbidden.Message, correlationId);
			}
			else if (exception is DGUnauthorizedException unauthorized)
			{
				logLevel = LogLevel.Debug;
				statusCode = HttpStatusCode.Unauthorized;
				result = this.Build(CodeOr(unauthorized.Code, this._errors.Unauthorized), ErrorVisibility.User, unauthorized.Message, correlationId);
			}
			else if (exception is DGConflictException conflict)
			{
				logLevel = LogLevel.Debug;
				statusCode = HttpStatusCode.Conflict;
				result = this.Build(CodeOr(conflict.Code, this._errors.ProcessConflict), ErrorVisibility.User, conflict.Message, correlationId);
			}
			else if (exception is DGUnderpinningException underpinning)
			{
				logLevel = LogLevel.Error;
				statusCode = HttpStatusCode.FailedDependency;
				result = this.Build(CodeOr(underpinning.Code, this._errors.UnderpinningService), ErrorVisibility.User, "The request could not be completed because a platform service failed.", correlationId);
				result.Causes = this.BuildCauses(underpinning);
			}
			else if (exception is DGIncompatibleResponseException incompatible)
			{
				logLevel = LogLevel.Error;
				statusCode = HttpStatusCode.BadGateway;
				result = this.Build(CodeOr(incompatible.Code, this._errors.IncompatibleResponse), ErrorVisibility.User, "The request could not be completed because a platform service returned an unexpected response.", correlationId);
				result.Causes = this.BuildCauses(incompatible);
			}
			else if (exception is DGValidationException validation)
			{
				logLevel = LogLevel.Debug;
				statusCode = HttpStatusCode.BadRequest;
				result = this.Build(CodeOr(validation.Code, this._errors.ModelValidation), ErrorVisibility.User, validation.Message ?? "The request is not valid.", correlationId);
				List<ValidationError> errors = validation.Errors?
					.SelectMany(x => (x.Value ?? Enumerable.Empty<String>()).Select(message => new ValidationError() { Field = x.Key, Message = message }))
					.ToList();
				if (errors != null && errors.Count > 0) result.Context = new Dictionary<String, Object>() { { "errors", errors } };
			}
			else if (exception is DGApplicationException application)
			{
				logLevel = LogLevel.Error;
				statusCode = HttpStatusCode.InternalServerError;
				result = this.Build(CodeOr(application.Code, this._errors.SystemError), ErrorVisibility.System, application.Message, correlationId);
			}
			else
			{
				logLevel = LogLevel.Error;
				statusCode = HttpStatusCode.InternalServerError;
				result = this.Build(this._errors.SystemError.Code, ErrorVisibility.System, this._errors.SystemError.Message ?? "System error", correlationId);
			}

			String serialization = JsonConvert.SerializeObject(result, SerializerSettings);

			return new HandledException() { StatusCode = statusCode, Message = serialization, Level = logLevel };
		}

		#region Builders

		private ErrorResponse Build(int code, String visibility, String message, String correlationId)
		{
			return new ErrorResponse()
			{
				Source = this._config.Source,
				Code = code,
				Visibility = visibility,
				Message = String.IsNullOrWhiteSpace(message) ? this._errors.SystemError.Message : message,
				CorrelationId = correlationId,
			};
		}

		/// <summary>
		/// Builds the flat list of causes: the error object returned by the underpinning service, with its
		/// <c>statusCode</c> and without its <c>causes</c>, followed unchanged and in order by the entries of its <c>causes</c>.
		/// If the response body is not a valid error object it is not copied: a single entry is added with what is known about the failure.
		/// </summary>
		private List<JObject> BuildCauses(DGUnderpinningException exception)
		{
			String source = exception.ErrorSource?.ToString() ?? "underpinning";
			JObject received = TryParseErrorObject(exception.ResponsePayload);

			int errorStatusCode = exception.ErrorStatusCode.HasValue ? exception.ErrorStatusCode.Value : -1;

			if (received == null)
			{
				JObject unknown = new JObject();
				unknown["statusCode"] = errorStatusCode;
				unknown["source"] = source;
				unknown["code"] = this._config.UpstreamErrorCode;
				unknown["visibility"] = ErrorVisibility.System;
				unknown["message"] = $"The {source} service returned an error response with status code {errorStatusCode}.";
				return new List<JObject>() { unknown };
			}

			JObject first = new JObject();
			first["statusCode"] = errorStatusCode;
			foreach (String property in ForwardedErrorProperties)
			{
				if (received.TryGetValue(property, out JToken value) && value.Type != JTokenType.Null) first[property] = value;
			}

			List<JObject> causes = new List<JObject>() { first };
			if (received["causes"] is JArray receivedCauses) causes.AddRange(receivedCauses.OfType<JObject>());
			return causes;
		}

		/// <summary>
		/// Builds the single cause of an incompatible response: the underpinning service answered, but its response did not match
		/// the expected model. The response content is never copied, as it is not an error object and may contain internal information.
		/// </summary>
		private List<JObject> BuildCauses(DGIncompatibleResponseException exception)
		{
			String source = exception.ErrorSource?.ToString() ?? "underpinning";

			JObject cause = new JObject();
			cause["source"] = source;
			cause["code"] = this._config.UpstreamErrorCode;
			cause["visibility"] = ErrorVisibility.System;
			cause["message"] = $"The response of the {source} service does not match the model expected by the gateway.";
			return new List<JObject>() { cause };
		}

		private static JObject TryParseErrorObject(String payload)
		{
			if (String.IsNullOrWhiteSpace(payload)) return null;

			JObject parsed;
			try { parsed = JObject.Parse(payload); }
			catch (JsonException) { return null; }

			if (!IsNonEmptyString(parsed["source"])) return null;
			if (!IsNonEmptyString(parsed["message"])) return null;
			if (!(parsed["visibility"] is JValue visibility && visibility.Type == JTokenType.String &&
				(visibility.Value<String>() == ErrorVisibility.User || visibility.Value<String>() == ErrorVisibility.System))) return null;
			JToken code = parsed["code"];
			if (code == null || !(code.Type == JTokenType.Integer || IsNonEmptyString(code))) return null;
			JToken context = parsed["context"];
			if (context != null && context.Type != JTokenType.Null && context.Type != JTokenType.Object) return null;

			return parsed;
		}

		private static Boolean IsNonEmptyString(JToken token) => token != null && token.Type == JTokenType.String && !String.IsNullOrWhiteSpace(token.Value<String>());

		#endregion

		#region Helpers

		private static int CodeOr(int code, ErrorDescription fallback) => code > 0 ? code : fallback.Code;

		#endregion

		#region Models

		public static class ErrorVisibility
		{
			public const String User = "user";
			public const String System = "system";
		}

		public class ErrorResponse
		{
			[JsonProperty("source")]
			public String Source { get; set; }
			[JsonProperty("code")]
			public Object Code { get; set; }
			[JsonProperty("visibility")]
			public String Visibility { get; set; }
			[JsonProperty("message")]
			public String Message { get; set; }
			[JsonProperty("context")]
			public Dictionary<String, Object> Context { get; set; }
			[JsonProperty("correlationId")]
			public String CorrelationId { get; set; }
			[JsonProperty("causes")]
			public List<JObject> Causes { get; set; }
		}

		public class ValidationError
		{
			[JsonProperty("field")]
			public String Field { get; set; }
			[JsonProperty("message")]
			public String Message { get; set; }
		}

		public class HandledException
		{
			public HttpStatusCode StatusCode { get; set; }
			public String Message { get; set; }
			public LogLevel Level { get; set; }
		}

		#endregion
	}
}
