# Build and delivery

The project is stored in GitHub and will use GitHub Actions to implement its CI/CD operations.

Azure will be used to host the project deliverables.

## Project deliverables

There are three project deliverables:

1. Angular client application
2. Web API container image, built from an Alpine-based .NET image and deployed to Azure Container Apps
3. Database: Azure SQL in production, outside the API container (LocalDB is for native Windows development only)

There will be a single GitHub Action, called "Deploy to Azure". This will:

1. Deploy the Angular application
   1. Execute tests

2. Deploy the Web API
   1. Execute tests
   2. Build the container image

3. Deploy
   1. Deploy the Web API container image to Azure Container Apps
   2. Deploy Angular client application

Step (3) "Deploy" must only be executed after successful completion of all steps in (1) and (2).

