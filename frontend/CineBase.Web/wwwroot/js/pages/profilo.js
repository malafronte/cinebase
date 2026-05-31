let profiloData = null;
let creditoData = null;
let cinemaPreferito = null;
let securityData = null;
let ordiniData = [];
let bigliettiData = [];
let ordiniCurrentPage = 1;
let bigliettiCurrentPage = 1;

const PROFILE_PAGE_SIZE = 5;
const SELECTED_CINEMA_STORAGE_KEY = 'cb_selected_cinema';
const PROFILE_SECTION_IDS = [
  'personal-section',
  'security-section',
  'preferences-section',
  'orders-section',
  'tickets-section'
];

function routePath(routeName, params, fallback) {
  return window.Routes?.getPath?.(routeName, params) || fallback;
}

function escapeHtml(value) {
  return String(value == null ? '' : value)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function createElement(tagName, className, textContent) {
  const element = document.createElement(tagName);
  if (className) element.className = className;
  if (textContent != null) element.textContent = String(textContent);
  return element;
}

function createIcon(className) {
  return createElement('i', className);
}

function replaceElementChildren(element, ...children) {
  if (!element) return;
  element.replaceChildren(...children.filter(Boolean));
}

function createTextMessage(className, text, iconClassName) {
  const message = createElement('p', className);
  if (iconClassName) message.append(createIcon(iconClassName), document.createTextNode(text));
  else message.textContent = text;
  return message;
}

function createEmptyState(iconClassName, title, message) {
  const wrapper = createElement('div', 'text-center py-8 text-brand-on-surface-variant');
  const icon = createIcon(iconClassName);
  icon.classList.add('text-4xl', 'mb-3', 'opacity-40');
  wrapper.append(
    icon,
    createElement('p', 'font-medium', title),
    createElement('p', 'text-sm mt-1', message)
  );
  return wrapper;
}

function createActionLink(href, className, iconClassName, text, title) {
  const link = createElement('a', className);
  link.href = href;
  if (title) {
    link.title = title;
    link.setAttribute('aria-label', title);
  }
  if (iconClassName) link.appendChild(createIcon(iconClassName));
  if (text) link.appendChild(document.createTextNode(text));
  return link;
}

function setButtonIconText(button, iconClassName, text) {
  if (!button) return;
  button.replaceChildren();
  button.append(createIcon(iconClassName), document.createTextNode(text));
}

function setButtonLabelWithChevron(button, iconClassName, text) {
  if (!button) return;
  const label = createElement('span');
  label.append(createIcon(iconClassName), document.createTextNode(text));
  button.replaceChildren(label, createIcon('fa-solid fa-chevron-right text-brand-on-surface-variant text-xs'));
}

function createStatusBadge(className, iconClassName, text) {
  const badge = createElement('span', className);
  if (iconClassName) badge.append(createIcon(iconClassName), document.createTextNode(text));
  else badge.textContent = text;
  return badge;
}

function createSecurityAlert(id, className, iconClassName, text, messageSpanId) {
  const alert = createElement('div', className);
  alert.id = id;
  const icon = createIcon(iconClassName);
  alert.appendChild(icon);
  if (messageSpanId) {
    const span = createElement('span', null, text);
    span.id = messageSpanId;
    alert.appendChild(span);
  } else {
    alert.appendChild(createElement('span', null, text));
  }
  return alert;
}

function createSummaryLine(iconClassName, text, className) {
  const line = createElement('p', className || 'text-sm text-brand-on-surface-variant');
  if (iconClassName) line.append(createIcon(iconClassName), document.createTextNode(text));
  else line.textContent = text;
  return line;
}

function createSecurityProviderRow(provider) {
  const isGoogle = provider.provider === 'Google' || provider.provider === 'google';
  const iconClassName = isGoogle ? 'fa-brands fa-google text-blue-500' : 'fa-brands fa-microsoft text-blue-600';
  const bgClassName = isGoogle ? 'bg-blue-500/15' : 'bg-blue-600/15';
  const row = createElement('div', 'flex items-center justify-between py-3 border-b border-brand-outline-variant/20');
  const left = createElement('div', 'flex items-center gap-3');
  const iconWrapper = createElement('div', `w-10 h-10 rounded-lg ${bgClassName} flex items-center justify-center`);
  iconWrapper.appendChild(createIcon(iconClassName));
  const details = createElement('div');
  details.append(
    createElement('p', 'font-medium text-brand-on-surface text-sm', isGoogle ? 'Google' : 'Microsoft'),
    createElement('p', 'text-xs text-brand-on-surface-variant', `Collegato il ${parseUtcDateTime(provider.linkedAtUtc).toLocaleDateString('it-IT')}${provider.lastLoginAtUtc ? ' · Ultimo accesso: ' + parseUtcDateTime(provider.lastLoginAtUtc).toLocaleDateString('it-IT') : ''}`)
  );
  left.append(iconWrapper, details);
  row.appendChild(left);
  return row;
}

function createSecurityCard(isLocalEnabled, lastChangedText) {
  const card = createElement('div', 'flex items-center justify-between py-3 border-b border-brand-outline-variant/20');
  const left = createElement('div', 'flex items-center gap-3');
  const iconWrapper = createElement('div', `w-10 h-10 rounded-lg ${isLocalEnabled ? 'bg-emerald-500/15' : 'bg-amber-500/15'} flex items-center justify-center`);
  iconWrapper.appendChild(createIcon(isLocalEnabled ? 'fa-solid fa-lock text-emerald-500' : 'fa-solid fa-key text-amber-500'));
  const details = createElement('div');
  details.append(
    createElement('p', 'font-medium text-brand-on-surface text-sm', isLocalEnabled ? 'Password locale' : 'Nessuna password locale'),
    createElement('p', 'text-xs text-brand-on-surface-variant', isLocalEnabled ? `Ultimo cambio: ${lastChangedText}` : 'Accedi solo con provider esterni')
  );
  left.append(iconWrapper, details);

  const badge = createStatusBadge(
    `inline-flex items-center gap-1 px-2 py-1 rounded-full text-xs font-semibold ${isLocalEnabled ? 'bg-emerald-500/15 text-emerald-500' : 'bg-amber-500/15 text-amber-500'}`,
    isLocalEnabled ? 'fa-solid fa-check text-[10px]' : 'fa-solid fa-exclamation text-[10px]',
    isLocalEnabled ? 'Attiva' : 'Non impostata'
  );
  card.append(left, badge);
  return card;
}

function createChangePasswordSection() {
  const outer = createElement('div', 'mt-4');
  const section = createElement('div', 'border border-brand-outline-variant/20 rounded-xl p-4');
  section.id = 'change-password-section';
  section.appendChild(createElement('h3', 'font-semibold text-brand-on-surface mb-3', 'Cambia Password'));
  section.append(
    createSecurityAlert('cp-error', 'hidden bg-brand-error-container border border-brand-error/30 text-brand-error px-3 py-2 rounded-lg mb-3 text-xs', 'fa-solid fa-circle-exclamation mr-1', '', 'cp-error-msg'),
    createSecurityAlert('cp-success', 'hidden bg-emerald-500/15 border border-emerald-500/30 text-emerald-500 px-3 py-2 rounded-lg mb-3 text-xs', 'fa-solid fa-check-circle mr-1', 'Password modificata. Effettua di nuovo il login.')
  );

  const fields = createElement('div', 'space-y-3');
  [
    ['cp-current', 'Password attuale', 'Password attuale', 'current-password', null],
    ['cp-new', 'Nuova password', 'Minimo 8 caratteri', 'new-password', '8'],
    ['cp-confirm', 'Conferma nuova password', 'Ripeti la password', 'new-password', null]
  ].forEach(([id, labelText, placeholder, autocomplete, minLength]) => {
    const field = createElement('div');
    const label = createElement('label', 'block text-xs font-medium text-brand-on-surface-variant mb-1', labelText);
    label.htmlFor = id;
    const input = createElement('input', 'ghost-input w-full px-3 py-2 text-sm rounded-lg');
    input.type = 'password';
    input.id = id;
    input.placeholder = placeholder;
    input.autocomplete = autocomplete;
    if (minLength) input.minLength = Number(minLength);
    field.append(label, input);
    fields.appendChild(field);
  });
  const button = createElement('button', 'btn-gold w-full py-2 text-sm font-semibold rounded-lg');
  button.type = 'button';
  button.id = 'cp-btn';
  button.append(
    createElement('span', null, 'Cambia Password'),
    (() => {
      const loader = createElement('span', 'hidden');
      loader.id = 'cp-btn-loader';
      loader.append(createIcon('fa-solid fa-spinner fa-spin mr-2'), document.createTextNode('Cambio in corso...'));
      return loader;
    })()
  );
  button.firstChild.id = 'cp-btn-text';
  fields.appendChild(button);
  section.appendChild(fields);
  outer.appendChild(section);
  return outer;
}

function createSetPasswordSection() {
  const outer = createElement('div', 'mt-4');
  const button = createElement('button', 'btn-gold w-full py-2 text-sm font-semibold rounded-lg');
  button.type = 'button';
  button.id = 'btn-set-password';
  button.append(createIcon('fa-solid fa-key mr-2'), document.createTextNode('Imposta una password'));
  outer.append(
    button,
    createElement('p', 'text-xs text-brand-on-surface-variant text-center mt-2', 'Riceverai un link via email per impostare una password locale'),
    createSecurityAlert('sp-success', 'hidden bg-emerald-500/15 border border-emerald-500/30 text-emerald-500 px-3 py-2 rounded-lg mt-3 text-xs', 'fa-solid fa-check-circle mr-1', 'Link per impostare la password inviato via email.')
  );
  return outer;
}

function createPrivacySection() {
  const section = createElement('div', 'mt-6 pt-4 border-t border-brand-outline-variant/20');
  const title = createElement('h3', 'font-semibold text-brand-on-surface mb-3');
  title.append(createIcon('fa-solid fa-shield-halved mr-2'), document.createTextNode('Privacy e dati'));
  section.appendChild(title);

  const actions = createElement('div', 'space-y-2');
  const exportButton = createElement('button', 'ghost-input w-full text-left px-3 py-2 text-sm rounded-lg flex items-center justify-between hover:bg-brand-surface-container');
  exportButton.type = 'button';
  exportButton.id = 'btn-export-data';
  const exportLabel = createElement('span');
  exportLabel.append(createIcon('fa-solid fa-download mr-2'), document.createTextNode('Esporta i miei dati'));
  exportButton.append(exportLabel, createIcon('fa-solid fa-chevron-right text-brand-on-surface-variant text-xs'));

  const deleteButton = createElement('button', 'ghost-input w-full text-left px-3 py-2 text-sm rounded-lg flex items-center justify-between hover:bg-brand-error-container/50 text-red-600 dark:text-red-400');
  deleteButton.type = 'button';
  deleteButton.id = 'btn-delete-account';
  const deleteLabel = createElement('span');
  deleteLabel.append(createIcon('fa-solid fa-trash-can mr-2'), document.createTextNode('Cancella il mio account'));
  deleteButton.append(deleteLabel, createIcon('fa-solid fa-chevron-right text-xs'));
  actions.append(exportButton, deleteButton);
  section.appendChild(actions);
  section.append(
    createSecurityAlert('export-success', 'hidden bg-emerald-500/15 border border-emerald-500/30 text-emerald-500 px-3 py-2 rounded-lg mt-3 text-xs', 'fa-solid fa-check-circle mr-1', 'Dati esportati con successo.'),
    createSecurityAlert('deletion-success', 'hidden bg-emerald-500/15 border border-emerald-500/30 text-emerald-500 px-3 py-2 rounded-lg mt-3 text-xs', 'fa-solid fa-check-circle mr-1', 'Ti abbiamo inviato un\'email di conferma. Clicca il link per completare la cancellazione.'),
    createSecurityAlert('gdpr-error', 'hidden bg-brand-error-container border border-brand-error/30 text-brand-error px-3 py-2 rounded-lg mt-3 text-xs', 'fa-solid fa-circle-exclamation mr-1', '', 'gdpr-error-msg')
  );
  return section;
}

document.addEventListener('DOMContentLoaded', async () => {
  await (Auth?.whenReady?.() || Promise.resolve());
  if (!Auth?.isLoggedIn?.()) {
    const redirectUrl = window.location.pathname + window.location.search;
    if (Auth?.redirectToLogin) {
      Auth.redirectToLogin(redirectUrl);
    } else {
      const loginPath = routePath(window.Routes?.NAMES.ACCEDI, null, '/accedi');
      window.location.replace(`${loginPath}?redirect=${encodeURIComponent(redirectUrl)}`);
    }
    return;
  }

  setupProfileAccordions();
  setupPaginationControls();

  await Promise.all([
    loadProfilo(),
    loadCredito(),
    loadCinemaPreferito(),
    loadOrdini(),
    loadBiglietti(),
    loadSecurity(),
  ]);

  setupProfiloForm();
  setupChangePasswordForm();
  setupSetPasswordButton();
});

function setupPaginationControls() {
  document.getElementById('ordini-prev')?.addEventListener('click', goToOrdiniPrevPage);
  document.getElementById('ordini-next')?.addEventListener('click', goToOrdiniNextPage);
  document.getElementById('biglietti-prev')?.addEventListener('click', goToBigliettiPrevPage);
  document.getElementById('biglietti-next')?.addEventListener('click', goToBigliettiNextPage);
}

function setupProfileAccordions() {
  if (document.body.dataset.profileAccordionsBound === 'true') return;
  document.body.dataset.profileAccordionsBound = 'true';

  document.querySelectorAll('.profile-accordion-trigger').forEach(trigger => {
    trigger.addEventListener('click', () => {
      const sectionId = trigger.dataset.sectionTarget;
      const isOpen = trigger.getAttribute('aria-expanded') === 'true';
      setProfileSectionOpen(sectionId, !isOpen, true);
    });
  });

  document.querySelectorAll('[data-open-section]').forEach(menuItem => {
    menuItem.addEventListener('click', () => {
      openProfileSection(menuItem.dataset.openSection, true);
    });
  });

  document.addEventListener('click', (event) => {
    const link = event.target.closest('a[href*="/account#"], a[href^="#"]');
    if (!link) return;

    const href = link.getAttribute('href') || '';
    const sectionId = href.split('#')[1];
    if (!PROFILE_SECTION_IDS.includes(sectionId)) return;

    event.preventDefault();
    openProfileSection(sectionId, true);
  });

  const hashSectionId = window.location.hash ? window.location.hash.slice(1) : null;
  if (PROFILE_SECTION_IDS.includes(hashSectionId)) {
    openProfileSection(hashSectionId, false);
  }

  window.addEventListener('hashchange', () => {
    const sectionId = window.location.hash ? window.location.hash.slice(1) : null;
    if (PROFILE_SECTION_IDS.includes(sectionId)) {
      openProfileSection(sectionId, true);
    }
  });
}

function openProfileSection(sectionId, shouldScroll) {
  setProfileSectionOpen(sectionId, true, shouldScroll);
}

function setProfileSectionOpen(sectionId, shouldOpen, shouldScroll) {
  if (!PROFILE_SECTION_IDS.includes(sectionId)) return;

  if (shouldOpen) {
    PROFILE_SECTION_IDS.forEach(id => {
      if (id !== sectionId) setProfileSectionState(id, false);
    });
  }

  setProfileSectionState(sectionId, shouldOpen);

  if (shouldOpen) {
    const section = document.getElementById(sectionId);
    const targetUrl = `${window.location.pathname}${window.location.search}#${sectionId}`;
    window.history.replaceState(null, '', targetUrl);

    if (shouldScroll && section) {
      section.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }
  } else if (window.location.hash === `#${sectionId}`) {
    window.history.replaceState(null, '', window.location.pathname + window.location.search);
  }
}

function setProfileSectionState(sectionId, isOpen) {
  const section = document.getElementById(sectionId);
  if (!section) return;

  const trigger = section.querySelector('.profile-accordion-trigger');
  const panel = section.querySelector('.profile-accordion-panel');
  const chevron = trigger?.querySelector('.fa-chevron-down');

  if (trigger) trigger.setAttribute('aria-expanded', String(isOpen));
  if (panel) panel.classList.toggle('hidden', !isOpen);
  if (chevron) chevron.classList.toggle('rotate-180', isOpen);

  section.classList.toggle('ring-1', isOpen);
  section.classList.toggle('ring-brand-gold/40', isOpen);
  updateProfileMenuState(sectionId, isOpen);
}

function updateProfileMenuState(sectionId, isActive) {
  document.querySelectorAll(`[data-open-section="${sectionId}"]`).forEach(item => {
    if (isActive) {
      item.setAttribute('aria-current', 'page');
    } else {
      item.removeAttribute('aria-current');
    }
    item.classList.toggle('border-brand-gold/50', isActive);
    item.classList.toggle('bg-brand-gold/10', isActive);
  });
}

async function loadProfilo() {
  try {
    profiloData = await API.getProfilo();
    fillProfiloForm();
  } catch (error) {
    handleApiError(error);
  }
}

function fillProfiloForm() {
  if (!profiloData) return;
  document.getElementById('profilo-email').value = profiloData.email || '';
  document.getElementById('profilo-nome').value = profiloData.nome || '';
  document.getElementById('profilo-cognome').value = profiloData.cognome || '';
  document.getElementById('profilo-telefono').value = profiloData.telefono || '';
}

function setupProfiloForm() {
  const form = document.getElementById('profilo-form');
  if (!form || form.dataset.bound === 'true') return;
  form.dataset.bound = 'true';

  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    const data = {
      nome: document.getElementById('profilo-nome').value.trim(),
      cognome: document.getElementById('profilo-cognome').value.trim(),
      telefono: document.getElementById('profilo-telefono').value.trim() || null
    };

    try {
      profiloData = await API.updateProfilo(data);
      fillProfiloForm();
      const user = Auth.getUser();
      if (user) {
        user.nome = profiloData.nome;
        user.cognome = profiloData.cognome;
        Auth.saveUser(user);
      }
      showToast('Profilo aggiornato con successo');
      if (typeof window.updateAuthUI === 'function') window.updateAuthUI();
      const savedEl = document.getElementById('profilo-saved');
      if (savedEl) {
        savedEl.classList.remove('hidden');
        setTimeout(() => savedEl.classList.add('hidden'), 2000);
      }
    } catch (error) {
      handleApiError(error);
    }
  });
}

