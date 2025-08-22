#!/usr/bin/env bash
set -euo pipefail

LOCATION="eastus"
RG="rg-free-tier-assignment"
SQL_SERVER="free-sql-server-$RANDOM"
SQL_ADMIN_USER="sqladminuser"
SQL_ADMIN_PASS="ChangeM3Now!"    # CHANGE ME
SQL_DB="ProductCatalog"
STORAGE="productstor$(shuf -i 10000-99999 -n 1)"
KV_NAME="kv-free-mini-$(shuf -i 10000-99999 -n 1)"
PLAN="plan-free-f1"
WEBAPP="free-catalog-api-$RANDOM"

az group create -n "$RG" -l "$LOCATION"

az sql server create -g "$RG" -n "$SQL_SERVER" -l "$LOCATION" -u "$SQL_ADMIN_USER" -p "$SQL_ADMIN_PASS"
az sql server firewall-rule create -g "$RG" -s "$SQL_SERVER" -n AllowAzureServices --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0
az sql db create -g "$RG" -s "$SQL_SERVER" -n "$SQL_DB" --edition Basic --max-size 250MB

CONN_STR="Server=tcp:${SQL_SERVER}.database.windows.net,1433;Database=${SQL_DB};User ID=${SQL_ADMIN_USER};Password=${SQL_ADMIN_PASS};Encrypt=true;TrustServerCertificate=false;Connection Timeout=30;"

az storage account create -g "$RG" -n "$STORAGE" -l "$LOCATION" --sku Standard_LRS --kind StorageV2 --allow-blob-public-access true
SA_KEY=$(az storage account keys list -g "$RG" -n "$STORAGE" --query '[0].value' -o tsv)
az storage container create --name product-images --account-name "$STORAGE" --account-key "$SA_KEY" --public-access blob
az storage container create --name thumbnails --account-name "$STORAGE" --account-key "$SA_KEY" --public-access blob

az keyvault create -g "$RG" -n "$KV_NAME" -l "$LOCATION"
az keyvault secret set --vault-name "$KV_NAME" --name "SqlConnString" --value "$CONN_STR"
API_KEY=$(head -c 16 /dev/urandom | base64 | tr -dc 'A-Za-z0-9' | head -c 32)
az keyvault secret set --vault-name "$KV_NAME" --name "ApiKey" --value "$API_KEY"

az appservice plan create -g "$RG" -n "$PLAN" --sku F1 --is-linux
az webapp create -g "$RG" -p "$PLAN" -n "$WEBAPP" --runtime "DOTNETCORE:8.0"
az webapp config appsettings set -g "$RG" -n "$WEBAPP" --settings \
  KEY_VAULT_NAME="$KV_NAME" \
  DB_CONN_SECRET_NAME="SqlConnString" \
  API_KEY_SECRET_NAME="ApiKey" \
  ASPNETCORE_URLS="http://0.0.0.0:8080" \
  WEBSITES_PORT="8080"

az webapp identity assign -g "$RG" -n "$WEBAPP"
PRINCIPAL_ID=$(az webapp show -g "$RG" -n "$WEBAPP" --query identity.principalId -o tsv)
az keyvault set-policy -n "$KV_NAME" --object-id "$PRINCIPAL_ID" --secret-permissions get list
