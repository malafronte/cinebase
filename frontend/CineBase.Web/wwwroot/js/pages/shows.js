let allCinemas = [];
let allFilms = [];
let allSale = [];
let currentPage = 1;
const pageSize = 10;
let totalPages = 1;
let totalShowsCount = 0;
let editingShowId = null;
let currentRole = '';

const TIPO_SALA_LABELS = { 0: '2D', 1: '3D', 2: 'ISENSE', 3: 'XL' };

function getRefundReviewPath(showCancellationId) {
  const path = window.Routes?.getPath?.(window.Routes.NAMES.ADMIN_RIMBORSI) || '/admin/rimborsi/revisioni';
  return window.Routes?.appendQuery?.(path, { showCancellationId }) || `${path}?showCancellationId=${encodeURIComponent(showCancellationId)}`;
}

function normalizeCollection(data) {
  if (Array.isArray(data)) return data;
  if (Array.isArray(data?.$values)) return data.$values;
  if (Array.isArray(data?.items)) return data.items;
  return [];
}

function normalizePaged(data) {
  if (Array.isArray(data) || Array.isArray(data?.$values)) {
    const items = normalizeCollection(data);
    return { items, page: 1, pageSize: items.length || pageSize, totalCount: items.length, totalPages: 1 };
  }
  const items = normalizeCollection(data?.items ?? data?.Items ?? []);
  const resolvedPage = Number(data?.page ?? data?.Page ?? 1);
  const resolvedPageSize = Number(data?.pageSize ?? data?.PageSize ?? pageSize);
  const resolvedTotalCount = Number(data?.totalCount ?? data?.TotalCount ?? items.length);
  const resolvedTotalPages = Number(data?.totalPages ?? data?.TotalPages ?? 1);
  return {
    items,
    page: Number.isFinite(resolvedPage) && resolvedPage > 0 ? resolvedPage : 1,
    pageSize: Number.isFinite(resolvedPageSize) && resolvedPageSize > 0 ? resolvedPageSize : pageSize,
    totalCount: Number.isFinite(resolvedTotalCount) && resolvedTotalCount >= 0 ? resolvedTotalCount : items.length,
    totalPages: Number.isFinite(resolvedTotalPages) && resolvedTotalPages > 0 ? resolvedTotalPages : 1
  };
}

function getCurrentRole() {
  if (typeof Auth === 'undefined' || !Auth) return '';
  if (typeof Auth.normalizeRole === 'function') return Auth.normalizeRole(Auth.getUserRole?.());
  const value = String(Auth.getUserRole?.() ?? '').trim().toLowerCase();
  if (value === '3' || value === 'cinemastaff') return 'cinemastaff';
  if (value === '2' || value === 'admin') return 'admin';
  if (value === '1' || value === 'poweruser') return 'poweruser';
  if (value === '0' || value === 'user') return 'user';
  return value;
}

function normalizeOperationalCinemas(data, capability) {
  const cinemas = normalizeCollection(data?.cinemas ?? data?.Cinemas ?? data);
  const pascalCapability = capability.charAt(0).toUpperCase() + capability.slice(1);
  return cinemas
    .filter(c => c && (c[capability] ?? c[pascalCapability]) !== false)
    .map(c => ({
      id: c.cinemaId ?? c.CinemaId ?? c.id,
      nome: c.cinemaNome ?? c.CinemaNome ?? c.nome ?? '',
      citta: c.cinemaCitta ?? c.CinemaCitta ?? c.citta ?? ''
    }))
    .filter(c => c.id != null);
}

function setElementHandler(element, eventName, handler) {
  if (!element) return;
  const key = `__${eventName}Handler`;
  if (element[key]) {
    element.removeEventListener(eventName, element[key]);
  }
  element[key] = handler;
  element.addEventListener(eventName, handler);
}

function clearElementHandler(element, eventName) {
  if (!element) return;
  const key = `__${eventName}Handler`;
  if (element[key]) {
    element.removeEventListener(eventName, element[key]);
    element[key] = null;
  }
}

function renderTextMessage(container, text, className) {
  if (!container) return;
  container.replaceChildren();
  const element = document.createElement('p');
  element.className = className;
  element.textContent = text;
  container.appendChild(element);
}

document.addEventListener('DOMContentLoaded', async () => {
  currentRole = getCurrentRole();
  setupStaticControls();
  await Promise.all([loadCinemas(), loadFilms()]);
  populateFilterCinemas();
  populateShowCinemaSelect();
  populateShowFilmSelect();
  setupFilters();
  setupShowForm();
  setupCascadingCinema();
  await loadShows();
});

function setupStaticControls() {
  document.getElementById('open-show-modal-btn')?.addEventListener('click', openShowModal);
  document.getElementById('pagination-first')?.addEventListener('click', goToFirstPage);
  document.getElementById('pagination-prev')?.addEventListener('click', goToPrevPage);
  document.getElementById('pagination-next')?.addEventListener('click', goToNextPage);
  document.getElementById('pagination-last')?.addEventListener('click', goToLastPage);
  document.getElementById('close-show-modal-btn')?.addEventListener('click', closeShowModal);
  document.getElementById('cancel-show-modal-btn')?.addEventListener('click', closeShowModal);
  document.getElementById('cancel-delete-modal-btn')?.addEventListener('click', closeDeleteModal);
  document.getElementById('cancel-cancel-modal-btn')?.addEventListener('click', closeCancelModal);
  document.getElementById('cancellation-detail-backdrop')?.addEventListener('click', closeCancellationDetailModal);
  document.getElementById('close-cancellation-detail-btn')?.addEventListener('click', closeCancellationDetailModal);
  document.getElementById('cancel-cancellation-detail-btn')?.addEventListener('click', closeCancellationDetailModal);

  const actions = document.getElementById('cancellation-detail-actions');
  if (actions && actions.dataset.bound !== 'true') {
    actions.addEventListener('click', (event) => {
      const control = event.target.closest('[data-cancellation-action]');
      if (!control || !actions.contains(control)) return;

      const action = control.getAttribute('data-cancellation-action');
      if (action === 'close') {
        closeCancellationDetailModal();
        return;
      }

      runCancellationAction(action);
    });

    actions.dataset.bound = 'true';
  }
}