async function loadCinemaPreferito() {
  const container = document.getElementById('cinema-preferito-content');
  try {
    const result = await API.getCinemaPreferito();
    cinemaPreferito = result;
    const cinemaPath = routePath(window.Routes?.NAMES.CINEMA_LIST, null, '/cinema');

    if (result?.cinemaId) {
      localStorage.setItem(SELECTED_CINEMA_STORAGE_KEY, String(result.cinemaId));
    } else {
      localStorage.removeItem(SELECTED_CINEMA_STORAGE_KEY);
    }

    if (!result || !result.cinemaId) {
      const wrapper = createElement('div', 'text-center py-4');
      wrapper.append(
        createElement('p', 'text-sm text-brand-on-surface-variant mb-3', 'Nessun cinema preferito impostato'),
        createActionLink(cinemaPath, 'btn-gold-sm', 'fa-solid fa-location-dot mr-1', 'Scegli cinema')
      );
      replaceElementChildren(container, wrapper);
      return;
    }

    const cinema = result.cinema || {};
    const wrapper = createElement('div', 'flex items-start gap-4');
    const iconWrapper = createElement('div', 'flex-shrink-0 w-12 h-12 rounded-xl bg-brand-gold/15 flex items-center justify-center');
    iconWrapper.appendChild(createIcon('fa-solid fa-location-dot text-brand-gold text-xl'));

    const details = createElement('div', 'flex-1 min-w-0');
    details.append(
      createElement('h3', 'font-semibold text-brand-on-surface truncate', cinema.nome || 'Cinema'),
      createElement('p', 'text-sm text-brand-on-surface-variant', [cinema.citta, cinema.indirizzo].filter(Boolean).join(' - '))
    );
    if (cinema.telefono) {
      details.appendChild(createSummaryLine('fa-solid fa-phone mr-1', cinema.telefono, 'text-xs text-brand-on-surface-variant mt-1'));
    }

    wrapper.append(
      iconWrapper,
      details,
      createActionLink(cinemaPath, 'btn-ghost text-xs', 'fa-solid fa-pen', null, 'Cambia cinema preferito')
    );
    replaceElementChildren(container, wrapper);
  } catch {
    replaceElementChildren(container, createElement('p', 'text-sm text-brand-on-surface-variant', 'Errore caricamento cinema preferito'));
  }
}

