# Authentication and Authorization

All communications to the UI and to the API must be over a secure network connection when in production. This will require configurability of endpoints across environments for the Angular client application.

## Authentication

Authentication is performed as an explicit step in the UI.

The natural position for a user is not to be authenticated.

An authenticated user must be remembered so they are not required to log in in a subsequent session within a configurable number of hours.

Authentication of users is via username and password. There is no MFA implementation.

## Authorisation

Use the .NET Identity implementation.

Apply role- or policy-based authorization to protected endpoints.

Validate claims and return consistent unauthorized and forbidden responses.
