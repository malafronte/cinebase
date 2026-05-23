var Routes = (function () {
  'use strict';

  // Canonical route names (source of truth for the entire app)
  var N = {
    HOME: 'HOME',
    PROGRAMMAZIONE: 'PROGRAMMAZIONE',
    FILM_DETAIL: 'FILM_DETAIL',
    CINEMA_LIST: 'CINEMA_LIST',
    CINEMA_DETAIL: 'CINEMA_DETAIL',
    PRIVACY: 'PRIVACY',
    COOKIE: 'COOKIE',
    TERMINI: 'TERMINI',
    ACCEDI: 'ACCEDI',
    REGISTRATI: 'REGISTRATI',
    ACCOUNT_VERIFICA_EMAIL: 'ACCOUNT_VERIFICA_EMAIL',
    PASSWORD_DIMENTICATA: 'PASSWORD_DIMENTICATA',
    PASSWORD_REIMPOSTA: 'PASSWORD_REIMPOSTA',
    SOCIAL_CALLBACK: 'SOCIAL_CALLBACK',
    ACCOUNT_CANCELLAZIONE: 'ACCOUNT_CANCELLAZIONE',
    ACCOUNT: 'ACCOUNT',
    PRENOTAZIONE_POSTI: 'PRENOTAZIONE_POSTI',
    PRENOTAZIONE_PAGAMENTO: 'PRENOTAZIONE_PAGAMENTO',
    PRENOTAZIONE_ESITO: 'PRENOTAZIONE_ESITO',
    ADMIN: 'ADMIN',
    ADMIN_FILMS: 'ADMIN_FILMS',
    ADMIN_REGISTI: 'ADMIN_REGISTI',
    ADMIN_CINEMA: 'ADMIN_CINEMA',
    ADMIN_SHOWS: 'ADMIN_SHOWS',
    ADMIN_CATEGORIE: 'ADMIN_CATEGORIE',
    ADMIN_SALE: 'ADMIN_SALE',
    ADMIN_CREDITO: 'ADMIN_CREDITO',
    ADMIN_BIGLIETTI: 'ADMIN_BIGLIETTI',
    ADMIN_UTENTI: 'ADMIN_UTENTI',
    ADMIN_RIMBORSI: 'ADMIN_RIMBORSI',
    ADMIN_SETTINGS: 'ADMIN_SETTINGS'
  };

  // Canonical URL patterns used by clean frontend routes
  var CANONICAL = {};
  CANONICAL[N.HOME] = '/';
  CANONICAL[N.PROGRAMMAZIONE] = '/programmazione';
  CANONICAL[N.FILM_DETAIL] = '/film/:id-:slug';
  CANONICAL[N.CINEMA_LIST] = '/cinema';
  CANONICAL[N.CINEMA_DETAIL] = '/cinema/:id-:slug';
  CANONICAL[N.PRIVACY] = '/privacy';
  CANONICAL[N.COOKIE] = '/cookie';
  CANONICAL[N.TERMINI] = '/termini-e-condizioni';
  CANONICAL[N.ACCEDI] = '/accedi';
  CANONICAL[N.REGISTRATI] = '/registrati';
  CANONICAL[N.ACCOUNT_VERIFICA_EMAIL] = '/account/verifica-email';
  CANONICAL[N.PASSWORD_DIMENTICATA] = '/password/dimenticata';
  CANONICAL[N.PASSWORD_REIMPOSTA] = '/password/reimposta';
  CANONICAL[N.SOCIAL_CALLBACK] = '/accesso/social/callback';
  CANONICAL[N.ACCOUNT_CANCELLAZIONE] = '/account/cancellazione/conferma';
  CANONICAL[N.ACCOUNT] = '/account';
  CANONICAL[N.PRENOTAZIONE_POSTI] = '/prenotazione/posti/:showId';
  CANONICAL[N.PRENOTAZIONE_PAGAMENTO] = '/prenotazione/pagamento/:orderId';
  CANONICAL[N.PRENOTAZIONE_ESITO] = '/prenotazione/esito/:orderId';
  CANONICAL[N.ADMIN] = '/admin';
  CANONICAL[N.ADMIN_FILMS] = '/admin/films';
  CANONICAL[N.ADMIN_REGISTI] = '/admin/registi';
  CANONICAL[N.ADMIN_CINEMA] = '/admin/cinema';
  CANONICAL[N.ADMIN_SHOWS] = '/admin/shows';
  CANONICAL[N.ADMIN_CATEGORIE] = '/admin/categorie';
  CANONICAL[N.ADMIN_SALE] = '/admin/sale';
  CANONICAL[N.ADMIN_CREDITO] = '/admin/credito/ricariche';
  CANONICAL[N.ADMIN_BIGLIETTI] = '/admin/biglietti/validazione';
  CANONICAL[N.ADMIN_UTENTI] = '/admin/utenti';
  CANONICAL[N.ADMIN_RIMBORSI] = '/admin/rimborsi/revisioni';
  CANONICAL[N.ADMIN_SETTINGS] = '/admin/settings';

  function normalizePathname(pathname) {
    var key = (pathname || '/').toLowerCase();
    if (key.length > 1 && key.endsWith('/')) key = key.slice(0, -1);
    return key;
  }

  function toSlug(value) {
    var normalized = String(value || '')
      .normalize('NFD')
      .replace(/[\u0300-\u036f]/g, '')
      .toLowerCase()
      .replace(/[^a-z0-9]+/g, '-')
      .replace(/^-+|-+$/g, '');

    return normalized || 'dettaglio';
  }

  function resolveDynamicName(pathname) {
    if (/^\/film\/[^/]+$/.test(pathname)) return N.FILM_DETAIL;
    if (/^\/cinema\/[^/]+$/.test(pathname)) return N.CINEMA_DETAIL;
    if (/^\/prenotazione\/posti\/[^/]+$/.test(pathname)) return N.PRENOTAZIONE_POSTI;
    if (/^\/prenotazione\/pagamento\/[^/]+$/.test(pathname)) return N.PRENOTAZIONE_PAGAMENTO;
    if (/^\/prenotazione\/esito\/[^/]+$/.test(pathname)) return N.PRENOTAZIONE_ESITO;
    return null;
  }

  function extractIdSegment(segment) {
    if (!segment) return null;
    var decoded = segment;
    try {
      decoded = decodeURIComponent(segment);
    } catch (e) {
      decoded = segment;
    }
    var match = decoded.match(/^(\d+)/);
    return match ? match[1] : decoded;
  }

  function getParams(pathname) {
    var key = normalizePathname(pathname);
    var match = key.match(/^\/film\/([^/]+)$/);
    if (match) return { name: N.FILM_DETAIL, params: { id: extractIdSegment(match[1]) } };

    match = key.match(/^\/cinema\/([^/]+)$/);
    if (match) return { name: N.CINEMA_DETAIL, params: { id: extractIdSegment(match[1]) } };

    match = key.match(/^\/prenotazione\/posti\/([^/]+)$/);
    if (match) return { name: N.PRENOTAZIONE_POSTI, params: { showId: extractIdSegment(match[1]) } };

    match = key.match(/^\/prenotazione\/pagamento\/([^/]+)$/);
    if (match) return { name: N.PRENOTAZIONE_PAGAMENTO, params: { orderId: extractIdSegment(match[1]) } };

    match = key.match(/^\/prenotazione\/esito\/([^/]+)$/);
    if (match) return { name: N.PRENOTAZIONE_ESITO, params: { orderId: extractIdSegment(match[1]) } };

    return { name: resolveName(key), params: {} };
  }

  function appendQuery(path, queryParams) {
    if (!queryParams) return path;

    var hash = '';
    var base = path || '/';
    var hashIndex = base.indexOf('#');
    if (hashIndex !== -1) {
      hash = base.slice(hashIndex);
      base = base.slice(0, hashIndex);
    }

    var queryIndex = base.indexOf('?');
    var query = new URLSearchParams(queryIndex === -1 ? '' : base.slice(queryIndex + 1));
    var pathname = queryIndex === -1 ? base : base.slice(0, queryIndex);

    if (queryParams instanceof URLSearchParams) {
      queryParams.forEach(function (value, key) {
        if (value != null && value !== '') query.set(key, value);
      });
    } else {
      for (var key in queryParams) {
        if (!queryParams.hasOwnProperty(key)) continue;
        var value = queryParams[key];
        if (value == null || value === '') continue;
        if (Array.isArray(value)) {
          query.delete(key);
          value.forEach(function (item) {
            if (item != null && item !== '') query.append(key, item);
          });
        } else {
          query.set(key, value);
        }
      }
    }

    var queryString = query.toString();
    return pathname + (queryString ? '?' + queryString : '') + hash;
  }

  // Resolve any canonical pathname to a route name
  function resolveName(pathname) {
    if (!pathname) return null;
    var key = normalizePathname(pathname);
    if (key === '/') return N.HOME;
    var dynamicName = resolveDynamicName(key);
    if (dynamicName) return dynamicName;
    for (var name in CANONICAL) {
      if (CANONICAL.hasOwnProperty(name) && CANONICAL[name] === key) {
        return name;
      }
    }
    return null;
  }

  // Get the current active path for a route (canonical after clean routing cutover)
  function getPath(name, params) {
    var path = CANONICAL[name];
    if (!path) return null;
    return applyParams(path, params);
  }

  // Get canonical path pattern (for future/SEO use)
  function getCanonical(name, params) {
    var path = CANONICAL[name];
    if (!path) return null;
    return applyParams(path, params);
  }

  function applyParams(path, params) {
    var resolvedParams = params ? Object.assign({}, params) : {};

    if (path.indexOf(':slug') !== -1 && !resolvedParams.slug) {
      var slugSource = resolvedParams.title || resolvedParams.name || resolvedParams.nome || resolvedParams.titolo;
      var derivedSlug = toSlug(slugSource);
      if (derivedSlug) {
        resolvedParams.slug = derivedSlug;
      }
    }

    for (var key in resolvedParams) {
      if (resolvedParams.hasOwnProperty(key)) {
        path = path.replace(':' + key, encodeURIComponent(resolvedParams[key]));
      }
    }

    path = path.replace(/-:slug\b/g, '');
    return path;
  }

  // Valid redirect check: internal relative path only
  function isValidInternalPath(path) {
    if (!path || typeof path !== 'string') return false;
    var trimmed = path.trim();
    if (trimmed.indexOf('/') !== 0) return false;
    if (trimmed.indexOf('//') === 0) return false;
    if (trimmed.indexOf(':') !== -1 && trimmed.indexOf(':') < 5) return false;

    try {
      var url = new URL(trimmed, 'https://cinebase.local');
      return !/\.html$/i.test(url.pathname);
    } catch (e) {
      return false;
    }
  }

  return {
    NAMES: N,
    resolveName: resolveName,
    getParams: getParams,
    getPath: getPath,
    getCanonical: getCanonical,
    appendQuery: appendQuery,
    isValidInternalPath: isValidInternalPath,
    toSlug: toSlug
  };
})();

if (typeof window !== 'undefined') {
  window.Routes = Routes;
}
