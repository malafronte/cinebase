# Tutorial Gestione Immagini Azure Container Registry

Data: 2026-06-02
Stato: guida operativa su retention, costi e pulizia delle immagini Docker su ACR

---

## 1. Scopo

Questo documento spiega come funziona lo storage delle immagini Docker su Azure Container Registry (ACR), quanto costa mantenere più versioni della stessa immagine e quali sono le best practice per la retention dei tag.

L'obiettivo è fornire:

- una comprensione chiara del modello di storage a layer di Docker e della deduplicazione;
- dati reali sui consumi attuali del registry CineBase;
- criteri operativi su quanti tag mantenere e quando pulire;
- comandi pronti per eliminare tag vecchi quando necessario.

---

## 2. Come Funziona Lo Storage Delle Immagini Docker

### 2.1 Il modello a layer

Docker non salva ogni tag come un blob indipendente. Ogni immagine è composta da **layer** immutabili e condivisi.

Quando fai `docker push` di una nuova versione di `cinebase-web`, Docker invia solo i layer che sono effettivamente cambiati. I layer non modificati (come il runtime ASP.NET, le dipendenze di sistema, i pacchetti NuGet non cambiati) vengono **riutilizzati** tra tutte le versioni dell'immagine.

```
Immagine v1:                    Immagine v2 (solo un fix in Program.cs):
┌──────────────────────┐        ┌──────────────────────┐
│ Layer 6: App code v1 │        │ Layer 6: App code v2 │  ← CAMBIATO (qualche KB)
├──────────────────────┤        ├──────────────────────┤
│ Layer 5: NuGet deps  │        │ Layer 5: NuGet deps  │  ← CONDIVISO (centinaia di MB)
├──────────────────────┤        ├──────────────────────┤
│ Layer 4: apt packages│        │ Layer 4: apt packages│  ← CONDIVISO
├──────────────────────┤        ├──────────────────────┤
│ Layer 3: ASP.NET 10  │        │ Layer 3: ASP.NET 10  │  ← CONDIVISO
├──────────────────────┤        ├──────────────────────┤
│ Layer 2: Debian base │        │ Layer 2: Debian base │  ← CONDIVISO
├──────────────────────┤        ├──────────────────────┤
│ Layer 1: scratch     │        │ Layer 1: scratch     │  ← CONDIVISO
└──────────────────────┘        └──────────────────────┘

Spazio occupato da v1: 300 MB   Spazio AGGIUNTIVO per v2: ~2 MB (solo layer 6)
                                Spazio TOTALE per entrambi: ~302 MB (non 600!)
```

### 2.2 Cosa significa in pratica

- **14 tag `dev-*` non occupano 14 × 300 MB**, ma circa 300 MB (layer base) + 13 × 2-5 MB (layer applicativi modificati) ≈ 330-360 MB totali.
- **Più tag = più metadati**, non necessariamente più spazio significativo.
- **Il layer dell'applicazione** (il codice compilato) è l'unico che cambia a ogni deploy ed è tipicamente 20-50 MB.
- **I layer di sistema** (runtime .NET, pacchetti apt, Debian base) non cambiano quasi mai tra versioni della stessa app.

### 2.3 Verifica reale sul registry CineBase

Al 2026-06-02, il nostro ACR `crcinebaseaca` (SKU Basic) riporta:

| Metrica | Valore |
|---|---|
| Storage usato | ~1.2 GB |
| Storage incluso (Basic) | 10 GB |
| Percentuale usata | 12% |
| Repository | 4 (`filmapi`, `cinebase-web`, `cinebase-seeder`, `cinebase-redirect`) |
| Tag totali | ~17 (tag timestamp `yyyyMMddHHmmss` + eventuali `latest` residui) |

Con diversi tag timestamp su `cinebase-web`, lo spazio effettivamente consumato è di circa 300-400 MB — non 4+ GB come si potrebbe pensare moltiplicando il numero di tag per la dimensione dell'immagine.

---

## 3. Prezzi ACR

### 3.1 SKU Basic (il nostro)

| Risorsa | Incluso | Extra |
|---|---|---|
| Storage | 10 GB | ~$0.10/GB/mese |
| Pull (download) | Illimitato | — |
| Push (upload) | Illimitato | — |
| Autenticazione | Admin + Entra ID | — |
| Retention policy | ❌ Non disponibile | Solo `acr purge` manuale |
| Geo-replicazione | ❌ | — |
| Rete privata | ❌ | — |

### 3.2 Costo mensile attuale

```
Storage usato:   1.2 GB
Soglia gratuita: 10 GB
Costo storage:   $0.00/mese
Costo SKU Basic: ~$0.17/ora ≈ $5/mese (primo registry)
                  ~$0.10/ora ≈ $3/mese (registry aggiuntivi, se presenti)
─────────────────────────────────
Costo totale:    ~€5-6/mese (solo SKU, storage gratuito)
```

