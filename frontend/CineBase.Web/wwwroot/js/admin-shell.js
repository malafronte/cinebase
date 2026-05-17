(function () {
  var R = (typeof Routes !== 'undefined') ? Routes : null;

  var ADMIN_PATHS = new Set();
  var PAGE_TITLES = {};

  function buildAdminPaths() {
    if (!R) {
      ADMIN_PATHS = new Set([
        '/admin', '/admin/films', '/admin/registi', '/admin/cinema',
        '/admin/shows', '/admin/categorie', '/admin/sale', '/admin/credito/ricariche',
        '/admin/biglietti/validazione', '/admin/utenti', '/admin/rimborsi/revisioni'
      ]);
      PAGE_TITLES = {
        '/admin': 'Dashboard', '/admin/films': 'Film',
        '/admin/registi': 'Registi', '/admin/cinema': 'Cinema',
        '/admin/shows': 'Show', '/admin/categorie': 'Categorie',
        '/admin/sale': 'Sale', '/admin/credito/ricariche': 'Ricarica Credito',
        '/admin/biglietti/validazione': 'Validazione Biglietti',
        '/admin/utenti': 'Gestione Utenti', '/admin/rimborsi/revisioni': 'Revisione Rimborsi'
      };
      return;
    }

    var N = R.NAMES;
    var pathMap = [
      [N.ADMIN, 'Dashboard'],
      [N.ADMIN_FILMS, 'Film'],
      [N.ADMIN_REGISTI, 'Registi'],
      [N.ADMIN_CINEMA, 'Cinema'],
      [N.ADMIN_SHOWS, 'Show'],
      [N.ADMIN_CATEGORIE, 'Categorie'],
      [N.ADMIN_SALE, 'Sale'],
      [N.ADMIN_CREDITO, 'Ricarica Credito'],
      [N.ADMIN_BIGLIETTI, 'Validazione Biglietti'],
      [N.ADMIN_UTENTI, 'Gestione Utenti'],
      [N.ADMIN_RIMBORSI, 'Revisione Rimborsi']
    ];

    ADMIN_PATHS = new Set();
    PAGE_TITLES = {};

    pathMap.forEach(function (entry) {
      var p = R.getPath(entry[0]);
      if (p) {
        ADMIN_PATHS.add(p);
        PAGE_TITLES[p] = entry[1];
      }
      var cp = R.getCanonical(entry[0]);
      if (cp && cp !== p) {
        ADMIN_PATHS.add(cp);
        PAGE_TITLES[cp] = entry[1];
      }
    });
  }

  buildAdminPaths();

  function getUser() {
    if (typeof Auth === 'undefined' || !Auth || typeof Auth.getUser !== 'function') return null;
    return Auth.getUser();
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

  function toggleSidebar() {
    var sidebar = document.getElementById('admin-sidebar');
    var backdrop = document.getElementById('admin-sidebar-backdrop');
    if (!sidebar || !backdrop) return;
    sidebar.classList.toggle('-translate-x-full');
    backdrop.classList.toggle('hidden');
  }

  function setActiveLinks() {
    var currentPath = window.location.pathname.toLowerCase();
    document.querySelectorAll('[data-admin-link]').forEach(function (el) {
      var href = (el.getAttribute('href') || '').toLowerCase();
      if (href === currentPath) {
        el.classList.add('active');
      } else {
        el.classList.remove('active');
      }
    });
  }

  function updateUserUI() {
    var user = getUser();
    var userNameEl = document.getElementById('admin-user-name');
    var userAvatarEl = document.getElementById('admin-user-avatar');
    var userMenuNameEl = document.getElementById('admin-user-menu-name');
    var roleBadgeEl = document.getElementById('admin-user-role-badge');

    if (userNameEl) userNameEl.textContent = user?.nome || user?.email || 'Utente';
    if (userMenuNameEl) userMenuNameEl.textContent = user?.email || '';
    if (userAvatarEl) {
      var first = (user?.nome || 'U').charAt(0);
      var second = (user?.cognome || 'N').charAt(0);
      userAvatarEl.textContent = (first + second).toUpperCase();
    }

    if (roleBadgeEl) {
      roleBadgeEl.classList.add('hidden');
      roleBadgeEl.textContent = '';
      var role = (typeof Auth !== 'undefined' && Auth) ? String(Auth.getUserRole() || '').trim().toLowerCase() : '';
      if (role === '2' || role === 'admin') {
        roleBadgeEl.textContent = 'Admin';
        roleBadgeEl.classList.add('text-white', 'bg-red-600');
        roleBadgeEl.classList.remove('hidden');
      } else if (role === '1' || role === 'poweruser') {
        roleBadgeEl.textContent = 'Power';
        roleBadgeEl.classList.add('text-yellow-900', 'bg-yellow-400', 'dark:text-yellow-100', 'dark:bg-yellow-700');
        roleBadgeEl.classList.remove('hidden');
      } else if (role === '3' || role === 'cinemastaff') {
        roleBadgeEl.textContent = 'Staff';
        roleBadgeEl.classList.add('text-emerald-900', 'bg-emerald-300', 'dark:text-emerald-100', 'dark:bg-emerald-700');
        roleBadgeEl.classList.remove('hidden');
      }
    }

    applyRoleVisibility(user);
  }

  function applyRoleVisibility(user) {
    var role = user?.ruolo != null ? String(user.ruolo) : null;
    var normalized = role ? role.toLowerCase() : null;
    document.querySelectorAll('[data-admin-roles]').forEach(function (el) {
      var allowedRoles = (el.getAttribute('data-admin-roles') || '').split(',').map(function (r) { return r.trim().toLowerCase(); });
      if (allowedRoles.length === 0) {
        el.classList.remove('hidden');
        return;
      }
      var userHasRole = normalized !== null && allowedRoles.indexOf(normalized) !== -1;
      if (userHasRole) {
        el.classList.remove('hidden');
      } else {
        el.classList.add('hidden');
      }
    });
  }

  function bindActions() {
    var sidebarToggle = document.getElementById('admin-sidebar-toggle');
    var backdrop = document.getElementById('admin-sidebar-backdrop');
    var userToggle = document.getElementById('admin-user-toggle');
    var userMenu = document.getElementById('admin-user-menu');
    var logoutBtn = document.getElementById('admin-logout-btn');

    if (sidebarToggle) sidebarToggle.addEventListener('click', toggleSidebar);
    if (backdrop) backdrop.addEventListener('click', toggleSidebar);

    if (userToggle && userMenu) {
      userToggle.addEventListener('click', function () {
        userMenu.classList.toggle('hidden');
      });
      document.addEventListener('click', function (event) {
        if (!userToggle.contains(event.target) && !userMenu.contains(event.target)) {
          userMenu.classList.add('hidden');
        }
      });
    }

    var handleLogout = function () {
      var homePath = R ? R.getPath(R.NAMES.HOME) : '/';
      if (typeof Auth === 'undefined' || !Auth || typeof Auth.logout !== 'function') {
        window.location.href = homePath;
        return;
      }
      Auth.logout().finally(function () {
        window.location.href = homePath;
      });
    };

    if (logoutBtn) logoutBtn.addEventListener('click', handleLogout);
  }

  function renderShell(main) {
    var currentPath = window.location.pathname.toLowerCase();
    var pageTitle = PAGE_TITLES[currentPath] || 'Area Admin';

    var homeP = R ? R.getPath(R.NAMES.HOME) : '/';
    var dashboardP = R ? R.getPath(R.NAMES.ADMIN) : '/admin';
    var filmsP = R ? R.getPath(R.NAMES.ADMIN_FILMS) : '/admin/films';
    var registiP = R ? R.getPath(R.NAMES.ADMIN_REGISTI) : '/admin/registi';
    var cinemasP = R ? R.getPath(R.NAMES.ADMIN_CINEMA) : '/admin/cinema';
    var showsP = R ? R.getPath(R.NAMES.ADMIN_SHOWS) : '/admin/shows';
    var categorieP = R ? R.getPath(R.NAMES.ADMIN_CATEGORIE) : '/admin/categorie';
    var saleP = R ? R.getPath(R.NAMES.ADMIN_SALE) : '/admin/sale';
    var creditoP = R ? R.getPath(R.NAMES.ADMIN_CREDITO) : '/admin/credito/ricariche';
    var bigliettiP = R ? R.getPath(R.NAMES.ADMIN_BIGLIETTI) : '/admin/biglietti/validazione';
    var utentiP = R ? R.getPath(R.NAMES.ADMIN_UTENTI) : '/admin/utenti';
    var rimborsiP = R ? R.getPath(R.NAMES.ADMIN_RIMBORSI) : '/admin/rimborsi/revisioni';
    var accountP = R ? R.getPath(R.NAMES.ACCOUNT) : '/account';

    var shell = document.createElement('div');
    shell.innerHTML = '<div id="admin-shell-root">' +
      '<div id="admin-sidebar-backdrop" class="fixed inset-0 bg-black/50 z-40 hidden md:hidden"></div>' +
      '<div class="flex w-full min-h-screen">' +
        '<aside id="admin-sidebar" class="w-64 sidebar-glass flex-shrink-0 flex flex-col fixed md:relative inset-y-0 left-0 z-50 -translate-x-full md:translate-x-0 transition-transform duration-300">' +
          '<div class="p-6">' +
            '<a href="' + homeP + '" class="flex items-center gap-3">' +
              '<div class="w-10 h-10 bg-brand-gold rounded-lg flex items-center justify-center text-white"><i class="fa-solid fa-film"></i></div>' +
              '<span class="text-xl font-bold text-brand-sidebar-text">CineBase</span>' +
            '</a>' +
          '</div>' +
          '<nav class="flex-1 px-4 space-y-1">' +
            '<a data-admin-link href="' + dashboardP + '" class="flex items-center gap-3 px-4 py-3 rounded-xl"><i class="fa-solid fa-gauge-high"></i>Dashboard</a>' +
            '<a data-admin-link href="' + filmsP + '" data-admin-roles="poweruser,admin" class="flex items-center gap-3 px-4 py-3 rounded-xl hidden"><i class="fa-solid fa-film"></i>Film</a>' +
            '<a data-admin-link href="' + registiP + '" data-admin-roles="poweruser,admin" class="flex items-center gap-3 px-4 py-3 rounded-xl hidden"><i class="fa-solid fa-user"></i>Registi</a>' +
            '<a data-admin-link href="' + cinemasP + '" data-admin-roles="admin" class="flex items-center gap-3 px-4 py-3 rounded-xl hidden"><i class="fa-solid fa-building"></i>Cinema</a>' +
            '<a data-admin-link href="' + showsP + '" class="flex items-center gap-3 px-4 py-3 rounded-xl"><i class="fa-solid fa-clock"></i>Show</a>' +
            '<a data-admin-link href="' + categorieP + '" data-admin-roles="poweruser,admin" class="flex items-center gap-3 px-4 py-3 rounded-xl hidden"><i class="fa-solid fa-tags"></i>Categorie</a>' +
            '<div class="my-2 border-t border-slate-800/50"></div>' +
            '<a data-admin-link href="' + saleP + '" data-admin-roles="poweruser,admin" class="flex items-center gap-3 px-4 py-3 rounded-xl hidden"><i class="fa-solid fa-chair"></i>Sale</a>' +
            '<a data-admin-link href="' + creditoP + '" class="flex items-center gap-3 px-4 py-3 rounded-xl"><i class="fa-solid fa-coins"></i>Ricarica Credito</a>' +
            '<a data-admin-link href="' + bigliettiP + '" class="flex items-center gap-3 px-4 py-3 rounded-xl"><i class="fa-solid fa-qrcode"></i>Validazione</a>' +
            '<a data-admin-link href="' + utentiP + '" data-admin-roles="admin" class="flex items-center gap-3 px-4 py-3 rounded-xl hidden"><i class="fa-solid fa-users-gear"></i>Utenti</a>' +
            '<a data-admin-link href="' + rimborsiP + '" data-admin-roles="poweruser,admin" class="flex items-center gap-3 px-4 py-3 rounded-xl hidden"><i class="fa-solid fa-rotate-left"></i>Rimborsi</a>' +
          '</nav>' +
          '<div class="p-4 border-t border-slate-800 space-y-1">' +
            '<button id="admin-theme-toggle" type="button" class="sidebar-theme-toggle w-full px-4 py-3 rounded-xl text-left">' +
              '<i class="fa-solid fa-moon theme-toggle-icon-moon"></i>' +
              '<i class="fa-solid fa-sun theme-toggle-icon-sun hidden"></i>' +
              '<span class="theme-toggle-label">Cambia tema</span>' +
            '</button>' +
            '<a href="#" class="flex items-center gap-3 px-4 py-3 rounded-xl text-brand-sidebar-text hover:text-brand-gold transition-colors">' +
              '<i class="fa-solid fa-gear"></i>Settings' +
            '</a>' +
          '</div>' +
        '</aside>' +
        '<div class="flex-1 min-h-screen overflow-x-auto">' +
          '<header class="bg-brand-surface-container-lowest ambient-shadow-sm border-b border-brand-outline-variant/10 sticky top-0 z-30">' +
            '<div class="px-4 sm:px-6 lg:px-8 py-4 flex items-center justify-between gap-4">' +
              '<div class="flex items-center gap-4">' +
                '<button id="admin-sidebar-toggle" class="md:hidden p-2 text-brand-on-surface hover:text-brand-gold" title="Apri menu" aria-label="Apri menu laterale"><i class="fa-solid fa-bars text-xl"></i></button>' +
                '<h1 class="text-xl sm:text-2xl font-bold text-brand-on-surface">' + pageTitle + '</h1>' +
              '</div>' +
              '<div class="flex items-center gap-3">' +
                '<div class="relative">' +
                  '<button id="admin-user-toggle" class="flex items-center gap-2 text-sm font-medium text-brand-on-surface">' +
                    '<div id="admin-user-avatar" class="w-8 h-8 bg-brand-surface-container-highest rounded-full flex items-center justify-center text-brand-on-surface font-semibold">UN</div>' +
                    '<span id="admin-user-name" class="hidden sm:inline">Utente</span>' +
                    '<span id="admin-user-role-badge" class="hidden text-xs px-1.5 py-0.5 rounded-full font-semibold"></span>' +
                  '</button>' +
                  '<div id="admin-user-menu" class="hidden absolute right-0 mt-2 w-56 bg-brand-surface-container rounded-xl shadow-lg border border-brand-outline-variant/10 py-2">' +
                    '<p id="admin-user-menu-name" class="px-4 py-2 text-xs text-brand-on-surface-variant"></p>' +
                    '<a href="' + accountP + '" class="block px-4 py-2 text-sm text-brand-on-surface hover:text-brand-gold hover:bg-brand-surface-container-high"><i class="fa-solid fa-user mr-2"></i>Profilo</a>' +
                    '<a href="' + accountP + '#tickets-section" class="block px-4 py-2 text-sm text-brand-on-surface hover:text-brand-gold hover:bg-brand-surface-container-high"><i class="fa-solid fa-ticket mr-2"></i>Biglietti</a>' +
                    '<hr class="my-1 border-brand-outline-variant/20">' +
                    '<button id="admin-logout-btn" class="w-full text-left px-4 py-2 text-sm text-red-500 hover:bg-brand-surface-container-high"><i class="fa-solid fa-sign-out-alt mr-2"></i>Logout</button>' +
                  '</div>' +
                '</div>' +
              '</div>' +
            '</div>' +
          '</header>' +
          '<div id="admin-shell-content" class="px-4 sm:px-6 lg:px-8 py-8"></div>' +
        '</div>' +
      '</div>' +
      '</div>';

    document.body.prepend(shell.firstElementChild);
    var target = document.getElementById('admin-shell-content');
    if (!target) return;
    main.className = '';
    target.appendChild(main);

    var themeToggle = document.getElementById('admin-theme-toggle');
    if (themeToggle) {
      themeToggle.addEventListener('click', function () {
        CineBaseTheme.toggle();
      });
    }
  }

  document.addEventListener('DOMContentLoaded', async function () {
    var pathname = window.location.pathname.toLowerCase();
    if (!ADMIN_PATHS.has(pathname)) return;

    var routeAllowed = await waitForRouteGuard();
    if (!routeAllowed) return;

    var main = document.querySelector('main');
    if (!main) return;

    var navbarContainer = document.getElementById('navbar-container');
    var footerContainer = document.getElementById('footer-container');
    if (navbarContainer) navbarContainer.remove();
    if (footerContainer) footerContainer.remove();

    renderShell(main);
    bindActions();
    setActiveLinks();
    updateUserUI();
  });
})();
