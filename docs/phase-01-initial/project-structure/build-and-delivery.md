# Build and delivery

The project is stored in GitHub and will use GitHub Actions to implement its CI/CD operations.

Azure will be used to host the project deliverables.

## Project deliverables

There are three project deliverables:

1. Angular client application, hosted as an Azure Storage static website
2. Web API container image, built from an Alpine-based .NET image, published to GitHub Container Registry, and deployed to Azure Container Apps
3. Database: Azure SQL in production, outside the API container and accessed using SQL username/password credentials from secure runtime configuration (LocalDB is for native Windows development only)

There will be a single GitHub Action, called "Deploy to Azure". This will:

1. Deploy the Angular application
   1. Execute tests
   2. Build the production static assets

2. Deploy the Web API
   1. Execute tests
   2. Build and publish the container image to GitHub Container Registry

3. Deploy
   1. Apply required Entity Framework Core migrations to Azure SQL
   2. Deploy the Web API container image to Azure Container Apps
   3. Publish the Angular static assets to Azure Storage

Step (3) "Deploy" must only be executed after successful completion of all steps in (1) and (2). The API image must not be deployed unless the migration step succeeds.

GitHub Actions credentials for publishing to GitHub Container Registry, deploying Azure resources, and applying Azure SQL migrations must be stored as GitHub Actions secrets with least-privilege access. Use SQL username/password credentials from those secrets for migrations. Configure Azure Container Apps to pull the image from GitHub Container Registry securely. Supply the running API's SQL username/password credentials through secure runtime configuration. Do not expose credentials in logs or bake them into the container image.

Before an administrator can use the protected administration API endpoints, an authorized operator must run the one-time CLI/console bootstrap operation. It must follow [BR-003](../business-rules/br-003-passwords-must-meet-strength-requirements.md), create no default credentials, and be unavailable after an administrator exists.

