# Validation and error handling

## Validation

Validation must be performed at all ingress points for the UI and/or API. It must not be assumed that input is valid.

## Error handling

Opportunities for exceptions to be thrown must be caught and logged in the fiest instance, providing the following (if available):
* Requested URL
* Exception message
* Exception detail
* Stack trace
* Requesting IP address
* Requesting user
* Correlation ID (see below)

No stack trace or exception information must be returned in any response, it is only acceptable to indicate failure, providing a correlation ID if available.

### Correlation ID

A correlation ID is a GUID that is created before operations that may cause exceptions. This is used in any exception logging and made available to the user to enable the develop to track the event in the logs.