async function loadCredito() {
  const container = document.getElementById('credito-content');
  try {
    creditoData = await API.getCreditoMe();

    const saldo = creditoData.saldoAttuale || 0;
    const movimenti = creditoData.movimenti || [];

    const fragment = document.createDocumentFragment();
    const header = createElement('div', 'flex items-center justify-between mb-4');
    const textBlock = createElement('div');
    textBlock.append(
      createElement('p', 'text-sm text-brand-on-surface-variant', 'Saldo disponibile'),
      createElement('p', 'text-2xl font-bold text-brand-gold', formatCurrency(saldo))
    );
    const iconWrapper = createElement('div', 'w-12 h-12 rounded-xl bg-brand-gold/15 flex items-center justify-center');
    iconWrapper.appendChild(createIcon('fa-solid fa-wallet text-brand-gold text-xl'));
    header.append(textBlock, iconWrapper);
    fragment.appendChild(header);

    if (movimenti.length > 0) {
      const recentMov = movimenti.slice(0, 5);
      const movementsWrapper = createElement('div', 'border-t border-brand-outline-variant/20 pt-3 mt-3');
      movementsWrapper.appendChild(createElement('p', 'text-xs font-semibold text-brand-on-surface-variant uppercase tracking-wider mb-2', 'Ultimi movimenti'));
      const list = createElement('div', 'space-y-2');

      recentMov.forEach(m => {
        const isPositive = m.tipo === 'TopUp' || m.tipo === 'Refund';
        const icon = isPositive ? 'fa-arrow-down' : 'fa-arrow-up';
        const color = isPositive ? 'text-emerald-500' : 'text-red-400';
        const sign = isPositive ? '+' : '';
        const date = parseUtcDateTime(m.createdAtUtc);
        const row = createElement('div', 'flex items-center justify-between text-sm');
        const left = createElement('div', 'flex items-center gap-2');
        left.append(
          createIcon(`fa-solid ${icon} ${color} text-xs`),
          createElement('span', 'text-brand-on-surface', getMovimentoLabel(m.tipo))
        );
        const right = createElement('div', 'text-right');
        right.append(
          createElement('span', `${color} font-semibold`, `${sign}${formatCurrency(m.importo)}`),
          createElement('p', 'text-xs text-brand-on-surface-variant', date.toLocaleDateString('it-IT', { day: 'numeric', month: 'short' }))
        );
        row.append(left, right);
        list.appendChild(row);
      });

      movementsWrapper.appendChild(list);
      fragment.appendChild(movementsWrapper);
    }

    replaceElementChildren(container, fragment);
  } catch {
    replaceElementChildren(container, createElement('p', 'text-sm text-brand-on-surface-variant', 'Errore caricamento credito'));
  }
}

