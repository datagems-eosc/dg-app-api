# Status & Error Codes

The HTTP Api exposed by the service exposes restful endpoints to offer its functionality. These endpoints are documented using the [OpenAPI specification](http://openapis.org/) and available for integrators to consult in the respective [API section](openapi.md).

In this section, we describe further the HTTP Status Codes that the service may expose, the format of the error responses and the Error Codes that can be expected. The format follows the DataGEMS platform specification for error responses, so that errors are reported in the same way by all DataGEMS services.

## Status Codes

Commonly used HTTP Response codes are in the service. It makes proper usage of these HTTP Status Codes and tries not to abuse their semantics. The following subset is used and documented in the respective [OpenAPI document](openapi.md):

* 200 OK - request has succeeded
* 400 Bad Request - request not processed due to a request/client error
* 401 Unauthorized - request was not successful because it lacks valid authentication credentials
* 403 Forbidden - understood the request but refused to process it. Authenticating or re-authenticating makes no difference. The request failure is tied to application logic, such as insufficient permissions to a resource or action
* 404 Not Found - cannot find the requested resource
* 405 Method Not Allowed - the requested HTTP method is not supported by the endpoint
* 424 Failed Dependency - method could not be performed on the resource because the requested action depended on another action, and that action failed
* 500 Internal Server Error - encountered an unexpected condition that prevented the service from fulfilling the request
* 502 Bad Gateway - an underpinning service responded, but its response could not be understood by the service

The HTTP Status Code is the primary signal of the outcome of a request. The error object returned in the response body refines it.

## Error Responses

Every response with a 4XX or 5XX status code has a JSON body (`Content-Type: application/json`) with the following shape. This also applies to the errors produced by the framework itself, such as requests to unknown endpoints, unsupported methods and failed authentication.

```json
{
    "source": "dg-app-api",
    "code": 113,
    "visibility": "user",
    "message": "Item 1b6d... of type Dataset not found",
    "correlationId": "4f0c2a..."
}
```

| Field | Present | Meaning |
|---|---|---|
| `source` | always | The component that produced the error. For the errors of this service it is `dg-app-api` |
| `code` | always | A stable error code, unique within the component. The codes of this service are numeric and listed [below](#error-codes). Callers may build logic on it |
| `visibility` | always | `user`: the `message` is written for end users and can be shown as is. `system`: the error is meant for integrators and operators; a generic message should be shown to end users instead |
| `message` | always | A short, human-readable description of the error |
| `context` | optional | A JSON object with structured details that help the caller handle the error, such as the offending fields of a request |
| `correlationId` | when available | The log correlation identifier of the request, so that the full details can be found in the logs, as covered in the relevant [Logging](logging.md) section |
| `causes` | when an underpinning service failed | The list of errors received from the underpinning services, as described in [Failed Dependency](#failed-dependency) |

Error responses never contain internal information such as exception details, stack traces, connection strings, internal hosts or credentials. These details are logged under the request's `correlationId` instead.

## Error Codes

The service exposes the following error codes:

| Code | HTTP Status | Visibility | Meaning | What the caller can do |
|---|---|---|---|---|
| 100 | 500 | system | An unexpected system error occurred | Retry later; if the error persists, report it with the `correlationId` |
| 101 | 403 | user | Insufficient rights for the requested resource or action | Request access to the resource, or authenticate with a user that has it |
| 102 | 400, 408, 413 | user (400, 413), system (408, and 400 if the body could not be read) | The request is not valid; the offending fields are listed in `context.errors`. With 408 the body arrived too slowly, and with 413 it is too large; these have no `context.errors` | Correct the request based on `context.errors`; retry after a 408, and send a smaller request after a 413 |
| 103 | 405 | system | Request for an unsupported action | Use a method supported by the endpoint, as documented in the [OpenAPI document](openapi.md) |
| 104 | 424 | user | An underpinning service failed while serving the request | Inspect `causes` for the initial cause; fix the request if the cause is a client error, otherwise retry later |
| 105 | 500 | system | Error exchanging tokens for an underpinning service | Retry later; if the error persists, report it with the `correlationId` |
| 106 | 400, 500 | user (400), system (500) | The authorized user is out of sync with the internal registry | Retry; if the error persists, report it with the `correlationId` |
| 107 | 400 | user | There is an etag conflict for the modified item | Reload the item to get the latest changes and apply the update again |
| 108 | 400 | user | Attempt to modify an immutable item or property | Do not modify the item or property |
| 109 | 400 | user | Upload not allowed based on the upload restrictions | Respect the upload restrictions, such as the allowed file size and type |
| 110 | 401 | user | The authorization token cannot be exchanged | Authenticate again to obtain a valid token |
| 111 | 400, 500 | user (400), system (500) | Invalid value for a parameter | Correct the value of the parameter named in the `message` |
| 112 | 500 | system | The user ID was not found | Authenticate again; if the error persists, report it with the `correlationId` |
| 113 | 404 | user | The requested item or resource was not found | Check the identifier of the item or the requested endpoint |
| 114 | 401 | user | Authentication is required or the provided token is not valid | Authenticate and send a valid bearer token |
| 115 | 502 | user | An underpinning service returned a response that does not match the model expected by the service | Retry later; if the error persists, report it with the `correlationId` |

The visibility of codes reported with HTTP Status 500 is always `system`.

## Bad Requests

For responses with status code 400 (Bad Request) and error code 102, the problems that were identified in the request are reported in `context.errors`. Each entry names the request property (`field`) and the problem found (`message`).

For example, if the caller is requesting a paged list of results without providing the ordering to be used and the service does not support default ordering, the response will be a 400 Bad Request with a payload as below:

```json
{
    "source": "dg-app-api",
    "code": 102,
    "visibility": "user",
    "message": "Validation Error",
    "context": {
        "errors": [
            { "field": "Page", "message": "paging not supported without ordering" }
        ]
    },
    "correlationId": "4f0c2a..."
}
```

In case the request had an array of objects and one of the properties within the array objects was faulty, the `field` indicates the specific faulty object and property. So, if we try to update a User Collection providing also the links to the Datasets that it should contain but we do not provide the dataset id for the 4th item in the list (index 3), the response will look like the following:

```json
{
    "source": "dg-app-api",
    "code": 102,
    "visibility": "user",
    "message": "Validation Error",
    "context": {
        "errors": [
            { "field": "UserDatasetCollections[3].DatasetId", "message": "DatasetId is required" }
        ]
    },
    "correlationId": "4f0c2a..."
}
```

## Failed Dependency

When this status code is used, the service, in the process of serving the request, called other services, and one of these underpinning services did not operate as expected. The response status code is 424 Failed Dependency with the error code 104. The response also contains the errors reported by the underpinning service in `causes`. This way, the response contains all the information that the platform can provide, without redefining all the possible error conditions of the underpinning services, and the error can be tracked across multiple services.

The `causes` list is **flat** and ordered from the closest service to the origin of the failure, so **the last entry is the initial cause**:

1. The first entry is the error object returned by the underpinning service, with the HTTP `statusCode` of its response added and without its own `causes`.
2. The entries of the `causes` of that error follow, unchanged and in the same order.

For example, a request to the Gateway calls the Task Orchestrator, which calls a profiling service that cannot find the dataset:

```json
{
    "source": "dg-app-api",
    "code": 104,
    "visibility": "user",
    "message": "The request could not be completed because a platform service failed.",
    "correlationId": "4f0c2a...",
    "causes": [
        {
            "statusCode": 424,
            "source": "data-model-management",
            "code": "AP_EXECUTION_FAILED",
            "visibility": "user",
            "message": "The analysis could not be completed.",
            "correlationId": "4f0c2a..."
        },
        {
            "statusCode": 404,
            "source": "dg-dataset-profiler",
            "code": "DATASET_NOT_FOUND",
            "visibility": "user",
            "message": "The dataset 1b6d... does not exist or is not accessible.",
            "correlationId": "4f0c2a..."
        }
    ]
}
```

The error object of the underpinning service is forwarded only if it follows the error response format. From the error object, only the fields `source`, `code`, `visibility`, `message`, `context` and `correlationId` are forwarded. If the underpinning service did not return a valid error object, or did not return a response at all, its response is not copied, as it may contain internal information. Instead, an entry is added with what is known about the failure, using the code `UPSTREAM_ERROR` and `visibility` `system`:

```json
{
    "source": "dg-app-api",
    "code": 104,
    "visibility": "user",
    "message": "The request could not be completed because a platform service failed.",
    "correlationId": "4f0c2a...",
    "causes": [
        {
            "statusCode": 500,
            "source": "dataset-linking",
            "code": "UPSTREAM_ERROR",
            "visibility": "system",
            "message": "The dataset-linking service returned an error response with status code 500."
        }
    ]
}
```

To show an error to an end user, use the `message` of the last entry with `visibility` `user`, looking first in `causes` and then in the error itself. If there is none, show a generic message together with the `correlationId`, so that the user can report it. For further troubleshooting, the additional information can be retrieved from the logs using the `correlationId`, as covered in the relevant [Logging](logging.md) section.

## Bad Gateway

When this status code is used, an underpinning service answered the request successfully, but its response could not be read into the model the service expects. This usually means that the contract between the service and the underpinning service is not aligned, for example after a change in the response of the underpinning service. The response status code is 502 Bad Gateway with the error code 115.

The response of the underpinning service is not an error object, so it is never copied. `causes` contains a single entry identifying the underpinning service, using the code `UPSTREAM_ERROR` and `visibility` `system`:

```json
{
    "source": "dg-app-api",
    "code": 115,
    "visibility": "user",
    "message": "The request could not be completed because a platform service returned an unexpected response.",
    "correlationId": "4f0c2a...",
    "causes": [
        {
            "source": "user-profiler",
            "code": "UPSTREAM_ERROR",
            "visibility": "system",
            "message": "The response of the user-profiler service does not match the model expected by the gateway."
        }
    ]
}
```
