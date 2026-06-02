// Contratto runtime API-first: backend diretto di default, edge rewrite solo se esplicitata.
const API_BASE_URL = window.CineBaseRuntime?.getApiBaseUrl?.() || window.CineBaseRuntimeConfig?.apiBaseUrl || '';

function buildApiRequestUrl(endpoint) {
  if (window.CineBaseRuntime?.buildApiUrl) {
    return window.CineBaseRuntime.buildApiUrl(endpoint);
  }

  const normalizedBaseUrl = typeof API_BASE_URL === 'string' ? API_BASE_URL.trim().replace(/\/$/, '') : '';
  if (normalizedBaseUrl) {
    const normalizedEndpoint = endpoint.startsWith('/') ? endpoint : `/${endpoint}`;
    return `${normalizedBaseUrl}${normalizedEndpoint}`;
  }

  throw new Error('CineBaseRuntimeConfig.apiBaseUrl non disponibile');
}

let isRefreshing = false;
let refreshSubscribers = [];

function subscribeTokenRefresh(callback) {
  refreshSubscribers.push(callback);
}

function onTokenRefreshed(token) {
  refreshSubscribers.forEach(callback => callback(token));
  refreshSubscribers = [];
}

function shouldIncludeCredentials(endpoint) {
  return /^\/auth\/(login|refresh|logout|external\/exchange|email-verification\/confirm|email-verification\/resend|forgot-password|reset-password)$/.test(endpoint || '');
}

function getAuthSafe() {
  return typeof window !== 'undefined' && window.Auth ? window.Auth : null;
}

async function waitForRouteGuard() {
  if (typeof window === 'undefined' || !window.RouteGuard || typeof window.RouteGuard.whenReady !== 'function') {
    return true;
  }

  try {
    return await window.RouteGuard.whenReady();
  } catch {
    return false;
  }
}

function normalizeRole(role) {
  if (role == null) return '';
  const value = String(role).trim().toLowerCase();
  if (value === '2' || value === 'admin') return 'admin';
  if (value === '1' || value === 'poweruser') return 'poweruser';
  if (value === '3' || value === 'cinemastaff') return 'cinemastaff';
  if (value === '0' || value === 'user') return 'user';
  return value;
}

function isAdminAreaPath(pathname) {
  const normalizedPath = (pathname || '').toLowerCase();
  const routeName = window.Routes?.resolveName?.(normalizedPath) || '';
  if (routeName.startsWith('ADMIN')) return true;

  const adminPaths = new Set([
    '/admin',
    '/admin/films',
    '/admin/registi',
    '/admin/cinema',
    '/admin/shows',
    '/admin/categorie',
    '/admin/sale',
    '/admin/credito/ricariche',
    '/admin/biglietti/validazione',
    '/admin/utenti',
    '/admin/rimborsi/revisioni'
  ]);
  return adminPaths.has(normalizedPath);
}

function getPagePermission(pathname) {
  if (window.RouteGuard?.getPermissionForPath) {
    return window.RouteGuard.getPermissionForPath(pathname);
  }

  const routeName = window.Routes?.resolveName?.(pathname || '');
  return routeName ? window.RouteGuard?.PAGE_PERMISSIONS?.[routeName] : null;
}

function enforceAdminAreaAccess() {
  const auth = getAuthSafe();
  if (!auth) return true;
  const pathname = (window.location.pathname || '').toLowerCase();
  if (!isAdminAreaPath(pathname)) return true;

  if (!auth.isLoggedIn()) {
    const redirectUrl = window.location.pathname + window.location.search;
    auth.redirectToLogin(redirectUrl);
    return false;
  }

  const role = normalizeRole(auth.getUserRole?.());
  const pagePermissions = getPagePermission(pathname);
  if (pagePermissions) {
    return pagePermissions.roles?.includes(role) === true;
  }

  if (role === 'admin' || role === 'poweruser') {
    return true;
  }

  const homePath = window.Routes?.getPath?.(window.Routes.NAMES.HOME) || '/';
  window.location.href = `${homePath}?forbidden=true`;
  return false;
}