function closeShowModal() {
  document.getElementById('show-modal')?.classList.add('hidden');
}

function closeDeleteModal() {
  document.getElementById('delete-modal')?.classList.add('hidden');
}

async function loadCinemas() {
  try {
    if (currentRole === 'cinemastaff') {
      allCinemas = normalizeOperationalCinemas(await API.getOperationalCinemas(), 'canManageShows');
      return;
    }

    allCinemas = normalizeCollection(await API.getCinemas());
  } catch (e) { console.error('Error loading cinemas:', e); }
}

async function loadFilms() {
  try { allFilms = normalizeCollection(await API.getFilms()); } catch (e) { console.error('Error loading films:', e); }
}

function populateFilterCinemas() {
  const select = document.getElementById('filter-cinema');
  if (!select) return;

  if (allCinemas.length === 0) {
    select.innerHTML = '<option value="">Nessun cinema autorizzato</option>';
    select.disabled = true;
    return;
  }

  const allLabel = currentRole === 'cinemastaff' ? 'Tutti i cinema autorizzati' : 'Tutti i cinema';
  select.innerHTML = `<option value="">${allLabel}</option>` +
    allCinemas.map(c => `<option value="${c.id}">${escapeHtml(c.nome)} - ${escapeHtml(c.citta)}</option>`).join('');
}

function populateShowCinemaSelect() {
  const select = document.getElementById('show-cinema');
  if (!select) return;

  if (allCinemas.length === 0) {
    select.innerHTML = '<option value="">Nessun cinema autorizzato</option>';
    select.disabled = true;
    return;
  }

  select.disabled = false;
  select.innerHTML = '<option value="">Seleziona Cinema</option>' +
    allCinemas.map(c => `<option value="${c.id}">${escapeHtml(c.nome)} - ${escapeHtml(c.citta)}</option>`).join('');
}

function populateShowFilmSelect() {
  const select = document.getElementById('show-film');
  if (!select) return;
  select.innerHTML = '<option value="">Seleziona Film</option>' +
    allFilms.map(f => `<option value="${f.id}">${escapeHtml(f.titolo)}</option>`).join('');
}

function populateShowSalaSelect(sale) {
  const select = document.getElementById('show-sala');
  if (!select) return;
  select.innerHTML = '<option value="">Seleziona Sala</option>' +
    sale.map(s => `<option value="${s.id}">Sala ${escapeHtml(s.numeroProgressivo)} - ${escapeHtml(TIPO_SALA_LABELS[s.tipoSala] || s.tipoSala)} (${s.posti ? s.posti.length : 0} posti)</option>`).join('');
}

function setupCascadingCinema() {
  const cinemaSelect = document.getElementById('show-cinema');
  const salaSelect = document.getElementById('show-sala');
  if (!cinemaSelect || !salaSelect) return;

  cinemaSelect.addEventListener('change', async () => {
    const cinemaId = cinemaSelect.value;
    salaSelect.innerHTML = '<option value="">Caricamento sale...</option>';
    salaSelect.disabled = !cinemaId;

    if (!cinemaId) {
      salaSelect.innerHTML = '<option value="">Seleziona prima il cinema</option>';
      return;
    }

    try {
      const sale = normalizeCollection(await API.getSale(Number(cinemaId)));
      populateShowSalaSelect(sale);
      salaSelect.disabled = false;
    } catch (e) {
      salaSelect.innerHTML = '<option value="">Errore caricamento sale</option>';
    }
  });

  // Also handle the filter cascading
  const filterCinema = document.getElementById('filter-cinema');
  const filterSala = document.getElementById('filter-sala');
  if (!filterCinema || !filterSala) return;

  filterCinema.addEventListener('change', async () => {
    const cinemaId = filterCinema.value;
    if (!cinemaId) {
      filterSala.innerHTML = '<option value="">Tutte le sale</option>';
      filterSala.disabled = true;
    } else {
      try {
        const sale = normalizeCollection(await API.getSale(Number(cinemaId)));
        filterSala.innerHTML = '<option value="">Tutte le sale</option>' +
          sale.map(s => `<option value="${s.id}">Sala ${escapeHtml(s.numeroProgressivo)} - ${escapeHtml(TIPO_SALA_LABELS[s.tipoSala] || s.tipoSala)}</option>`).join('');
        filterSala.disabled = false;
      } catch (e) {
        filterSala.innerHTML = '<option value="">Errore</option>';
      }
    }
    currentPage = 1;
    await loadShows();
  });
}

function setupFilters() {
  const filterSala = document.getElementById('filter-sala');
  const filterFilm = document.getElementById('filter-film');
  const filterDate = document.getElementById('filter-date');

  const populateFilmFilter = () => {
    if (!filterFilm) return;
    filterFilm.innerHTML = '<option value="">Tutti i film</option>' +
      allFilms.map(f => `<option value="${f.id}">${escapeHtml(f.titolo)}</option>`).join('');
  };
  populateFilmFilter();

  if (filterSala) {
    filterSala.addEventListener('change', async () => { currentPage = 1; await loadShows(); });
  }
  if (filterFilm) {
    filterFilm.addEventListener('change', async () => { currentPage = 1; await loadShows(); });
  }
  if (filterDate) {
    filterDate.addEventListener('change', async () => { currentPage = 1; await loadShows(); });
  }
}

