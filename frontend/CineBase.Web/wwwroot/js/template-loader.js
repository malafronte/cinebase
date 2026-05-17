const templateCache = {};

async function waitForRouteGuardIfNeeded() {
  if (typeof window === 'undefined' || !window.RouteGuard || typeof window.RouteGuard.whenReady !== 'function') {
    return true;
  }

  try {
    return await window.RouteGuard.whenReady();
  } catch {
    return false;
  }
}

function createSafeComponentFragment(html) {
  const template = document.createElement('template');
  template.innerHTML = html;

  template.content.querySelectorAll('script').forEach((script) => {
    script.remove();
  });

  template.content.querySelectorAll('*').forEach((element) => {
    Array.from(element.attributes).forEach((attribute) => {
      if (/^on/i.test(attribute.name)) {
        element.removeAttribute(attribute.name);
      }
    });
  });

  return template.content;
}

async function loadComponent(elementId, componentPath) {
  const container = document.getElementById(elementId);
  if (!container) return;

  try {
    let html = templateCache[componentPath];

    if (!html) {
      const response = await fetch(componentPath);
      if (!response.ok) throw new Error(`Errore caricamento ${componentPath}`);
      html = await response.text();
      templateCache[componentPath] = html;
    }

    container.replaceChildren(createSafeComponentFragment(html));
  } catch (error) {
    console.error('Errore caricamento componente:', error);
  }
}

function loadCookieBanner() {
  if (!document.body || document.querySelector('script[data-cookie-banner-loader="true"]')) {
    return;
  }

  const cookieBannerScript = document.createElement('script');
  cookieBannerScript.src = '/js/cookie-banner.js';
  cookieBannerScript.dataset.cookieBannerLoader = 'true';
  document.body.appendChild(cookieBannerScript);
}

async function loadLayoutComponents() {
  const routeAllowed = await waitForRouteGuardIfNeeded();
  if (!routeAllowed) return;

  const currentPath = (window.location.pathname || '/').toLowerCase();
  const currentRouteName = window.Routes?.resolveName?.(currentPath) || null;
  const landingRouteNames = new Set(['HOME', 'PROGRAMMAZIONE', 'FILM_DETAIL', 'CINEMA_LIST', 'CINEMA_DETAIL', 'ACCEDI', 'REGISTRATI', 'ACCOUNT', 'PRENOTAZIONE_POSTI', 'PRENOTAZIONE_PAGAMENTO', 'PRENOTAZIONE_ESITO', 'PASSWORD_DIMENTICATA', 'PASSWORD_REIMPOSTA', 'SOCIAL_CALLBACK', 'ACCOUNT_CANCELLAZIONE', 'PRIVACY', 'COOKIE', 'TERMINI']);
  const adminShellRouteNames = new Set(['ADMIN', 'ADMIN_FILMS', 'ADMIN_REGISTI', 'ADMIN_CINEMA', 'ADMIN_SHOWS', 'ADMIN_CATEGORIE', 'ADMIN_SALE', 'ADMIN_CREDITO', 'ADMIN_BIGLIETTI', 'ADMIN_UTENTI', 'ADMIN_RIMBORSI']);
  const isAdminShellPage = adminShellRouteNames.has(currentRouteName);
  if (isAdminShellPage) {
    loadCookieBanner();
    document.dispatchEvent(new Event('components:loaded'));
    return;
  }

  const navbarContainer = document.getElementById('navbar-container');
  const footerContainer = document.getElementById('footer-container');
  if (!navbarContainer && !footerContainer) return;

  const isLandingPage = currentPath === '/' || landingRouteNames.has(currentRouteName);
  if (!isLandingPage) {
    document.dispatchEvent(new Event('components:loaded'));
    return;
  }

  await Promise.all([
    loadComponent('navbar-container', '/components/navbar-landing.html'),
    loadComponent('footer-container', '/components/footer-landing.html')
  ]);

  document.dispatchEvent(new Event('components:loaded'));

  // Load cookie notice banner on landing/admin pages
  loadCookieBanner();
}

document.addEventListener('DOMContentLoaded', loadLayoutComponents);