async function loadOrdini() {
  try {
    const data = await API.getOrdini();
    ordiniData = normalizeCollection(data);
    ordiniCurrentPage = 1;
    renderOrdini();
  } catch {
    ordiniData = [];
    hidePagination('ordini');
    updateResultCount('ordini-count', 0, 'ordine', 'ordini');
    const container = document.getElementById('ordini-list');
    replaceElementChildren(container, createElement('p', 'text-sm text-brand-error text-center py-4', 'Errore caricamento ordini'));
  }
}

async function loadBiglietti() {
  try {
    const data = await API.getBiglietti();
    bigliettiData = normalizeCollection(data);
    bigliettiCurrentPage = 1;
    renderBiglietti();
  } catch {
    bigliettiData = [];
    hidePagination('biglietti');
    updateResultCount('biglietti-count', 0, 'biglietto', 'biglietti');
    const container = document.getElementById('biglietti-list');
    replaceElementChildren(container, createElement('p', 'text-sm text-brand-error text-center py-4', 'Errore caricamento biglietti'));
  }
}

function renderOrdini() {
  const container = document.getElementById('ordini-list');
  if (!container) return;

  updateResultCount('ordini-count', ordiniData.length, 'ordine', 'ordini');

  if (!ordiniData.length) {
    hidePagination('ordini');
    replaceElementChildren(container, createEmptyState('fa-solid fa-receipt', 'Nessun ordine', 'I tuoi ordini appariranno qui'));
    return;
  }

  const totalPages = Math.max(1, Math.ceil(ordiniData.length / PROFILE_PAGE_SIZE));
  ordiniCurrentPage = Math.min(Math.max(ordiniCurrentPage, 1), totalPages);
  const startIndex = (ordiniCurrentPage - 1) * PROFILE_PAGE_SIZE;
  const pageItems = ordiniData.slice(startIndex, startIndex + PROFILE_PAGE_SIZE);

  replaceElementChildren(container, ...pageItems.map(renderOrdineCard));
  bindOrdiniActions(container);
  updatePagination('ordini', ordiniCurrentPage, totalPages, ordiniData.length, startIndex + 1, startIndex + pageItems.length, 'ordini');
}