async function loadShows() {
  const tableBody = document.getElementById('shows-table-body');
  if (!tableBody) return;

  try {
    const params = { page: currentPage, pageSize };
    const cinemaId = document.getElementById('filter-cinema')?.value;
    const salaId = document.getElementById('filter-sala')?.value;
    const filmId = document.getElementById('filter-film')?.value;
    const date = document.getElementById('filter-date')?.value;

    if (cinemaId) params.cinemaId = Number(cinemaId);
    if (salaId) params.salaId = Number(salaId);
    if (filmId) params.filmId = Number(filmId);
    if (date) params.date = date;

    if (currentRole === 'cinemastaff' && allCinemas.length === 0) {
      totalPages = 1;
      totalShowsCount = 0;
      currentPage = 1;
      renderShows([]);
      renderPagination(0);
      document.getElementById('pagination-info').textContent = 'Nessun cinema autorizzato';
      return;
    }

    if (currentRole === 'cinemastaff' && !cinemaId) {
      await loadShowsForAuthorizedCinemas(params);
      return;
    }

    if (currentRole === 'cinemastaff' && cinemaId && !allCinemas.some(c => Number(c.id) === Number(cinemaId))) {
      totalPages = 1;
      totalShowsCount = 0;
      currentPage = 1;
      renderShows([]);
      renderPagination(0);
      return;
    }

    const response = await API.getShows(params);
    const paged = normalizePaged(response);
    totalPages = paged.totalPages;
    totalShowsCount = paged.totalCount;
    currentPage = paged.page;

    renderShows(paged.items);
    renderPagination(paged.items.length);
  } catch (error) {
    handleApiError(error);
    tableBody.innerHTML = '<tr><td colspan="8" class="px-6 py-4 text-center text-brand-error">Errore nel caricamento degli show</td></tr>';
    renderPagination(0);
    document.getElementById('pagination-info').textContent = 'Nessun risultato';
  }
}

async function loadShowsForAuthorizedCinemas(baseParams) {
  const tableBody = document.getElementById('shows-table-body');
  const requests = allCinemas.map(cinema => API.getShows({
    ...baseParams,
    page: 1,
    pageSize: 1000,
    cinemaId: Number(cinema.id)
  }));

  const responses = await Promise.all(requests);
  const shows = responses
    .flatMap(response => normalizePaged(response).items)
    .sort((a, b) => new Date(a.startAtUtc || 0) - new Date(b.startAtUtc || 0));

  totalShowsCount = shows.length;
  totalPages = Math.max(1, Math.ceil(totalShowsCount / pageSize));
  if (currentPage > totalPages) currentPage = totalPages;

  const start = (currentPage - 1) * pageSize;
  const pageItems = shows.slice(start, start + pageSize);
  renderShows(pageItems);
  renderPagination(pageItems.length);

  if (tableBody && shows.length === 0) {
    tableBody.innerHTML = '<tr><td colspan="8" class="px-6 py-4 text-center text-brand-on-surface-variant">Nessuno show trovato nei cinema autorizzati</td></tr>';
  }
}

function resolveName(id, collection, nameField) {
  if (!id) return '-';
  const item = collection.find(i => Number(i.id) === Number(id));
  return item ? item[nameField] : `ID ${id}`;
}

