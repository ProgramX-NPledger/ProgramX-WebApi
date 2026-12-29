# Validation and error handling

## Validation

Validation must be performed at all ingress points for the UI and/or API. It must not be assumed that input is valid.

CSV import validation must report row-level errors in the preview and must not persist any rows until the entire import is valid. The server must revalidate all submitted rows when committing the import.

## Error handling

Exceptions must be logged with a correlation ID (see below), a route template and a bounded failure category. Stack traces may be stored provided they contain no PII, credentials or other secrets. Do not put PII, full URLs, IP addresses, user identifiers, credentials or tokens in exception logs, or log raw exception messages or details that could contain sensitive data. Page-visit records are a separate SQL dataset; see the [user guide](../../phase-02-scouts/documentation/README.md#page-visits-and-privacy).

No stack trace or exception information must be returned in any response, it is only acceptable to indicate failure, providing a correlation ID if available.

### Correlation ID

A correlation ID is a GUID that is created before operations that may cause exceptions. This is used in any exception logging and made available to the user to enable the develop to track the event in the logs.
