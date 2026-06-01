# CineBase - Variabili di provisioning infrastruttura Azure (FASE 8)
#
# UTILIZZO:
#   1. Copia questo file come "00-variables.ps1"
#   2. Personalizza i valori sottostanti
#   3. Esegui: .\infra\azure\aca\01-provision-infra.ps1
#
# NOTA: questo file .example è committato e contiene valori di esempio.
#       Il file 00-variables.ps1 NON va committato (è già in .gitignore).

# =============================================================================
# RESOURCE GROUP
# =============================================================================
$RESOURCE_GROUP = "rg-cinebase-aca"
$LOCATION       = "italynorth"

# =============================================================================
# AZURE CONTAINER REGISTRY (ACR)
# =============================================================================
# Deve essere globalmente univoco, solo caratteri alfanumerici minuscoli.
# Se il nome è già in uso, lo script aggiunge un suffisso numerico automatico.
$ACR_NAME = "crcinebaseaca"
$ACR_SKU  = "Basic"

# Credenziali admin ACR per pull immagini (ottenute da az acr credential show)
# Lasciare vuote: lo script 01-provision-infra.ps1 le ottiene e salva in 00-variables.ps1.
$ACR_USERNAME = ""
$ACR_PASSWORD_SECRET = ""

# =============================================================================
# LOG ANALYTICS WORKSPACE
# =============================================================================
$LOG_ANALYTICS_WORKSPACE_NAME = "log-cinebase-aca"

# =============================================================================
# AZURE CONTAINER APPS ENVIRONMENT
# =============================================================================
$ACA_ENV_NAME = "cae-cinebase"
# Se $true, l'ambiente ACA viene creato con un IP dedicato e load balancer dedicato.
# Per ambienti di sviluppo il default $false (shared IP) è sufficiente e costa meno.
$ACA_ENV_DEDICATED = $false

# =============================================================================
# STORAGE ACCOUNT E FILE SHARES
# =============================================================================
# Deve essere globalmente univoco, solo caratteri alfanumerici minuscoli, 3-24 caratteri.
$STORAGE_ACCOUNT_NAME = "stcinebaseaca"
$STORAGE_SKU          = "Standard_LRS"

# File share per persistenza MariaDB (quota in GB)
$SHARE_MARIADB_DATA_QUOTA = 5

# File share per upload media/covers (quota in GB)
$SHARE_MEDIA_UPLOADS_QUOTA = 5

# =============================================================================
# MANAGED IDENTITY
# =============================================================================
$MANAGED_IDENTITY_NAME = "id-cinebase-aca"

# =============================================================================
# TAG IMMAGINI DOCKER
# =============================================================================
# Il tag con cui buildare e pushare le immagini su ACR.
# Consigliato: usare il git short hash per tracciabilità.
$IMAGE_TAG = "latest"

# =============================================================================
# MARIADB CREDENZIALI (FASE 9)
# =============================================================================
# Lasciare vuote per farle generare automaticamente da 10-deploy-mariadb.ps1.
# Dopo il deploy, lo script le salva in 00-variables.ps1.
$MARIADB_ROOT_PASSWORD = ""
$MARIADB_USER_PASSWORD = ""

# =============================================================================
# FILMAPI E SEEDER CREDENZIALI (FASE 10)
# =============================================================================
# Generate automaticamente da 20-deploy-filmapi.ps1.
# Dopo il deploy, lo script le salva in 00-variables.ps1.
$JWT_SECRET = ""
$ADMIN_SEED_PASSWORD = ""

# =============================================================================
# SMTP (FASE 12 - Aruba noreply@cinebase.it, porta 465 SslOnConnect)
# =============================================================================
# Lasciare vuoti per default (backend parte senza inviare email reali).
# In FASE 12 valorizzare con credenziali SMTP Aruba.
$SMTP_HOST = ""
$SMTP_PORT = "465"
$SMTP_USER = "noreply@cinebase.it"
$SMTP_PASSWORD_SECRET = ""
$SMTP_FROM_EMAIL = "noreply@cinebase.it"
$SMTP_REQUIRE_AUTH = "true"
$SMTP_SECURE_SOCKET_OPTIONS = "SslOnConnect"

# =============================================================================
# SEED (FASE 10)
# =============================================================================
# "snapshot" = offline (default, non richiede token TMDB)
# "live"     = da TMDB (richiede TMDB_BEARER_TOKEN)
$SEED_SOURCE_MODE = "snapshot"

# =============================================================================
# CLEANUP (FASE 12)
# =============================================================================
$HOLD_CLEANUP_INTERVAL_MINUTES = "5"
$PENDING_ORDER_MAX_AGE_MINUTES = "30"

# =============================================================================
# URL PUBBLICHE (popolate in FASE 11 con il frontend deployato)
# =============================================================================
# URL base del frontend (usata per link email, redirect, CORS)
$FRONTEND_PUBLIC_BASE_URL = ""
# Origini CORS consentite (separate da virgola)
$CORS_ALLOWED_ORIGINS = ""

# =============================================================================
# FRONTEND (FASE 11 - valori popolati dal deploy)
# =============================================================================
# API_BASE_URL e MEDIA_BASE_URL puntano al backend.
# Popolati automaticamente da 40-deploy-frontend.ps1.
$API_BASE_URL = ""
$MEDIA_BASE_URL = ""

# =============================================================================
# OAUTH - GOOGLE (FASE 12)
# =============================================================================
# Client ID vuoto = provider nascosto. Valorizzare in FASE 12.
$GOOGLE_OAUTH_CLIENT_ID = ""
# Secret: "placeholder" minimo per ACA (non accetta vuoti)
$GOOGLE_OAUTH_SECRET = "placeholder"
# Redirect URI: https://api.cinebase.it/auth/external/google/callback (prod) o http://localhost:5000/auth/external/google/callback (locale)
$GOOGLE_OAUTH_REDIRECT_URI = ""

# =============================================================================
# OAUTH - MICROSOFT (FASE 12)
# =============================================================================
# Client ID vuoto = provider nascosto. Valorizzare in FASE 12.
$MICROSOFT_OAUTH_CLIENT_ID = ""
# Secret: "placeholder" minimo per ACA
$MICROSOFT_OAUTH_SECRET = "placeholder"
# Redirect URI: https://api.cinebase.it/auth/external/microsoft/callback (prod) o http://localhost:5000/auth/external/microsoft/callback (locale)
$MICROSOFT_OAUTH_REDIRECT_URI = ""
$MICROSOFT_AUTHORITY = ""

# =============================================================================
# STRIPE (placeholder - FASE 12)
# =============================================================================
$STRIPE_PUBLISHABLE_API_KEY = "placeholder"
$STRIPE_SECRET_API_KEY = "placeholder"
$STRIPE_WEBHOOK_SECRET = "placeholder"

# =============================================================================
# TMDB (opzionale - solo per seed "live")
# =============================================================================
$TMDB_BEARER_TOKEN = "placeholder"
