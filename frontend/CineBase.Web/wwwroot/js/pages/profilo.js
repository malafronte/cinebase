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

document.addEventListener('DOMContentLoaded', async () => {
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
    const safeCinemaPath = escapeHtml(cinemaPath);

    if (result?.cinemaId) {
      localStorage.setItem(SELECTED_CINEMA_STORAGE_KEY, String(result.cinemaId));
    }

    if (!result || !result.cinemaId) {
      container.innerHTML = `
        <div class="text-center py-4">
          <p class="text-sm text-brand-on-surface-variant mb-3">Nessun cinema preferito impostato</p>
          <a href="${safeCinemaPath}" class="btn-gold-sm">
            <i class="fa-solid fa-location-dot mr-1"></i>Scegli cinema
          </a>
        </div>`;
      return;
    }

    const cinema = result.cinema || {};
    const safeCinemaName = escapeHtml(cinema.nome || 'Cinema');
    const safeLocation = escapeHtml([cinema.citta, cinema.indirizzo].filter(Boolean).join(' - '));
    const safePhone = escapeHtml(cinema.telefono || '');
    container.innerHTML = `
      <div class="flex items-start gap-4">
        <div class="flex-shrink-0 w-12 h-12 rounded-xl bg-brand-gold/15 flex items-center justify-center">
          <i class="fa-solid fa-location-dot text-brand-gold text-xl"></i>
        </div>
        <div class="flex-1 min-w-0">
          <h3 class="font-semibold text-brand-on-surface truncate">${safeCinemaName}</h3>
          <p class="text-sm text-brand-on-surface-variant">${safeLocation}</p>
          ${safePhone ? `<p class="text-xs text-brand-on-surface-variant mt-1"><i class="fa-solid fa-phone mr-1"></i>${safePhone}</p>` : ''}
        </div>
        <a href="${safeCinemaPath}" class="btn-ghost text-xs" title="Cambia cinema preferito">
          <i class="fa-solid fa-pen"></i>
        </a>
      </div>`;
  } catch {
    container.innerHTML = `<p class="text-sm text-brand-on-surface-variant">Errore caricamento cinema preferito</p>`;
  }
}

async function loadCredito() {
  const container = document.getElementById('credito-content');
  try {
    creditoData = await API.getCreditoMe();

    const saldo = creditoData.saldoAttuale || 0;
    const movimenti = creditoData.movimenti || [];

    let html = `
      <div class="flex items-center justify-between mb-4">
        <div>
          <p class="text-sm text-brand-on-surface-variant">Saldo disponibile</p>
          <p class="text-2xl font-bold text-brand-gold">${escapeHtml(formatCurrency(saldo))}</p>
        </div>
        <div class="w-12 h-12 rounded-xl bg-brand-gold/15 flex items-center justify-center">
          <i class="fa-solid fa-wallet text-brand-gold text-xl"></i>
        </div>
      </div>`;

    if (movimenti.length > 0) {
      const recentMov = movimenti.slice(0, 5);
      html += `<div class="border-t border-brand-outline-variant/20 pt-3 mt-3">
        <p class="text-xs font-semibold text-brand-on-surface-variant uppercase tracking-wider mb-2">Ultimi movimenti</p>
        <div class="space-y-2">`;

      recentMov.forEach(m => {
        const isPositive = m.tipo === 'TopUp' || m.tipo === 'Refund';
        const icon = isPositive ? 'fa-arrow-down' : 'fa-arrow-up';
        const color = isPositive ? 'text-emerald-500' : 'text-red-400';
        const sign = isPositive ? '+' : '';
        const date = new Date(m.createdAtUtc);
        const safeLabel = escapeHtml(getMovimentoLabel(m.tipo));
        const safeAmount = escapeHtml(`${sign}${formatCurrency(m.importo)}`);
        const safeDate = escapeHtml(date.toLocaleDateString('it-IT', { day: 'numeric', month: 'short' }));

        html += `
          <div class="flex items-center justify-between text-sm">
            <div class="flex items-center gap-2">
              <i class="fa-solid ${icon} ${color} text-xs"></i>
              <span class="text-brand-on-surface">${safeLabel}</span>
            </div>
            <div class="text-right">
              <span class="${color} font-semibold">${safeAmount}</span>
              <p class="text-xs text-brand-on-surface-variant">${safeDate}</p>
            </div>
          </div>`;
      });

      html += `</div></div>`;
    }

    container.innerHTML = html;
  } catch {
    container.innerHTML = `<p class="text-sm text-brand-on-surface-variant">Errore caricamento credito</p>`;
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
    container.innerHTML = `<p class="text-sm text-brand-error text-center py-4">Errore caricamento ordini</p>`;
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
    container.innerHTML = `<p class="text-sm text-brand-error text-center py-4">Errore caricamento biglietti</p>`;
  }
}

