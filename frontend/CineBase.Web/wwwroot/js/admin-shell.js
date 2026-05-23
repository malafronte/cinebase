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
      [N.ADMIN_RIMBORSI, 'Revisione Rimborsi'],
      [N.ADMIN_SETTINGS, 'Impostazioni']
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

  function createIcon(className) {
    var icon = document.createElement('i');
    icon.className = className;
    return icon;
  }

  function appendChildren(parent, children) {
    children.forEach(function (child) {
      if (child == null) return;
      parent.appendChild(typeof child === 'string' ? document.createTextNode(child) : child);
    });
    return parent;
  }

  function createElement(tagName, options) {
    var element = document.createElement(tagName);
    var config = options || {};

    if (config.id) element.id = config.id;
    if (config.className) element.className = config.className;
    if (config.text != null) element.textContent = config.text;

    if (config.attrs) {
      Object.keys(config.attrs).forEach(function (name) {
        var value = config.attrs[name];
        if (value != null) {
          element.setAttribute(name, value);
        }
      });
    }

    if (config.children) {
      appendChildren(element, config.children);
    }

    return element;
  }

  function createSidebarLink(href, iconClass, label, roles) {
    var attrs = { href: href, 'data-admin-link': '' };
    var className = 'flex items-center gap-3 px-4 py-3 rounded-xl';

    if (roles) {
      attrs['data-admin-roles'] = roles;
      className += ' hidden';
    }

    return createElement('a', {
      className: className,
      attrs: attrs,
      children: [createIcon(iconClass), label]
    });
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
    var settingsP = R ? R.getPath(R.NAMES.ADMIN_SETTINGS) : '/admin/settings';
    var accountP = R ? R.getPath(R.NAMES.ACCOUNT) : '/account';

    var navItems = [
      { href: dashboardP, icon: 'fa-solid fa-gauge-high', label: 'Dashboard' },
      { href: filmsP, icon: 'fa-solid fa-film', label: 'Film', roles: 'poweruser,admin' },
      { href: registiP, icon: 'fa-solid fa-user', label: 'Registi', roles: 'poweruser,admin' },
      { href: cinemasP, icon: 'fa-solid fa-building', label: 'Cinema', roles: 'admin' },
      { href: showsP, icon: 'fa-solid fa-clock', label: 'Show' },
      { href: categorieP, icon: 'fa-solid fa-tags', label: 'Categorie', roles: 'poweruser,admin' },
      { divider: true },
      { href: saleP, icon: 'fa-solid fa-chair', label: 'Sale', roles: 'poweruser,admin' },
      { href: creditoP, icon: 'fa-solid fa-coins', label: 'Ricarica Credito' },
      { href: bigliettiP, icon: 'fa-solid fa-qrcode', label: 'Validazione' },
      { href: utentiP, icon: 'fa-solid fa-users-gear', label: 'Utenti', roles: 'admin' },
      { href: rimborsiP, icon: 'fa-solid fa-rotate-left', label: 'Rimborsi', roles: 'poweruser,admin' }
    ];

    var root = createElement('div', { id: 'admin-shell-root' });
    var backdrop = createElement('div', {
      id: 'admin-sidebar-backdrop',
      className: 'fixed inset-0 bg-black/50 z-40 hidden md:hidden'
    });
    var layout = createElement('div', { className: 'flex w-full min-h-screen' });

    var sidebar = createElement('aside', {
      id: 'admin-sidebar',
      className: 'w-64 sidebar-glass flex-shrink-0 flex flex-col fixed md:relative inset-y-0 left-0 z-50 -translate-x-full md:translate-x-0 transition-transform duration-300'
    });

    var brandLink = createElement('a', {
      className: 'flex items-center gap-3',
      attrs: { href: homeP },
      children: [
        createElement('div', {
          className: 'w-10 h-10 bg-brand-gold rounded-lg flex items-center justify-center text-white',
          children: [createIcon('fa-solid fa-film')]
        }),
        createElement('span', {
          className: 'text-xl font-bold text-brand-sidebar-text',
          text: 'CineBase'
        })
      ]
    });

    var nav = createElement('nav', { className: 'flex-1 px-4 space-y-1' });
    navItems.forEach(function (item) {
      if (item.divider) {
        nav.appendChild(createElement('div', { className: 'my-2 border-t border-slate-800/50' }));
        return;
      }

      nav.appendChild(createSidebarLink(item.href, item.icon, item.label, item.roles));
    });

    var themeToggle = createElement('button', {
      id: 'admin-theme-toggle',
      className: 'sidebar-theme-toggle w-full px-4 py-3 rounded-xl text-left',
      attrs: { type: 'button' },
      children: [
        createIcon('fa-solid fa-moon theme-toggle-icon-moon'),
        createIcon('fa-solid fa-sun theme-toggle-icon-sun hidden'),
        createElement('span', { className: 'theme-toggle-label', text: 'Cambia tema' })
      ]
    });

    var sidebarFooter = createElement('div', {
      className: 'p-4 border-t border-slate-800 space-y-1',
      children: [
        themeToggle,
        createElement('a', {
          className: 'flex items-center gap-3 px-4 py-3 rounded-xl text-brand-sidebar-text hover:text-brand-gold transition-colors',
          attrs: { href: settingsP, 'data-admin-roles': 'admin' },
          children: [createIcon('fa-solid fa-gear'), 'Impostazioni']
        })
      ]
    });

    sidebar.append(
      createElement('div', { className: 'p-6', children: [brandLink] }),
      nav,
      sidebarFooter
    );

    var sidebarToggle = createElement('button', {
      id: 'admin-sidebar-toggle',
      className: 'md:hidden p-2 text-brand-on-surface hover:text-brand-gold',
      attrs: {
        type: 'button',
        title: 'Apri menu',
        'aria-label': 'Apri menu laterale'
      },
      children: [createIcon('fa-solid fa-bars text-xl')]
    });

    var userToggle = createElement('button', {
      id: 'admin-user-toggle',
      className: 'flex items-center gap-2 text-sm font-medium text-brand-on-surface',
      attrs: { type: 'button' },
      children: [
        createElement('div', {
          id: 'admin-user-avatar',
          className: 'w-8 h-8 bg-brand-surface-container-highest rounded-full flex items-center justify-center text-brand-on-surface font-semibold',
          text: 'UN'
        }),
        createElement('span', { id: 'admin-user-name', className: 'hidden sm:inline', text: 'Utente' }),
        createElement('span', { id: 'admin-user-role-badge', className: 'hidden text-xs px-1.5 py-0.5 rounded-full font-semibold' })
      ]
    });

    var userMenu = createElement('div', {
      id: 'admin-user-menu',
      className: 'hidden absolute right-0 mt-2 w-56 bg-brand-surface-container rounded-xl shadow-lg border border-brand-outline-variant/10 py-2',
      children: [
        createElement('p', {
          id: 'admin-user-menu-name',
          className: 'px-4 py-2 text-xs text-brand-on-surface-variant'
        }),
        createElement('a', {
          className: 'block px-4 py-2 text-sm text-brand-on-surface hover:text-brand-gold hover:bg-brand-surface-container-high',
          attrs: { href: accountP },
          children: [createIcon('fa-solid fa-user mr-2'), 'Profilo']
        }),
        createElement('a', {
          className: 'block px-4 py-2 text-sm text-brand-on-surface hover:text-brand-gold hover:bg-brand-surface-container-high',
          attrs: { href: accountP + '#tickets-section' },
          children: [createIcon('fa-solid fa-ticket mr-2'), 'Biglietti']
        }),
        createElement('hr', { className: 'my-1 border-brand-outline-variant/20' }),
        createElement('button', {
          id: 'admin-logout-btn',
          className: 'w-full text-left px-4 py-2 text-sm text-red-500 hover:bg-brand-surface-container-high',
          attrs: { type: 'button' },
          children: [createIcon('fa-solid fa-sign-out-alt mr-2'), 'Logout']
        })
      ]
    });

    var header = createElement('header', {
      className: 'bg-brand-surface-container-lowest ambient-shadow-sm border-b border-brand-outline-variant/10 sticky top-0 z-30',
      children: [
        createElement('div', {
          className: 'px-4 sm:px-6 lg:px-8 py-4 flex items-center justify-between gap-4',
          children: [
            createElement('div', {
              className: 'flex items-center gap-4',
              children: [
                sidebarToggle,
                createElement('h1', {
                  className: 'text-xl sm:text-2xl font-bold text-brand-on-surface',
                  text: pageTitle
                })
              ]
            }),
            createElement('div', {
              className: 'flex items-center gap-3',
              children: [
                createElement('div', {
                  className: 'relative',
                  children: [userToggle, userMenu]
                })
              ]
            })
          ]
        })
      ]
    });

    var target = createElement('div', {
      id: 'admin-shell-content',
      className: 'px-4 sm:px-6 lg:px-8 py-8'
    });

    var content = createElement('div', {
      className: 'flex-1 min-h-screen overflow-x-auto',
      children: [header, target]
    });

    layout.append(sidebar, content);
    root.append(backdrop, layout);

    document.body.prepend(root);
    main.className = '';
    target.appendChild(main);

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
