const auditTests = Object.freeze({
  profileSecurity: 'profilo renders security, pagination, export and deletion flows',
  profileSetPassword: 'profilo renders set-password flow when local credentials are missing',
  showsAdmin: 'shows admin page supports pagination, edit, cancellation, detail and delete flows',
  showsSeatPriceDefaults: 'shows admin edit keeps custom seat prices and refreshes default-derived ones when base price changes',
  showsCinemaStaff: 'shows cinema staff page limits actions to authorized cinemas',
  showsAdminPlanner: 'shows admin planner supports multi-sala grid, slot selection and batch submit',
  usersAdmin: 'users admin page supports invite, role, security, assignments, setup password and delete flows',
  ticketValidation: 'ticket validation page supports lookup, validation, auto mode and error state',
  checkoutResult: 'checkout result page renders order, tickets, downloads and auth-aware shared components',
  anonymousSharedLayout: 'anonymous shared navbar and footer stay functional on landing layout pages',
  homeAnonymous: 'home page renders featured films and forbidden toast for anonymous users',
  homeAuthenticated: 'home page switches CTA when the user is authenticated',
  programmazione: 'programmazione covers no-cinema, modal selection, tabs and search states',
  schedaFilm: 'scheda film covers trailer, cinema selection and anonymous booking redirect',
  myCinemasList: 'my cinemas list redirects anonymous users when they set a preferred cinema',
  myCinemaDetail: 'my cinema detail renders schedule and allows saving a preferred cinema',
  acquistaAnonymous: 'acquista redirects anonymous users to login',
  acquistaAuthenticated: 'acquista renders seat selection, hold lifecycle, resume state and order creation',
  pagamentoMain: 'pagamento handles legal blocking, mixed split and credit-only payment',
  pagamentoPaidRedirect: 'pagamento redirects already paid orders to the result page',
  dashboard: 'dashboard renders KPIs, upcoming screenings and revenue stats',
  filmsAdmin: 'films admin supports create, edit and delete flows',
  filmsAdminCoverPreview: 'films admin cover preview supports URL input, file preview and remove',
  cinemasAdmin: 'cinemas admin supports search, create, edit and delete flows',
  categorieAdmin: 'categorie admin supports create, edit and delete flows',
  registiAdmin: 'registi admin supports search, create, edit and delete flows',
  saleAdmin: 'sale admin supports create, seat editor save and delete flows',
  adminSettings: 'admin settings page loads and saves platform configuration',
  refundReview: 'refund review supports filters, detail modal and resolution flow',
  ricaricaCredito: 'ricarica credito supports user search, selection, validation and top-up history',
  login: 'login page covers expired banner, validation failure and successful redirect',
  loginNoProviders: 'login page hides external provider buttons when none are configured',
  registration: 'registration page covers password strength, legal validation, success modal and login redirect',
  registrationNoProviders: 'registration page hides external provider buttons when none are configured',
  forgotPassword: 'forgot password page covers validation and success state',
  resetPassword: 'reset password page covers missing token, validation and success state',
  socialLoginComplete: 'social login completion covers missing code, legal acceptance and redirect',
  legalPages: 'legal pages render shared layout and injected content',
  deletionConfirmation: 'account deletion confirmation page covers invalid and successful token states',
  utcDateHandling: 'utc date handling displays correct time across dashboard and profilo with bare UTC strings',
  filmsStatusFilterAndTmdbImport: 'films admin status filter and TMDB import flow',
  registiFilterSortModal: 'admin registi supports default InCartellone filter, sort dropdown, search and film list modal',
  registaDeleteBlocked: 'regista delete blocked shows specific film count message',
  showsFilmDropdownFilter: 'shows admin dropdown filters InCartellone and toggle InArrivo',
  schedaFilmGoToShowsScroll: 'scheda film go-to-shows button scrolls to visible section',
  salaDisableConfirmation: 'sale admin disable shows confirmation modal and warning icon on shows'
});