function renderOrdini() {
  const container = document.getElementById('ordini-list');
  if (!container) return;

  updateResultCount('ordini-count', ordiniData.length, 'ordine', 'ordini');

  if (!ordiniData.length) {
    hidePagination('ordini');
    container.innerHTML = `
      <div class="text-center py-8 text-brand-on-surface-variant">
        <i class="fa-solid fa-receipt text-4xl mb-3 opacity-40"></i>
        <p class="font-medium">Nessun ordine</p>
        <p class="text-sm mt-1">I tuoi ordini appariranno qui</p>
      </div>`;
    return;
  }

  const totalPages = Math.max(1, Math.ceil(ordiniData.length / PROFILE_PAGE_SIZE));
  ordiniCurrentPage = Math.min(Math.max(ordiniCurrentPage, 1), totalPages);
  const startIndex = (ordiniCurrentPage - 1) * PROFILE_PAGE_SIZE;
  const pageItems = ordiniData.slice(startIndex, startIndex + PROFILE_PAGE_SIZE);

  container.innerHTML = pageItems.map(renderOrdineCard).join('');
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
  const startDate = new Date(o.startAtUtc);
  const dateStr = startDate.toLocaleDateString('it-IT', { day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' });
  const statoBadge = getStatoBadge(o.stato);
  const safeFilmTitle = escapeHtml(o.filmTitolo || 'Film');
  const safeCinemaName = escapeHtml(o.cinemaNome || 'Cinema');
  const safeSalaName = escapeHtml(o.salaNome || 'Sala');
  const safeDate = escapeHtml(dateStr);
  const ticketCount = Number.isFinite(Number(o.numeroBiglietti)) ? Number(o.numeroBiglietti) : 0;
  const safeTotal = escapeHtml(formatCurrency(o.totaleLordo || 0));
  const safeOrderCode = escapeHtml(o.codiceOrdine || '');
  const safeOrderId = escapeHtml(String(o.id ?? ''));
  const detailsHref = escapeHtml(routePath(window.Routes?.NAMES.PRENOTAZIONE_ESITO, { orderId: o.id }, `/prenotazione/esito/${encodeURIComponent(o.id)}`));

  return `
    <div class="border border-brand-outline-variant/20 rounded-xl p-4 mb-3 hover:bg-brand-surface-container-high/50 transition-colors">
      <div class="flex flex-col gap-3 sm:flex-row sm:justify-between sm:items-start">
        <div class="flex-1 min-w-0">
          <div class="flex items-center gap-2 mb-1">
            <h3 class="font-semibold text-brand-on-surface truncate">${safeFilmTitle}</h3>
            ${statoBadge}
          </div>
          <p class="text-sm text-brand-on-surface-variant">
            <i class="fa-solid fa-location-dot mr-1"></i>${safeCinemaName} - ${safeSalaName}
          </p>
          <p class="text-sm text-brand-on-surface-variant">
            <i class="fa-regular fa-calendar mr-1"></i>${safeDate}
          </p>
          <div class="flex flex-wrap gap-3 mt-2 text-sm">
            <span class="text-brand-on-surface-variant">
              <i class="fa-solid fa-ticket mr-1"></i>${ticketCount} bigliett${ticketCount === 1 ? 'o' : 'i'}
            </span>
            <span class="text-brand-gold font-semibold">${safeTotal}</span>
          </div>
          <p class="text-xs text-brand-on-surface-variant mt-1 font-mono">${safeOrderCode}</p>
        </div>
        <div class="flex gap-1 sm:flex-col sm:ml-2 sm:flex-shrink-0">
          ${o.stato === 'Paid' && safeOrderId ? `<button type="button" data-download-pdf="${safeOrderId}" class="btn-ghost text-xs" title="Scarica PDF"><i class="fa-solid fa-file-pdf mr-1"></i>PDF</button>` : ''}
          <a href="${detailsHref}" class="btn-ghost text-xs" title="Dettagli"><i class="fa-solid fa-eye mr-1"></i>Dettagli</a>
        </div>
      </div>
    </div>`;
}

function renderBiglietti() {
  const container = document.getElementById('biglietti-list');
  if (!container) return;

  updateResultCount('biglietti-count', bigliettiData.length, 'biglietto', 'biglietti');

  if (!bigliettiData.length) {
    hidePagination('biglietti');
    container.innerHTML = `
      <div class="text-center py-8 text-brand-on-surface-variant">
        <i class="fa-solid fa-ticket text-4xl mb-3 opacity-40"></i>
        <p class="font-medium">Nessun biglietto</p>
        <p class="text-sm mt-1">I tuoi biglietti appariranno qui dopo l'acquisto</p>
      </div>`;
    return;
  }

  const totalPages = Math.max(1, Math.ceil(bigliettiData.length / PROFILE_PAGE_SIZE));
  bigliettiCurrentPage = Math.min(Math.max(bigliettiCurrentPage, 1), totalPages);
  const startIndex = (bigliettiCurrentPage - 1) * PROFILE_PAGE_SIZE;
  const pageItems = bigliettiData.slice(startIndex, startIndex + PROFILE_PAGE_SIZE);

  container.innerHTML = pageItems.map(renderBigliettoCard).join('');
  updatePagination('biglietti', bigliettiCurrentPage, totalPages, bigliettiData.length, startIndex + 1, startIndex + pageItems.length, 'biglietti');
}

function renderBigliettoCard(b) {
  const startDate = new Date(b.startAtUtc);
  const dateStr = startDate.toLocaleDateString('it-IT', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
  const statoClass = b.stato === 'Issued' ? 'text-emerald-500' : b.stato === 'Validated' ? 'text-blue-500' : 'text-brand-on-surface-variant';
  const statoLabel = b.stato === 'Issued' ? 'Emesso' : b.stato === 'Validated' ? 'Validato' : b.stato === 'Cancelled' ? 'Annullato' : b.stato;
  const safeFilmTitle = escapeHtml(b.filmTitolo || 'Film');
  const safeCinemaName = escapeHtml(b.cinemaNome || 'Cinema');
  const safeSalaName = escapeHtml(b.salaNome || 'Sala');
  const safeDate = escapeHtml(dateStr);
  const safeSeatLabel = escapeHtml(`${b.settore || 'Settore'} - Fila ${b.fila ?? '-'}, Posto ${b.numero ?? '-'}`);
  const safePrice = escapeHtml(formatCurrency(b.prezzoTotale || 0));
  const safeCode = escapeHtml(b.codiceBiglietto || '');
  const validatedAt = b.validatoAtUtc
    ? escapeHtml(new Date(b.validatoAtUtc).toLocaleDateString('it-IT', { day: 'numeric', month: 'long', year: 'numeric', hour: '2-digit', minute: '2-digit' }))
    : '';

  return `
    <div class="border border-brand-outline-variant/20 rounded-xl p-4 mb-3 hover:bg-brand-surface-container-high/50 transition-colors">
      <div class="flex justify-between items-start">
        <div class="flex-1 min-w-0">
          <div class="flex items-center gap-2 mb-1">
            <h3 class="font-semibold text-brand-on-surface truncate">${safeFilmTitle}</h3>
            <span class="${statoClass} text-xs font-semibold">${escapeHtml(statoLabel)}</span>
          </div>
          <p class="text-sm text-brand-on-surface-variant">
            <i class="fa-solid fa-location-dot mr-1"></i>${safeCinemaName} - ${safeSalaName}
          </p>
          <p class="text-sm text-brand-on-surface-variant">
            <i class="fa-regular fa-calendar mr-1"></i>${safeDate}
          </p>
          <div class="flex flex-wrap gap-3 mt-2 text-sm">
            <span class="text-brand-on-surface-variant">
              <i class="fa-solid fa-chair mr-1"></i>${safeSeatLabel}
            </span>
            <span class="text-brand-gold font-semibold">${safePrice}</span>
          </div>
          <p class="text-xs text-brand-on-surface-variant mt-1 font-mono">${safeCode}</p>
          ${validatedAt ? `<p class="text-xs text-blue-500 mt-1"><i class="fa-solid fa-check mr-1"></i>Validato il ${validatedAt}</p>` : ''}
        </div>
      </div>
    </div>`;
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
      container.innerHTML = '<p class="text-sm text-brand-on-surface-variant">Errore caricamento informazioni di sicurezza</p>';
      return;
    }

    const providers = securityData.externalLogins || [];
    const hasLocal = securityData.localCredentialsEnabled;
    const hasSocial = providers.length > 0;

    let html = '';

    if (hasLocal) {
      html += `
        <div class="flex items-center justify-between py-3 border-b border-brand-outline-variant/20">
          <div class="flex items-center gap-3">
            <div class="w-10 h-10 rounded-lg bg-emerald-500/15 flex items-center justify-center">
              <i class="fa-solid fa-lock text-emerald-500"></i>
            </div>
            <div>
              <p class="font-medium text-brand-on-surface text-sm">Password locale</p>
              <p class="text-xs text-brand-on-surface-variant">Ultimo cambio: ${securityData.passwordChangedAtUtc ? new Date(securityData.passwordChangedAtUtc).toLocaleDateString('it-IT') : 'Mai'}</p>
            </div>
          </div>
          <span class="inline-flex items-center gap-1 px-2 py-1 rounded-full text-xs font-semibold bg-emerald-500/15 text-emerald-500">
            <i class="fa-solid fa-check text-[10px]"></i>Attiva
          </span>
        </div>`;
    } else {
      html += `
        <div class="flex items-center justify-between py-3 border-b border-brand-outline-variant/20">
          <div class="flex items-center gap-3">
            <div class="w-10 h-10 rounded-lg bg-amber-500/15 flex items-center justify-center">
              <i class="fa-solid fa-key text-amber-500"></i>
            </div>
            <div>
              <p class="font-medium text-brand-on-surface text-sm">Nessuna password locale</p>
              <p class="text-xs text-brand-on-surface-variant">Accedi solo con provider esterni</p>
            </div>
          </div>
          <span class="inline-flex items-center gap-1 px-2 py-1 rounded-full text-xs font-semibold bg-amber-500/15 text-amber-500">
            <i class="fa-solid fa-exclamation text-[10px]"></i>Non impostata
          </span>
        </div>`;
    }

    providers.forEach(p => {
      const isGoogle = p.provider === 'Google' || p.provider === 'google';
      const isMicrosoft = p.provider === 'Microsoft' || p.provider === 'microsoft';
      const icon = isGoogle ? 'fa-brands fa-google' : 'fa-brands fa-microsoft';
      const color = isGoogle ? 'text-blue-500' : 'text-blue-600';
      const bgColor = isGoogle ? 'bg-blue-500/15' : 'bg-blue-600/15';

      html += `
        <div class="flex items-center justify-between py-3 border-b border-brand-outline-variant/20">
          <div class="flex items-center gap-3">
            <div class="w-10 h-10 rounded-lg ${bgColor} flex items-center justify-center">
              <i class="${icon} ${color}"></i>
            </div>
            <div>
              <p class="font-medium text-brand-on-surface text-sm">${isGoogle ? 'Google' : 'Microsoft'}</p>
              <p class="text-xs text-brand-on-surface-variant">Collegato il ${new Date(p.linkedAtUtc).toLocaleDateString('it-IT')}${p.lastLoginAtUtc ? ' · Ultimo accesso: ' + new Date(p.lastLoginAtUtc).toLocaleDateString('it-IT') : ''}</p>
            </div>
          </div>
        </div>`;
    });

    if (!hasLocal && !hasSocial) {
      html += '<p class="text-sm text-brand-on-surface-variant py-2">Nessun provider configurato</p>';
    }

    if (hasLocal) {
      html += `
        <div class="mt-4">
          <div id="change-password-section" class="border border-brand-outline-variant/20 rounded-xl p-4">
            <h3 class="font-semibold text-brand-on-surface mb-3">Cambia Password</h3>
            <div id="cp-error" class="hidden bg-brand-error-container border border-brand-error/30 text-brand-error px-3 py-2 rounded-lg mb-3 text-xs">
              <i class="fa-solid fa-circle-exclamation mr-1"></i>
              <span id="cp-error-msg"></span>
            </div>
            <div id="cp-success" class="hidden bg-emerald-500/15 border border-emerald-500/30 text-emerald-500 px-3 py-2 rounded-lg mb-3 text-xs">
              <i class="fa-solid fa-check-circle mr-1"></i>
              <span>Password modificata. Effettua di nuovo il login.</span>
            </div>
            <div class="space-y-3">
              <div>
                <label for="cp-current" class="block text-xs font-medium text-brand-on-surface-variant mb-1">Password attuale</label>
                <input type="password" id="cp-current" class="ghost-input w-full px-3 py-2 text-sm rounded-lg" placeholder="Password attuale" autocomplete="current-password">
              </div>
              <div>
                <label for="cp-new" class="block text-xs font-medium text-brand-on-surface-variant mb-1">Nuova password</label>
                <input type="password" id="cp-new" class="ghost-input w-full px-3 py-2 text-sm rounded-lg" placeholder="Minimo 8 caratteri" autocomplete="new-password" minlength="8">
              </div>
              <div>
                <label for="cp-confirm" class="block text-xs font-medium text-brand-on-surface-variant mb-1">Conferma nuova password</label>
                <input type="password" id="cp-confirm" class="ghost-input w-full px-3 py-2 text-sm rounded-lg" placeholder="Ripeti la password" autocomplete="new-password">
              </div>
              <button type="button" id="cp-btn" class="btn-gold w-full py-2 text-sm font-semibold rounded-lg">
                <span id="cp-btn-text">Cambia Password</span>
                <span id="cp-btn-loader" class="hidden"><i class="fa-solid fa-spinner fa-spin mr-2"></i>Cambio in corso...</span>
              </button>
            </div>
          </div>
        </div>`;
    } else {
      html += `
        <div class="mt-4">
          <button type="button" id="btn-set-password" class="btn-gold w-full py-2 text-sm font-semibold rounded-lg">
            <i class="fa-solid fa-key mr-2"></i>Imposta una password
          </button>
          <p class="text-xs text-brand-on-surface-variant text-center mt-2">Riceverai un link via email per impostare una password locale</p>
          <div id="sp-success" class="hidden bg-emerald-500/15 border border-emerald-500/30 text-emerald-500 px-3 py-2 rounded-lg mt-3 text-xs">
            <i class="fa-solid fa-check-circle mr-1"></i>
            <span>Link per impostare la password inviato via email.</span>
          </div>
        </div>`;
    }

    html += `
        <div class="mt-6 pt-4 border-t border-brand-outline-variant/20">
          <h3 class="font-semibold text-brand-on-surface mb-3"><i class="fa-solid fa-shield-halved mr-2"></i>Privacy e dati</h3>
          <div class="space-y-2">
            <button type="button" id="btn-export-data" class="ghost-input w-full text-left px-3 py-2 text-sm rounded-lg flex items-center justify-between hover:bg-brand-surface-container">
              <span><i class="fa-solid fa-download mr-2"></i>Esporta i miei dati</span>
              <i class="fa-solid fa-chevron-right text-brand-on-surface-variant text-xs"></i>
            </button>
            <button type="button" id="btn-delete-account" class="ghost-input w-full text-left px-3 py-2 text-sm rounded-lg flex items-center justify-between hover:bg-brand-error-container/50 text-red-600 dark:text-red-400">
              <span><i class="fa-solid fa-trash-can mr-2"></i>Cancella il mio account</span>
              <i class="fa-solid fa-chevron-right text-xs"></i>
            </button>
          </div>
          <div id="export-success" class="hidden bg-emerald-500/15 border border-emerald-500/30 text-emerald-500 px-3 py-2 rounded-lg mt-3 text-xs">
            <i class="fa-solid fa-check-circle mr-1"></i>
            <span>Dati esportati con successo.</span>
          </div>
          <div id="deletion-success" class="hidden bg-emerald-500/15 border border-emerald-500/30 text-emerald-500 px-3 py-2 rounded-lg mt-3 text-xs">
            <i class="fa-solid fa-check-circle mr-1"></i>
            <span>Ti abbiamo inviato un'email di conferma. Clicca il link per completare la cancellazione.</span>
          </div>
          <div id="gdpr-error" class="hidden bg-brand-error-container border border-brand-error/30 text-brand-error px-3 py-2 rounded-lg mt-3 text-xs">
            <i class="fa-solid fa-circle-exclamation mr-1"></i>
            <span id="gdpr-error-msg"></span>
          </div>
        </div>`;

    container.innerHTML = html;

    setupChangePasswordForm();
    setupSetPasswordButton();
    setupExportDataButton();
    setupDeleteAccountButton();
  } catch {
    container.innerHTML = '<p class="text-sm text-brand-on-surface-variant">Errore caricamento informazioni di sicurezza</p>';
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
    btn.innerHTML = '<i class="fa-solid fa-spinner fa-spin mr-2"></i>Invio in corso...';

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
      btn.innerHTML = '<i class="fa-solid fa-key mr-2"></i>Imposta una password';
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
      return '<span class="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-semibold bg-emerald-500/15 text-emerald-500"><i class="fa-solid fa-check text-[10px]"></i>Pagato</span>';
    case 'Pending':
      return '<span class="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-semibold bg-amber-500/15 text-amber-500"><i class="fa-solid fa-clock text-[10px]"></i>In attesa</span>';
    case 'Failed':
      return '<span class="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-semibold bg-red-500/15 text-red-500"><i class="fa-solid fa-xmark text-[10px]"></i>Fallito</span>';
    case 'Cancelled':
      return '<span class="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-semibold bg-brand-on-surface-variant/15 text-brand-on-surface-variant"><i class="fa-solid fa-ban text-[10px]"></i>Annullato</span>';
    case 'Expired':
      return '<span class="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-semibold bg-brand-on-surface-variant/15 text-brand-on-surface-variant"><i class="fa-solid fa-hourglass-end text-[10px]"></i>Scaduto</span>';
    default:
      return `<span class="text-xs">${escapeHtml(stato)}</span>`;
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
    btn.innerHTML = '<i class="fa-solid fa-spinner fa-spin mr-2"></i>Esportazione in corso...';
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
      btn.innerHTML = '<i class="fa-solid fa-download mr-2"></i>Esporta i miei dati';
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
  const overlay = document.createElement('div');
  overlay.className = 'fixed inset-0 bg-black/50 flex items-center justify-center z-50';
  overlay.id = 'deletion-modal-overlay';

  overlay.innerHTML = `
    <div class="bg-brand-surface rounded-2xl border border-brand-outline-variant/20 p-6 mx-4 max-w-md w-full shadow-2xl">
      <div class="text-center mb-4">
        <div class="w-12 h-12 rounded-full bg-brand-error-container/50 flex items-center justify-center mx-auto mb-3">
          <i class="fa-solid fa-triangle-exclamation text-brand-error text-xl"></i>
        </div>
        <h3 class="text-lg font-semibold text-brand-on-surface">Cancella il mio account</h3>
      </div>
      <div class="bg-brand-error-container/20 border border-brand-error/20 rounded-xl p-3 mb-4">
        <p class="text-xs text-brand-on-surface-variant leading-relaxed">
          <strong class="text-brand-error">Attenzione:</strong> la cancellazione è irreversibile.
          I tuoi dati personali saranno anonimizzati. I dati delle transazioni
          (ordini, biglietti, credito) saranno conservati in forma anonima per
          obblighi fiscali (10 anni).
        </p>
      </div>
      <p class="text-sm text-brand-on-surface-variant mb-3">Scrivi <strong>CANCELLA</strong> per confermare:</p>
      <input type="text" id="deletion-confirm-input" class="ghost-input w-full px-3 py-2 text-sm rounded-lg mb-4" placeholder="CANCELLA" autocomplete="off">
      <div class="flex gap-3">
        <button type="button" id="deletion-cancel-btn" class="ghost-input flex-1 py-2 text-sm font-semibold rounded-lg">Annulla</button>
        <button type="button" id="deletion-confirm-btn" class="btn-gold flex-1 py-2 text-sm font-semibold rounded-lg opacity-50 cursor-not-allowed" disabled>
          <span id="deletion-btn-text">Richiedi cancellazione</span>
          <span id="deletion-btn-loader" class="hidden"><i class="fa-solid fa-spinner fa-spin mr-1"></i>Invio...</span>
        </button>
      </div>
    </div>
  `;

  document.body.appendChild(overlay);

  const input = document.getElementById('deletion-confirm-input');
  const confirmBtn = document.getElementById('deletion-confirm-btn');
  const cancelBtn = document.getElementById('deletion-cancel-btn');
  const btnText = document.getElementById('deletion-btn-text');
  const btnLoader = document.getElementById('deletion-btn-loader');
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
