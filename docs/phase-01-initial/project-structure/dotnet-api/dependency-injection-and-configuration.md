# Dependency injection and configuration

## Dependency Injection

Services must be injected into consuming objects. Use interfaces where possible.

### .NET Dependency Injection
Services must be scoped appropriate to the request, starting with the most restrictive to larger scope according to the following rules:

| Scope | When to use |
|---|---|
| per-request | Where the resource or service has been instantiated specific to the request/operation. Use this scope sparingly. |
| singleton | Where the resource or service does not carry request state and can be re-used. Prefer this scope. |
| scoped | Scope according to the lifetime of an object within the current context. |

### .NET Configuration

All aspects that may be changed must be configurable using the standard .NET best practice.

Do not commit any API tokens or credentials, instead, use placeholders and create necessary infrastructure to allow secrets to be injected as part of the CI/CD pipeline.
