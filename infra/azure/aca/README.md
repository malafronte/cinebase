# CineBase - Deployment Azure Container Apps

Deployment containerizzato di CineBase su Azure Container Apps (ACA). Questa cartella contiene script, manifest e documentazione per il provisioning dell'infrastruttura e il deploy dei servizi.

## Struttura

```
azure/aca/
├── README.md                          ← questo file
├── 00-variables.example.ps1           ← template variabili di provisioning
├── 01-provision-infra.ps1             ← provisioning infrastruttura base (FASE 8)
├── 10-mariadb.containerapp.yaml       ← manifest MariaDB (FASE 9)
├── 20-filmapi.containerapp.yaml       ← manifest backend FilmAPI (FASE 10)
├── 30-filmapi-seeder.job.yaml         ← manifest job seeder (FASE 10)
├── 40-cinebase-web.containerapp.yaml  ← manifest frontend CineBase.Web (FASE 11)
├── 50-post-deploy-checklist.md        ← checklist operativa post-deploy (FASE 12)
└── 99-smoke.ps1                       ← smoke test operativo ACA (FASE 13)
```

## Prerequisiti

- [Azure CLI](https://docs.microsoft.com/cli/azure/install-azure-cli) installata e autenticata (`az login`)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) installato e running
- Sottoscrizione Azure attiva
- Permessi di creazione risorse nella sottoscrizione

## Quickstart (FASE 8)

```powershell
# 1. Copia e personalizza le variabili
Copy-Item azure/aca/00-variables.example.ps1 azure/aca/00-variables.ps1
# Modifica 00-variables.ps1 con i valori desiderati

# 2. Provisioning infrastruttura
.\azure\aca\01-provision-infra.ps1 -VariablesFile azure/aca/00-variables.ps1

# 3. Al termine lo script mostra il riepilogo delle risorse create
```

## Risorse Azure create (FASE 8)

| Risorsa | Naming | Note |
|---|---|---|
| Resource Group | `rg-cinebase-aca` | Contiene tutte le risorse |
| Container Registry | `crcinebaseaca*` | SKU Basic, admin user abilitato (fallback) |
| Log Analytics Workspace | `log-cinebase-aca` | Centralizza i log ACA |
| ACA Environment | `cae-cinebase` | Ambiente di esecuzione container |
| Storage Account | `stcinebase*` | Standard_LRS, contiene le file share |
| File Share | `mariadb-data` | Persistenza database (5 GB) |
| File Share | `media-uploads` | Upload copertine/media (5 GB) |
| Managed Identity | `id-cinebase-aca` | User-assigned, ruolo `AcrPull` su ACR |

## Architettura ACA

```
ACA Environment (cae-cinebase)
├── mariadb (interno, TCP 3306)     ← Container App interna, no ingress pubblico
├── filmapi (esterno, HTTP/HTTPS)   ← Container App pubblica
├── cinebase-web (esterno, HTTP/HTTPS) ← Container App pubblica
└── filmapi-seeder (job on-demand)  ← ACA Job, esecuzione manuale
```

## Riferimenti

- [Guida deployment ACA completa](../../docs/project/dev_iteration/6/GuidaDeploymentACA.md)
- [Piano di Lavoro Iterazione 6](../../docs/project/dev_iteration/6/PianoDiLavoro.md)
- [Guida EducationalGames ACA](https://github.com/GreppiDev/Info5IA2526WebDev/blob/main/azure/containers/examples/educationalgames/aca/index.md)
- [Documentazione ufficiale ACA](https://docs.microsoft.com/azure/container-apps/)
