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

document.addEventListener('DOMContentLoaded', async () => {
  currentRole = getCurrentRole();
  await Promise.all([loadCinemas(), loadFilms()]);
  populateFilterCinemas();
  populateShowCinemaSelect();
  populateShowFilmSelect();
  setupFilters();
  setupShowForm();
  setupCascadingCinema();
  await loadShows();
});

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
    allCinemas.map(c => `<option value="${c.id}">${c.nome} - ${c.citta}</option>`).join('');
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
    allCinemas.map(c => `<option value="${c.id}">${c.nome} - ${c.citta}</option>`).join('');
}

function populateShowFilmSelect() {
  const select = document.getElementById('show-film');
  if (!select) return;
  select.innerHTML = '<option value="">Seleziona Film</option>' +
    allFilms.map(f => `<option value="${f.id}">${f.titolo}</option>`).join('');
}

function populateShowSalaSelect(sale) {
  const select = document.getElementById('show-sala');
  if (!select) return;
  select.innerHTML = '<option value="">Seleziona Sala</option>' +
    sale.map(s => `<option value="${s.id}">Sala ${s.numeroProgressivo} - ${TIPO_SALA_LABELS[s.tipoSala] || s.tipoSala} (${s.posti ? s.posti.length : 0} posti)</option>`).join('');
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
          sale.map(s => `<option value="${s.id}">Sala ${s.numeroProgressivo} - ${TIPO_SALA_LABELS[s.tipoSala] || s.tipoSala}</option>`).join('');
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
      allFilms.map(f => `<option value="${f.id}">${f.titolo}</option>`).join('');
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
    const canCancel = !isCancelled && (currentRole === 'admin' || currentRole === 'poweruser');
    const titleEscaped = escapeAttr(filmTitle);
    const cancelBtn = canCancel
      ? `<button onclick="cancelShow(${show.id}, '${titleEscaped}')" class="text-orange-600 hover:text-orange-900 mr-3" title="Annulla show"><i class="fa-solid fa-ban"></i></button>`
      : '';
    const deleteDisabled = isCancelled;
    const deleteBtn = deleteDisabled
      ? `<button class="text-gray-400 cursor-not-allowed mr-3" title="Show annullato, usa Annulla"><i class="fa-solid fa-trash"></i></button>`
      : `<button onclick="deleteShow(${show.id}, '${titleEscaped}')" class="text-red-600 hover:text-red-900 mr-3" title="Elimina show"><i class="fa-solid fa-trash"></i></button>`;

    return `
      <tr class="row-hover ${isCancelled ? 'opacity-60' : ''}">
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant">${show.id}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface">${filmTitle}${stateBadge}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface">${cinemaNome}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface">${salaNome}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant">${tipoLabel}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant">${startDate} ${startTime}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant">${prezzo}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm font-medium">
          <button onclick="editShow(${show.id})" class="text-brand-gold hover:text-brand-gold-dark mr-3" title="Modifica show">
            <i class="fa-solid fa-pencil"></i>
          </button>
          ${cancelBtn}
          ${deleteBtn}
        </td>
      </tr>
    `;
  }).join('');
}

function escapeHtml(text) {
  if (!text) return '';
  return String(text).replace(/&/g, '&amp;').replace(/'/g, '&#39;').replace(/"/g, '&quot;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
}

function escapeAttr(text) {
  if (!text) return '';
  return String(text).replace(/\\/g, '\\\\').replace(/'/g, "\\'");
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
  document.getElementById('confirm-delete-btn').onclick = async () => {
    try {
      await API.deleteShow(id);
      showToast('Show eliminato con successo');
      closeDeleteModal();
      await loadShows();
    } catch (error) {
      handleApiError(error);
      closeDeleteModal();
    }
  };
}

let cancelShowId = null;

async function cancelShow(id, title) {
  cancelShowId = id;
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
    document.getElementById('cancel-preview').innerHTML = `<p class="text-red-600">Errore: ${error.message || 'Impossibile caricare l\'anteprima.'}</p>`;
  }
}

function renderCancellationPreview(preview) {
  const el = document.getElementById('cancel-preview');
  if (!preview.canCancel) {
    el.innerHTML = `
      <div class="p-3 bg-red-50 dark:bg-red-900/30 rounded-lg text-red-700 dark:text-red-300">
        <p class="font-semibold">Annullamento non consentito</p>
        <ul class="list-disc pl-5 mt-1">${preview.blockingReasons.map(r => `<li>${r}</li>`).join('')}</ul>
      </div>`;
    document.getElementById('cancel-preview-btn').classList.add('hidden');
    return;
  }

  const warnings = preview.warnings.length > 0
    ? `<div class="p-2 bg-yellow-50 dark:bg-yellow-900/30 rounded text-yellow-800 dark:text-yellow-200 text-xs">${preview.warnings.map(w => `⚠ ${w}`).join('<br>')}</div>`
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

  document.getElementById('cancel-confirm-btn').onclick = async () => {
    const reason = document.getElementById('cancel-reason').value.trim();
    if (!reason) {
      showToast('Il motivo dell\'annullamento è obbligatorio', 'warning');
      return;
    }

    const confirmPaid = document.getElementById('cancel-confirm-paid');
    if (preview.paidOrdersCount > 0 && !confirmPaid.checked) {
      showToast('Conferma il rimborso dei biglietti pagati', 'warning');
      return;
    }

    if (preview.validatedTicketsCount > 0) {
      showToast('Ci sono biglietti già validati. L\'annullamento richiede revisione manuale.', 'warning');
      return;
    }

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
      if (result.manualReviewCount > 0) msg += ` ${result.manualReviewCount} casi in revisione manuale.`;
      showToast(msg);
      closeCancelModal();
      await loadShows();
    } catch (error) {
      showToast(error.message || 'Errore durante l\'annullamento', 'error');
      document.getElementById('cancel-confirm-btn').disabled = false;
      document.getElementById('cancel-confirm-btn').textContent = 'Conferma Annullamento';
    }
  };
}

function closeCancelModal() {
  document.getElementById('cancel-modal').classList.add('hidden');
  cancelShowId = null;
}

window.cancelShow = cancelShow;
window.closeCancelModal = closeCancelModal;
window.goToPage = goToPage;
window.goToFirstPage = goToFirstPage;
window.goToPrevPage = goToPrevPage;
window.goToNextPage = goToNextPage;
window.goToLastPage = goToLastPage;
