# CineBase - Deployment Azure Container Apps

Deployment containerizzato di CineBase su Azure Container Apps (ACA). Questa cartella contiene script, manifest e documentazione per il provisioning dell'infrastruttura e il deploy dei servizi.

## Struttura

```
azure/aca/
├── README.md                          ← questo file
├── 00-variables.example.ps1           ← template variabili di provisioning
├── 01-provision-infra.ps1             ← provisioning infrastruttura base (FASE 8)
├── 10-mariadb.containerapp.yaml       ← manifest MariaDB (FASE 9)
├── 10-deploy-mariadb.ps1              ← script deploy MariaDB
├── 20-filmapi.containerapp.yaml       ← manifest backend FilmAPI (FASE 10)
├── 20-deploy-filmapi.ps1              ← script deploy FilmAPI + seeder
├── 30-filmapi-seeder.job.yaml         ← manifest job seeder (FASE 10)
├── 40-cinebase-web.containerapp.yaml  ← manifest frontend CineBase.Web (FASE 11)
├── 40-deploy-frontend.ps1             ← script deploy frontend
├── 50-configure-custom-domains.ps1    ← configurazione domini custom (FASE 12)
├── 51-deploy-redirect.ps1             ← deploy redirect apex→www
├── 90-destroy.ps1                     ← distruzione risorse / stop demo (FASE 14)
├── 99-smoke.ps1                       ← smoke test operativo ACA (FASE 13)
└── redirect/                          ← Dockerfile redirect nginx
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

## Arresto demo / azzeramento costi (FASE 14)

Quando la demo non serve, puoi fermare o distruggere le risorse per azzerare i costi:

```powershell
# Opzione 1: Soft-stop (ferma le container app, ACR rimane ~$0.35/giorno)
.\infra\azure\aca\90-destroy.ps1 -SoftStop

# Opzione 2: Distruzione completa (costo zero, tutto cancellato)
.\infra\azure\aca\90-destroy.ps1
```

I costi attuali sono ~$3.74/giorno (~$22.46 in 6 giorni), principalmente da:
- Container Apps (vCPU + memoria active/idle): ~$3.30/giorno
- Container Registry Basic: ~$0.35/giorno
- Storage/Log Analytics: trascurabili (~$0.10/giorno)

Per riattivare la demo dopo un soft-stop, riesegui gli script di deploy (10-, 20-, 40-).
Dopo una distruzione completa, riesegui tutto da FASE 8 (01-provision-infra.ps1).

## Riferimenti

- [Guida deployment ACA completa](../../docs/project/dev_iteration/6/GuidaDeploymentACA.md)
- [Piano di Lavoro Iterazione 6](../../docs/project/dev_iteration/6/PianoDiLavoro.md)
- [Guida EducationalGames ACA](https://github.com/GreppiDev/Info5IA2526WebDev/blob/main/azure/containers/examples/educationalgames/aca/index.md)
- [Documentazione ufficiale ACA](https://docs.microsoft.com/azure/container-apps/)