async function parseSuccessfulResponse(response) {
  if (response.status === 204) return null;

  const contentType = response.headers.get('content-type') || '';
  if (contentType.includes('application/json')) {
    return response.json();
  }

  return response.text();
}

// Helper function per fetch con error handling e retry su 401
async function apiFetch(endpoint, options = {}) {
  const routeAllowed = await waitForRouteGuard();
  if (!routeAllowed) {
    throw { status: 403, message: 'Pagina non autorizzata' };
  }

  if (!enforceAdminAreaAccess()) {
    throw { status: 403, message: 'Non autorizzato ad accedere a questa pagina' };
  }

  const hasFormDataBody = typeof FormData !== 'undefined' && options.body instanceof FormData;
  const defaultOptions = {
    headers: hasFormDataBody
      ? {}
      : {
          'Content-Type': 'application/json'
        }
  };

  const auth = getAuthSafe();
  const accessToken = auth?.getAccessToken?.();
  if (accessToken) {
    defaultOptions.headers['Authorization'] = `Bearer ${accessToken}`;
  }

  const requestOptions = {
    ...defaultOptions,
    ...options,
    headers: {
      ...defaultOptions.headers,
      ...(options.headers || {})
    }
  };

  if (shouldIncludeCredentials(endpoint) && !Object.prototype.hasOwnProperty.call(requestOptions, 'credentials')) {
    requestOptions.credentials = 'include';
  }

  if (hasFormDataBody) {
    delete requestOptions.headers['Content-Type'];
    delete requestOptions.headers['content-type'];
  }

  let response;

  try {
    response = await fetch(buildApiRequestUrl(endpoint), requestOptions);
  } catch {
    throw {
      status: 0,
      message: 'Impossibile connettersi al server. Verifica che il servizio sia attivo.'
    };
  }

  if (response.status === 401 && !options._noRetry && auth) {

    if (isRefreshing) {
      return new Promise((resolve, reject) => {
        subscribeTokenRefresh(async (newToken) => {
          try {
            const retryOptions = {
              ...requestOptions,
              _noRetry: true,
              headers: {
                ...requestOptions.headers,
                Authorization: `Bearer ${newToken}`
              }
            };
            const retryResponse = await fetch(buildApiRequestUrl(endpoint), retryOptions);
            if (retryResponse.ok) {
              resolve(parseSuccessfulResponse(retryResponse));
            } else {
              throw { status: retryResponse.status, message: 'Richiesta fallita dopo refresh' };
            }
          } catch (err) {
            reject(err);
          }
        });
      });
    }

    isRefreshing = true;

    try {
      await auth.refreshAccessToken();
      const newToken = auth.getAccessToken();
      onTokenRefreshed(newToken);
      isRefreshing = false;

      const retryOptions = {
        ...requestOptions,
        _noRetry: true,
        headers: {
          ...requestOptions.headers,
          Authorization: `Bearer ${newToken}`
        }
      };
      const retryResponse = await fetch(buildApiRequestUrl(endpoint), retryOptions);

      if (retryResponse.ok) {
        return parseSuccessfulResponse(retryResponse);
      }

      throw { status: retryResponse.status, message: 'Richiesta fallita dopo refresh' };
    } catch (refreshError) {
      isRefreshing = false;
      auth.clearAuth();
      const redirectUrl = window.location.pathname + window.location.search;
      auth.redirectToLogin(redirectUrl);
      throw { status: 401, message: 'Sessione scaduta' };
    }
  }

  if (!response.ok) {
    const contentType = response.headers.get('content-type') || '';
    let message = 'Errore di rete';
    let errors;
    let errorBody = {};

    if (contentType.includes('application/json')) {
      const errorJson = await response.json().catch(() => null);
      if (errorJson) {
        if (typeof errorJson === 'string') {
          message = errorJson;
        } else {
          message = errorJson.error || errorJson.message || errorJson.title || message;
          errors = errorJson.errors;
          errorBody = errorJson;
        }
      }
    } else {
      const errorText = await response.text().catch(() => '');
      if (errorText) {
        message = errorText;
      }
    }

    throw { status: response.status, message, errors, body: errorBody };
  }

  if (response.status === 204) return null;

  const contentType = response.headers.get('content-type') || '';
  if (!contentType.includes('application/json')) {
    const bodyText = await response.text().catch(() => '');
    throw {
      status: 502,
      message: `Risposta non valida dal backend (${contentType || 'content-type assente'})`,
      details: bodyText.slice(0, 200)
    };
  }

  return response.json();
}