function renderShows(shows) {
  const tableBody = document.getElementById('shows-table-body');
  if (!tableBody) return;

  if (!shows.length) {
    tableBody.innerHTML = '<tr><td colspan="8" class="px-6 py-4 text-center text-brand-on-surface-variant">Nessuno show trovato</td></tr>';
    return;
  }

  tableBody.innerHTML = shows.map(show => {
    const filmTitle = show.filmTitolo || resolveName(show.filmId, allFilms, 'titolo');
    const cinemaNome = show.cinemaNome || resolveName(show.cinemaId, allCinemas, 'nome');
    const salaNome = show.salaNome || `Sala (ID ${show.salaId})`;
    const tipoLabel = TIPO_SALA_LABELS[show.salaTipo] || '-';
    const startDate = show.startAtUtc ? formatDate(show.startAtUtc) : '-';
    const startTime = show.startAtUtc ? formatTime(show.startAtUtc) : '-';
    const prezzo = show.prezzoBase != null ? `&euro;${Number(show.prezzoBase).toFixed(2)}` : '-';
    const isCancelled = show.state === 'Cancelled';
    const stateBadge = isCancelled
      ? '<span class="inline-block px-2 py-0.5 text-xs rounded-full bg-red-100 text-red-800 dark:bg-red-900 dark:text-red-200 ml-2">Annullato</span>'
      : '';
    const cancellationId = Number(show.cancellationId || 0);
    const manualReviewCount = Number(show.manualReviewCount || 0);
    const refundIssueCount = Number(show.refundsPendingCount || 0) + Number(show.refundsFailedCount || 0) + Number(show.emailsFailedCount || 0);
    const cancellationSummary = isCancelled && cancellationId > 0 && (manualReviewCount > 0 || refundIssueCount > 0)
      ? `<div class="mt-1 text-xs text-brand-on-surface-variant">${[
          manualReviewCount > 0 ? `${manualReviewCount} revisioni manuali` : '',
          refundIssueCount > 0 ? `${refundIssueCount} azioni rimborso/email` : ''
        ].filter(Boolean).map(escapeHtml).join(' · ')}</div>`
      : '';
    const canCancel = !isCancelled && (currentRole === 'admin' || currentRole === 'poweruser');
    const safeShowId = escapeHtml(show.id);
    const safeCancellationId = escapeHtml(cancellationId);
    const safeFilmTitle = escapeHtml(filmTitle);
    const cancelBtn = canCancel
      ? `<button type="button" data-show-action="cancel" data-show-id="${safeShowId}" data-show-title="${safeFilmTitle}" class="text-orange-600 hover:text-orange-900 mr-3" title="Annulla show"><i class="fa-solid fa-ban"></i></button>`
      : '';
    const cancellationDetailBtn = isCancelled && cancellationId > 0
      ? `<button type="button" data-show-action="detail" data-cancellation-id="${safeCancellationId}" class="text-blue-600 hover:text-blue-900 mr-3" title="Dettaglio annullamento e retry"><i class="fa-solid fa-clipboard-list"></i></button>`
      : '';
    const manualReviewBtn = isCancelled && cancellationId > 0 && manualReviewCount > 0
      ? `<a href="${getRefundReviewPath(cancellationId)}" class="text-purple-600 hover:text-purple-900 mr-3" title="Apri revisioni manuali"><i class="fa-solid fa-rotate-left"></i></a>`
      : '';
    const deleteDisabled = isCancelled;
    const deleteBtn = deleteDisabled
      ? `<button class="text-gray-400 cursor-not-allowed mr-3" title="Show annullato, usa Annulla"><i class="fa-solid fa-trash"></i></button>`
      : `<button type="button" data-show-action="delete" data-show-id="${safeShowId}" data-show-title="${safeFilmTitle}" class="text-red-600 hover:text-red-900 mr-3" title="Elimina show"><i class="fa-solid fa-trash"></i></button>`;

    return `
      <tr class="row-hover ${isCancelled ? 'opacity-60' : ''}">
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant">${show.id}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface">${escapeHtml(filmTitle)}${stateBadge}${cancellationSummary}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface">${escapeHtml(cinemaNome)}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface">${escapeHtml(salaNome)}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant">${escapeHtml(tipoLabel)}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant">${startDate} ${startTime}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant">${prezzo}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm font-medium">
          <button type="button" data-show-action="edit" data-show-id="${safeShowId}" class="text-brand-gold hover:text-brand-gold-dark mr-3" title="Modifica show">
            <i class="fa-solid fa-pencil"></i>
          </button>
          ${cancelBtn}
          ${cancellationDetailBtn}
          ${manualReviewBtn}
          ${deleteBtn}
        </td>
      </tr>
    `;
  }).join('');

  if (tableBody.dataset.bound !== 'true') {
    tableBody.addEventListener('click', (event) => {
      const button = event.target.closest('[data-show-action]');
      if (!button || !tableBody.contains(button)) return;

      const action = button.getAttribute('data-show-action');
      if (action === 'detail') {
        const cancellationId = Number(button.getAttribute('data-cancellation-id'));
        if (Number.isFinite(cancellationId)) {
          openCancellationDetail(cancellationId);
        }
        return;
      }

      const showId = Number(button.getAttribute('data-show-id'));
      if (!Number.isFinite(showId)) return;

      if (action === 'edit') {
        editShow(showId);
        return;
      }

      if (action === 'cancel') {
        cancelShow(showId, button.getAttribute('data-show-title') || '');
        return;
      }

      if (action === 'delete') {
        deleteShow(showId, button.getAttribute('data-show-title') || '');
      }
    });

    tableBody.dataset.bound = 'true';
  }
}