Nota: il costo orario dello SKU Basic si paga indipendentemente dall'utilizzo. Lo storage si paga solo oltre i 10 GB.

### 3.3 Quando inizierebbe a costare di più

Con un'immagine media di ~300 MB (layer condivisi) e ~30 MB di layer applicativo per ogni nuovo tag, per saturare i 10 GB gratuiti servirebbero circa:

- **~30 immagini completamente diverse** (300 MB ciascuna, senza layer condivisi) → ~9 GB
- **~300 tag della stessa immagine** (~30 MB di layer nuovo per tag)

Nella pratica, con il nostro flusso di deploy attuale, siamo lontani anni dal saturare i 10 GB.

---

## 4. Best Practice Per La Retention Dei Tag

### 4.1 Principi generali

| Tag | Quanti tenerne | Per quanto | Perché |
|---|---|---|---|
| Timestamp `yyyyMMddHHmmss` | 3-5 | Rolling | Ogni deploy produce un tag univoco. Servono per rollback rapido se un deploy introduce un bug |
| `latest` | 0 | — | **Non più usato.** Il workflow corrente usa sempre tag timestamp; `latest` è un residuo dei primi deploy |

### 4.2 Perché non serve tenere tutto

1. **Rollback**: per tornare indietro bastano le ultime 3-5 versioni. Se un bug è stato introdotto 10 deploy fa, probabilmente è già stato notato e risolto.
2. **Audit**: la cronologia dei deploy è già tracciata nei commit Git e nei log delle container app ACA (`az containerapp revision list`).
3. **Spazio**: anche se la deduplicazione riduce l'impatto, accumulare decine di tag crea rumore nella lista e rallenta le operazioni di listing.
4. **Sicurezza**: immagini molto vecchie potrebbero contenere vulnerabilità note in pacchetti di sistema ormai patchati. Non vanno tenute in un registry attivo.

### 4.3 Strategia consigliata per CineBase

```
┌─────────────────────────────────────────────────────────┐
│  Tag da MANTENERE                                        │
│                                                          │
│  ✓ Ultimi 3-5 tag timestamp (per rollback)              │
│                                                          │
├─────────────────────────────────────────────────────────┤
│  Tag da ELIMINARE                                        │
│                                                          │
│  ✗ Tag timestamp più vecchi del quintultimo             │
│  ✗ Tag latest (non più in uso)                          │
│  ✗ Tag untagged (immagini senza tag, residui di build)  │
│                                                          │
└─────────────────────────────────────────────────────────┘
```

### 4.4 Quando attivare la pulizia

| Trigger | Azione |
|---|---|
| Storage > 5 GB (50%) | Pulizia manuale dei tag vecchi |
| Storage > 8 GB (80%) | Pulizia urgente + eventuale upgrade SKU |
| Dopo ogni 10 deploy | Revisione tag (opzionale, buona pratica) |
| Prima di un cambio di strategia di tagging | Pulizia completa dei tag vecchi |

---

## 5. Comandi Operativi

### 5.1 Ispezione

```powershell
$ACR = "crcinebaseaca"
$RG = "rg-cinebase-aca"

# Lista repository
az acr repository list --name $ACR --output table

# Lista tag per repository
az acr repository show-tags --name $ACR --repository cinebase-web --output table
az acr repository show-tags --name $ACR --repository filmapi --output table
az acr repository show-tags --name $ACR --repository cinebase-seeder --output table

# Spazio occupato
az acr show-usage --name $ACR --resource-group $RG --query "value[?name=='Size']" -o json

# Dettaglio manifest (layer e dimensioni per un tag specifico)
az acr manifest show --name $ACR --repository cinebase-web --tag latest
```

### 5.2 Eliminazione tag specifici

```powershell
# Eliminare un singolo tag
az acr repository delete --name $ACR --repository cinebase-web --tag 20260601161202 --yes

# Eliminare più tag insieme (PowerShell)
$oldTags = @("20260601161202", "20260601161908", "20260601170013")
foreach ($tag in $oldTags) {
    Write-Host "Eliminazione: cinebase-web:$tag"
    az acr repository delete --name $ACR --repository cinebase-web --tag $tag --yes
}
```

### 5.3 Eliminazione tramite `acr purge` (raccomandato per pulizie massicce)

Il comando `acr purge` gira come task ACR e permette di esprimere regole dichiarative:

