const componentCache = {};

function createElement(tagName, className, textContent) {
  const element = document.createElement(tagName);
  if (className) element.className = className;
  if (textContent != null) element.textContent = String(textContent);
  return element;
}

function appendChildren(element, ...children) {
  element.append(...children.filter(Boolean));
  return element;
}

function createIcon(className) {
  return createElement('i', className);
}

function createLink(href, className, textContent, id) {
  const link = createElement('a', className, textContent);
  link.href = href;
  if (id) link.id = id;
  return link;
}

function createButton(className, id, textContent) {
  const button = createElement('button', className, textContent);
  button.type = 'button';
  if (id) button.id = id;
  return button;
}

function createListItem(child) {
  const item = document.createElement('li');
  if (child) item.appendChild(child);
  return item;
}

function createNavbarLandingComponent() {
  const nav = createElement('nav', 'sticky top-0 z-50 glass-panel ambient-shadow-sm border-b border-brand-outline-variant/20');
  const container = createElement('div', 'container mx-auto px-4 h-20 flex items-center justify-between');

  const logo = createElement('a', 'text-2xl font-bold text-brand-gold tracking-tight flex items-center gap-2');
  logo.href = '/';
  appendChildren(
    logo,
    createElement('span', 'text-3xl', '\uD83C\uDFAC'),
    document.createTextNode('CineBase')
  );

  const desktopLinks = createElement('div', 'hidden md:flex items-center gap-4');
  const selectedCinema = createElement('div', 'hidden items-center gap-2 px-3 py-1.5 rounded-full bg-brand-surface-container border border-brand-outline-variant/20');
  selectedCinema.id = 'navbar-cinema-display';
  const selectedCinemaName = createElement('span', 'text-sm font-medium text-brand-on-surface max-w-32 truncate');
  selectedCinemaName.id = 'navbar-selected-cinema';
  appendChildren(selectedCinema, createIcon('fa-solid fa-location-dot text-brand-gold text-sm'), selectedCinemaName);

  const themeToggle = createButton('theme-toggle-btn');
  themeToggle.dataset.themeToggle = 'true';
  themeToggle.title = 'Cambia tema';
  appendChildren(
    themeToggle,
    createIcon('fa-solid fa-moon theme-toggle-icon-moon text-lg'),
    createIcon('fa-solid fa-sun theme-toggle-icon-sun text-lg hidden')
  );

  const userMenuToggle = createElement('button', 'flex items-center gap-2 text-brand-on-surface hover:text-brand-gold transition-colors');
  userMenuToggle.id = 'user-menu-toggle';
  appendChildren(
    userMenuToggle,
    (() => {
      const name = createElement('span', 'font-semibold text-sm');
      name.id = 'user-name';
      return name;
    })(),
    (() => {
      const badge = createElement('span', 'hidden text-xs px-1.5 py-0.5 rounded-full font-semibold');
      badge.id = 'user-role-badge';
      return badge;
    })(),
    createIcon('fa-solid fa-chevron-down text-xs')
  );

  const userMenu = createElement('div', 'hidden absolute right-0 mt-2 w-48 bg-brand-surface-container rounded-xl shadow-lg border border-brand-outline-variant/20 py-2');
  userMenu.id = 'user-menu';
  const profileLink = createElement('a', 'block px-4 py-2 text-brand-on-surface hover:text-brand-gold hover:bg-brand-surface-container-high');
  profileLink.href = '/account';
  appendChildren(profileLink, createIcon('fa-solid fa-user mr-2'), document.createTextNode('Profilo'));
  const ticketsLink = createElement('a', 'block px-4 py-2 text-brand-on-surface hover:text-brand-gold hover:bg-brand-surface-container-high');
  ticketsLink.href = '/account#tickets-section';
  appendChildren(ticketsLink, createIcon('fa-solid fa-ticket mr-2'), document.createTextNode('Biglietti'));
  const logoutBtn = createButton('nav-menu-danger w-full text-left px-4 py-2', 'logout-btn');
  appendChildren(logoutBtn, createIcon('fa-solid fa-sign-out-alt mr-2'), document.createTextNode('Logout'));
  const divider = createElement('hr', 'my-2 border-brand-outline-variant/30');
  userMenu.append(profileLink, ticketsLink, divider, logoutBtn);

  const userDropdown = createElement('div', 'hidden relative');
  userDropdown.id = 'user-dropdown';
  userDropdown.append(userMenuToggle, userMenu);

  desktopLinks.append(
    selectedCinema,
    createLink('/programmazione', 'btn-outline-brand text-sm tracking-widest', 'Programmazione'),
    themeToggle,
    createLink('/admin', 'hidden btn-gold text-sm tracking-widest admin-only', 'Area Admin', 'admin-area-btn'),
    createLink('/accedi', 'btn-outline-brand text-sm', 'Login', 'login-btn'),
    createLink('/registrati', 'btn-gold text-sm', 'Registrati', 'register-btn'),
    userDropdown
  );

  const mobileMenuToggle = createButton('p-2 text-brand-on-surface', 'mobile-menu-toggle');
  mobileMenuToggle.appendChild(createIcon('fa-solid fa-bars text-2xl'));
  const mobileToggleWrapper = createElement('div', 'md:hidden');
  mobileToggleWrapper.appendChild(mobileMenuToggle);

  container.append(logo, desktopLinks, mobileToggleWrapper);

  const mobileMenu = createElement('div', 'hidden md:hidden glass-panel border-t border-brand-outline-variant/20');
  mobileMenu.id = 'mobile-menu';
  const mobileMenuContent = createElement('div', 'px-4 py-4 space-y-4');

  const mobileCinemaDisplay = createElement('div', 'hidden items-center gap-2 px-3 py-2 rounded-xl bg-brand-surface-container border border-brand-outline-variant/20');
  mobileCinemaDisplay.id = 'mobile-navbar-cinema-display';
  const mobileCinemaText = createElement('div');
  const mobileCinemaName = createElement('span', 'text-sm font-medium text-brand-on-surface');
  mobileCinemaName.id = 'mobile-navbar-selected-cinema';
  mobileCinemaText.append(
    createElement('p', 'text-xs text-brand-on-surface-variant', 'Cinema'),
    mobileCinemaName
  );
  mobileCinemaDisplay.append(createIcon('fa-solid fa-location-dot text-brand-gold'), mobileCinemaText);

  const mobileNavigation = createElement('div', 'space-y-4');
  mobileNavigation.append(
    createElement('p', 'text-xs uppercase tracking-widest text-brand-on-surface-variant', 'Navigazione'),
    createLink('/programmazione', 'block py-2 text-center rounded-xl btn-outline-brand', 'Programmazione'),
    createLink('/admin', 'hidden block py-2 text-center rounded-xl btn-gold admin-only', 'Area Admin', 'mobile-admin-area-btn')
  );

  const mobileAccountSection = createElement('div', 'border-t border-brand-outline-variant/20 pt-3');
  const mobileAuthLinks = createElement('div', 'space-y-2');
  mobileAuthLinks.id = 'mobile-auth-links';
  mobileAuthLinks.append(
    createElement('p', 'text-xs uppercase tracking-widest text-brand-on-surface-variant', 'Account'),
    createLink('/accedi', 'block py-2 text-center rounded-xl btn-outline-brand', 'Login'),
    createLink('/registrati', 'block py-2 text-center rounded-xl btn-gold', 'Registrati')
  );

  const mobileUserMenu = createElement('div', 'hidden space-y-1');
  mobileUserMenu.id = 'mobile-user-menu';
  const mobileUserName = createElement('p', 'py-1 text-brand-gold font-semibold');
  mobileUserName.id = 'mobile-user-name';
  const mobileUserRoleBadge = createElement('p', 'hidden text-xs');
  mobileUserRoleBadge.id = 'mobile-user-role-badge';
  const mobileProfileLink = createLink('/account', 'block py-2 text-brand-on-surface hover:text-brand-gold', 'Profilo');
  const mobileTicketsLink = createLink('/account#tickets-section', 'block py-2 text-brand-on-surface hover:text-brand-gold', 'Biglietti');
  const mobileLogoutBtn = createButton('nav-menu-danger w-full text-left py-3 rounded-xl mt-2', 'mobile-logout-btn', 'Logout');
  mobileUserMenu.append(
    createElement('p', 'text-xs uppercase tracking-widest text-brand-on-surface-variant', 'Account'),
    mobileUserName,
    mobileUserRoleBadge,
    mobileProfileLink,
    mobileTicketsLink,
    mobileLogoutBtn
  );
  mobileAccountSection.append(mobileAuthLinks, mobileUserMenu);

  const mobileThemeSection = createElement('div', 'border-t border-brand-outline-variant/20 pt-3');
  const mobileThemeToggle = createButton('w-full flex items-center gap-3 py-2 text-brand-on-surface hover:text-brand-gold transition-colors');
  mobileThemeToggle.dataset.themeToggle = 'true';
  mobileThemeToggle.title = 'Cambia tema';
  appendChildren(
    mobileThemeToggle,
    createIcon('fa-solid fa-moon theme-toggle-icon-moon text-lg'),
    createIcon('fa-solid fa-sun theme-toggle-icon-sun text-lg hidden'),
    createElement('span', null, 'Cambia tema')
  );
  mobileThemeSection.appendChild(mobileThemeToggle);

  mobileMenuContent.append(mobileCinemaDisplay, mobileNavigation, mobileAccountSection, mobileThemeSection);
  mobileMenu.appendChild(mobileMenuContent);
  nav.append(container, mobileMenu);
  return nav;
}

