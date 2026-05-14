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

function executeInlineScripts(container) {
  const scripts = container.querySelectorAll('script');
  scripts.forEach(script => {
    const newScript = document.createElement('script');
    newScript.textContent = script.textContent;
    script.parentNode.replaceChild(newScript, script);
  });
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

    container.innerHTML = html;
    executeInlineScripts(container);
  } catch (error) {
    console.error('Errore caricamento componente:', error);
  }
}

async function loadLayoutComponents() {
  const routeAllowed = await waitForRouteGuardIfNeeded();
  if (!routeAllowed) return;

  const navbarContainer = document.getElementById('navbar-container');
  const footerContainer = document.getElementById('footer-container');

  if (!navbarContainer && !footerContainer) return;

  const currentPath = (window.location.pathname || '/').toLowerCase();
  const currentRouteName = window.Routes?.resolveName?.(currentPath) || null;
  const landingRouteNames = new Set(['HOME', 'PROGRAMMAZIONE', 'FILM_DETAIL', 'CINEMA_LIST', 'CINEMA_DETAIL', 'ACCEDI', 'REGISTRATI', 'ACCOUNT', 'PRENOTAZIONE_POSTI', 'PRENOTAZIONE_PAGAMENTO', 'PRENOTAZIONE_ESITO', 'PASSWORD_DIMENTICATA', 'PASSWORD_REIMPOSTA', 'SOCIAL_CALLBACK', 'ACCOUNT_CANCELLAZIONE', 'PRIVACY', 'COOKIE', 'TERMINI']);
  const adminShellRouteNames = new Set(['ADMIN_FILMS', 'ADMIN_REGISTI', 'ADMIN_CINEMA', 'ADMIN_SHOWS', 'ADMIN_CATEGORIE', 'ADMIN_SALE', 'ADMIN_CREDITO', 'ADMIN_BIGLIETTI', 'ADMIN_UTENTI', 'ADMIN_RIMBORSI']);
  const isAdminShellPage = adminShellRouteNames.has(currentRouteName);
  if (isAdminShellPage) {
    document.dispatchEvent(new Event('components:loaded'));
    return;
  }
  const isLandingPage = currentPath === '/' || landingRouteNames.has(currentRouteName);
  const navbarPath = isLandingPage ? '/components/navbar-landing.html' : '/components/navbar-admin.html';
  const footerPath = isLandingPage ? '/components/footer-landing.html' : '/components/footer-admin.html';

  await Promise.all([
    loadComponent('navbar-container', navbarPath),
    loadComponent('footer-container', footerPath)
  ]);

  document.dispatchEvent(new Event('components:loaded'));

  // Load cookie notice banner on landing pages
  if (isLandingPage || isAdminShellPage) {
    var cookieBannerScript = document.createElement('script');
    cookieBannerScript.src = '/js/cookie-banner.js';
    document.body.appendChild(cookieBannerScript);
  }
}

document.addEventListener('DOMContentLoaded', loadLayoutComponents);