```powershell
# ANTEPRIMA (--dry-run): mostra cosa verrebbe eliminato senza eliminare
az acr run --registry $ACR --cmd `
  "acr purge --filter 'cinebase-web:.*' --ago 30d --keep 5 --untagged --dry-run" `
  /dev/null

# ESECUZIONE REALE: elimina i tag più vecchi di 30 giorni, tenendo gli ultimi 5
az acr run --registry $ACR --cmd `
  "acr purge --filter 'cinebase-web:.*' --ago 30d --keep 5 --untagged" `
  /dev/null

# Pulizia di TUTTI i repository (mantieni ultimi 5 tag per ogni repo)
az acr run --registry $ACR --cmd `
  "acr purge --filter '.*:.*' --ago 30d --keep 5 --untagged" `
  /dev/null
```

**Spiegazione dei parametri `acr purge`:**

| Parametro | Significato |
|---|---|
| `--filter 'repo:regex'` | Filtra per repository e tag (regex sul nome del tag) |
| `--ago 30d` | Elimina i tag più vecchi di 30 giorni |
| `--keep 5` | Mantieni almeno gli ultimi 5 tag (per data di creazione) |
| `--untagged` | Elimina anche i manifest senza tag (residui di build) |
| `--dry-run` | Solo anteprima, non elimina nulla |

### 5.4 Pulizia completa (reset totale di un repository)

```powershell
# ELIMINA TUTTI i tag tranne gli ultimi 5 da cinebase-web
$allTags = az acr repository show-tags --name $ACR --repository cinebase-web --output tsv | Sort-Object -Descending
$toDelete = $allTags | Select-Object -Skip 5
foreach ($tag in $toDelete) {
    Write-Host "Eliminazione: cinebase-web:$tag"
    az acr repository delete --name $ACR --repository cinebase-web --tag $tag --yes
}
```

**⚠️ Attenzione**: questo comando è irreversibile. Eseguire solo se si è certi di non aver bisogno di rollback a versioni precedenti.

### 5.5 Script di pulizia automatizzato

```powershell
# Script riutilizzabile: mantiene ultimi N tag timestamp
param(
    [string]$AcrName = "crcinebaseaca",
    [string]$Repository = "cinebase-web",
    [int]$Keep = 5
)

$allTags = az acr repository show-tags --name $AcrName --repository $Repository --output tsv
# Filtra solo tag con pattern yyyyMMddHHmmss (14 cifre)
$timestampTags = $allTags | Where-Object { $_ -match '^\d{14}$' } | Sort-Object -Descending

if ($timestampTags.Count -le $Keep) {
    Write-Host "Solo $($timestampTags.Count) tag timestamp trovati. Nessuna pulizia necessaria (keep=$Keep)."
    return
}

$toDelete = $timestampTags | Select-Object -Skip $Keep
Write-Host "Repository: $Repository"
Write-Host "Tag timestamp totali: $($timestampTags.Count)"
Write-Host "Da mantenere: $Keep"
Write-Host "Da eliminare: $($toDelete.Count)"

foreach ($tag in $toDelete) {
    Write-Host "  Eliminazione: $Repository`:$tag"
    az acr repository delete --name $AcrName --repository $Repository --tag $tag --yes
}

Write-Host "Completato."
```

Uso:
```powershell
# Mantieni ultimi 5 tag su cinebase-web
.\cleanup-acr-tags.ps1 -Repository cinebase-web -Keep 5

# Dry-run (solo conteggio, non elimina)
.\cleanup-acr-tags.ps1 -Repository cinebase-web -Keep 999
```

---

## 6. Riepilogo

| Domanda | Risposta |
|---|---|
| Quanto costa tenere diversi tag timestamp? | ~€0 extra. I layer condivisi fanno sì che lo spazio aggiuntivo sia minimo. |
| Quanti tag servono per rollback? | 3-5 sono più che sufficienti. |
| Quando preoccuparsi dello storage? | Oltre i 5 GB (50% della quota Basic). |
| Qual è il comando per pulire? | `az acr run --registry crcinebaseaca --cmd "acr purge --filter 'cinebase-web:.*' --ago 30d --keep 5 --untagged" /dev/null` |
| La pulizia è urgente? | No. Siamo al 12% della quota con crescita lenta. |
| Serve fare l'upgrade a SKU Standard? | No. Basic basta finché restiamo sotto 10 GB e non ci serve geo-replicazione o retention policy automatica. |
| I tag `latest` vanno ancora usati? | No. Il workflow corrente usa sempre tag timestamp (`yyyyMMddHHmmss`). I `latest` residui possono essere eliminati. |

---

## 7. Riferimenti

- [ACR SKU e prezzi](https://azure.microsoft.com/en-us/pricing/details/container-registry/)
- [ACR purge command reference](https://learn.microsoft.com/en-us/azure/container-registry/container-registry-auto-purge)
- [Best practice ACR tag retention](https://learn.microsoft.com/en-us/azure/container-registry/container-registry-best-practices#repository-and-tag-management)