function createFooterLandingComponent() {
  const footer = createElement('footer', 'bg-brand-surface-container border-t border-brand-outline-variant/10 pt-16 pb-8');
  const container = createElement('div', 'container mx-auto px-4');
  const grid = createElement('div', 'grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-12 mb-12');

  const brandInfo = createElement('div', 'space-y-4');
  const brandLink = createLink('/', 'text-2xl font-bold text-brand-gold tracking-tight flex items-center gap-2');
  brandLink.appendChild(document.createTextNode('\uD83C\uDFAC CineBase'));
  brandInfo.append(
    brandLink,
    createElement('p', 'text-brand-on-surface-variant leading-relaxed', 'La piattaforma leader per la gestione centralizzata delle sale cinematografiche.')
  );

  const navigation = createElement('div');
  const navigationList = createElement('ul', 'space-y-3 text-brand-on-surface-variant');
  navigation.append(createElement('h4', 'text-lg font-bold mb-6 text-brand-on-surface', 'Navigazione'), navigationList);
  [
    createLink('/', 'hover:text-brand-gold transition-colors', 'Home'),
    createLink('/programmazione', 'hover:text-brand-gold transition-colors', 'Programmazione'),
    createLink('/accedi', 'hover:text-brand-gold transition-colors', 'Login', 'footer-login-link'),
    createLink('/registrati', 'hover:text-brand-gold transition-colors', 'Registrati', 'footer-register-link'),
    createLink('/account', 'hidden hover:text-brand-gold transition-colors', 'Profilo', 'footer-profile-link'),
    createLink('/account#tickets-section', 'hidden hover:text-brand-gold transition-colors', 'Biglietti', 'footer-bookings-link'),
    (() => {
      const link = createLink('/admin/films', 'hidden hover:text-brand-gold transition-colors admin-only', 'Film', 'footer-films-link');
      link.dataset.footerRoles = 'poweruser,admin';
      return link;
    })(),
    (() => {
      const link = createLink('/admin/cinema', 'hidden hover:text-brand-gold transition-colors admin-only', 'Cinema', 'footer-cinemas-link');
      link.dataset.footerRoles = 'admin';
      return link;
    })(),
    (() => {
      const link = createLink('/admin', 'hidden hover:text-brand-gold transition-colors admin-only', 'Area Admin', 'footer-admin-link');
      link.dataset.footerRoles = 'cinemastaff,poweruser,admin';
      return link;
    })()
  ].forEach((link) => navigationList.appendChild(createListItem(link)));

  const support = createElement('div');
  const supportList = createElement('ul', 'space-y-3 text-brand-on-surface-variant');
  support.append(createElement('h4', 'text-lg font-bold mb-6 text-brand-on-surface', 'Supporto'), supportList);
  [
    createLink('/termini-e-condizioni', 'hover:text-brand-gold transition-colors', 'Termini e Condizioni'),
    createLink('/privacy', 'hover:text-brand-gold transition-colors', 'Informativa Privacy'),
    createLink('/cookie', 'hover:text-brand-gold transition-colors', 'Cookie Policy')
  ].forEach((link) => supportList.appendChild(createListItem(link)));

  const social = createElement('div');
  social.appendChild(createElement('h4', 'text-lg font-bold mb-6 text-brand-on-surface', 'Seguici'));
  const socialLinks = createElement('div', 'flex gap-4 mb-6');
  ['fa-facebook', 'fa-instagram', 'fa-twitter'].forEach((iconName) => {
    const link = createLink('#', 'w-10 h-10 rounded-full bg-brand-surface-container-highest flex items-center justify-center hover:bg-brand-gold transition-colors');
    link.appendChild(createIcon(`fa-brands ${iconName}`));
    socialLinks.appendChild(link);
  });
  social.appendChild(socialLinks);

  grid.append(brandInfo, navigation, support, social);

  const footerBottom = createElement('div', 'border-t border-brand-outline-variant/10 pt-8 flex flex-col md:flex-row justify-between items-center gap-4 text-sm text-brand-on-surface-variant');
  footerBottom.append(
    createElement('p', null, 'Sviluppato con ASP.NET Core + Tailwind CSS per scopo didattico.'),
    createElement('p', null, '\u00A9 2026 CineBase. Tutti i diritti riservati.')
  );

  container.append(grid, footerBottom);
  footer.appendChild(container);
  return footer;
}

