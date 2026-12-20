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

All aspects that may be changed must be configurable using standard .NET configuration providers. This includes database connection settings, JWT issuer/audience and signing configuration, and the JWT lifetime. Configure the JWT lifetime in minutes with a default of 600 minutes. Production Azure SQL authentication uses SQL username/password credentials supplied through secure runtime configuration, not managed identity.

Do not commit API tokens, credentials, database connection strings, or JWT signing keys. Use .NET user secrets for local development and inject secrets through secure runtime configuration for deployed environments. Store CI/CD credentials in GitHub Actions secrets, limit their permissions, and do not expose them in build logs or bake them into the Docker image.
