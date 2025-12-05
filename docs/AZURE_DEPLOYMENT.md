# Campaign Manager - Azure Deployment Architecture

## Executive Summary

This document provides a comprehensive guide for deploying Campaign Manager on Microsoft Azure using containerized architecture. The recommended setup ensures high availability, scalability, security, and cost-efficiency.

---

## Table of Contents

1. [Architecture Overview](#architecture-overview)
2. [Azure Services Used](#azure-services-used)
3. [Deployment Options](#deployment-options)
4. [Recommended Architecture](#recommended-architecture)
5. [Step-by-Step Deployment](#step-by-step-deployment)
6. [Configuration Details](#configuration-details)
7. [Security Configuration](#security-configuration)
8. [Monitoring & Logging](#monitoring--logging)
9. [Cost Optimization](#cost-optimization)
10. [Disaster Recovery](#disaster-recovery)

---

## Architecture Overview

### High-Level Architecture Diagram

```
                                    ┌─────────────────────────────────────────────────────────────────┐
                                    │                         AZURE                                    │
                                    │                                                                  │
    ┌──────────┐                    │  ┌─────────────────────────────────────────────────────────┐    │
    │          │                    │  │                   Azure Front Door                       │    │
    │  Users   │◄──────────────────►│  │  (Global Load Balancer, WAF, SSL, CDN)                  │    │
    │          │                    │  └────────────────────────┬────────────────────────────────┘    │
    └──────────┘                    │                           │                                      │
                                    │           ┌───────────────┴───────────────┐                      │
                                    │           ▼                               ▼                      │
                                    │  ┌─────────────────────┐     ┌─────────────────────┐            │
                                    │  │  Azure Container    │     │  Azure Container    │            │
                                    │  │  Apps (Web)         │     │  Apps (API)         │            │
                                    │  │  ─────────────────  │     │  ─────────────────  │            │
                                    │  │  • Blazor WASM     │     │  • ASP.NET Core    │            │
                                    │  │  • Static files    │     │  • REST API        │            │
                                    │  │  • Auto-scale      │     │  • Auto-scale      │            │
                                    │  └─────────────────────┘     └──────────┬──────────┘            │
                                    │                                         │                        │
                                    │                              ┌──────────▼──────────┐            │
                                    │                              │  Azure SQL Database │            │
                                    │                              │  ─────────────────  │            │
                                    │                              │  • Geo-replication  │            │
                                    │                              │  • Auto-backup      │            │
                                    │                              │  • TDE Encryption   │            │
                                    │                              └──────────┬──────────┘            │
                                    │                                         │                        │
                                    │  ┌─────────────────────┐     ┌──────────▼──────────┐            │
                                    │  │  Azure Key Vault    │     │  Azure Blob Storage │            │
                                    │  │  ─────────────────  │     │  ─────────────────  │            │
                                    │  │  • Secrets          │     │  • Reports          │            │
                                    │  │  • Certificates     │     │  • Attachments      │            │
                                    │  │  • Encryption Keys  │     │  • Backups          │            │
                                    │  └─────────────────────┘     └─────────────────────┘            │
                                    │                                                                  │
                                    │  ┌─────────────────────┐     ┌─────────────────────┐            │
                                    │  │  Azure Monitor      │     │  Azure Redis Cache  │            │
                                    │  │  ─────────────────  │     │  ─────────────────  │            │
                                    │  │  • App Insights     │     │  • Session cache    │            │
                                    │  │  • Log Analytics    │     │  • Rate limiting    │            │
                                    │  │  • Alerts           │     │  • Token blacklist  │            │
                                    │  └─────────────────────┘     └─────────────────────┘            │
                                    │                                                                  │
                                    └──────────────────────────────────────────────────────────────────┘
```

---

## Azure Services Used

| Service | Purpose | SKU Recommendation |
|---------|---------|-------------------|
| **Azure Front Door** | Global load balancing, WAF, SSL termination | Standard |
| **Azure Container Apps** | Container hosting for Web and API | Consumption plan |
| **Azure SQL Database** | Primary data storage | Standard S2 (start) |
| **Azure Key Vault** | Secrets and key management | Standard |
| **Azure Blob Storage** | File storage, backups | Hot tier |
| **Azure Redis Cache** | Caching, session management | Basic C1 |
| **Azure Monitor** | Logging, monitoring, alerts | Standard |
| **Azure Container Registry** | Docker image storage | Basic |

---

## Deployment Options

### Option 1: Azure Container Apps (Recommended)

**Best for**: Production workloads, auto-scaling, cost-efficiency

**Pros**:
- Serverless container hosting
- Built-in auto-scaling
- Pay per use
- Easy CI/CD integration
- Managed infrastructure

### Option 2: Azure Kubernetes Service (AKS)

**Best for**: Complex microservices, full Kubernetes control

**Pros**:
- Full Kubernetes capabilities
- Advanced networking
- Custom scaling policies

**Cons**:
- Higher complexity
- More management overhead

### Option 3: Azure App Service

**Best for**: Simple deployments, traditional hosting

**Pros**:
- Easy deployment
- Built-in scaling
- Deployment slots

---

## Recommended Architecture

### For Production (Recommended)

```yaml
Environment: Production
Region: East US (Primary), West US (DR)

Web Frontend:
  Service: Azure Container Apps
  Instances: 2-10 (auto-scale)
  CPU: 0.5 cores
  Memory: 1 GB
  
API Backend:
  Service: Azure Container Apps
  Instances: 2-10 (auto-scale)
  CPU: 1 core
  Memory: 2 GB

Database:
  Service: Azure SQL Database
  Tier: Standard S2
  Size: 250 GB
  Backup: Geo-redundant

Caching:
  Service: Azure Redis Cache
  Tier: Basic C1
  
Security:
  - Azure Front Door with WAF
  - Private endpoints for database
  - Managed Identity for service-to-service auth
```

---

## Step-by-Step Deployment

### Prerequisites

```bash
# Install Azure CLI
curl -sL https://aka.ms/InstallAzureCLIDeb | sudo bash

# Install Docker
sudo apt-get update
sudo apt-get install docker.io

# Login to Azure
az login
```

### Step 1: Create Resource Group

```bash
# Set variables
RESOURCE_GROUP="rg-campaignmanager-prod"
LOCATION="eastus"

# Create resource group
az group create --name $RESOURCE_GROUP --location $LOCATION
```

### Step 2: Create Azure Container Registry

```bash
ACR_NAME="acrcampaignmanager"

# Create ACR
az acr create \
  --resource-group $RESOURCE_GROUP \
  --name $ACR_NAME \
  --sku Basic \
  --admin-enabled true

# Get ACR credentials
ACR_LOGIN_SERVER=$(az acr show --name $ACR_NAME --query loginServer -o tsv)
ACR_PASSWORD=$(az acr credential show --name $ACR_NAME --query passwords[0].value -o tsv)
```

### Step 3: Build and Push Docker Images

**Dockerfile for API (src/CampaignManager.Api/Dockerfile):**

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 80
EXPOSE 443

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["src/CampaignManager.Api/CampaignManager.Api.csproj", "CampaignManager.Api/"]
COPY ["src/CampaignManager.Data/CampaignManager.Data.csproj", "CampaignManager.Data/"]
COPY ["src/CampaignManager.Shared/CampaignManager.Shared.csproj", "CampaignManager.Shared/"]
RUN dotnet restore "CampaignManager.Api/CampaignManager.Api.csproj"
COPY src/ .
WORKDIR "/src/CampaignManager.Api"
RUN dotnet build "CampaignManager.Api.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "CampaignManager.Api.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "CampaignManager.Api.dll"]
```

**Dockerfile for Web (src/CampaignManager.Web/Dockerfile):**

```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["src/CampaignManager.Web/CampaignManager.Web.csproj", "CampaignManager.Web/"]
COPY ["src/CampaignManager.Shared/CampaignManager.Shared.csproj", "CampaignManager.Shared/"]
RUN dotnet restore "CampaignManager.Web/CampaignManager.Web.csproj"
COPY src/ .
WORKDIR "/src/CampaignManager.Web"
RUN dotnet publish "CampaignManager.Web.csproj" -c Release -o /app/publish

FROM nginx:alpine AS final
COPY --from=build /app/publish/wwwroot /usr/share/nginx/html
COPY nginx.conf /etc/nginx/nginx.conf
EXPOSE 80
```

**Build and push:**

```bash
# Login to ACR
az acr login --name $ACR_NAME

# Build and push API
docker build -t $ACR_LOGIN_SERVER/campaignmanager-api:v1 -f src/CampaignManager.Api/Dockerfile .
docker push $ACR_LOGIN_SERVER/campaignmanager-api:v1

# Build and push Web
docker build -t $ACR_LOGIN_SERVER/campaignmanager-web:v1 -f src/CampaignManager.Web/Dockerfile .
docker push $ACR_LOGIN_SERVER/campaignmanager-web:v1
```

### Step 4: Create Azure SQL Database

```bash
SQL_SERVER_NAME="sql-campaignmanager"
SQL_DB_NAME="CampaignManagerDB"
SQL_ADMIN_USER="sqladmin"
SQL_ADMIN_PASSWORD="YourSecurePassword123!"

# Create SQL Server
az sql server create \
  --resource-group $RESOURCE_GROUP \
  --name $SQL_SERVER_NAME \
  --admin-user $SQL_ADMIN_USER \
  --admin-password $SQL_ADMIN_PASSWORD

# Create database
az sql db create \
  --resource-group $RESOURCE_GROUP \
  --server $SQL_SERVER_NAME \
  --name $SQL_DB_NAME \
  --service-objective S2

# Allow Azure services
az sql server firewall-rule create \
  --resource-group $RESOURCE_GROUP \
  --server $SQL_SERVER_NAME \
  --name AllowAzureServices \
  --start-ip-address 0.0.0.0 \
  --end-ip-address 0.0.0.0
```

### Step 5: Create Azure Key Vault

```bash
KEY_VAULT_NAME="kv-campaignmanager"

# Create Key Vault
az keyvault create \
  --resource-group $RESOURCE_GROUP \
  --name $KEY_VAULT_NAME \
  --location $LOCATION

# Store secrets
az keyvault secret set --vault-name $KEY_VAULT_NAME --name "JwtKey" --value "YourSuperSecretJwtKey256Bits"
az keyvault secret set --vault-name $KEY_VAULT_NAME --name "SqlConnectionString" --value "Server=tcp:$SQL_SERVER_NAME.database.windows.net,1433;Database=$SQL_DB_NAME;User ID=$SQL_ADMIN_USER;Password=$SQL_ADMIN_PASSWORD;Encrypt=true;Connection Timeout=30;"
```

### Step 6: Create Azure Container Apps Environment

```bash
CONTAINER_ENV="cae-campaignmanager"

# Create Container Apps environment
az containerapp env create \
  --resource-group $RESOURCE_GROUP \
  --name $CONTAINER_ENV \
  --location $LOCATION

# Create API Container App
az containerapp create \
  --resource-group $RESOURCE_GROUP \
  --name "ca-campaignmanager-api" \
  --environment $CONTAINER_ENV \
  --image $ACR_LOGIN_SERVER/campaignmanager-api:v1 \
  --registry-server $ACR_LOGIN_SERVER \
  --registry-username $ACR_NAME \
  --registry-password $ACR_PASSWORD \
  --target-port 80 \
  --ingress external \
  --min-replicas 2 \
  --max-replicas 10 \
  --cpu 1.0 \
  --memory 2Gi \
  --env-vars \
    "ASPNETCORE_ENVIRONMENT=Production" \
    "ConnectionStrings__DefaultConnection=secretref:sqlconnectionstring"

# Create Web Container App
az containerapp create \
  --resource-group $RESOURCE_GROUP \
  --name "ca-campaignmanager-web" \
  --environment $CONTAINER_ENV \
  --image $ACR_LOGIN_SERVER/campaignmanager-web:v1 \
  --registry-server $ACR_LOGIN_SERVER \
  --registry-username $ACR_NAME \
  --registry-password $ACR_PASSWORD \
  --target-port 80 \
  --ingress external \
  --min-replicas 2 \
  --max-replicas 10 \
  --cpu 0.5 \
  --memory 1Gi
```

### Step 7: Create Azure Front Door

```bash
FRONT_DOOR_NAME="fd-campaignmanager"

# Create Front Door profile
az afd profile create \
  --resource-group $RESOURCE_GROUP \
  --profile-name $FRONT_DOOR_NAME \
  --sku Standard_AzureFrontDoor

# Get Container Apps URLs
API_URL=$(az containerapp show --name "ca-campaignmanager-api" --resource-group $RESOURCE_GROUP --query "properties.configuration.ingress.fqdn" -o tsv)
WEB_URL=$(az containerapp show --name "ca-campaignmanager-web" --resource-group $RESOURCE_GROUP --query "properties.configuration.ingress.fqdn" -o tsv)

# Create endpoints and origins (simplified - use Azure Portal for complete setup)
az afd endpoint create \
  --resource-group $RESOURCE_GROUP \
  --profile-name $FRONT_DOOR_NAME \
  --endpoint-name "ep-campaignmanager"
```

### Step 8: Create Redis Cache

```bash
REDIS_NAME="redis-campaignmanager"

az redis create \
  --resource-group $RESOURCE_GROUP \
  --name $REDIS_NAME \
  --location $LOCATION \
  --sku Basic \
  --vm-size c1
```

---

## Configuration Details

### Environment Variables for API

```yaml
ASPNETCORE_ENVIRONMENT: Production
ConnectionStrings__DefaultConnection: "@Microsoft.KeyVault(SecretUri=https://kv-campaignmanager.vault.azure.net/secrets/SqlConnectionString)"
Jwt__Key: "@Microsoft.KeyVault(SecretUri=https://kv-campaignmanager.vault.azure.net/secrets/JwtKey)"
Jwt__Issuer: "CampaignManager"
Jwt__Audience: "CampaignManagerUsers"
Redis__ConnectionString: "redis-campaignmanager.redis.cache.windows.net:6380,password=xxx,ssl=True,abortConnect=False"
ApplicationInsights__ConnectionString: "InstrumentationKey=xxx"
```

### Environment Variables for Web

```yaml
ApiBaseUrl: "https://api.campaignmanager.com"
```

### appsettings.Production.json (API)

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Warning",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "Cors": {
    "AllowedOrigins": [
      "https://campaignmanager.com",
      "https://www.campaignmanager.com"
    ]
  },
  "Jwt": {
    "Issuer": "CampaignManager",
    "Audience": "CampaignManagerUsers",
    "ExpirationInHours": 24
  }
}
```

---

## Security Configuration

### Network Security

1. **Private Endpoints for SQL Database**
```bash
az network private-endpoint create \
  --resource-group $RESOURCE_GROUP \
  --name "pe-sql-campaignmanager" \
  --vnet-name "vnet-campaignmanager" \
  --subnet "snet-private" \
  --private-connection-resource-id $(az sql server show --name $SQL_SERVER_NAME --resource-group $RESOURCE_GROUP --query id -o tsv) \
  --connection-name "plc-sql" \
  --group-ids sqlServer
```

2. **WAF Policy for Front Door**
```bash
az network front-door waf-policy create \
  --resource-group $RESOURCE_GROUP \
  --name "waf-campaignmanager" \
  --mode Prevention \
  --sku Standard_AzureFrontDoor
```

### Managed Identity

Enable managed identity for secure service-to-service communication:

```bash
# Enable managed identity for Container App
az containerapp identity assign \
  --resource-group $RESOURCE_GROUP \
  --name "ca-campaignmanager-api" \
  --system-assigned

# Grant Key Vault access
az keyvault set-policy \
  --name $KEY_VAULT_NAME \
  --object-id $(az containerapp identity show --name "ca-campaignmanager-api" --resource-group $RESOURCE_GROUP --query principalId -o tsv) \
  --secret-permissions get list
```

---

## Monitoring & Logging

### Application Insights Setup

```bash
# Create Application Insights
az monitor app-insights component create \
  --resource-group $RESOURCE_GROUP \
  --app "ai-campaignmanager" \
  --location $LOCATION \
  --kind web

# Get connection string
az monitor app-insights component show \
  --resource-group $RESOURCE_GROUP \
  --app "ai-campaignmanager" \
  --query connectionString -o tsv
```

### Log Analytics Workspace

```bash
az monitor log-analytics workspace create \
  --resource-group $RESOURCE_GROUP \
  --workspace-name "law-campaignmanager" \
  --location $LOCATION
```

### Alerts Configuration

```bash
# CPU Alert
az monitor metrics alert create \
  --resource-group $RESOURCE_GROUP \
  --name "alert-high-cpu" \
  --scopes $(az containerapp show --name "ca-campaignmanager-api" --resource-group $RESOURCE_GROUP --query id -o tsv) \
  --condition "avg percentage CPU > 80" \
  --description "High CPU usage detected"
```

---

## Cost Optimization

### Estimated Monthly Costs (USD)

| Service | Configuration | Est. Monthly Cost |
|---------|--------------|-------------------|
| Azure Container Apps (Web) | 2 replicas, 0.5 CPU, 1GB | $30-50 |
| Azure Container Apps (API) | 2 replicas, 1 CPU, 2GB | $60-100 |
| Azure SQL Database | Standard S2 | $75 |
| Azure Front Door | Standard | $35 |
| Azure Redis Cache | Basic C1 | $25 |
| Azure Key Vault | Standard | $5 |
| Azure Blob Storage | 100GB Hot | $5 |
| Azure Monitor | Standard | $20 |
| **Total** | | **$255-315** |

### Cost Saving Tips

1. **Use Reserved Capacity** for SQL Database (up to 40% savings)
2. **Enable Auto-scaling** with minimum replicas during off-hours
3. **Use Spot Instances** for non-production environments
4. **Review and right-size** resources monthly
5. **Enable auto-shutdown** for development environments

---

## Disaster Recovery

### Backup Strategy

| Component | Backup Method | Retention | RPO |
|-----------|--------------|-----------|-----|
| SQL Database | Auto backup + Geo-replication | 35 days | 5 min |
| Blob Storage | GRS replication | 30 days | 15 min |
| Configuration | Git repository | Forever | Real-time |
| Secrets | Key Vault soft-delete | 90 days | Real-time |

### Failover Procedure

1. **Database Failover**
```bash
az sql db replica set-primary \
  --resource-group $RESOURCE_GROUP \
  --server $SQL_SERVER_NAME-secondary \
  --name $SQL_DB_NAME
```

2. **Update Front Door** to route to secondary region
3. **Verify Container Apps** in secondary region are healthy
4. **Update DNS** if using custom domain

---

## CI/CD Pipeline (GitHub Actions)

```yaml
name: Deploy to Azure

on:
  push:
    branches: [main]

env:
  AZURE_CONTAINER_REGISTRY: acrcampaignmanager.azurecr.io
  RESOURCE_GROUP: rg-campaignmanager-prod

jobs:
  build-and-deploy:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v3
      
      - name: Azure Login
        uses: azure/login@v1
        with:
          creds: ${{ secrets.AZURE_CREDENTIALS }}
      
      - name: Build and push API
        run: |
          az acr build --registry acrcampaignmanager \
            --image campaignmanager-api:${{ github.sha }} \
            --file src/CampaignManager.Api/Dockerfile .
      
      - name: Build and push Web
        run: |
          az acr build --registry acrcampaignmanager \
            --image campaignmanager-web:${{ github.sha }} \
            --file src/CampaignManager.Web/Dockerfile .
      
      - name: Deploy API
        run: |
          az containerapp update \
            --name ca-campaignmanager-api \
            --resource-group ${{ env.RESOURCE_GROUP }} \
            --image ${{ env.AZURE_CONTAINER_REGISTRY }}/campaignmanager-api:${{ github.sha }}
      
      - name: Deploy Web
        run: |
          az containerapp update \
            --name ca-campaignmanager-web \
            --resource-group ${{ env.RESOURCE_GROUP }} \
            --image ${{ env.AZURE_CONTAINER_REGISTRY }}/campaignmanager-web:${{ github.sha }}
```

---

## Quick Reference Commands

```bash
# View container logs
az containerapp logs show --name ca-campaignmanager-api --resource-group $RESOURCE_GROUP

# Scale replicas
az containerapp update --name ca-campaignmanager-api --resource-group $RESOURCE_GROUP --min-replicas 3 --max-replicas 15

# View metrics
az monitor metrics list --resource $(az containerapp show --name ca-campaignmanager-api --resource-group $RESOURCE_GROUP --query id -o tsv) --metric "CpuPercentage"

# Restart container
az containerapp revision restart --name ca-campaignmanager-api --resource-group $RESOURCE_GROUP --revision $(az containerapp revision list --name ca-campaignmanager-api --resource-group $RESOURCE_GROUP --query "[0].name" -o tsv)
```

---

*Document Version: 1.0*
*Last Updated: December 2024*
