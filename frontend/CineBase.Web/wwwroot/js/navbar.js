let userMenuOutsideClickBound = false;

function setActiveNavLink() {
  var currentPath = window.location.pathname;
  var R = (typeof Routes !== 'undefined') ? Routes : null;

  function matchActive(href) {
    if (href === currentPath) return true;
    if (R && typeof R.resolveName === 'function') {
      var currentName = R.resolveName(currentPath);
      var linkPath = href;
      try {
        linkPath = new URL(href, window.location.origin).pathname;
      } catch (e) {
        linkPath = href;
      }
      if (currentName && currentName === R.resolveName(linkPath)) return true;
    }
    if (currentPath === '/' && R && href === R.getPath(R.NAMES.HOME)) return true;
    return false;
  }

  var desktopLinks = document.querySelectorAll('nav .nav-link');
  desktopLinks.forEach(function (link) {
    var href = link.getAttribute('href');
    var isActive = matchActive(href);

    if (isActive) {
      link.classList.add('text-brand-gold', 'border-b-2', 'border-brand-gold');
      link.classList.remove('text-brand-on-surface-variant', 'hover:text-brand-gold');
    } else {
      link.classList.remove('text-brand-gold', 'border-b-2', 'border-brand-gold');
      link.classList.add('text-brand-on-surface-variant', 'hover:text-brand-gold');
    }
  });

  var mobileLinks = document.querySelectorAll('#mobile-menu a');
  mobileLinks.forEach(function (link) {
    var href = link.getAttribute('href');
    var isActive = matchActive(href);

    if (isActive) {
      link.classList.add('text-brand-gold', 'bg-brand-surface-container');
      link.classList.remove('text-brand-on-surface', 'hover:bg-brand-surface-container');
    } else {
      link.classList.remove('text-brand-gold', 'bg-brand-surface-container');
      link.classList.add('text-brand-on-surface', 'hover:bg-brand-surface-container');
    }
  });
}

function normalizeRole(role) {
  if (role == null) return '';

  var value = String(role).trim().toLowerCase();
  if (value === '2' || value === 'admin') return 'admin';
  if (value === '1' || value === 'poweruser') return 'poweruser';
  if (value === '3' || value === 'cinemastaff') return 'cinemastaff';
  if (value === '0' || value === 'user') return 'user';
  return value;
}

function renderRoleBadge(element, role) {
  if (!element) return;

  element.className = 'hidden text-xs px-1.5 py-0.5 rounded-full font-semibold';
  element.textContent = '';

  if (role === 'admin') {
    element.textContent = 'Admin';
    element.classList.add('text-white', 'bg-red-600');
  } else if (role === 'poweruser') {
    element.textContent = 'Power';
    element.classList.add('text-yellow-900', 'bg-yellow-400', 'dark:text-yellow-100', 'dark:bg-yellow-700');
  } else if (role === 'cinemastaff') {
    element.textContent = 'Staff';
    element.classList.add('text-emerald-900', 'bg-emerald-300', 'dark:text-emerald-100', 'dark:bg-emerald-700');
  } else {
    return;
  }

  element.classList.remove('hidden');
}

function updateNavbarAuthUI() {
  var loginBtn = document.getElementById('login-btn');
  var registerBtn = document.getElementById('register-btn');
  var userDropdown = document.getElementById('user-dropdown');
  var userName = document.getElementById('user-name');
  var userRoleBadge = document.getElementById('user-role-badge');
  var mobileAuthLinks = document.getElementById('mobile-auth-links');
  var mobileUserMenu = document.getElementById('mobile-user-menu');
  var mobileUserName = document.getElementById('mobile-user-name');
  var mobileUserRoleBadge = document.getElementById('mobile-user-role-badge');
  var user = window.Auth?.getUser?.() || null;
  var isLoggedIn = !!(window.Auth?.isLoggedIn?.() && user);
  var role = normalizeRole(isLoggedIn ? (window.Auth?.getUserRole?.() ?? null) : null);
  var isBackofficeUser = role === 'admin' || role === 'poweruser' || role === 'cinemastaff';

  if (loginBtn) loginBtn.classList.toggle('hidden', isLoggedIn);
  if (registerBtn) registerBtn.classList.toggle('hidden', isLoggedIn);
  if (userDropdown) userDropdown.classList.toggle('hidden', !isLoggedIn);
  if (mobileAuthLinks) mobileAuthLinks.classList.toggle('hidden', isLoggedIn);
  if (mobileUserMenu) mobileUserMenu.classList.toggle('hidden', !isLoggedIn);

  if (userName) {
    userName.textContent = isLoggedIn ? (user.nome || user.email || 'Utente') : '';
  }

  if (mobileUserName) {
    mobileUserName.textContent = isLoggedIn ? (user.nome || user.email || 'Utente') : '';
  }

  renderRoleBadge(userRoleBadge, role);
  renderRoleBadge(mobileUserRoleBadge, role);

  document.querySelectorAll('nav .admin-only').forEach(function (element) {
    element.classList.toggle('hidden', !isBackofficeUser);
  });
}