function bindOrdiniActions(container) {
  container.querySelectorAll('[data-download-pdf]').forEach((button) => {
    if (button.dataset.bound === 'true') return;

    button.addEventListener('click', () => {
      const orderId = button.getAttribute('data-download-pdf');
      if (orderId) {
        downloadPdf(orderId);
      }
    });

    button.dataset.bound = 'true';
  });
}

function renderOrdineCard(o) {
  const startDate = parseUtcDateTime(o.startAtUtc);
  const dateStr = startDate.toLocaleDateString('it-IT', { day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' });
  const statoBadge = getStatoBadge(o.stato);
  const ticketCount = Number.isFinite(Number(o.numeroBiglietti)) ? Number(o.numeroBiglietti) : 0;
  const card = createElement('div', 'border border-brand-outline-variant/20 rounded-xl p-4 mb-3 hover:bg-brand-surface-container-high/50 transition-colors');
  const layout = createElement('div', 'flex flex-col gap-3 sm:flex-row sm:justify-between sm:items-start');
  const details = createElement('div', 'flex-1 min-w-0');
  const titleRow = createElement('div', 'flex items-center gap-2 mb-1');
  titleRow.append(createElement('h3', 'font-semibold text-brand-on-surface truncate', o.filmTitolo || 'Film'), statoBadge);
  details.append(
    titleRow,
    createSummaryLine('fa-solid fa-location-dot mr-1', `${o.cinemaNome || 'Cinema'} - ${o.salaNome || 'Sala'}`),
    createSummaryLine('fa-regular fa-calendar mr-1', dateStr)
  );

  const meta = createElement('div', 'flex flex-wrap gap-3 mt-2 text-sm');
  meta.append(
    createSummaryLine('fa-solid fa-ticket mr-1', `${ticketCount} bigliett${ticketCount === 1 ? 'o' : 'i'}`, 'text-brand-on-surface-variant'),
    createElement('span', 'text-brand-gold font-semibold', formatCurrency(o.totaleLordo || 0))
  );
  details.append(meta, createElement('p', 'text-xs text-brand-on-surface-variant mt-1 font-mono', o.codiceOrdine || ''));

  const actions = createElement('div', 'flex gap-1 sm:flex-col sm:ml-2 sm:flex-shrink-0');
  if (o.stato === 'Paid' && o.id != null) {
    const pdfButton = createElement('button', 'btn-ghost text-xs');
    pdfButton.type = 'button';
    pdfButton.setAttribute('data-download-pdf', String(o.id));
    pdfButton.title = 'Scarica PDF';
    pdfButton.append(createIcon('fa-solid fa-file-pdf mr-1'), document.createTextNode('PDF'));
    actions.appendChild(pdfButton);
  }
  actions.appendChild(createActionLink(routePath(window.Routes?.NAMES.PRENOTAZIONE_ESITO, { orderId: o.id }, `/prenotazione/esito/${encodeURIComponent(o.id)}`), 'btn-ghost text-xs', 'fa-solid fa-eye mr-1', 'Dettagli', 'Dettagli'));

  layout.append(details, actions);
  card.appendChild(layout);
  return card;
}

function renderBiglietti() {
  const container = document.getElementById('biglietti-list');
  if (!container) return;

  updateResultCount('biglietti-count', bigliettiData.length, 'biglietto', 'biglietti');

  if (!bigliettiData.length) {
    hidePagination('biglietti');
    replaceElementChildren(container, createEmptyState('fa-solid fa-ticket', 'Nessun biglietto', 'I tuoi biglietti appariranno qui dopo l\'acquisto'));
    return;
  }

  const totalPages = Math.max(1, Math.ceil(bigliettiData.length / PROFILE_PAGE_SIZE));
  bigliettiCurrentPage = Math.min(Math.max(bigliettiCurrentPage, 1), totalPages);
  const startIndex = (bigliettiCurrentPage - 1) * PROFILE_PAGE_SIZE;
  const pageItems = bigliettiData.slice(startIndex, startIndex + PROFILE_PAGE_SIZE);

  replaceElementChildren(container, ...pageItems.map(renderBigliettoCard));
  updatePagination('biglietti', bigliettiCurrentPage, totalPages, bigliettiData.length, startIndex + 1, startIndex + pageItems.length, 'biglietti');
}

function renderBigliettoCard(b) {
  const startDate = parseUtcDateTime(b.startAtUtc);
  const dateStr = startDate.toLocaleDateString('it-IT', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
  const statoClass = b.stato === 'Issued' ? 'text-emerald-500' : b.stato === 'Validated' ? 'text-blue-500' : 'text-brand-on-surface-variant';
  const statoLabel = b.stato === 'Issued' ? 'Emesso' : b.stato === 'Validated' ? 'Validato' : b.stato === 'Cancelled' ? 'Annullato' : b.stato;
  const card = createElement('div', 'border border-brand-outline-variant/20 rounded-xl p-4 mb-3 hover:bg-brand-surface-container-high/50 transition-colors');
  const layout = createElement('div', 'flex justify-between items-start');
  const details = createElement('div', 'flex-1 min-w-0');
  const titleRow = createElement('div', 'flex items-center gap-2 mb-1');
  titleRow.append(
    createElement('h3', 'font-semibold text-brand-on-surface truncate', b.filmTitolo || 'Film'),
    createElement('span', `${statoClass} text-xs font-semibold`, statoLabel)
  );
  details.append(
    titleRow,
    createSummaryLine('fa-solid fa-location-dot mr-1', `${b.cinemaNome || 'Cinema'} - ${b.salaNome || 'Sala'}`),
    createSummaryLine('fa-regular fa-calendar mr-1', dateStr)
  );
  const meta = createElement('div', 'flex flex-wrap gap-3 mt-2 text-sm');
  meta.append(
    createSummaryLine('fa-solid fa-chair mr-1', `${b.settore || 'Settore'} - Fila ${b.fila ?? '-'}, Posto ${b.numero ?? '-'}`, 'text-brand-on-surface-variant'),
    createElement('span', 'text-brand-gold font-semibold', formatCurrency(b.prezzoTotale || 0))
  );
  details.append(meta, createElement('p', 'text-xs text-brand-on-surface-variant mt-1 font-mono', b.codiceBiglietto || ''));
  if (b.validatoAtUtc) {
    details.appendChild(createSummaryLine('fa-solid fa-check mr-1', `Validato il ${parseUtcDateTime(b.validatoAtUtc).toLocaleDateString('it-IT', { day: 'numeric', month: 'long', year: 'numeric', hour: '2-digit', minute: '2-digit' })}`, 'text-xs text-blue-500 mt-1'));
  }
  layout.appendChild(details);
  card.appendChild(layout);
  return card;
}

function updateResultCount(elementId, count, singularLabel, pluralLabel) {
  const el = document.getElementById(elementId);
  if (!el) return;

  if (!count) {
    el.classList.add('hidden');
    return;
  }

  el.textContent = `${count} ${count === 1 ? singularLabel : pluralLabel}`;
  el.classList.remove('hidden');
}

function updatePagination(prefix, currentPage, totalPages, totalItems, startItem, endItem, itemLabel) {
  const pagination = document.getElementById(`${prefix}-pagination`);
  if (!pagination) return;

  if (totalPages <= 1) {
    pagination.classList.add('hidden');
    return;
  }

  pagination.classList.remove('hidden');

  const info = document.getElementById(`${prefix}-pagination-info`);
  const indicator = document.getElementById(`${prefix}-page-indicator`);
  const prevBtn = document.getElementById(`${prefix}-prev`);
  const nextBtn = document.getElementById(`${prefix}-next`);

  if (info) info.textContent = `Mostrando ${startItem}-${endItem} di ${totalItems} ${itemLabel}`;
  if (indicator) indicator.textContent = `${currentPage} / ${totalPages}`;

  setPaginationButtonState(prevBtn, currentPage <= 1);
  setPaginationButtonState(nextBtn, currentPage >= totalPages);
}

function hidePagination(prefix) {
  const pagination = document.getElementById(`${prefix}-pagination`);
  if (pagination) pagination.classList.add('hidden');
}

function setPaginationButtonState(button, disabled) {
  if (!button) return;
  button.disabled = disabled;
  button.classList.toggle('opacity-50', disabled);
  button.classList.toggle('cursor-not-allowed', disabled);
}

function goToOrdiniPrevPage() {
  if (ordiniCurrentPage <= 1) return;
  ordiniCurrentPage -= 1;
  renderOrdini();
}

function goToOrdiniNextPage() {
  const totalPages = Math.max(1, Math.ceil(ordiniData.length / PROFILE_PAGE_SIZE));
  if (ordiniCurrentPage >= totalPages) return;
  ordiniCurrentPage += 1;
  renderOrdini();
}

function goToBigliettiPrevPage() {
  if (bigliettiCurrentPage <= 1) return;
  bigliettiCurrentPage -= 1;
  renderBiglietti();
}

function goToBigliettiNextPage() {
  const totalPages = Math.max(1, Math.ceil(bigliettiData.length / PROFILE_PAGE_SIZE));
  if (bigliettiCurrentPage >= totalPages) return;
  bigliettiCurrentPage += 1;
  renderBiglietti();
}

async function loadSecurity() {
  const container = document.getElementById('security-content');
  try {
    securityData = await Auth.getAccountSecurity();

    if (!securityData) {
      replaceElementChildren(container, createElement('p', 'text-sm text-brand-on-surface-variant', 'Errore caricamento informazioni di sicurezza'));
      return;
    }

    const providers = securityData.externalLogins || [];
    const hasLocal = securityData.localCredentialsEnabled;
    const hasSocial = providers.length > 0;
    const fragment = document.createDocumentFragment();
    fragment.appendChild(createSecurityCard(hasLocal, securityData.passwordChangedAtUtc ? parseUtcDateTime(securityData.passwordChangedAtUtc).toLocaleDateString('it-IT') : 'Mai'));
    providers.forEach((provider) => fragment.appendChild(createSecurityProviderRow(provider)));
    if (!hasLocal && !hasSocial) {
      fragment.appendChild(createElement('p', 'text-sm text-brand-on-surface-variant py-2', 'Nessun provider configurato'));
    }
    fragment.appendChild(hasLocal ? createChangePasswordSection() : createSetPasswordSection());
    fragment.appendChild(createPrivacySection());

    replaceElementChildren(container, fragment);

    setupChangePasswordForm();
    setupSetPasswordButton();
    setupExportDataButton();
    setupDeleteAccountButton();
  } catch {
    replaceElementChildren(container, createElement('p', 'text-sm text-brand-on-surface-variant', 'Errore caricamento informazioni di sicurezza'));
  }
}

function setupChangePasswordForm() {
  const cpBtn = document.getElementById('cp-btn');
  if (!cpBtn) return;
  if (cpBtn.dataset.bound === 'true') return;
  cpBtn.dataset.bound = 'true';

  const cpCurrent = document.getElementById('cp-current');
  const cpNew = document.getElementById('cp-new');
  const cpConfirm = document.getElementById('cp-confirm');
  const cpError = document.getElementById('cp-error');
  const cpErrorMsg = document.getElementById('cp-error-msg');
  const cpSuccess = document.getElementById('cp-success');
  const cpBtnText = document.getElementById('cp-btn-text');
  const cpBtnLoader = document.getElementById('cp-btn-loader');

  cpBtn.addEventListener('click', async () => {
    if (cpError) cpError.classList.add('hidden');
    if (cpSuccess) cpSuccess.classList.add('hidden');

    const current = cpCurrent?.value;
    const newPwd = cpNew?.value;
    const confirm = cpConfirm?.value;

    if (!current) {
      showCpError('Inserisci la password attuale');
      return;
    }
    if (!newPwd || newPwd.length < 8) {
      showCpError('La nuova password deve essere di almeno 8 caratteri');
      return;
    }
    if (!(/[a-z]/.test(newPwd) && /[A-Z]/.test(newPwd) && /\d/.test(newPwd))) {
      showCpError('La password deve contenere almeno una maiuscola, una minuscola e un numero');
      return;
    }
    if (newPwd !== confirm) {
      showCpError('Le password non coincidono');
      return;
    }

    if (cpBtn) cpBtn.disabled = true;
    if (cpBtnText) cpBtnText.classList.add('hidden');
    if (cpBtnLoader) cpBtnLoader.classList.remove('hidden');

    try {
      await Auth.changePassword(current, newPwd);
      if (cpSuccess) cpSuccess.classList.remove('hidden');
      if (cpCurrent) cpCurrent.value = '';
      if (cpNew) cpNew.value = '';
      if (cpConfirm) cpConfirm.value = '';
    } catch (err) {
      showCpError(err.message || 'Errore durante il cambio password');
    } finally {
      if (cpBtn) cpBtn.disabled = false;
      if (cpBtnText) cpBtnText.classList.remove('hidden');
      if (cpBtnLoader) cpBtnLoader.classList.add('hidden');
    }
  });

  function showCpError(msg) {
    if (cpError && cpErrorMsg) {
      cpErrorMsg.textContent = msg;
      cpError.classList.remove('hidden');
    } else {
      showToast(msg, 'danger');
    }
  }
}

function setupSetPasswordButton() {
  const btn = document.getElementById('btn-set-password');
  const spSuccess = document.getElementById('sp-success');

  if (!btn) return;
  if (btn.dataset.bound === 'true') return;
  btn.dataset.bound = 'true';

  btn.addEventListener('click', async () => {
    btn.disabled = true;
    setButtonIconText(btn, 'fa-solid fa-spinner fa-spin mr-2', 'Invio in corso...');

    try {
      await Auth.requestSetPassword();
      if (spSuccess) {
        spSuccess.classList.remove('hidden');
      } else {
        showToast('Link per impostare la password inviato via email.', 'success');
      }
      btn.classList.add('hidden');
    } catch (err) {
      btn.disabled = false;
      setButtonIconText(btn, 'fa-solid fa-key mr-2', 'Imposta una password');
      showToast(err.message || 'Errore nella richiesta', 'danger');
    }
  });
}

async function downloadPdf(orderId) {
  try {
    const blob = await API.getOrdinePdf(orderId);
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `biglietti.pdf`;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
  } catch {
    showToast('Errore nel download del PDF', 'danger');
  }
}

function normalizeCollection(data) {
  if (Array.isArray(data)) return data;
  if (Array.isArray(data?.$values)) return data.$values;
  if (Array.isArray(data?.items)) return data.items;
  return [];
}

function formatCurrency(amount) {
  return new Intl.NumberFormat('it-IT', { style: 'currency', currency: 'EUR' }).format(amount);
}

function getStatoBadge(stato) {
  switch (stato) {
    case 'Paid':
      return createStatusBadge('inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-semibold bg-emerald-500/15 text-emerald-500', 'fa-solid fa-check text-[10px]', 'Pagato');
    case 'Pending':
      return createStatusBadge('inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-semibold bg-amber-500/15 text-amber-500', 'fa-solid fa-clock text-[10px]', 'In attesa');
    case 'Failed':
      return createStatusBadge('inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-semibold bg-red-500/15 text-red-500', 'fa-solid fa-xmark text-[10px]', 'Fallito');
    case 'Cancelled':
      return createStatusBadge('inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-semibold bg-brand-on-surface-variant/15 text-brand-on-surface-variant', 'fa-solid fa-ban text-[10px]', 'Annullato');
    case 'Expired':
      return createStatusBadge('inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-semibold bg-brand-on-surface-variant/15 text-brand-on-surface-variant', 'fa-solid fa-hourglass-end text-[10px]', 'Scaduto');
    default:
      return createElement('span', 'text-xs', stato);
  }
}

function getMovimentoLabel(tipo) {
  switch (tipo) {
    case 'TopUp': return 'Ricarica';
    case 'DebitOrder': return 'Acquisto';
    case 'Refund': return 'Rimborso';
    case 'Adjustment': return 'Rettifica';
    default: return tipo;
  }
}

function setupExportDataButton() {
  const btn = document.getElementById('btn-export-data');
  const exportSuccess = document.getElementById('export-success');
  const gdprError = document.getElementById('gdpr-error');
  const gdprErrorMsg = document.getElementById('gdpr-error-msg');

  if (!btn) return;
  if (btn.dataset.bound === 'true') return;
  btn.dataset.bound = 'true';

  btn.addEventListener('click', async () => {
    setButtonLabelWithChevron(btn, 'fa-solid fa-spinner fa-spin mr-2', 'Esportazione in corso...');
    btn.disabled = true;
    if (exportSuccess) exportSuccess.classList.add('hidden');
    if (gdprError) gdprError.classList.add('hidden');

    try {
      const data = await API.exportMyData();
      const blob = new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' });
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `cinebase-export-${new Date().toISOString().split('T')[0]}.json`;
      document.body.appendChild(a);
      a.click();
      document.body.removeChild(a);
      URL.revokeObjectURL(url);
      if (exportSuccess) exportSuccess.classList.remove('hidden');
    } catch (err) {
      if (gdprError && gdprErrorMsg) {
        gdprErrorMsg.textContent = err.message || 'Errore durante l\'esportazione dei dati';
        gdprError.classList.remove('hidden');
      }
    } finally {
      setButtonLabelWithChevron(btn, 'fa-solid fa-download mr-2', 'Esporta i miei dati');
      btn.disabled = false;
    }
  });
}

function setupDeleteAccountButton() {
  const btn = document.getElementById('btn-delete-account');
  const deletionSuccess = document.getElementById('deletion-success');
  const gdprError = document.getElementById('gdpr-error');
  const gdprErrorMsg = document.getElementById('gdpr-error-msg');

  if (!btn) return;
  if (btn.dataset.bound === 'true') return;
  btn.dataset.bound = 'true';

  btn.addEventListener('click', () => {
    if (deletionSuccess) deletionSuccess.classList.add('hidden');
    if (gdprError) gdprError.classList.add('hidden');

    showDeletionConfirmModal();
  });
}

function showDeletionConfirmModal() {
  const overlay = createElement('div', 'fixed inset-0 bg-black/50 flex items-center justify-center z-50');
  overlay.id = 'deletion-modal-overlay';

  const dialog = createElement('div', 'bg-brand-surface rounded-2xl border border-brand-outline-variant/20 p-6 mx-4 max-w-md w-full shadow-2xl');
  const header = createElement('div', 'text-center mb-4');
  const headerIconWrapper = createElement('div', 'w-12 h-12 rounded-full bg-brand-error-container/50 flex items-center justify-center mx-auto mb-3');
  headerIconWrapper.appendChild(createIcon('fa-solid fa-triangle-exclamation text-brand-error text-xl'));
  header.append(
    headerIconWrapper,
    createElement('h3', 'text-lg font-semibold text-brand-on-surface', 'Cancella il mio account')
  );

  const warningBox = createElement('div', 'bg-brand-error-container/20 border border-brand-error/20 rounded-xl p-3 mb-4');
  const warningText = createElement('p', 'text-xs text-brand-on-surface-variant leading-relaxed');
  warningText.append(
    createElement('strong', 'text-brand-error', 'Attenzione:'),
    document.createTextNode(' la cancellazione è irreversibile. I tuoi dati personali saranno anonimizzati. I dati delle transazioni (ordini, biglietti, credito) saranno conservati in forma anonima per obblighi fiscali (10 anni).')
  );
  warningBox.appendChild(warningText);

  const prompt = createElement('p', 'text-sm text-brand-on-surface-variant mb-3');
  prompt.append(
    document.createTextNode('Scrivi '),
    createElement('strong', null, 'CANCELLA'),
    document.createTextNode(' per confermare:')
  );

  const input = createElement('input', 'ghost-input w-full px-3 py-2 text-sm rounded-lg mb-4');
  input.type = 'text';
  input.id = 'deletion-confirm-input';
  input.placeholder = 'CANCELLA';
  input.autocomplete = 'off';

  const actions = createElement('div', 'flex gap-3');
  const cancelBtn = createElement('button', 'ghost-input flex-1 py-2 text-sm font-semibold rounded-lg', 'Annulla');
  cancelBtn.type = 'button';
  cancelBtn.id = 'deletion-cancel-btn';

  const confirmBtn = createElement('button', 'btn-gold flex-1 py-2 text-sm font-semibold rounded-lg opacity-50 cursor-not-allowed');
  confirmBtn.type = 'button';
  confirmBtn.id = 'deletion-confirm-btn';
  confirmBtn.disabled = true;
  const btnText = createElement('span', null, 'Richiedi cancellazione');
  btnText.id = 'deletion-btn-text';
  const btnLoader = createElement('span', 'hidden');
  btnLoader.id = 'deletion-btn-loader';
  btnLoader.append(createIcon('fa-solid fa-spinner fa-spin mr-1'), document.createTextNode('Invio...'));
  confirmBtn.append(btnText, btnLoader);
  actions.append(cancelBtn, confirmBtn);

  dialog.append(header, warningBox, prompt, input, actions);
  overlay.appendChild(dialog);

  document.body.appendChild(overlay);

  const deletionSuccess = document.getElementById('deletion-success');
  const gdprError = document.getElementById('gdpr-error');
  const gdprErrorMsg = document.getElementById('gdpr-error-msg');

  input.addEventListener('input', () => {
    if (input.value.trim() === 'CANCELLA') {
      confirmBtn.disabled = false;
      confirmBtn.classList.remove('opacity-50', 'cursor-not-allowed');
    } else {
      confirmBtn.disabled = true;
      confirmBtn.classList.add('opacity-50', 'cursor-not-allowed');
    }
  });

  cancelBtn.addEventListener('click', () => overlay.remove());
  overlay.addEventListener('click', (e) => { if (e.target === overlay) overlay.remove(); });

  confirmBtn.addEventListener('click', async () => {
    if (input.value.trim() !== 'CANCELLA') return;

    confirmBtn.disabled = true;
    btnText.classList.add('hidden');
    btnLoader.classList.remove('hidden');

    try {
      await API.requestAccountDeletion();
      overlay.remove();
      if (deletionSuccess) deletionSuccess.classList.remove('hidden');
    } catch (err) {
      overlay.remove();
      if (gdprError && gdprErrorMsg) {
        gdprErrorMsg.textContent = err.message || 'Errore nella richiesta di cancellazione';
        gdprError.classList.remove('hidden');
      }
    }
  });
}