function escapeHtml(text) {
  if (!text) return '';
  return String(text).replace(/&/g, '&amp;').replace(/'/g, '&#39;').replace(/"/g, '&quot;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
}

function escapeAttr(text) {
  if (!text) return '';
  return String(text)
    .replace(/\r?\n/g, ' ')
    .replace(/\\/g, '\\\\')
    .replace(/'/g, "\\'")
    .replace(/&/g, '&amp;')
    .replace(/"/g, '&quot;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;');
}

function renderPagination(serverItemsCount) {
  const paginationInfo = document.getElementById('pagination-info');
  const pageIndicator = document.getElementById('page-indicator');
  const firstBtn = document.getElementById('pagination-first');
  const prevBtn = document.getElementById('pagination-prev');
  const nextBtn = document.getElementById('pagination-next');
  const lastBtn = document.getElementById('pagination-last');

  if (!paginationInfo || !pageIndicator || !firstBtn || !prevBtn || !nextBtn || !lastBtn) return;

  if (totalShowsCount === 0 || serverItemsCount === 0) {
    paginationInfo.textContent = 'Nessun risultato';
    pageIndicator.textContent = 'Pagina 1 di 1';
    firstBtn.disabled = true;
    prevBtn.disabled = true;
    nextBtn.disabled = true;
    lastBtn.disabled = true;
    return;
  }

  const startItem = ((currentPage - 1) * pageSize) + 1;
  const endItem = Math.min(currentPage * pageSize, totalShowsCount);
  paginationInfo.textContent = `Mostrando ${startItem}-${endItem} di ${totalShowsCount} show`;
  pageIndicator.textContent = `Pagina ${currentPage} di ${totalPages}`;
  firstBtn.disabled = currentPage <= 1;
  prevBtn.disabled = currentPage <= 1;
  nextBtn.disabled = currentPage >= totalPages;
  lastBtn.disabled = currentPage >= totalPages;
}

async function goToPage(page) {
  if (page < 1 || page > totalPages || page === currentPage) return;
  currentPage = page;
  await loadShows();
}

function goToFirstPage() { goToPage(1); }
function goToPrevPage() { goToPage(currentPage - 1); }
function goToNextPage() { goToPage(currentPage + 1); }
function goToLastPage() { goToPage(totalPages); }

function openShowModal() {
  const form = document.getElementById('show-form');
  if (!form) return;

  if (allCinemas.length === 0) {
    showToast('Non hai cinema autorizzati per gestire gli show', 'warning');
    return;
  }

  form.reset();
  editingShowId = null;
  document.getElementById('modal-title').textContent = 'Aggiungi Show';
  document.getElementById('show-sala').disabled = true;
  document.getElementById('show-sala').innerHTML = '<option value="">Seleziona prima il cinema</option>';
  document.getElementById('show-modal').classList.remove('hidden');
}

async function editShow(id) {
  try {
    const show = await API.getShow(id);
    if (!show) { showToast('Show non trovato', 'danger'); return; }

    const form = document.getElementById('show-form');
    if (!form) return;
    editingShowId = id;

    document.getElementById('modal-title').textContent = 'Modifica Show';
    document.getElementById('show-cinema').value = show.cinemaId || '';

    const salaSelect = document.getElementById('show-sala');
    const cinemaId = show.cinemaId;
    if (cinemaId) {
      const sale = normalizeCollection(await API.getSale(Number(cinemaId)));
      populateShowSalaSelect(sale);
      salaSelect.disabled = false;
      salaSelect.value = show.salaId || '';
    }

    document.getElementById('show-film').value = show.filmId || '';

    if (show.startAtUtc) {
      const d = new Date(show.startAtUtc);
      const pad = (n) => String(n).padStart(2, '0');
      document.getElementById('show-start').value =
        `${d.getFullYear()}-${pad(d.getMonth()+1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
    }

    document.getElementById('show-durata').value = show.durataMinutiSnapshot || '';
    document.getElementById('show-prezzo').value = show.prezzoBase != null ? show.prezzoBase : '';

    document.getElementById('show-modal').classList.remove('hidden');
  } catch (error) {
    handleApiError(error);
  }
}

function setupShowForm() {
  const form = document.getElementById('show-form');
  if (!form) return;

  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    const data = {
      cinemaId: Number(form.cinemaId.value),
      salaId: Number(form.salaId.value),
      filmId: Number(form.filmId.value),
      startAtUtc: form.startAtUtc.value ? new Date(form.startAtUtc.value).toISOString() : null
    };

    const durata = form.durataMinutiSnapshot.value;
    if (durata) data.durataMinutiSnapshot = Number(durata);

    const prezzo = form.prezzoBase.value;
    if (prezzo) data.prezzoBase = Number(prezzo);

    try {
      if (editingShowId) {
        await API.updateShow(editingShowId, {
          cinemaId: data.cinemaId,
          salaId: data.salaId,
          filmId: data.filmId,
          startAtUtc: data.startAtUtc,
          durataMinutiSnapshot: data.durataMinutiSnapshot,
          prezzoBase: data.prezzoBase
        });
        showToast('Show aggiornato con successo');
      } else {
        await API.createShow(data);
        showToast('Show creato con successo');
      }
      closeShowModal();
      await loadShows();
    } catch (error) {
      handleApiError(error);
    }
  });
}

async function deleteShow(id, title) {
  document.getElementById('delete-message').textContent = `Sei sicuro di voler eliminare lo show "${title}"?`;
  document.getElementById('delete-modal').classList.remove('hidden');
  setElementHandler(document.getElementById('confirm-delete-btn'), 'click', async () => {
    try {
      await API.deleteShow(id);
      showToast('Show eliminato con successo');
      closeDeleteModal();
      await loadShows();
    } catch (error) {
      handleApiError(error);
      closeDeleteModal();
    }
  });
}

let cancelShowId = null;
let activeCancellationId = null;

function resetCancelModal() {
  const confirmBtn = document.getElementById('cancel-confirm-btn');
  const previewBtn = document.getElementById('cancel-preview-btn');
  const confirmPaid = document.getElementById('cancel-confirm-paid');

  if (confirmBtn) {
    confirmBtn.disabled = false;
    confirmBtn.textContent = 'Conferma Annullamento';
    clearElementHandler(confirmBtn, 'click');
  }
  if (previewBtn) previewBtn.classList.remove('hidden');
  if (confirmPaid) confirmPaid.checked = false;

  ['cancel-reason', 'cancel-public-message', 'cancel-email-subject', 'cancel-email-body'].forEach(id => {
    const el = document.getElementById(id);
    if (el) el.value = '';
  });

  const refundNow = document.getElementById('cancel-refund-now');
  const sendEmail = document.getElementById('cancel-send-email');
  if (refundNow) refundNow.checked = true;
  if (sendEmail) sendEmail.checked = true;
  setCancelValidationMessage('');
}

function setCancelValidationMessage(message, type = 'warning') {
  const el = document.getElementById('cancel-validation-message');
  if (!el) {
    if (message) showToast(message, type);
    return;
  }

  if (!message) {
    el.textContent = '';
    el.classList.add('hidden');
    return;
  }

  const styles = {
    warning: 'rounded-lg border border-amber-200 bg-amber-50 px-3 py-2 text-sm text-amber-800 dark:border-amber-900/60 dark:bg-amber-900/30 dark:text-amber-100',
    danger: 'rounded-lg border border-red-200 bg-red-50 px-3 py-2 text-sm text-red-800 dark:border-red-900/60 dark:bg-red-900/30 dark:text-red-100'
  };

  el.className = styles[type] || styles.warning;
  el.textContent = message;
}

function requiresManualCancellation(preview) {
  const manualReasons = normalizeCollection(preview.manualReviewReasons);
  const warnings = normalizeCollection(preview.warnings);
  const items = normalizeCollection(preview.items);
  return Number(preview.validatedTicketsCount || 0) > 0
    || manualReasons.some(r => String(r).toLowerCase().includes('iniziato'))
    || warnings.some(w => String(w).toLowerCase().includes('iniziato'))
    || items.some(item => normalizeCollection(item.warningReasons).some(r => String(r).toUpperCase().includes('SHOW_STARTED')));
}

async function cancelShow(id, title) {
  cancelShowId = id;
  resetCancelModal();
  document.getElementById('cancel-show-title').textContent = title;
  document.getElementById('cancel-preview').innerHTML = '<p class="text-brand-on-surface-variant">Caricamento anteprima...</p>';
  document.getElementById('cancel-preview-btn').classList.remove('hidden');
  document.getElementById('cancel-confirm-btn').classList.add('hidden');
  document.getElementById('cancel-step2').classList.add('hidden');
  document.getElementById('cancel-modal').classList.remove('hidden');

  try {
    const preview = await API.getCancellationPreview(id);
    renderCancellationPreview(preview);
  } catch (error) {
    renderTextMessage(
      document.getElementById('cancel-preview'),
      `Errore: ${error.message || 'Impossibile caricare l\'anteprima.'}`,
      'text-red-600'
    );
  }
}

function renderCancellationPreview(preview) {
  const el = document.getElementById('cancel-preview');
  if (!preview.canCancel) {
    el.innerHTML = `
      <div class="p-3 bg-red-50 dark:bg-red-900/30 rounded-lg text-red-700 dark:text-red-300">
        <p class="font-semibold">Annullamento non consentito</p>
        <ul class="list-disc pl-5 mt-1">${normalizeCollection(preview.blockingReasons).map(r => `<li>${escapeHtml(r)}</li>`).join('')}</ul>
      </div>`;
    document.getElementById('cancel-preview-btn').classList.add('hidden');
    return;
  }

  const mustUseManualReview = requiresManualCancellation(preview);
  const warnings = normalizeCollection(preview.warnings).length > 0 || mustUseManualReview
    ? `<div class="p-2 bg-yellow-50 dark:bg-yellow-900/30 rounded text-yellow-800 dark:text-yellow-200 text-xs">${[
        ...normalizeCollection(preview.warnings).map(w => `Attenzione: ${escapeHtml(w)}`),
        ...(mustUseManualReview ? ['Revisione manuale obbligatoria: biglietti validati o show già iniziato/passato.'] : [])
      ].join('<br>')}</div>`
    : '';

  el.innerHTML = `
    ${warnings}
    <div class="grid grid-cols-2 gap-2 text-xs">
      <div class="p-2 bg-brand-surface-container rounded"><span class="font-semibold">Ordini pagati:</span> ${preview.paidOrdersCount}</div>
      <div class="p-2 bg-brand-surface-container rounded"><span class="font-semibold">Ordini in attesa:</span> ${preview.pendingOrdersCount}</div>
      <div class="p-2 bg-brand-surface-container rounded"><span class="font-semibold">Checkout aperti:</span> ${preview.checkoutInProgressOrdersCount}</div>
      <div class="p-2 bg-brand-surface-container rounded"><span class="font-semibold">Biglietti emessi:</span> ${preview.issuedTicketsCount}</div>
      <div class="p-2 bg-brand-surface-container rounded"><span class="font-semibold">Biglietti validati:</span> ${preview.validatedTicketsCount}</div>
      <div class="p-2 bg-brand-surface-container rounded"><span class="font-semibold">Rimborso carta:</span> &euro;${Number(preview.cardRefundTotal).toFixed(2)}</div>
      <div class="p-2 bg-brand-surface-container rounded"><span class="font-semibold">Rimborso credito:</span> &euro;${Number(preview.creditRefundTotal).toFixed(2)}</div>
      <div class="p-2 bg-brand-surface-container rounded col-span-2"><span class="font-semibold">Totale rimborso:</span> &euro;${Number(preview.totalRefundAmount).toFixed(2)}</div>
    </div>
    <div class="text-xs text-brand-on-surface-variant">
      ${preview.emailRecipientsCount} destinatari email | ${preview.manualReviewCount} casi in revisione manuale
    </div>
  `;

  document.getElementById('cancel-step2').classList.remove('hidden');
  document.getElementById('cancel-preview-btn').classList.add('hidden');
  document.getElementById('cancel-confirm-btn').classList.remove('hidden');
  document.getElementById('cancel-confirm-check-label').style.display = preview.paidOrdersCount > 0 ? '' : 'none';
  document.getElementById('cancel-confirm-btn').disabled = mustUseManualReview;
  document.getElementById('cancel-confirm-btn').textContent = mustUseManualReview ? 'Revisione manuale richiesta' : 'Conferma Annullamento';

  setCancelValidationMessage('');
  const reasonInput = document.getElementById('cancel-reason');
  const confirmPaidInput = document.getElementById('cancel-confirm-paid');
  const confirmButton = document.getElementById('cancel-confirm-btn');
  if (reasonInput) setElementHandler(reasonInput, 'input', () => setCancelValidationMessage(''));
  if (confirmPaidInput) setElementHandler(confirmPaidInput, 'change', () => setCancelValidationMessage(''));

  setElementHandler(confirmButton, 'click', async () => {
    if (mustUseManualReview) {
      const message = 'Questo show richiede revisione manuale: non è possibile usare il flusso automatico.';
      setCancelValidationMessage(message, 'warning');
      showToast(message, 'warning');
      return;
    }

    const reason = document.getElementById('cancel-reason').value.trim();
    if (!reason) {
      const message = 'Il motivo dell\'annullamento è obbligatorio';
      setCancelValidationMessage(message, 'warning');
      showToast(message, 'warning');
      return;
    }

    const confirmPaid = document.getElementById('cancel-confirm-paid');
    if (preview.paidOrdersCount > 0 && !confirmPaid.checked) {
      const message = 'Conferma il rimborso dei biglietti pagati';
      setCancelValidationMessage(message, 'warning');
      showToast(message, 'warning');
      return;
    }

    if (requiresManualCancellation(preview)) {
      const message = 'Biglietti validati o show già iniziato: l\'annullamento richiede revisione manuale.';
      setCancelValidationMessage(message, 'warning');
      showToast(message, 'warning');
      return;
    }

    setCancelValidationMessage('');
    document.getElementById('cancel-confirm-btn').disabled = true;
    document.getElementById('cancel-confirm-btn').textContent = 'Annullamento in corso...';

    try {
      const result = await API.cancelShow(cancelShowId, {
        reason: reason,
        publicMessage: document.getElementById('cancel-public-message').value.trim() || null,
        processRefundsNow: document.getElementById('cancel-refund-now').checked,
        sendEmail: document.getElementById('cancel-send-email').checked,
        confirmPaidTickets: preview.paidOrdersCount > 0 ? confirmPaid.checked : true
      });

      let msg = `Show annullato. ${result.ticketsCancelledCount} biglietti cancellati.`;
      if (result.refundsCompletedCount > 0) msg += ` ${result.refundsCompletedCount} rimborsi completati.`;
      if (result.refundsFailedCount > 0) msg += ` ${result.refundsFailedCount} rimborsi falliti.`;
      if (result.emailsSentCount > 0) msg += ` ${result.emailsSentCount} email inviate.`;
      if (result.emailsFailedCount > 0) msg += ` ${result.emailsFailedCount} email non inviate.`;
      if (result.manualReviewCount > 0) msg += ` ${result.manualReviewCount} casi in revisione manuale.`;
      showToast(msg);
      closeCancelModal();
      await loadShows();

      if (result.manualReviewCount > 0 && result.cancellationId && confirm('Aprire il workspace Revisione Rimborsi per questi casi manuali?')) {
        window.location.href = getRefundReviewPath(result.cancellationId);
      }
    } catch (error) {
      const message = error.message || 'Errore durante l\'annullamento';
      setCancelValidationMessage(message, 'danger');
      showToast(message, 'danger');
      confirmButton.disabled = false;
      confirmButton.textContent = 'Conferma Annullamento';
    }
  });
}

function closeCancelModal() {
  document.getElementById('cancel-modal').classList.add('hidden');
  resetCancelModal();
  cancelShowId = null;
}

async function openCancellationDetail(cancellationId) {
  activeCancellationId = cancellationId;
  const modal = document.getElementById('cancellation-detail-modal');
  const content = document.getElementById('cancellation-detail-content');
  const actions = document.getElementById('cancellation-detail-actions');
  if (!modal || !content || !actions) return;

  modal.classList.remove('hidden');
  content.innerHTML = '<p class="text-brand-on-surface-variant">Caricamento dettaglio annullamento...</p>';
  actions.innerHTML = '<button type="button" data-cancellation-action="close" class="btn-outline-brand px-4 py-2 rounded-lg text-sm font-medium">Chiudi</button>';

  try {
    const detail = await API.getCancellation(cancellationId);
    renderCancellationDetail(detail);
  } catch (error) {
    renderTextMessage(content, `Errore: ${error.message || 'Caricamento fallito'}`, 'text-red-600');
  }
}

function renderCancellationDetail(detail) {
  const content = document.getElementById('cancellation-detail-content');
  const actions = document.getElementById('cancellation-detail-actions');
  if (!content || !actions) return;

  const refunds = normalizeCollection(detail.refunds);
  const pendingRefunds = refunds.filter(r => r.status === 'Pending').length;
  const failedRefunds = refunds.filter(r => r.status === 'Failed').length;
  const completedRefunds = refunds.filter(r => r.status === 'Completed').length;
  const failedEmails = refunds.filter(r => !r.emailSent && r.emailLastError).length;
  const manualReviewCount = Number(detail.manualReviewCount || 0);
  const cancelledAt = detail.cancelledAtUtc ? new Date(detail.cancelledAtUtc).toLocaleString('it-IT') : '-';

  const refundRows = refunds.length > 0
    ? refunds.map(r => `
        <tr>
          <td class="px-3 py-2">${escapeHtml(r.codiceOrdine || '-')}</td>
          <td class="px-3 py-2">${escapeHtml(r.userEmail || '-')}</td>
          <td class="px-3 py-2">${escapeHtml(r.status || '-')}</td>
          <td class="px-3 py-2 text-right">&euro;${Number(r.importoTotale || 0).toFixed(2)}</td>
          <td class="px-3 py-2">${escapeHtml(r.failureMessage || r.emailLastError || '-')}</td>
        </tr>`).join('')
    : '<tr><td colspan="5" class="px-3 py-3 text-center text-brand-on-surface-variant">Nessun rimborso automatico collegato</td></tr>';

  content.innerHTML = `
    <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
      <div class="p-3 rounded-lg bg-brand-surface-container">
        <div class="text-xs text-brand-on-surface-variant">Show</div>
        <div class="font-semibold">${escapeHtml(detail.filmTitolo || 'Show')}</div>
        <div class="text-xs text-brand-on-surface-variant">${escapeHtml(detail.cinemaNome || '-')}</div>
      </div>
      <div class="p-3 rounded-lg bg-brand-surface-container">
        <div class="text-xs text-brand-on-surface-variant">Annullamento</div>
        <div class="font-semibold">${cancelledAt}</div>
        <div class="text-xs text-brand-on-surface-variant">${escapeHtml(detail.cancelledByName || '-')}</div>
      </div>
    </div>
    <div class="p-3 rounded-lg bg-brand-surface-container text-sm">
      <div><span class="font-semibold">Motivo:</span> ${escapeHtml(detail.reason || '-')}</div>
      ${detail.publicMessage ? `<div class="mt-1"><span class="font-semibold">Messaggio pubblico:</span> ${escapeHtml(detail.publicMessage)}</div>` : ''}
      ${detail.internalNotes ? `<div class="mt-1"><span class="font-semibold">Note interne:</span> ${escapeHtml(detail.internalNotes)}</div>` : ''}
    </div>
    <div class="grid grid-cols-2 sm:grid-cols-5 gap-2 text-center">
      <div class="p-2 rounded bg-brand-surface-container"><div class="text-lg font-bold text-yellow-600">${pendingRefunds}</div><div class="text-xs">Pending</div></div>
      <div class="p-2 rounded bg-brand-surface-container"><div class="text-lg font-bold text-green-600">${completedRefunds}</div><div class="text-xs">Completati</div></div>
      <div class="p-2 rounded bg-brand-surface-container"><div class="text-lg font-bold text-red-600">${failedRefunds}</div><div class="text-xs">Falliti</div></div>
      <div class="p-2 rounded bg-brand-surface-container"><div class="text-lg font-bold text-purple-600">${manualReviewCount}</div><div class="text-xs">Manuali</div></div>
      <div class="p-2 rounded bg-brand-surface-container"><div class="text-lg font-bold text-orange-600">${failedEmails}</div><div class="text-xs">Email fallite</div></div>
    </div>
    <div class="overflow-x-auto border border-brand-outline-variant/20 rounded-lg">
      <table class="min-w-full divide-y divide-brand-outline-variant/10 text-xs">
        <thead class="bg-brand-surface-container"><tr>
          <th class="px-3 py-2 text-left">Ordine</th>
          <th class="px-3 py-2 text-left">Utente</th>
          <th class="px-3 py-2 text-left">Stato</th>
          <th class="px-3 py-2 text-right">Totale</th>
          <th class="px-3 py-2 text-left">Errore</th>
        </tr></thead>
        <tbody class="divide-y divide-brand-outline-variant/10">${refundRows}</tbody>
      </table>
    </div>`;

  const actionButtons = [
    '<button type="button" data-cancellation-action="close" class="btn-outline-brand px-4 py-2 rounded-lg text-sm font-medium">Chiudi</button>'
  ];

  if (manualReviewCount > 0) {
    actionButtons.unshift(`<a href="${getRefundReviewPath(detail.id)}" class="px-4 py-2 rounded-lg text-sm font-medium bg-purple-600 text-white hover:bg-purple-700">Apri revisioni manuali</a>`);
  }
  if (pendingRefunds > 0) {
    actionButtons.unshift('<button type="button" data-cancellation-action="process" class="px-4 py-2 rounded-lg text-sm font-medium bg-green-600 text-white hover:bg-green-700">Processa pending</button>');
  }
  if (failedRefunds > 0) {
    actionButtons.unshift('<button type="button" data-cancellation-action="refunds" class="px-4 py-2 rounded-lg text-sm font-medium bg-red-600 text-white hover:bg-red-700">Retry refund</button>');
  }
  if (failedEmails > 0) {
    actionButtons.unshift('<button type="button" data-cancellation-action="emails" class="px-4 py-2 rounded-lg text-sm font-medium bg-orange-600 text-white hover:bg-orange-700">Retry email</button>');
  }

  actions.innerHTML = actionButtons.join('');
}

async function runCancellationAction(action) {
  if (!activeCancellationId) return;

  const actionMap = {
    process: { label: 'processare i rimborsi pending', call: API.processRefunds },
    refunds: { label: 'ritentare i rimborsi falliti', call: API.retryFailedRefunds },
    emails: { label: 'ritentare le email fallite', call: API.retryFailedEmails }
  };
  const config = actionMap[action];
  if (!config) return;

  if (!confirm(`Confermi di voler ${config.label}?`)) return;

  try {
    const result = await config.call(activeCancellationId);
    const parts = [];
    if (result.refundsCompletedCount) parts.push(`${result.refundsCompletedCount} rimborsi completati`);
    if (result.refundsFailedCount) parts.push(`${result.refundsFailedCount} rimborsi falliti`);
    if (result.emailsSentCount) parts.push(`${result.emailsSentCount} email inviate`);
    if (result.emailsFailedCount) parts.push(`${result.emailsFailedCount} email fallite`);
    showToast(parts.length ? parts.join('. ') : 'Operazione completata');
    await openCancellationDetail(activeCancellationId);
    await loadShows();
  } catch (error) {
    showToast(error.message || 'Operazione fallita', 'danger');
  }
}

function closeCancellationDetailModal() {
  document.getElementById('cancellation-detail-modal')?.classList.add('hidden');
  activeCancellationId = null;
}

window.cancelShow = cancelShow;
window.closeCancelModal = closeCancelModal;
window.openCancellationDetail = openCancellationDetail;
window.closeCancellationDetailModal = closeCancellationDetailModal;
window.runCancellationAction = runCancellationAction;
window.goToPage = goToPage;
window.goToFirstPage = goToFirstPage;
window.goToPrevPage = goToPrevPage;
window.goToNextPage = goToNextPage;
window.goToLastPage = goToLastPage;
