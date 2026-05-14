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
    ADMIN_RIMBORSI: 'ADMIN_RIMBORSI'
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

  // Legacy .html paths mapped to canonical route names
  var LEGACY_TO_NAME = {};
  LEGACY_TO_NAME['/index.html'] = N.HOME;
  LEGACY_TO_NAME['/programmazione.html'] = N.PROGRAMMAZIONE;
  LEGACY_TO_NAME['/scheda-film.html'] = N.FILM_DETAIL;
  LEGACY_TO_NAME['/my-cinemas.html'] = N.CINEMA_LIST;
  LEGACY_TO_NAME['/privacy.html'] = N.PRIVACY;
  LEGACY_TO_NAME['/cookie.html'] = N.COOKIE;
  LEGACY_TO_NAME['/termini-condizioni.html'] = N.TERMINI;
  LEGACY_TO_NAME['/login.html'] = N.ACCEDI;
  LEGACY_TO_NAME['/registrazione.html'] = N.REGISTRATI;
  LEGACY_TO_NAME['/recupera-password.html'] = N.PASSWORD_DIMENTICATA;
  LEGACY_TO_NAME['/reimposta-password.html'] = N.PASSWORD_REIMPOSTA;
  LEGACY_TO_NAME['/social-login-complete.html'] = N.SOCIAL_CALLBACK;
  LEGACY_TO_NAME['/conferma-cancellazione.html'] = N.ACCOUNT_CANCELLAZIONE;
  LEGACY_TO_NAME['/profilo.html'] = N.ACCOUNT;
  LEGACY_TO_NAME['/acquista.html'] = N.PRENOTAZIONE_POSTI;
  LEGACY_TO_NAME['/pagamento.html'] = N.PRENOTAZIONE_PAGAMENTO;
  LEGACY_TO_NAME['/esito-acquisto.html'] = N.PRENOTAZIONE_ESITO;
  LEGACY_TO_NAME['/dashboard.html'] = N.ADMIN;
  LEGACY_TO_NAME['/films.html'] = N.ADMIN_FILMS;
  LEGACY_TO_NAME['/registi.html'] = N.ADMIN_REGISTI;
  LEGACY_TO_NAME['/cinemas.html'] = N.ADMIN_CINEMA;
  LEGACY_TO_NAME['/shows.html'] = N.ADMIN_SHOWS;
  LEGACY_TO_NAME['/categorie.html'] = N.ADMIN_CATEGORIE;
  LEGACY_TO_NAME['/sale.html'] = N.ADMIN_SALE;
  LEGACY_TO_NAME['/ricarica-credito.html'] = N.ADMIN_CREDITO;
  LEGACY_TO_NAME['/validazione-biglietti.html'] = N.ADMIN_BIGLIETTI;
  LEGACY_TO_NAME['/utenti.html'] = N.ADMIN_UTENTI;
  LEGACY_TO_NAME['/refund-review.html'] = N.ADMIN_RIMBORSI;

  // Name to legacy path (reverse map; for first-occurrence names)
  var NAME_TO_LEGACY = {};
  for (var legacyPath in LEGACY_TO_NAME) {
    if (LEGACY_TO_NAME.hasOwnProperty(legacyPath)) {
      var name = LEGACY_TO_NAME[legacyPath];
      if (!NAME_TO_LEGACY[name]) {
        NAME_TO_LEGACY[name] = legacyPath;
      }
    }
  }

  function normalizePathname(pathname) {
    var key = (pathname || '/').toLowerCase();
    if (key.length > 1 && key.endsWith('/')) key = key.slice(0, -1);
    return key;
  }

  function resolveDynamicName(pathname) {
    if (pathname === '/film' || /^\/film\/[^/]+$/.test(pathname)) return N.FILM_DETAIL;
    if (/^\/cinema\/[^/]+$/.test(pathname)) return N.CINEMA_DETAIL;
    if (pathname === '/prenotazione/posti' || /^\/prenotazione\/posti\/[^/]+$/.test(pathname)) return N.PRENOTAZIONE_POSTI;
    if (pathname === '/prenotazione/pagamento' || /^\/prenotazione\/pagamento\/[^/]+$/.test(pathname)) return N.PRENOTAZIONE_PAGAMENTO;
    if (pathname === '/prenotazione/esito' || /^\/prenotazione\/esito\/[^/]+$/.test(pathname)) return N.PRENOTAZIONE_ESITO;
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
    var match = key.match(/^\/film(?:\/([^/]+))?$/);
    if (match) return { name: N.FILM_DETAIL, params: { id: extractIdSegment(match[1]) } };

    match = key.match(/^\/cinema\/([^/]+)$/);
    if (match) return { name: N.CINEMA_DETAIL, params: { id: extractIdSegment(match[1]) } };

    match = key.match(/^\/prenotazione\/posti(?:\/([^/]+))?$/);
    if (match) return { name: N.PRENOTAZIONE_POSTI, params: { showId: extractIdSegment(match[1]) } };

    match = key.match(/^\/prenotazione\/pagamento(?:\/([^/]+))?$/);
    if (match) return { name: N.PRENOTAZIONE_PAGAMENTO, params: { orderId: extractIdSegment(match[1]) } };

    match = key.match(/^\/prenotazione\/esito(?:\/([^/]+))?$/);
    if (match) return { name: N.PRENOTAZIONE_ESITO, params: { orderId: extractIdSegment(match[1]) } };

    return { name: resolveName(key), params: {} };
  }

  function takeQueryParam(query, names) {
    var normalizedNames = names.map(function (name) { return name.toLowerCase(); });
    var found = null;

    query.forEach(function (value, key) {
      if (found != null) return;
      if (normalizedNames.indexOf(String(key).toLowerCase()) !== -1) {
        found = { key: key, value: value };
      }
    });

    if (found) {
      query.delete(found.key);
      return found.value;
    }

    return null;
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

  function buildUrl(name, params, queryParams, hash) {
    var path = getPath(name, params) || '/';
    var withQuery = appendQuery(path, queryParams);
    if (!hash) return withQuery;
    return withQuery + (String(hash).charAt(0) === '#' ? hash : '#' + hash);
  }

  function toCanonicalUrl(value) {
    if (!isValidInternalPath(value)) return null;

    var url;
    try {
      url = new URL(value, 'https://cinebase.local');
    } catch (e) {
      return null;
    }

    var pathname = normalizePathname(url.pathname);
    var name = resolveName(pathname);
    if (!name) return value;

    var query = new URLSearchParams(url.search);
    var params = getParams(pathname).params || {};

    if (name === N.FILM_DETAIL) {
      var filmId = params.id || takeQueryParam(query, ['id']);
      if (filmId) params.id = filmId;
    } else if (name === N.CINEMA_DETAIL || (name === N.CINEMA_LIST && pathname === '/my-cinemas.html')) {
      var cinemaId = params.id || takeQueryParam(query, ['IdCinema', 'id']);
      if (cinemaId) params.id = cinemaId;
      if (params.id) name = N.CINEMA_DETAIL;
    } else if (name === N.PRENOTAZIONE_POSTI) {
      var showId = params.showId || takeQueryParam(query, ['showId']);
      if (showId) params.showId = showId;
    } else if (name === N.PRENOTAZIONE_PAGAMENTO || name === N.PRENOTAZIONE_ESITO) {
      var orderId = params.orderId || takeQueryParam(query, ['orderId']);
      if (orderId) params.orderId = orderId;
    }

    var canonicalPath = getPath(name, params);
    if (!canonicalPath || canonicalPath.indexOf(':') !== -1) {
      canonicalPath = CANONICAL[name] && CANONICAL[name].indexOf(':') === -1 ? CANONICAL[name] : pathname;
    }

    return appendQuery(canonicalPath + (url.hash || ''), query);
  }

  // Resolve any pathname (legacy or canonical) to a route name
  function resolveName(pathname) {
    if (!pathname) return null;
    var key = normalizePathname(pathname);
    if (key === '/') return N.HOME;
    if (LEGACY_TO_NAME[key]) return LEGACY_TO_NAME[key];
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
    var path = CANONICAL[name] || NAME_TO_LEGACY[name];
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
    if (!params) return path;
    for (var key in params) {
      if (params.hasOwnProperty(key)) {
        path = path.replace(':' + key, encodeURIComponent(params[key]));
      }
    }
    path = path.replace(/-:slug\b/g, '');
    return path;
  }

  // Legacy path set (for fast .has() checks)
  function makeLegacySet() {
    var s = new Set();
    for (var p in LEGACY_TO_NAME) {
      if (LEGACY_TO_NAME.hasOwnProperty(p)) s.add(p);
    }
    return s;
  }

  var LEGACY_PATHS = makeLegacySet();

  // Valid redirect check: internal relative path only
  function isValidInternalPath(path) {
    if (!path || typeof path !== 'string') return false;
    var trimmed = path.trim();
    if (trimmed.indexOf('/') !== 0) return false;
    if (trimmed.indexOf('//') === 0) return false;
    if (trimmed.indexOf(':') !== -1 && trimmed.indexOf(':') < 5) return false;
    return true;
  }

  return {
    NAMES: N,
    CANONICAL: CANONICAL,
    LEGACY_TO_NAME: LEGACY_TO_NAME,
    LEGACY_PATHS: LEGACY_PATHS,
    resolveName: resolveName,
    getParams: getParams,
    getPath: getPath,
    getCanonical: getCanonical,
    appendQuery: appendQuery,
    buildUrl: buildUrl,
    toCanonicalUrl: toCanonicalUrl,
    isValidInternalPath: isValidInternalPath
  };
})();

if (typeof window !== 'undefined') {
  window.Routes = Routes;
}