// API Object
const API = {
  // Registi
  getRegisti: (params = {}) => {
    const query = new URLSearchParams();

    if (params.page != null) query.set('page', String(params.page));
    if (params.pageSize != null) query.set('pageSize', String(params.pageSize));
    if (params.search) query.set('search', String(params.search));
    if (params.sort) query.set('sort', String(params.sort));
    if (params.filmStato) query.set('filmStato', String(params.filmStato));

    const queryString = query.toString();
    return apiFetch(`/registi${queryString ? `?${queryString}` : ''}`);
  },
  getRegista: (id) => apiFetch(`/registi/${id}`),
  createRegista: (data) => apiFetch('/registi', { 
    method: 'POST', 
    body: JSON.stringify(data) 
  }),
  updateRegista: (id, data) => apiFetch(`/registi/${id}`, { 
    method: 'PUT', 
    body: JSON.stringify(data) 
  }),
  deleteRegista: (id) => apiFetch(`/registi/${id}`, { method: 'DELETE' }),
  getRegistaFilms: (id) => apiFetch(`/registi/${id}/films`),
  
  // Film
  getFilms: (params = {}) => {
    const query = new URLSearchParams();

    if (params.page != null) query.set('page', String(params.page));
    if (params.pageSize != null) query.set('pageSize', String(params.pageSize));
    if (params.search) query.set('search', String(params.search));
    if (params.stato) query.set('stato', String(params.stato));

    const queryString = query.toString();
    return apiFetch(`/films${queryString ? `?${queryString}` : ''}`);
  },
  getFilm: (id) => apiFetch(`/films/${id}`),
  getFilmShowCount: (id) => apiFetch(`/films/${id}/show-count`),
  createFilm: (data) => apiFetch('/films', { 
    method: 'POST', 
    body: JSON.stringify(data) 
  }),
  updateFilm: (id, data) => apiFetch(`/films/${id}`, { 
    method: 'PUT', 
    body: JSON.stringify(data) 
  }),
deleteFilm: (id) => apiFetch(`/films/${id}`, { method: 'DELETE' }),

  uploadCover: async (file) => {
    const formData = new FormData();
    formData.append('file', file);
    return apiFetch('/media/covers', {
      method: 'POST',
      body: formData
    });
  },

  // TMDB Import
  searchTmdb: (query) => apiFetch(`/tmdb/search?query=${encodeURIComponent(query)}`),
  getTmdbMovie: (tmdbId) => apiFetch(`/tmdb/movie/${tmdbId}`),
  importTmdb: (tmdbId) => apiFetch(`/tmdb/import/${tmdbId}`, { method: 'POST' }),

    // Cinema
  getCinemas: (params = {}) => {
    const query = new URLSearchParams();

    if (params.page != null) query.set('page', String(params.page));
    if (params.pageSize != null) query.set('pageSize', String(params.pageSize));
    if (params.search) query.set('search', String(params.search));

    const queryString = query.toString();
    return apiFetch(`/cinemas${queryString ? `?${queryString}` : ''}`);
  },
  getCinema: (id) => apiFetch(`/cinemas/${id}`),
  createCinema: (data) => apiFetch('/cinemas', { 
    method: 'POST', 
    body: JSON.stringify(data) 
  }),
  updateCinema: (id, data) => apiFetch(`/cinemas/${id}`, { 
    method: 'PUT', 
    body: JSON.stringify(data) 
  }),
  deleteCinema: (id) => apiFetch(`/cinemas/${id}`, { method: 'DELETE' }),
  
  // Profilo
  getProfilo: () => apiFetch('/profilo'),
  updateProfilo: (data) => apiFetch('/profilo', {
    method: 'PUT',
    body: JSON.stringify(data)
  }),

  // Categorie
  getCategorie: () => apiFetch('/categorie'),
  getCategoria: (id) => apiFetch(`/categorie/${id}`),
  createCategoria: (data) => apiFetch('/categorie', {
    method: 'POST',
    body: JSON.stringify(data)
  }),
  updateCategoria: (id, data) => apiFetch(`/categorie/${id}`, {
    method: 'PUT',
    body: JSON.stringify(data)
  }),
  deleteCategoria: (id) => apiFetch(`/categorie/${id}`, { method: 'DELETE' }),

  // Auth esterni
  getExternalProviders: () => apiFetch('/auth/external/providers'),
  exchangeExternalCode: (code, deviceId) => apiFetch('/auth/external/exchange', {
    method: 'POST',
    body: JSON.stringify({ code, deviceId })
  }),

  // Legal acceptance
  acceptLegalDocuments: () => apiFetch('/auth/me/legal-acceptance', {
    method: 'POST'
  }),

  // Admin Utenti (v2 paginato)
  getUtenti: (params = {}) => {
    const query = new URLSearchParams();
    if (params.page != null) query.set('page', String(params.page));
    if (params.pageSize != null) query.set('pageSize', String(params.pageSize));
    if (params.search) query.set('search', String(params.search));
    if (params.role != null && params.role !== '') query.set('role', String(params.role));
    const queryString = query.toString();
    return apiFetch(`/admin/utenti${queryString ? `?${queryString}` : ''}`);
  },
  getAdminAssignableRoles: () => apiFetch('/admin/utenti/roles'),
  createAdminInvite: (data) => apiFetch('/admin/utenti/inviti', {
    method: 'POST',
    body: JSON.stringify(data)
  }),
  sendPasswordSetup: (userId) => apiFetch(`/admin/utenti/${userId}/password-setup`, {
    method: 'POST'
  }),
  updateRuolo: (id, data) => apiFetch(`/admin/utenti/${id}/ruolo`, {
    method: 'PUT',
    body: JSON.stringify(data)
  }),
  getUserSecurity: (userId) => apiFetch(`/admin/utenti/${userId}/security`),

  // GDPR / Account deletion & data export
  exportMyData: () => apiFetch('/auth/me/export', { method: 'POST' }),
  requestAccountDeletion: () => apiFetch('/auth/me/delete/request', { method: 'POST' }),
  confirmAccountDeletion: (token) => apiFetch('/auth/me/delete/confirm', {
    method: 'POST',
    body: JSON.stringify({ token })
  }),
  adminDeleteUser: (userId) => apiFetch(`/admin/utenti/${userId}`, { method: 'DELETE' }),
  adminExportUserData: (userId) => apiFetch(`/admin/utenti/${userId}/export`, { method: 'POST' }),
  adminDisableUser: (userId) => apiFetch(`/admin/utenti/${userId}/disable`, { method: 'POST' }),
  adminEnableUser: (userId) => apiFetch(`/admin/utenti/${userId}/enable`, { method: 'POST' }),

  // Programmazione v2 (film-centric)
  getProgrammazioneFilms: (params = {}) => {
    const query = new URLSearchParams();
    if (params.tab) query.set('tab', params.tab);
    if (params.search) query.set('search', params.search);
    if (params.categoriaId) query.set('categoriaId', String(params.categoriaId));
    if (params.cinemaId) query.set('cinemaId', String(params.cinemaId));
    if (params.page != null) query.set('page', String(params.page));
    if (params.pageSize != null) query.set('pageSize', String(params.pageSize));
    const queryString = query.toString();
    return apiFetch(`/programmazione/films${queryString ? `?${queryString}` : ''}`);
  },
  getProgrammazioneCinemas: (params = {}) => {
    const query = new URLSearchParams();
    if (params.lat != null) query.set('lat', String(params.lat));
    if (params.lng != null) query.set('lng', String(params.lng));
    const queryString = query.toString();
    return apiFetch(`/programmazione/cinemas${queryString ? `?${queryString}` : ''}`);
  },
  getCinemaPreferito: () => apiFetch('/profilo/cinema-preferito'),
  setCinemaPreferito: (cinemaId) => {
    if (cinemaId == null) {
      return apiFetch('/profilo/cinema-preferito', { method: 'PUT' });
    }
    return apiFetch(`/profilo/cinema-preferito/${cinemaId}`, { method: 'PUT' });
  },

  // Scheda film
  getFilmScheda: (filmId, cinemaId) => {
    const query = cinemaId ? `?cinemaId=${cinemaId}` : '';
    return apiFetch(`/films/${filmId}/scheda${query}`);
  },

  // My cinemas - lista cinema
  getMyCinemas: (params = {}) => {
    const query = new URLSearchParams();
    if (params.lat != null) query.set('lat', String(params.lat));
    if (params.lng != null) query.set('lng', String(params.lng));
    const queryString = query.toString();
    return apiFetch(`/my-cinemas${queryString ? `?${queryString}` : ''}`);
  },

  // My cinemas - programmazione giornaliera cinema
  getCinemaSchedule: (cinemaId, date) => {
    const query = date ? `?date=${date}` : '';
    return apiFetch(`/my-cinemas/${cinemaId}/schedule${query}`);
  },

  // Checkout - Seat map
  getSeatMap: (showId) => apiFetch(`/checkout/shows/${showId}/seat-map`),

  // Checkout - Hold posti
  createHold: (showId, salaPostoIds) => apiFetch('/checkout/holds', {
    method: 'POST',
    body: JSON.stringify({ showId, salaPostoIds })
  }),

  // Checkout - Refresh hold (keep-alive)
  refreshHold: (holdToken) => apiFetch(`/checkout/holds/${encodeURIComponent(holdToken)}/refresh`, {
    method: 'POST'
  }),

  // Checkout - Release hold
  releaseHold: (holdToken) => apiFetch(`/checkout/holds/${encodeURIComponent(holdToken)}`, {
    method: 'DELETE'
  }),

  // Checkout - Crea ordine pendente
  createOrdine: (holdToken, idempotencyKey) => {
    const headers = {};
    if (idempotencyKey) headers['Idempotency-Key'] = idempotencyKey;
    return apiFetch('/checkout/orders', {
      method: 'POST',
      headers,
      body: JSON.stringify({ holdToken, idempotencyKey: idempotencyKey || undefined })
    });
  },

  // Checkout - Lista ordini utente
  getOrdini: () => apiFetch('/checkout/orders'),

  // Checkout - Dettaglio ordine
  getOrdine: (orderId) => apiFetch(`/checkout/orders/${orderId}`),

  // Checkout - Paga ordine
  payOrdine: (orderId, metodoPagamento, importoCreditoRichiesto, idempotencyKey) => {
    const headers = {};
    if (idempotencyKey) headers['Idempotency-Key'] = idempotencyKey;
    return apiFetch(`/checkout/orders/${orderId}/pay`, {
      method: 'POST',
      headers,
      body: JSON.stringify({
        metodoPagamento,
        importoCreditoRichiesto: importoCreditoRichiesto || null,
        idempotencyKey: idempotencyKey || undefined
      })
    });
  },

  // Checkout - Annulla ordine pendente
  cancelOrdine: (orderId) => apiFetch(`/checkout/orders/${orderId}/cancel`, {
    method: 'POST'
  }),

  // Checkout - Crea sessione Stripe Checkout hosted
  createStripeCheckoutSession: (orderId, payload, idempotencyKey) => {
    const headers = {};
    if (idempotencyKey) headers['Idempotency-Key'] = idempotencyKey;
    return apiFetch(`/checkout/orders/${orderId}/stripe-checkout-session`, {
      method: 'POST',
      headers,
      body: JSON.stringify(payload || {})
    });
  },

  // Checkout - Stato checkout hosted
  getCheckoutStatus: (orderId) => apiFetch(`/checkout/orders/${orderId}/checkout-status`),

  // Checkout - Riconcilia sessione Stripe
  reconcileCheckoutSession: (orderId) => apiFetch(`/checkout/orders/${orderId}/reconcile-checkout-session`, {
    method: 'POST'
  }),

  // Frontend runtime config
  getFrontendConfig: () => apiFetch('/config/frontend'),

  // Checkout - Download PDF ordine
  getOrdinePdf: async (orderId) => {
    const auth = getAuthSafe();
    const accessToken = auth?.getAccessToken?.();
    const response = await fetch(buildApiRequestUrl(`/checkout/orders/${orderId}/pdf`), {
      headers: {
        'Authorization': `Bearer ${accessToken}`
      }
    });
    if (!response.ok) throw { status: response.status, message: 'Errore download PDF' };
    return response.blob();
  },

  // Checkout - Lista biglietti utente
  getBiglietti: () => apiFetch('/checkout/tickets'),

  // Checkout - Dettaglio biglietto
  getBiglietto: (ticketId) => apiFetch(`/checkout/tickets/${ticketId}`),

  // Credito - Saldo e movimenti
  getCreditoMe: () => apiFetch('/credito/me'),

  // Sale (admin)
  getSale: (cinemaId) => apiFetch(`/cinemas/${cinemaId}/sale`),
  getSala: (salaId) => apiFetch(`/sale/${salaId}`),
  createSala: (cinemaId, data) => apiFetch(`/cinemas/${cinemaId}/sale`, {
    method: 'POST',
    body: JSON.stringify(data)
  }),
  updateSala: (salaId, data) => apiFetch(`/sale/${salaId}`, {
    method: 'PUT',
    body: JSON.stringify(data)
  }),
  deleteSala: (salaId) => apiFetch(`/sale/${salaId}`, { method: 'DELETE' }),
  getSalaPosti: (salaId) => apiFetch(`/sale/${salaId}/posti`),
  saveSalaPosti: (salaId, data) => apiFetch(`/sale/${salaId}/posti`, {
    method: 'PUT',
    body: JSON.stringify(data)
  }),
  getSalaShowCount: (salaId) => apiFetch(`/sale/${salaId}/show-count`),

  // Shows (admin)
  getShows: (params = {}) => {
    const query = new URLSearchParams();
    if (params.page != null) query.set('page', String(params.page));
    if (params.pageSize != null) query.set('pageSize', String(params.pageSize));
    if (params.cinemaId) query.set('cinemaId', String(params.cinemaId));
    if (params.salaId) query.set('salaId', String(params.salaId));
    if (params.filmId) query.set('filmId', String(params.filmId));
    if (params.dateFrom) query.set('dateFrom', params.dateFrom);
    if (params.dateTo) query.set('dateTo', params.dateTo);
    if (params.includeHidden) query.set('includeHidden', 'true');
    const queryString = query.toString();
    return apiFetch(`/shows${queryString ? `?${queryString}` : ''}`);
  },
  getShow: (id, params = {}) => {
    const query = new URLSearchParams();
    if (params.includeHidden) query.set('includeHidden', 'true');
    const queryString = query.toString();
    return apiFetch(`/shows/${id}${queryString ? `?${queryString}` : ''}`);
  },
  createShow: (data) => apiFetch('/shows', {
    method: 'POST',
    body: JSON.stringify(data)
  }),
  updateShow: (id, data) => apiFetch(`/shows/${id}`, {
    method: 'PUT',
    body: JSON.stringify(data)
  }),
  deleteShow: (id) => apiFetch(`/shows/${id}`, { method: 'DELETE' }),
  getShowsOccupancy: (salaId, from, to) => {
    const query = new URLSearchParams();
    query.set('salaId', String(salaId));
    query.set('from', from.toISOString());
    query.set('to', to.toISOString());
    return apiFetch(`/shows/occupancy?${query.toString()}`);
  },
  planBatchShows: (data) => apiFetch('/shows/batch', {
    method: 'POST',
    body: JSON.stringify(data)
  }),

  // Credito Admin
  getUserByEmail: (email) => apiFetch(`/admin/credito/users?email=${encodeURIComponent(email)}`),
  getRicariche: (email) => {
    const query = email ? `?email=${encodeURIComponent(email)}` : '';
    return apiFetch(`/admin/credito/ricariche${query}`);
  },
  ricaricaCredito: (data) => apiFetch('/admin/credito/ricariche', {
    method: 'POST',
    body: JSON.stringify(data)
  }),

  // Validazione Biglietti
  lookupTicket: (code, cinemaId) => {
    const query = cinemaId ? `?cinemaId=${encodeURIComponent(cinemaId)}` : '';
    return apiFetch(`/admin/tickets/validate/${encodeURIComponent(code)}${query}`);
  },
  validateTicket: (data) => apiFetch('/admin/tickets/validate', {
    method: 'POST',
    body: JSON.stringify(data)
  }),

  // Staff operational cinemas
  getOperationalCinemas: () => apiFetch('/staff/me/cinemas'),

  // Admin user cinema assignments
  getUserCinemaAssignments: (userId) => apiFetch(`/admin/utenti/${userId}/cinema-assignments`),
  updateUserCinemaAssignments: (userId, data) => apiFetch(`/admin/utenti/${userId}/cinema-assignments`, {
    method: 'PUT',
    body: JSON.stringify(data)
  }),

  // Show cancellation
  getCancellationPreview: (showId) => apiFetch(`/shows/${showId}/cancellation-preview`),
  cancelShow: (showId, data) => apiFetch(`/shows/${showId}/cancel`, {
    method: 'POST',
    body: JSON.stringify(data)
  }),
  getCancellation: (id) => apiFetch(`/show-cancellations/${id}`),
  processRefunds: (id) => apiFetch(`/show-cancellations/${id}/refunds/process`, { method: 'POST' }),
  retryFailedRefunds: (id) => apiFetch(`/show-cancellations/${id}/refunds/retry`, { method: 'POST' }),
  retryFailedEmails: (id) => apiFetch(`/show-cancellations/${id}/emails/retry`, { method: 'POST' }),
  getManualReviews: (params) => {
    const clean = {};
    for (const [k, v] of Object.entries(params || {})) {
      if (v !== undefined && v !== null && v !== '') clean[k] = v;
    }
    return apiFetch(`/show-cancellations/manual-reviews?${new URLSearchParams(clean).toString()}`);
  },
  resolveManualReview: (id, data) => apiFetch(`/show-cancellations/manual-reviews/${id}/resolve`, {
    method: 'POST',
    body: JSON.stringify(data)
  }),

  // Platform Settings
  getSettings: () => apiFetch('/admin/settings'),
  updateSettings: (data) => apiFetch('/admin/settings', {
    method: 'PUT',
    body: JSON.stringify(data)
  }),

  // Dashboard Revenue Stats
  getRevenueSummary: (cinemaId) => {
    const query = cinemaId ? `?cinemaId=${encodeURIComponent(cinemaId)}` : '';
    return apiFetch(`/admin/dashboard/revenue-summary${query}`);
  },
  getRevenueTrend: (cinemaId, granularity) => {
    const params = new URLSearchParams();
    if (cinemaId) params.set('cinemaId', String(cinemaId));
    if (granularity) params.set('granularity', granularity);
    const query = params.toString();
    return apiFetch(`/admin/dashboard/revenue-trend${query ? '?' + query : ''}`);
  },
  getTopFilms: (cinemaId, period) => {
    const params = new URLSearchParams();
    if (cinemaId) params.set('cinemaId', String(cinemaId));
    if (period) params.set('period', period);
    const query = params.toString();
    return apiFetch(`/admin/dashboard/top-films${query ? '?' + query : ''}`);
  }
};