const pageStateMatrix = [
  {
    route: '/account',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/profilo.html',
      'frontend/CineBase.Web/wwwroot/js/pages/profilo.js'
    ],
    importance: 'critical',
    targetCoverage: 0.9,
    states: [
      { id: 'security-local-password', description: 'local password security state and change password flow', coveredBy: [auditTests.profileSecurity] },
      { id: 'security-no-local-password', description: 'social-only security state and set-password request flow', coveredBy: [auditTests.profileSetPassword] },
      { id: 'orders-pagination', description: 'orders section pagination', coveredBy: [auditTests.profileSecurity] },
      { id: 'tickets-pagination', description: 'tickets section pagination', coveredBy: [auditTests.profileSecurity] },
      { id: 'export-data', description: 'personal data export flow', coveredBy: [auditTests.profileSecurity] },
      { id: 'delete-account-confirmation', description: 'account deletion modal confirmation flow', coveredBy: [auditTests.profileSecurity] },
      { id: 'utc-date-display', description: 'order dates displayed correctly with bare UTC strings from backend', coveredBy: [auditTests.utcDateHandling] }
    ]
  },
  {
    route: '/admin/shows',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/shows.html',
      'frontend/CineBase.Web/wwwroot/js/pages/shows.js'
    ],
    importance: 'critical',
    targetCoverage: 0.9,
    states: [
      { id: 'admin-pagination', description: 'admin pagination across multiple pages', coveredBy: [auditTests.showsAdmin] },
      { id: 'admin-edit-modal', description: 'edit modal open and close', coveredBy: [auditTests.showsAdmin] },
      { id: 'admin-seat-price-default-refresh', description: 'edit save refreshes default-derived seat prices while keeping custom overrides', coveredBy: [auditTests.showsSeatPriceDefaults] },
      { id: 'admin-cancel-flow', description: 'show cancellation preview and confirmation', coveredBy: [auditTests.showsAdmin] },
      { id: 'admin-cancellation-detail', description: 'cancellation detail modal and process action', coveredBy: [auditTests.showsAdmin] },
      { id: 'admin-delete-flow', description: 'delete confirmation and table refresh', coveredBy: [auditTests.showsAdmin] },
      { id: 'staff-authorized-scope', description: 'cinema staff scoped filters and allowed actions', coveredBy: [auditTests.showsCinemaStaff] },
      { id: 'staff-create-modal', description: 'cinema staff modal opens with restricted cinema options', coveredBy: [auditTests.showsCinemaStaff] },
      { id: 'admin-planner-modal', description: 'planner modal open, grid render, slot selection and batch submit', coveredBy: [auditTests.showsAdminPlanner] },
      { id: 'film-dropdown-InCartellone', description: 'film dropdown shows InCartellone films', coveredBy: [auditTests.showsFilmDropdownFilter] },
      { id: 'film-dropdown-toggle-InArrivo', description: 'toggle includes InArrivo films in dropdown', coveredBy: [auditTests.showsFilmDropdownFilter] }
    ]
  },
  {
    route: '/admin/utenti',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/utenti.html',
      'frontend/CineBase.Web/wwwroot/js/pages/utenti.js'
    ],
    importance: 'critical',
    targetCoverage: 0.9,
    states: [
      { id: 'pagination', description: 'paginated table navigation', coveredBy: [auditTests.usersAdmin] },
      { id: 'invite-flow', description: 'invite modal with CinemaStaff assignments', coveredBy: [auditTests.usersAdmin] },
      { id: 'security-modal', description: 'user security detail modal', coveredBy: [auditTests.usersAdmin] },
      { id: 'role-change', description: 'role change modal and update flow', coveredBy: [auditTests.usersAdmin] },
      { id: 'assignments-flow', description: 'cinema assignments modal submit flow', coveredBy: [auditTests.usersAdmin] },
      { id: 'send-password-setup', description: 'password setup confirmation modal', coveredBy: [auditTests.usersAdmin] },
      { id: 'delete-user', description: 'delete user confirmation and table refresh', coveredBy: [auditTests.usersAdmin] }
    ]
  },
  {
    route: '/admin/biglietti/validazione',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/validazione-biglietti.html',
      'frontend/CineBase.Web/wwwroot/js/pages/validazione-biglietti.js'
    ],
    importance: 'critical',
    targetCoverage: 0.9,
    states: [
      { id: 'lookup-flow', description: 'ticket lookup and detail rendering', coveredBy: [auditTests.ticketValidation] },
      { id: 'manual-validate', description: 'manual validation result and recent list update', coveredBy: [auditTests.ticketValidation] },
      { id: 'auto-mode', description: 'auto mode validation path', coveredBy: [auditTests.ticketValidation] },
      { id: 'lookup-error', description: 'not-found lookup state', coveredBy: [auditTests.ticketValidation] }
    ]
  },
  {
    route: '/prenotazione/esito/:orderId',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/esito-acquisto.html',
      'frontend/CineBase.Web/wwwroot/js/pages/esito-acquisto.js'
    ],
    importance: 'high',
    targetCoverage: 0.8,
    states: [
      { id: 'success-summary', description: 'success header and order summary render', coveredBy: [auditTests.checkoutResult] },
      { id: 'download-pdf', description: 'ticket pdf download action', coveredBy: [auditTests.checkoutResult] },
      { id: 'auth-aware-shared-ui', description: 'authenticated shared navbar and footer links', coveredBy: [auditTests.checkoutResult] }
    ]
  },
  {
    route: '/',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/index.html',
      'frontend/CineBase.Web/wwwroot/js/pages/home.js'
    ],
    importance: 'high',
    targetCoverage: 0.8,
    states: [
      { id: 'forbidden-toast', description: 'forbidden query toast and query cleanup', coveredBy: [auditTests.homeAnonymous] },
      { id: 'featured-grid-anonymous', description: 'featured grid and anonymous CTA', coveredBy: [auditTests.homeAnonymous] },
      { id: 'featured-grid-authenticated', description: 'authenticated featured CTA variant', coveredBy: [auditTests.homeAuthenticated] }
    ]
  },
  {
    route: '/programmazione',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/programmazione.html',
      'frontend/CineBase.Web/wwwroot/js/pages/programmazione.js'
    ],
    importance: 'critical',
    targetCoverage: 0.9,
    states: [
      { id: 'no-cinema-state', description: 'no selected cinema state', coveredBy: [auditTests.programmazione] },
      { id: 'cinema-modal-selection', description: 'cinema modal open and selection', coveredBy: [auditTests.programmazione] },
      { id: 'selected-cinema-header', description: 'selected cinema header render', coveredBy: [auditTests.programmazione] },
      { id: 'tab-switch-and-load-more', description: 'tab switch to full catalog and load-more visibility', coveredBy: [auditTests.programmazione] },
      { id: 'search-filter', description: 'search filtering in the selected cinema context', coveredBy: [auditTests.programmazione] }
    ]
  },
  {
    route: '/film/:id',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/scheda-film.html',
      'frontend/CineBase.Web/wwwroot/js/pages/scheda-film.js'
    ],
    importance: 'critical',
    targetCoverage: 0.9,
    states: [
      { id: 'no-cinema-warning', description: 'warning state when no cinema is selected', coveredBy: [auditTests.schedaFilm] },
      { id: 'trailer-open-close', description: 'trailer player open and close', coveredBy: [auditTests.schedaFilm] },
      { id: 'cinema-modal-selection', description: 'cinema selection modal flow', coveredBy: [auditTests.schedaFilm] },
      { id: 'shows-render', description: 'show list render after cinema selection', coveredBy: [auditTests.schedaFilm] },
      { id: 'anonymous-booking-redirect', description: 'redirect to login when clicking a show anonymously', coveredBy: [auditTests.schedaFilm] },
      { id: 'go-to-shows-scroll', description: 'go-to-shows button scrolls to visible section', coveredBy: [auditTests.schedaFilmGoToShowsScroll] }
    ]
  },
  {
    route: '/cinema',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/my-cinemas.html',
      'frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js'
    ],
    importance: 'high',
    targetCoverage: 0.8,
    states: [
      { id: 'list-render', description: 'cinema list render with cards', coveredBy: [auditTests.myCinemasList] },
      { id: 'anonymous-preferred-redirect', description: 'redirect to login when anonymous user sets preferred cinema', coveredBy: [auditTests.myCinemasList] }
    ]
  },
  {
    route: '/cinema/:id',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/my-cinemas.html',
      'frontend/CineBase.Web/wwwroot/js/pages/my-cinemas.js'
    ],
    importance: 'high',
    targetCoverage: 0.8,
    states: [
      { id: 'detail-render', description: 'cinema detail view render', coveredBy: [auditTests.myCinemaDetail] },
      { id: 'schedule-render', description: 'daily schedule render with shows', coveredBy: [auditTests.myCinemaDetail] },
      { id: 'set-preferred-authenticated', description: 'authenticated preferred cinema save flow', coveredBy: [auditTests.myCinemaDetail] }
    ]
  },
  {
    route: '/prenotazione/posti/:showId',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/acquista.html',
      'frontend/CineBase.Web/wwwroot/js/pages/acquista.js'
    ],
    importance: 'critical',
    targetCoverage: 0.9,
    states: [
      { id: 'anonymous-redirect', description: 'redirect to login when unauthenticated', coveredBy: [auditTests.acquistaAnonymous] },
      { id: 'public-price-range', description: 'public show price range reflects real seat prices including zero', coveredBy: [auditTests.acquistaAuthenticated] },
      { id: 'seatmap-render', description: 'seat map and summary render', coveredBy: [auditTests.acquistaAuthenticated] },
      { id: 'seat-selection-hold', description: 'seat selection creates hold and countdown', coveredBy: [auditTests.acquistaAuthenticated] },
      { id: 'multi-seat-summary', description: 'multiple seats update summary', coveredBy: [auditTests.acquistaAuthenticated] },
      { id: 'deselect-refresh', description: 'deselecting a seat refreshes hold state', coveredBy: [auditTests.acquistaAuthenticated] },
      { id: 'order-creation-redirect', description: 'continue creates order and redirects to payment', coveredBy: [auditTests.acquistaAuthenticated] },
      { id: 'resume-held-by-me', description: 'held-by-me seats rebuild summary and resume pending payment on return', coveredBy: [auditTests.acquistaAuthenticated] }
    ]
  },
  {
    route: '/prenotazione/pagamento/:orderId',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/pagamento.html',
      'frontend/CineBase.Web/wwwroot/js/pages/pagamento.js'
    ],
    importance: 'critical',
    targetCoverage: 0.9,
    states: [
      { id: 'paid-order-redirect', description: 'already paid order redirects to result page', coveredBy: [auditTests.pagamentoPaidRedirect] },
      { id: 'legal-blocking', description: 'checkout legal checkbox blocks payment', coveredBy: [auditTests.pagamentoMain] },
      { id: 'mixed-split', description: 'mixed payment slider and split labels', coveredBy: [auditTests.pagamentoMain] },
      { id: 'credit-only-payment', description: 'credit-only payment success redirect', coveredBy: [auditTests.pagamentoMain] }
    ]
  },
  {
    route: '/admin',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/dashboard.html',
      'frontend/CineBase.Web/wwwroot/js/pages/dashboard.js'
    ],
    importance: 'standard',
    targetCoverage: 0.7,
    states: [
      { id: 'kpi-render', description: 'overview KPI cards render', coveredBy: [auditTests.dashboard] },
      { id: 'upcoming-shows-list', description: 'upcoming shows table render', coveredBy: [auditTests.dashboard] },
      { id: 'revenue-cards', description: 'revenue summary cards with delta percentage', coveredBy: [auditTests.dashboard] },
      { id: 'revenue-chart', description: 'revenue trend chart with bars and cumulative line', coveredBy: [auditTests.dashboard] },
      { id: 'cinema-filter', description: 'cinema filter for revenue data', coveredBy: [auditTests.dashboard] },
      { id: 'top-films-ranking', description: 'top films ranking table with period filter', coveredBy: [auditTests.dashboard] },
      { id: 'utc-date-display', description: 'show dates displayed correctly with bare UTC strings from backend', coveredBy: [auditTests.utcDateHandling] }
    ]
  },
  {
    route: '/admin/films',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/films.html',
      'frontend/CineBase.Web/wwwroot/js/pages/films.js'
    ],
    importance: 'high',
    targetCoverage: 0.8,
    states: [
      { id: 'stats-render', description: 'catalog stats render', coveredBy: [auditTests.filmsAdmin] },
      { id: 'create-film', description: 'create film flow', coveredBy: [auditTests.filmsAdmin] },
      { id: 'edit-film', description: 'edit film flow', coveredBy: [auditTests.filmsAdmin] },
      { id: 'delete-film', description: 'delete film flow', coveredBy: [auditTests.filmsAdmin] },
      { id: 'cover-preview', description: 'cover preview panel with URL input, file preview and remove', coveredBy: [auditTests.filmsAdminCoverPreview] },
      { id: 'status-filter-InArrivo', description: 'filter by InArrivo status', coveredBy: [auditTests.filmsStatusFilterAndTmdbImport] },
      { id: 'status-filter-InCartellone', description: 'filter by InCartellone status', coveredBy: [auditTests.filmsStatusFilterAndTmdbImport] },
      { id: 'form-new-fields', description: 'descrizione lunga, cast text, data rilascio, stato in edit form', coveredBy: [auditTests.filmsStatusFilterAndTmdbImport] },
      { id: 'tmdb-import-flow', description: 'TMDB import modal search, preview and import', coveredBy: [auditTests.filmsStatusFilterAndTmdbImport] }
    ]
  },
  {
    route: '/admin/cinema',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/cinemas.html',
      'frontend/CineBase.Web/wwwroot/js/pages/cinemas.js'
    ],
    importance: 'high',
    targetCoverage: 0.8,
    states: [
      { id: 'search', description: 'search/filter state', coveredBy: [auditTests.cinemasAdmin] },
      { id: 'create-cinema', description: 'create cinema flow', coveredBy: [auditTests.cinemasAdmin] },
      { id: 'edit-cinema', description: 'edit cinema flow', coveredBy: [auditTests.cinemasAdmin] },
      { id: 'delete-cinema', description: 'delete cinema flow', coveredBy: [auditTests.cinemasAdmin] }
    ]
  },
  {
    route: '/admin/categorie',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/categorie.html',
      'frontend/CineBase.Web/wwwroot/js/pages/categorie.js'
    ],
    importance: 'standard',
    targetCoverage: 0.7,
    states: [
      { id: 'create-category', description: 'create category flow', coveredBy: [auditTests.categorieAdmin] },
      { id: 'edit-category', description: 'edit category flow', coveredBy: [auditTests.categorieAdmin] },
      { id: 'delete-category', description: 'delete category flow', coveredBy: [auditTests.categorieAdmin] }
    ]
  },
  {
    route: '/admin/registi',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/registi.html',
      'frontend/CineBase.Web/wwwroot/js/pages/registi.js'
    ],
    importance: 'high',
    targetCoverage: 0.8,
    states: [
      { id: 'default-InCartellone', description: 'default filter shows InCartellone registi only', coveredBy: [auditTests.registiFilterSortModal] },
      { id: 'sort-recenti', description: 'sort by recenti orders by CreatedAtUtc', coveredBy: [auditTests.registiFilterSortModal] },
      { id: 'sort-nome-az', description: 'sort by nome A-Z uses alphabetical order', coveredBy: [auditTests.registiFilterSortModal] },
      { id: 'sort-piu-film', description: 'sort by più film orders by film count desc', coveredBy: [auditTests.registiFilterSortModal] },
      { id: 'search-combined', description: 'search combined with active sort/filter', coveredBy: [auditTests.registiFilterSortModal] },
      { id: 'film-list-modal', description: 'film list modal shows title, year and status', coveredBy: [auditTests.registiFilterSortModal] },
      { id: 'search', description: 'search/filter state', coveredBy: [auditTests.registiAdmin] },
      { id: 'create-director', description: 'create director flow', coveredBy: [auditTests.registiAdmin] },
      { id: 'edit-director', description: 'edit director flow', coveredBy: [auditTests.registiAdmin] },
      { id: 'delete-director', description: 'delete director flow', coveredBy: [auditTests.registiAdmin] },
      { id: 'delete-blocked', description: 'delete blocked with film count message', coveredBy: [auditTests.registaDeleteBlocked] }
    ]
  },
  {
    route: '/admin/sale',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/sale.html',
      'frontend/CineBase.Web/wwwroot/js/pages/sale.js'
    ],
    importance: 'high',
    targetCoverage: 0.8,
    states: [
      { id: 'cinema-selection-load', description: 'load sale table after cinema selection', coveredBy: [auditTests.saleAdmin] },
      { id: 'create-sala', description: 'create sala flow', coveredBy: [auditTests.saleAdmin] },
      { id: 'seat-editor-save', description: 'seat editor generate and save flow', coveredBy: [auditTests.saleAdmin] },
      { id: 'delete-sala', description: 'delete sala flow', coveredBy: [auditTests.saleAdmin] },
      { id: 'disabled-sala-badge', description: 'disabled sala shows Non attiva badge and unchecked checkbox', coveredBy: [auditTests.salaDisableConfirmation] }
    ]
  },
  {
    route: '/admin/settings',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/settings.html',
      'frontend/CineBase.Web/wwwroot/js/pages/settings.js'
    ],
    importance: 'high',
    targetCoverage: 0.8,
    states: [
      { id: 'page-render', description: 'settings page renders with default values', coveredBy: [auditTests.adminSettings] },
      { id: 'save-flow', description: 'settings save updates values and shows toast', coveredBy: [auditTests.adminSettings] }
    ]
  },
  {
    route: '/admin/rimborsi/revisioni',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/refund-review.html',
      'frontend/CineBase.Web/wwwroot/js/pages/refund-review.js'
    ],
    importance: 'high',
    targetCoverage: 0.8,
    states: [
      { id: 'kpi-and-filter', description: 'KPI cards plus filter/search flow', coveredBy: [auditTests.refundReview] },
      { id: 'detail-modal', description: 'detail modal render', coveredBy: [auditTests.refundReview] },
      { id: 'resolution-flow', description: 'resolve review action', coveredBy: [auditTests.refundReview] }
    ]
  },
  {
    route: '/admin/credito/ricariche',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/ricarica-credito.html',
      'frontend/CineBase.Web/wwwroot/js/pages/ricarica-credito.js'
    ],
    importance: 'high',
    targetCoverage: 0.8,
    states: [
      { id: 'search-results', description: 'user search result cards render', coveredBy: [auditTests.ricaricaCredito] },
      { id: 'selected-user-panel', description: 'selected user panel render', coveredBy: [auditTests.ricaricaCredito] },
      { id: 'top-up-history-update', description: 'top-up updates balance and history', coveredBy: [auditTests.ricaricaCredito] }
    ]
  },
  {
    route: '/accedi',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/login.html',
      'frontend/CineBase.Web/wwwroot/js/pages/login.js'
    ],
    importance: 'high',
    targetCoverage: 0.8,
    states: [
      { id: 'expired-and-social-banners', description: 'expired session and social error banners', coveredBy: [auditTests.login] },
      { id: 'password-toggle', description: 'password visibility toggle', coveredBy: [auditTests.login] },
      { id: 'invalid-credentials', description: 'invalid credentials error flow', coveredBy: [auditTests.login] },
      { id: 'success-redirect', description: 'successful login redirect flow', coveredBy: [auditTests.login] },
      { id: 'providers-hidden-when-unconfigured', description: 'social buttons hidden when backend exposes no providers', coveredBy: [auditTests.loginNoProviders] }
    ]
  },
  {
    route: '/registrati',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/registrazione.html',
      'frontend/CineBase.Web/wwwroot/js/pages/registrazione.js'
    ],
    importance: 'high',
    targetCoverage: 0.8,
    states: [
      { id: 'password-strength', description: 'password strength meter changes', coveredBy: [auditTests.registration] },
      { id: 'confirm-mismatch', description: 'confirm password mismatch', coveredBy: [auditTests.registration] },
      { id: 'legal-validation', description: 'privacy and terms validation', coveredBy: [auditTests.registration] },
      { id: 'success-redirect', description: 'successful registration redirect', coveredBy: [auditTests.registration] },
      { id: 'providers-hidden-when-unconfigured', description: 'social buttons hidden when backend exposes no providers', coveredBy: [auditTests.registrationNoProviders] }
    ]
  },
  {
    route: '/password/dimenticata',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/recupera-password.html',
      'frontend/CineBase.Web/wwwroot/js/pages/recupera-password.js'
    ],
    importance: 'standard',
    targetCoverage: 0.7,
    states: [
      { id: 'render-state', description: 'page render and interactive form presence', coveredBy: [auditTests.forgotPassword] },
      { id: 'success-state', description: 'success card after request', coveredBy: [auditTests.forgotPassword] }
    ]
  },
  {
    route: '/password/reimposta',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/reimposta-password.html',
      'frontend/CineBase.Web/wwwroot/js/pages/reimposta-password.js'
    ],
    importance: 'high',
    targetCoverage: 0.8,
    states: [
      { id: 'missing-token', description: 'invalid token card for missing token', coveredBy: [auditTests.resetPassword] },
      { id: 'confirm-mismatch', description: 'confirm password mismatch', coveredBy: [auditTests.resetPassword] },
      { id: 'success-state', description: 'success card after reset', coveredBy: [auditTests.resetPassword] }
    ]
  },
  {
    route: '/accesso/social/callback',
    pageFiles: [
      'frontend/CineBase.Web/wwwroot/social-login-complete.html',
      'frontend/CineBase.Web/wwwroot/js/pages/social-login-complete.js'
    ],
    importance: 'high',
    targetCoverage: 0.8,
    states: [
      { id: 'missing-code', description: 'missing code error state', coveredBy: [auditTests.socialLoginComplete] },
      { id: 'legal-acceptance-validation', description: 'legal acceptance validation', coveredBy: [auditTests.socialLoginComplete] },
      { id: 'success-redirect', description: 'successful completion redirect', coveredBy: [auditTests.socialLoginComplete] }
    ]
  },
  {
    route: '/privacy',
    pageFiles: ['frontend/CineBase.Web/wwwroot/privacy.html'],
    importance: 'standard',
    targetCoverage: 0.7,
    states: [
      { id: 'shared-layout', description: 'shared anonymous navbar/footer render', coveredBy: [auditTests.anonymousSharedLayout] },
      { id: 'content-render', description: 'privacy content injected correctly', coveredBy: [auditTests.legalPages] }
    ]
  },
  {
    route: '/cookie',
    pageFiles: ['frontend/CineBase.Web/wwwroot/cookie.html'],
    importance: 'standard',
    targetCoverage: 0.7,
    states: [
      { id: 'content-render', description: 'cookie content injected correctly', coveredBy: [auditTests.legalPages] }
    ]
  },
  {
    route: '/termini-e-condizioni',
    pageFiles: ['frontend/CineBase.Web/wwwroot/termini-condizioni.html'],
    importance: 'standard',
    targetCoverage: 0.7,
    states: [
      { id: 'content-render', description: 'terms content injected correctly', coveredBy: [auditTests.legalPages] }
    ]
  },
  {
    route: '/account/cancellazione/conferma',
    pageFiles: ['frontend/CineBase.Web/wwwroot/conferma-cancellazione.html'],
    importance: 'high',
    targetCoverage: 0.8,
    states: [
      { id: 'missing-token-error', description: 'error state without token', coveredBy: [auditTests.deletionConfirmation] },
      { id: 'valid-token-success', description: 'success state with valid token', coveredBy: [auditTests.deletionConfirmation] }
    ]
  }
];

module.exports = {
  auditTests,
  pageStateMatrix
};
