var RouteGuard = (function () {
  var PAGE_PERMISSIONS = {
    '/index.html': { roles: ['anonimo', 'user', 'cinemastaff', 'poweruser', 'admin'], authRequired: false },
    '/programmazione.html': { roles: ['anonimo', 'user', 'cinemastaff', 'poweruser', 'admin'], authRequired: false },
    '/scheda-film.html': { roles: ['anonimo', 'user', 'cinemastaff', 'poweruser', 'admin'], authRequired: false },
    '/my-cinemas.html': { roles: ['anonimo', 'user', 'cinemastaff', 'poweruser', 'admin'], authRequired: false },
    '/login.html': { roles: ['anonimo'], authRequired: false, anonymousOnly: true },
    '/registrazione.html': { roles: ['anonimo'], authRequired: false, anonymousOnly: true },
    '/dashboard.html': { roles: ['cinemastaff', 'poweruser', 'admin'], authRequired: true },
    '/films.html': { roles: ['poweruser', 'admin'], authRequired: true },
    '/registi.html': { roles: ['poweruser', 'admin'], authRequired: true },
    '/cinemas.html': { roles: ['admin'], authRequired: true },
    '/shows.html': { roles: ['cinemastaff', 'poweruser', 'admin'], authRequired: true },
    '/categorie.html': { roles: ['poweruser', 'admin'], authRequired: true },
    '/sale.html': { roles: ['poweruser', 'admin'], authRequired: true },
    '/ricarica-credito.html': { roles: ['cinemastaff', 'poweruser', 'admin'], authRequired: true },
    '/validazione-biglietti.html': { roles: ['cinemastaff', 'poweruser', 'admin'], authRequired: true },
    '/utenti.html': { roles: ['admin'], authRequired: true },
    '/refund-review.html': { roles: ['poweruser', 'admin'], authRequired: true },
    '/profilo.html': { roles: ['user', 'cinemastaff', 'poweruser', 'admin'], authRequired: true },
    '/acquista.html': { roles: ['user', 'cinemastaff', 'poweruser', 'admin'], authRequired: true },
    '/pagamento.html': { roles: ['user', 'cinemastaff', 'poweruser', 'admin'], authRequired: true },
    '/esito-acquisto.html': { roles: ['user', 'cinemastaff', 'poweruser', 'admin'], authRequired: true },
    '/recupera-password.html': { roles: ['anonimo', 'user', 'cinemastaff', 'poweruser', 'admin'], authRequired: false },
    '/reimposta-password.html': { roles: ['anonimo', 'user', 'cinemastaff', 'poweruser', 'admin'], authRequired: false },
    '/social-login-complete.html': { roles: ['anonimo', 'user', 'cinemastaff', 'poweruser', 'admin'], authRequired: false },
    '/conferma-cancellazione.html': { roles: ['anonimo', 'user', 'cinemastaff', 'poweruser', 'admin'], authRequired: false },
    '/privacy.html': { roles: ['anonimo', 'user', 'cinemastaff', 'poweruser', 'admin'], authRequired: false },
    '/cookie.html': { roles: ['anonimo', 'user', 'cinemastaff', 'poweruser', 'admin'], authRequired: false },
    '/termini-condizioni.html': { roles: ['anonimo', 'user', 'cinemastaff', 'poweruser', 'admin'], authRequired: false }
  };

  var ROUTE_NAME_TO_PERMISSION_PATH = {
    HOME: '/index.html',
    PROGRAMMAZIONE: '/programmazione.html',
    FILM_DETAIL: '/scheda-film.html',
    CINEMA_LIST: '/my-cinemas.html',
    CINEMA_DETAIL: '/my-cinemas.html',
    PRIVACY: '/privacy.html',
    COOKIE: '/cookie.html',
    TERMINI: '/termini-condizioni.html',
    ACCEDI: '/login.html',
    REGISTRATI: '/registrazione.html',
    PASSWORD_DIMENTICATA: '/recupera-password.html',
    PASSWORD_REIMPOSTA: '/reimposta-password.html',
    SOCIAL_CALLBACK: '/social-login-complete.html',
    ACCOUNT_CANCELLAZIONE: '/conferma-cancellazione.html',
    ACCOUNT: '/profilo.html',
    PRENOTAZIONE_POSTI: '/acquista.html',
    PRENOTAZIONE_PAGAMENTO: '/pagamento.html',
    PRENOTAZIONE_ESITO: '/esito-acquisto.html',
    ADMIN: '/dashboard.html',
    ADMIN_FILMS: '/films.html',
    ADMIN_REGISTI: '/registi.html',
    ADMIN_CINEMA: '/cinemas.html',
    ADMIN_SHOWS: '/shows.html',
    ADMIN_CATEGORIE: '/categorie.html',
    ADMIN_SALE: '/sale.html',
    ADMIN_CREDITO: '/ricarica-credito.html',
    ADMIN_BIGLIETTI: '/validazione-biglietti.html',
    ADMIN_UTENTI: '/utenti.html',
    ADMIN_RIMBORSI: '/refund-review.html'
  };

  var ACCESS_TOKEN_KEY = 'cb_access_token';
  var REFRESH_TOKEN_KEY = 'cb_refresh_token';
  var AUTH_READY_EVENT = 'auth:ready';
  var guardState = {
    initialized: false,
    resolved: false,
    allowed: false,
    permission: null
  };
  var readyResolver = null;
  var readyPromise = new Promise(function (resolve) {
    readyResolver = resolve;
  });

  function normalizeRole(role) {
    if (role == null) return 'anonimo';
    var value = String(role).trim().toLowerCase();
    if (value === '2' || value === 'admin') return 'admin';
    if (value === '1' || value === 'poweruser') return 'poweruser';
    if (value === '3' || value === 'cinemastaff') return 'cinemastaff';
    if (value === '0' || value === 'user') return 'user';
    return 'anonimo';
  }

  function parseJwt(token) {
    try {
      var parts = token.split('.');
      if (parts.length < 2) return null;
      var base64 = parts[1].replace(/-/g, '+').replace(/_/g, '/');
      var jsonPayload = decodeURIComponent(
        atob(base64)
          .split('')
          .map(function (c) { return '%' + ('00' + c.charCodeAt(0).toString(16)).slice(-2); })
          .join('')
      );
      return JSON.parse(jsonPayload);
    } catch (e) {
      return null;
    }
  }

  function getAccessToken() {
    try {
      return localStorage.getItem(ACCESS_TOKEN_KEY);
    } catch (e) {
      return null;
    }
  }

  function getRefreshToken() {
    try {
      return localStorage.getItem(REFRESH_TOKEN_KEY);
    } catch (e) {
      return null;
    }
  }

  function getAuthSafe() {
    if (typeof window === 'undefined') return null;
    return window.Auth || null;
  }

  function ensurePendingStyle() {
    if (typeof document === 'undefined') return;
    if (document.getElementById('route-guard-pending-style')) return;

    var style = document.createElement('style');
    style.id = 'route-guard-pending-style';
    style.textContent = '' +
      '@keyframes routeGuardSpin{to{transform:rotate(360deg)}}' +
      'html[data-route-guard-pending="true"]{background:var(--route-guard-surface,#0f172a)}' +
      'html[data-route-guard-pending="true"] body{visibility:hidden}' +
      'html[data-route-guard-pending="true"]::before{' +
      'content:"";position:fixed;left:50%;top:50%;width:2.5rem;height:2.5rem;' +
      'margin-left:-1.25rem;margin-top:-1.25rem;border-radius:9999px;' +
      'border:3px solid rgba(148,163,184,.35);border-top-color:#d4af37;' +
      'animation:routeGuardSpin .8s linear infinite;z-index:2147483647}' +
      '@media (prefers-color-scheme: light){html[data-route-guard-pending="true"]{background:var(--route-guard-surface,#f8fafc)}}';

    (document.head || document.documentElement).appendChild(style);
  }

  function setPending(isPending) {
    if (typeof document === 'undefined' || !document.documentElement) return;

    if (isPending) {
      ensurePendingStyle();
      document.documentElement.setAttribute('data-route-guard-pending', 'true');
      return;
    }

    document.documentElement.removeAttribute('data-route-guard-pending');
  }

  function getCurrentPathname() {
    if (typeof window === 'undefined' || !window.location) return '/';
    return (window.location.pathname || '/').toLowerCase();
  }

  function getPermissionForRouteName(routeName) {
    var legacyPath = ROUTE_NAME_TO_PERMISSION_PATH[routeName];
    return legacyPath ? PAGE_PERMISSIONS[legacyPath] || null : null;
  }

  function getPermissionForPath(pathname) {
    var pageKey = (pathname || '/').toLowerCase();
    var directPermission = PAGE_PERMISSIONS[pageKey];
    if (directPermission) return directPermission;

    if (typeof Routes !== 'undefined' && Routes && typeof Routes.resolveName === 'function') {
      return getPermissionForRouteName(Routes.resolveName(pageKey));
    }

    return null;
  }

  function getCurrentPermission() {
    return getPermissionForPath(getCurrentPathname());
  }

  function isGuardedPermission(permission) {
    return !!permission && (permission.authRequired || permission.anonymousOnly);
  }

  function resolveGuard(allowed) {
    if (guardState.resolved) return guardState.allowed;

    guardState.resolved = true;
    guardState.allowed = !!allowed;

    if (guardState.allowed) {
      setPending(false);
    }

    if (readyResolver) {
      readyResolver(guardState.allowed);
      readyResolver = null;
    }

    if (typeof document !== 'undefined') {
      document.dispatchEvent(new Event(guardState.allowed ? 'routeguard:authorized' : 'routeguard:blocked'));
      document.dispatchEvent(new Event('routeguard:resolved'));
    }

    return guardState.allowed;
  }

  function whenAuthReady(timeoutMs) {
    var auth = getAuthSafe();
    if (auth) return Promise.resolve(auth);

    return new Promise(function (resolve) {
      var settled = false;
      var timeoutId = null;

      function finish(value) {
        if (settled) return;
        settled = true;
        if (timeoutId != null) {
          window.clearTimeout(timeoutId);
        }
        if (typeof document !== 'undefined') {
          document.removeEventListener(AUTH_READY_EVENT, onAuthReady);
        }
        resolve(value);
      }

      function onAuthReady() {
        finish(getAuthSafe());
      }

      if (typeof document !== 'undefined') {
        document.addEventListener(AUTH_READY_EVENT, onAuthReady, { once: true });
      }

      timeoutId = window.setTimeout(function () {
        finish(getAuthSafe());
      }, timeoutMs || 1500);
    });
  }

  async function tryProactiveRefresh() {
    var auth = getAuthSafe();
    if (!auth || typeof auth.refreshAccessToken !== 'function') return false;
    if (!getRefreshToken()) return false;

    try {
      await auth.refreshAccessToken();
      return true;
    } catch (e) {
      return false;
    }
  }

  function isTokenValid() {
    var token = getAccessToken();
    if (!token) return false;
    var payload = parseJwt(token);
    if (!payload) return false;
    return payload.exp > Math.ceil(Date.now() / 1000);
  }

  function getRoleFromToken() {
    var token = getAccessToken();
    if (!token) return null;
    var payload = parseJwt(token);
    if (!payload) return null;
    return payload.role || null;
  }

  function getDefaultLandingPath(role) {
    var R = (typeof Routes !== 'undefined') ? Routes : null;
    return role === 'cinemastaff' || role === 'poweruser' || role === 'admin'
      ? (R ? R.getPath(R.NAMES.ADMIN) : '/dashboard.html')
      : (R ? R.getPath(R.NAMES.HOME) : '/index.html');
  }

  async function ensureAuthReadyForRefresh(permission) {
    if (!isGuardedPermission(permission)) return;
    if (isTokenValid()) return;
    if (!getRefreshToken()) return;
    if (getAuthSafe()) return;

    await whenAuthReady(1500);
  }

  async function check() {
    var pathname = window.location.pathname;
    var permission = guardState.permission || getPermissionForPath(pathname);
    if (!permission) return resolveGuard(true);

    await ensureAuthReadyForRefresh(permission);

    var isLoggedIn = isTokenValid();
    if (!isLoggedIn) {
      var refreshed = await tryProactiveRefresh();
      if (refreshed) {
        isLoggedIn = isTokenValid();
      }
    }

    var role = normalizeRole(isLoggedIn ? getRoleFromToken() : null);

    if (permission.anonymousOnly && isLoggedIn) {
      var params = new URLSearchParams(window.location.search);
      var redirect = params.get('redirect');
      if (redirect && redirect.indexOf('/') === 0 && redirect.indexOf('//') !== 0) {
        resolveGuard(false);
        window.location.replace(redirect);
      } else {
        resolveGuard(false);
        window.location.replace(getDefaultLandingPath(role));
      }
      return false;
    }

    if (permission.authRequired && !isLoggedIn) {
      var redirectUrl = pathname + window.location.search;
      resolveGuard(false);
      var loginP = (typeof Routes !== 'undefined') ? Routes.getPath(Routes.NAMES.ACCEDI) : '/login.html';
      window.location.replace(loginP + '?redirect=' + encodeURIComponent(redirectUrl));
      return false;
    }

    if (!permission.roles.includes(role)) {
      resolveGuard(false);
      var homeP = (typeof Routes !== 'undefined') ? Routes.getPath(Routes.NAMES.HOME) : '/index.html';
      window.location.replace(homeP + '?forbidden=true');
      return false;
    }

    resolveGuard(true);
    return true;
  }

  function init() {
    if (guardState.initialized) return readyPromise;

    guardState.initialized = true;
    guardState.permission = getCurrentPermission();

    if (isGuardedPermission(guardState.permission)) {
      setPending(true);
    }

    Promise.resolve()
      .then(check)
      .catch(function () {
        resolveGuard(false);
        setPending(false);
      });

    return readyPromise;
  }

  init();

  return {
    check: check,
    normalizeRole: normalizeRole,
    PAGE_PERMISSIONS: PAGE_PERMISSIONS,
    getPermissionForPath: getPermissionForPath,
    whenReady: function () { return readyPromise; },
    isPending: function () { return !guardState.resolved; }
  };
})();

if (typeof window !== 'undefined') {
  window.RouteGuard = RouteGuard;
}
