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

		public async Task Invoke(HttpContext context)
		{
			try
			{
				await this._next(context);
			}
			catch (System.Exception ex)
			{
				if (context.Response.HasStarted)
				{
					this._logger.LogError(ex, "unhandled exception after the response has started; cannot write error response");
					throw;
				}
				await this.HandleAsync(context, ex);
				return;
			}

			if (!context.Response.HasStarted &&
				context.Response.StatusCode >= 400 &&
				context.Response.ContentLength is null &&
				String.IsNullOrEmpty(context.Response.ContentType))
			{
				await this.HandleStatusCodeAsync(context);
			}
		}

		private async Task HandleAsync(HttpContext context, System.Exception exception)
		{
			HandledException handled = this.HandleException(context, exception);

			this._logger.Log(handled.Level, exception, "returning code {code} and payload {seralization}", handled.StatusCode, handled.Message);

			await WriteAsync(context, handled);
		}

		private async Task HandleStatusCodeAsync(HttpContext context)
		{
			HttpStatusCode statusCode = (HttpStatusCode)context.Response.StatusCode;
			ErrorResponse error = this.BuildForStatusCode(statusCode, CorrelationIdOf(context));
			HandledException handled = new HandledException()
			{
				StatusCode = statusCode,
				Message = JsonConvert.SerializeObject(error, SerializerSettings),
				Level = LogLevel.Debug
			};

			this._logger.Log(handled.Level, "returning code {code} and payload {seralization}", handled.StatusCode, handled.Message);

			await WriteAsync(context, handled);
		}

		private static async Task WriteAsync(HttpContext context, HandledException handled)
		{
			context.Response.ContentType = "application/json";
			context.Response.StatusCode = (int)handled.StatusCode;
			await context.Response.WriteAsync(handled.Message);
		}

		protected virtual HandledException HandleException(HttpContext context, System.Exception exception)
		{
			HttpStatusCode statusCode;
			ErrorResponse result;
			LogLevel logLevel;
			String correlationId = CorrelationIdOf(context);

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
			else if (exception is DGUnderpinningException underpinning)
			{
				logLevel = LogLevel.Error;
				statusCode = HttpStatusCode.FailedDependency;
				result = this.Build(CodeOr(underpinning.Code, this._errors.UnderpinningService), ErrorVisibility.User, "The request could not be completed because a platform service failed.", correlationId);
				result.Causes = this.BuildCauses(underpinning);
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

		private ErrorResponse BuildForStatusCode(HttpStatusCode statusCode, String correlationId)
		{
			switch (statusCode)
			{
				case HttpStatusCode.Unauthorized: return this.Build(this._errors.Unauthorized.Code, ErrorVisibility.User, this._errors.Unauthorized.Message, correlationId);
				case HttpStatusCode.Forbidden: return this.Build(this._errors.Forbidden.Code, ErrorVisibility.User, this._errors.Forbidden.Message, correlationId);
				case HttpStatusCode.NotFound: return this.Build(this._errors.NotFound.Code, ErrorVisibility.System, "The requested resource does not exist.", correlationId);
				case HttpStatusCode.MethodNotAllowed: return this.Build(this._errors.UnsupportedAction.Code, ErrorVisibility.System, this._errors.UnsupportedAction.Message, correlationId);
				default:
					{
						int status = (int)statusCode;
						if (status >= 500) return this.Build(this._errors.SystemError.Code, ErrorVisibility.System, this._errors.SystemError.Message, correlationId);
						return this.Build(this._errors.ModelValidation.Code, ErrorVisibility.System, "The request could not be processed.", correlationId);
					}
			}
		}

		/// <summary>
		/// Builds the flat list of causes: the error object returned by the underpinning service, with its
		/// <c>statusCode</c> and without its <c>causes</c>, followed unchanged and in order by the entries of its <c>causes</c>.
		/// If the response body is not a valid error object it is not copied: a single entry is added with what is known about the failure.
		/// </summary>
		private List<JObject> BuildCauses(DGUnderpinningException exception)
		{
			String source = SourceOf(exception.ErrorSource);
			JObject received = TryParseErrorObject(exception.ResponsePayload);

			if (received == null)
			{
				if (source == null && !exception.ErrorStatusCode.HasValue) return null;

				JObject unknown = new JObject();
				if (exception.ErrorStatusCode.HasValue) unknown["statusCode"] = exception.ErrorStatusCode.Value;
				if (source != null) unknown["source"] = source;
				unknown["code"] = this._config.UpstreamErrorCode;
				unknown["visibility"] = ErrorVisibility.System;
				unknown["message"] = exception.ErrorStatusCode.HasValue
					? $"The {source ?? "underpinning"} service returned an error response with status code {exception.ErrorStatusCode.Value}."
					: $"The {source ?? "underpinning"} service could not be reached or returned an unexpected response.";
				return new List<JObject>() { unknown };
			}

			JObject first = new JObject();
			if (exception.ErrorStatusCode.HasValue) first["statusCode"] = exception.ErrorStatusCode.Value;
			foreach (String property in ForwardedErrorProperties)
			{
				if (received.TryGetValue(property, out JToken value) && value.Type != JTokenType.Null) first[property] = value;
			}

			List<JObject> causes = new List<JObject>() { first };
			if (received["causes"] is JArray receivedCauses) causes.AddRange(receivedCauses.OfType<JObject>());
			return causes;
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

		private static String CorrelationIdOf(HttpContext context) => context.RequestServices?.GetService<LogCorrelationScope>()?.CorrelationId;

		private static String SourceOf(UnderpinningServiceType? type)
		{
			switch (type)
			{
				case UnderpinningServiceType.AAI: return "dg-aai";
				case UnderpinningServiceType.DataManagement: return "data-model-management";
				case UnderpinningServiceType.CrossDatasetDiscovery: return "cross-dataset-discovery";
				case UnderpinningServiceType.InDataExploration: return "in-dataset-discovery";
				case UnderpinningServiceType.Workflow: return "dg-data-workflow";
				case UnderpinningServiceType.QueryRecommender: return "query-recommender";
				case UnderpinningServiceType.TaskOrchestrator: return "data-model-management";
				case UnderpinningServiceType.DatasetRecommender: return "dataset-recsys";
				case UnderpinningServiceType.DatasetPackaging: return "dataset-packaging";
				case UnderpinningServiceType.DatasetLinking: return "dataset-linking";
				case UnderpinningServiceType.IntentDisambiguation: return "dg-intent-disambiguation";
				case UnderpinningServiceType.APGenerator: return "ap-generator";
				case UnderpinningServiceType.UserProfiler: return "user-profiler";
				case null: return null;
				default: return type.ToString();
			}
		}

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