function getComponentNode(componentPath) {
  if (!componentCache[componentPath]) {
    const componentFactory = {
      '/components/navbar-landing.html': createNavbarLandingComponent,
      '/components/footer-landing.html': createFooterLandingComponent
    }[componentPath];

    if (typeof componentFactory !== 'function') {
      throw new Error(`Componente non supportato: ${componentPath}`);
    }

    componentCache[componentPath] = componentFactory();
  }

  return componentCache[componentPath].cloneNode(true);
}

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

async function loadComponent(elementId, componentPath) {
  const container = document.getElementById(elementId);
  if (!container) return;

  try {
    container.replaceChildren(getComponentNode(componentPath));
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

function loadDisclaimerBanner() {
  if (!document.body || document.querySelector('script[data-disclaimer-banner-loader="true"]')) {
    return;
  }

  const disclaimerScript = document.createElement('script');
  disclaimerScript.src = '/js/disclaimer-banner.js';
  disclaimerScript.dataset.disclaimerBannerLoader = 'true';
  document.body.appendChild(disclaimerScript);
}

async function loadLayoutComponents() {
  const routeAllowed = await waitForRouteGuardIfNeeded();
  if (!routeAllowed) return;

  const currentPath = (window.location.pathname || '/').toLowerCase();
  const currentRouteName = window.Routes?.resolveName?.(currentPath) || null;
  const landingRouteNames = new Set(['HOME', 'PROGRAMMAZIONE', 'FILM_DETAIL', 'CINEMA_LIST', 'CINEMA_DETAIL', 'ACCEDI', 'REGISTRATI', 'ACCOUNT_VERIFICA_EMAIL', 'ACCOUNT', 'PRENOTAZIONE_POSTI', 'PRENOTAZIONE_PAGAMENTO', 'PRENOTAZIONE_ESITO', 'PASSWORD_DIMENTICATA', 'PASSWORD_REIMPOSTA', 'SOCIAL_CALLBACK', 'ACCOUNT_CANCELLAZIONE', 'PRIVACY', 'COOKIE', 'TERMINI']);
  const adminShellRouteNames = new Set(['ADMIN', 'ADMIN_FILMS', 'ADMIN_REGISTI', 'ADMIN_CINEMA', 'ADMIN_SHOWS', 'ADMIN_CATEGORIE', 'ADMIN_SALE', 'ADMIN_CREDITO', 'ADMIN_BIGLIETTI', 'ADMIN_UTENTI', 'ADMIN_RIMBORSI', 'ADMIN_SETTINGS']);
  const isAdminShellPage = adminShellRouteNames.has(currentRouteName);
  if (isAdminShellPage) {
    loadCookieBanner();
    loadDisclaimerBanner();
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

  // Load cookie notice and disclaimer banner on landing/admin pages
  loadCookieBanner();
  loadDisclaimerBanner();
}

document.addEventListener('DOMContentLoaded', loadLayoutComponents);