function updateFooterAuthUI() {
  var loginLink = document.getElementById('footer-login-link');
  var registerLink = document.getElementById('footer-register-link');
  var profileLink = document.getElementById('footer-profile-link');
  var bookingsLink = document.getElementById('footer-bookings-link');
  var isLoggedIn = !!window.Auth?.isLoggedIn?.();
  var role = normalizeRole(isLoggedIn ? (window.Auth?.getUserRole?.() ?? null) : null);

  if (loginLink) loginLink.classList.toggle('hidden', isLoggedIn);
  if (registerLink) registerLink.classList.toggle('hidden', isLoggedIn);
  if (profileLink) profileLink.classList.toggle('hidden', !isLoggedIn);
  if (bookingsLink) bookingsLink.classList.toggle('hidden', !isLoggedIn);

  document.querySelectorAll('footer .admin-only').forEach(function (element) {
    var allowedRoles = (element.getAttribute('data-footer-roles') || 'poweruser,admin')
      .split(',')
      .map(function (item) { return item.trim().toLowerCase(); })
      .filter(Boolean);

    element.classList.toggle('hidden', !(isLoggedIn && allowedRoles.includes(role)));
  });
}

function handleNavbarLogout() {
  var homePath = window.Routes?.getPath?.(window.Routes.NAMES.HOME) || '/';
  var logout = window.Auth?.logout;

  if (typeof logout !== 'function') {
    window.location.href = homePath;
    return;
  }

  logout.call(window.Auth)
    .catch(function () {
      return null;
    })
    .finally(function () {
      window.location.href = homePath;
    });
}

function bindThemeToggleButtons() {
  document.querySelectorAll('[data-theme-toggle="true"]').forEach(function (button) {
    if (button.dataset.themeToggleBound === 'true') return;

    button.addEventListener('click', function () {
      window.CineBaseTheme?.toggle?.();
    });

    button.dataset.themeToggleBound = 'true';
  });
}

function bindNavbarActions() {
  var userMenuToggle = document.getElementById('user-menu-toggle');
  var logoutBtn = document.getElementById('logout-btn');
  var mobileLogoutBtn = document.getElementById('mobile-logout-btn');

  if (userMenuToggle && userMenuToggle.dataset.userMenuBound !== 'true') {
    userMenuToggle.addEventListener('click', function () {
      var userMenu = document.getElementById('user-menu');
      if (userMenu) {
        userMenu.classList.toggle('hidden');
      }
    });
    userMenuToggle.dataset.userMenuBound = 'true';
  }

  if (logoutBtn && logoutBtn.dataset.logoutBound !== 'true') {
    logoutBtn.addEventListener('click', handleNavbarLogout);
    logoutBtn.dataset.logoutBound = 'true';
  }

  if (mobileLogoutBtn && mobileLogoutBtn.dataset.logoutBound !== 'true') {
    mobileLogoutBtn.addEventListener('click', handleNavbarLogout);
    mobileLogoutBtn.dataset.logoutBound = 'true';
  }

  if (!userMenuOutsideClickBound) {
    document.addEventListener('click', function (event) {
      var menuToggle = document.getElementById('user-menu-toggle');
      var userMenu = document.getElementById('user-menu');

      if (!menuToggle || !userMenu) return;
      if (menuToggle.contains(event.target) || userMenu.contains(event.target)) return;

      userMenu.classList.add('hidden');
    });

    userMenuOutsideClickBound = true;
  }
}

function updateCinemaDisplay(cinemaName) {
  var desktopDisplay = document.getElementById('navbar-cinema-display');
  var desktopName = document.getElementById('navbar-selected-cinema');
  var mobileDisplay = document.getElementById('mobile-navbar-cinema-display');
  var mobileName = document.getElementById('mobile-navbar-selected-cinema');
  var hasCinema = !!cinemaName;

  if (desktopDisplay) {
    desktopDisplay.classList.toggle('hidden', !hasCinema);
    desktopDisplay.classList.toggle('flex', hasCinema);
  }

  if (mobileDisplay) {
    mobileDisplay.classList.toggle('hidden', !hasCinema);
    mobileDisplay.classList.toggle('flex', hasCinema);
  }

  if (desktopName) {
    desktopName.textContent = hasCinema ? cinemaName : '';
  }

  if (mobileName) {
    mobileName.textContent = hasCinema ? cinemaName : '';
  }
}

function setupMobileMenu() {
  const menuToggle = document.getElementById('mobile-menu-toggle');
  const mobileMenu = document.getElementById('mobile-menu');

  if (!menuToggle || !mobileMenu) return;
  if (menuToggle.dataset.menuBound === 'true') return;

  menuToggle.addEventListener('click', () => {
    mobileMenu.classList.toggle('hidden');
  });

  const mobileLinks = mobileMenu.querySelectorAll('a');
  mobileLinks.forEach(link => {
    if (link.dataset.menuCloseBound === 'true') return;

    link.addEventListener('click', () => {
      mobileMenu.classList.add('hidden');
    });

    link.dataset.menuCloseBound = 'true';
  });

  menuToggle.dataset.menuBound = 'true';
}

function initializeNavbar() {
  setActiveNavLink();
  setupMobileMenu();
  bindThemeToggleButtons();
  bindNavbarActions();
  updateNavbarAuthUI();
  updateFooterAuthUI();
}

window.updateAuthUI = updateNavbarAuthUI;
window.updateFooterAuthUI = updateFooterAuthUI;
window.updateNavbarCinema = updateCinemaDisplay;
window.initializeNavbar = initializeNavbar;

document.addEventListener('components:loaded', initializeNavbar);
document.addEventListener('auth:changed', function () {
  updateNavbarAuthUI();
  updateFooterAuthUI();
});
document.addEventListener('cinema:changed', function (event) {
  updateCinemaDisplay(event.detail?.cinemaName || null);
});

document.addEventListener('DOMContentLoaded', () => {
  if (document.querySelector('nav')) {
    initializeNavbar();
  }
});
