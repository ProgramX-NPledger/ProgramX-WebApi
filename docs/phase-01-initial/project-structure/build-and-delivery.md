# Build and delivery

The project is stored in GitHub and will use GitHub Actions to implement its CI/CD operations.

Azure will be used to host the project deliverables.

## Project deliverables

There are three project deliverables:

1. Angular client application, hosted on Azure Static Web Apps
2. Web API container image, built from an Alpine-based .NET image, published to GitHub Container Registry, and deployed to an Azure Web App for Containers
3. Database: Azure SQL in production, outside the API container and accessed using SQL username/password credentials from secure runtime configuration (LocalDB is for native Windows development only)

The Alpine API image installs ICU and disables .NET globalization-invariant mode, which the SQL Server client does not support.

There will be a single GitHub Action, called "Deploy to Azure". This will:

1. Deploy the Angular application
   1. Execute tests
   2. Build the production static assets

2. Deploy the Web API
   1. Execute tests
   2. Build and publish the container image to GitHub Container Registry

3. Deploy
   1. Apply required Entity Framework Core migrations to Azure SQL
   2. Deploy the Web API container image to the Azure Web App
   3. Publish the Angular static assets to Azure Static Web Apps

Step (3) "Deploy" must only be executed after successful completion of all steps in (1) and (2). The API image must not be deployed unless the migration step succeeds.

GitHub Actions credentials for publishing to GitHub Container Registry, deploying Azure resources, and applying Azure SQL migrations must be stored as GitHub Actions secrets with least-privilege access. Use SQL username/password credentials from those secrets for migrations. Configure the Azure Web App to pull the image from GitHub Container Registry securely. Supply the running API's SQL username/password credentials through secure runtime configuration. Do not expose credentials in logs or bake them into the container image.

Before an administrator can use the protected administration API endpoints, an authorized operator must use a one-time bootstrap operation. It must follow [BR-003](../business-rules/br-003-passwords-must-meet-strength-requirements.md), create no default credentials, and be unavailable after an account exists. The CLI/console operation remains available.

Alternatively, an operator may create the first administrator through `POST /api/admin/bootstrap`. Configure a long, randomly generated `BOOTSTRAP_SECRET` in the GitHub Actions production environment and deploy; send it over HTTPS in the `X-Bootstrap-Secret` header with JSON containing `email` and `password`. The username is `admin`. Both bootstrap methods require a relational database with transaction support, not the development in-memory provider. The endpoint is disabled when the secret is absent, rejects requests once any account exists, and logs request metadata and outcomes without logging credentials. After use, remove the GitHub secret and redeploy to clear the app setting. Remote IP is the connection peer and may be a proxy address.


## Deployment configuration

Workflow: `.github/workflows/deploy-to-azure.yml`. Azure authentication uses OIDC (`azure/login`); no Azure password is stored.

Secrets: `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`, `AZURE_SQL_ADMIN_USER`, `AZURE_SQL_ADMIN_PASSWORD` (migrations), `AZURE_SQL_APP_USER`, `AZURE_SQL_APP_PASSWORD` (running API), `JWT_SIGNING_KEY`, `GHCR_PULL_USERNAME`, `GHCR_PULL_TOKEN` (`read:packages`), `AZURE_STATIC_WEB_APPS_API_TOKEN`, optional `BOOTSTRAP_SECRET` (first administrator only).

Variables: `AZURE_RESOURCE_GROUP`, `AZURE_SQL_SERVER_NAME`, `AZURE_SQL_DATABASE_NAME`, `AZURE_WEBAPP_NAME`, `API_BASE_URL` (for example `https://<app>.azurewebsites.net`), `FRONTEND_ORIGIN` (the existing Static Web App origin, or a comma-separated list of origins), `JWT_ISSUER`, `JWT_AUDIENCE`.

The workflow adds `https://apps.programx.co.uk` to `FRONTEND_ORIGIN` when setting the API's `Frontend__Origins`; both the Static Web App and custom domains remain allowed for CORS and activity share previews. Origins must include the scheme and host, without a path or trailing slash. The deployment checks a CORS preflight for each configured origin after the API restarts. To repair an existing deployment before the workflow runs, update the API Web App's `Frontend__Origins` setting to include both origins, separated by a comma.

The Angular client reads the API origin from `config.js`, which the workflow overwrites with `API_BASE_URL` before publishing. The Azure SQL server, Web App (Linux, container) and Static Web App must exist before the first run, and the app SQL user must have `db_datareader`, `db_datawriter` on the database. The migration job temporarily adds a firewall rule for the runner and removes it afterwards.

Page visits are stored in the `PageVisits` SQL table; deploy the migration before the API. Configure the API Web App setting `VisitTracking__TrustedProxyNetworks` with a comma-separated list of verified immediate proxy IP addresses or CIDR ranges before relying on IP fingerprints. Do not trust unverified ranges: forwarded headers may be spoofed. With an unverified proxy the fingerprint is null and a warning is logged. Fingerprints are keyed using a key derived from `Jwt__SigningKey`, so rotating that signing key changes fingerprints. Daily, the API removes fingerprints and browser details and reduces query strings after three days, but retains authenticated usernames until records are deleted after 12 months; it must be running and able to reach SQL for cleanup to occur. Page-visit ingestion is limited to 600 requests per minute per verified fingerprint; unverified addresses share one limit. See the [page-visit privacy guidance](../../phase-02-scouts/documentation/README.md#page-visits-and-privacy).
