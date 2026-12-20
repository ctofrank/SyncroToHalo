# Deploying SyncroToHalo to Azure

SyncroToHalo is a single HTTP-triggered Azure Function that receives a Syncro ticket webhook, recreates the ticket in HaloPSA (including attachments), and then resolves the Syncro ticket.

| Item | Value |
| --- | --- |
| Function name | `SyncroWebhook` |
| Trigger | HTTP `POST` at `/api/SyncroWebhook` (function key required) |
| Runtime | .NET 10, isolated worker model, Functions runtime v4 |
| Local run | `func start` on port `7088`, settings from `local.settings.json` |

`local.settings.json` is git-ignored and never published. Locally it supplies all settings; in Azure they come from Function App settings (secrets via Key Vault — see section 3).

---

## 1. Azure resources to create

| Resource | Purpose |
| --- | --- |
| Resource group | Container for everything below |
| Storage account | Backs `AzureWebJobsStorage` (Function App internal state) |
| Function App (Windows, Consumption or Flex Consumption) | Hosts the app; runtime `dotnet-isolated`, Functions version `~4` |
| Application Insights | Logging / tracing |
| Key Vault | Holds the app's secrets in production (section 3) |

Example (adjust names/region as needed):

```bash
az group create -n rg-syncrotohalo -l eastus2
az storage account create -n stsyncrotohalo -g rg-syncrotohalo -l eastus2 --sku Standard_LRS --kind StorageV2
az functionapp create -n syncro2halo -g rg-syncrotohalo --storage-account stsyncrotohalo \
  --consumption-plan-location eastus2 --runtime dotnet-isolated --runtime-version 10 --functions-version 4
az monitor app-insights component create -n ai-syncrotohalo -g rg-syncrotohalo -l eastus2
az keyvault create -n kv-syncrotohalo -g rg-syncrotohalo -l eastus2 --enable-rbac-authorization true
```

---

## 2. App settings

The code reads these keys **by exact name** (case-sensitive). Every one is required — the app fails to start if any is missing.

### Plain settings

| Setting | Example value |
| --- | --- |
| `FUNCTIONS_WORKER_RUNTIME` | `dotnet-isolated` |
| `FUNCTIONS_EXTENSION_VERSION` | `~4` |
| `AzureWebJobsStorage` | `DefaultEndpointsProtocol=https;AccountName=stsyncrotohalo;AccountKey=<key>;EndpointSuffix=core.windows.net` |
| `APPLICATIONINSIGHTS_CONNECTION_STRING` | `<connection string from App Insights>` |
| `SyncroBaseUrl` | `https://<your-company>.syncromsp.com` |
| `HaloBaseUrl` | `https://<your-halo-instance>` |

### Secret settings

| Setting | Source |
| --- | --- |
| `SyncroApiKey` | Syncro API key (Syncro portal → your user → API key) |
| `HaloClientId` | HaloPSA client ID for the integration app |
| `HaloSecret` | HaloPSA client secret |

In production these should live in Key Vault and be referenced from app settings (section 3). Locally they go in `local.settings.json` as plain values.

> **Note:** `AzureWebJobsStorage` and the host settings above must stay plain app settings — the Functions host reads them directly and they cannot be Key Vault references.

---

## 3. Key Vault (recommended for production)

Key Vault keeps secrets out of plain app settings. The Function App's managed identity reads them at startup; no code changes are needed.

### 3.1 Enable managed identity and grant access

```bash
# System-assigned identity on the Function App
az functionapp identity assign -n syncro2halo -g rg-syncrotohalo

# Grant the identity permission to read secrets
az role assignment create \
  --role "Key Vault Secrets User" \
  --assignee-object-id $(az functionapp identity show -n syncro2halo -g rg-syncrotohalo --query principalId -o tsv) \
  --scope $(az keyvault show -n kv-syncrotohalo -g rg-syncrotohalo --query id -o tsv)
```

### 3.2 Store the secrets

Secret names must match the app-setting names exactly:

```bash
az keyvault secret set --vault-name kv-syncrotohalo --name SyncroApiKey --value "<your-syncro-api-key>"
az keyvault secret set --vault-name kv-syncrotohalo --name HaloClientId --value "<your-halo-client-id>"
az keyvault secret set --vault-name kv-syncrotohalo --name HaloSecret   --value "<your-halo-client-secret>"
```

### 3.3 Reference the secrets from app settings

Use the `@Microsoft.KeyVault(SecretUri=…)` syntax — the platform resolves these before the app starts:

```bash
az functionapp config appsettings set -n syncro2halo -g rg-syncrotohalo --settings \
  "SyncroApiKey=@Microsoft.KeyVault(SecretUri=https://kv-syncrotohalo.vault.azure.net/secrets/SyncroApiKey)" \
  "HaloClientId=@Microsoft.KeyVault(SecretUri=https://kv-syncrotohalo.vault.azure.net/secrets/HaloClientId)" \
  "HaloSecret=@Microsoft.KeyVault(SecretUri=https://kv-syncrotohalo.vault.azure.net/secrets/HaloSecret)"
```

(The same can be done in the portal: Function App → **Settings → Key vault** → enable and select the vault, then reference the secrets in the app settings blade.)

Notes:
- Secret values are resolved when the app starts — after rotating a secret, restart the Function App to pick up the new value.
- The portal's Key Vault blade can also grant the identity access automatically; the CLI role assignment above is the explicit equivalent.

---

## 4. Deploy the code

### Option A — Core Tools

```bash
func azure functionapp publish syncro2halo
```

### Option B — publish + zip deploy

```bash
dotnet publish -c Release -o publish
Compress-Archive -Path publish\* -DestinationPath publish.zip
az functionapp deployment source config-zip -g rg-syncrotohalo -n syncro2halo --src publish.zip
```

The zip must contain `host.json`, the app DLL, and NuGet dependencies at the root.

---

## 5. Register the webhook in Syncro

The function uses function-level authorization, so the `?code=` parameter is mandatory.

```bash
az functionapp function keys list -g rg-syncrotohalo -n syncro2halo --function-name SyncroWebhook -o table
```

In Syncro (Admin → Webhooks), add a webhook pointing to:

```
https://syncro2halo.azurewebsites.net/api/SyncroWebhook?code=<function-key>
```

---

## 6. Verify

POST a sample payload and check the response:

```powershell
$body = '{"attributes":{"id":123,"number":456}}'
Invoke-RestMethod -Method Post `
  -Uri 'https://syncro2halo.azurewebsites.net/api/SyncroWebhook?code=<function-key>' `
  -Body $body -ContentType 'application/json'
```

| Response | Meaning |
| --- | --- |
| `200` — "…processed." | Ticket copied to Halo and Syncro ticket resolved |
| `400` — "Invalid payload." | Body missing or `attributes.id` is 0 |
| `500` | Halo copy failed; the Syncro close step was skipped |

**Caution:** there is no deduplication — if Syncro retries a webhook (e.g. after a timeout), a second Halo ticket is created. Check the retry settings on the Syncro side if duplicates appear.
