# Logging and Observability

## Responsibilities
- Emit structured, useful logs.
- Add health checks for operational readiness.
- Add appropriate tracing and metrics.

It is intended to use Azure Application Insights to help with logging.

## OSM requests and responses

Log every outbound OSM request attempt and its response or failure, including token exchanges, refreshes, retries, downloads, timeouts and cancellations. Use structured, allowlisted metadata: a generated correlation ID, operation name, HTTP method, timestamp, duration, attempt number, and HTTP status or a bounded failure category when no response is received. Include a valid `Retry-After` value when present.

Do not store PII. Never log request or response bodies, attachment contents, full URLs or query strings, user or member identifiers, IP addresses, names, credentials, authorization headers, cookies, or tokens. Do not log arbitrary upstream error messages or exception text that may contain these values. Configure HTTP instrumentation, tracing and Application Insights to enforce the same restrictions, including automatic dependency telemetry. Verify with synthetic sensitive data that both successful and failed calls produce metadata logs without leaking content or credentials.

For an OSM file manifest with `status: false`, log the operation, error value type, recognized error code and a coarse diagnostic hint. Unrecognized codes and messages are never logged verbatim, so the exact cause may remain unknown.

Stack traces may be stored for diagnostics, provided they contain no PII, credentials or other secrets.
