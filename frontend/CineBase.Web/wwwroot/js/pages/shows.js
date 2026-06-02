let allCinemas = [];
let allFilms = [];
let allSale = [];
let planSettingsCache = null;
let currentPage = 1;
const pageSize = 10;
let totalPages = 1;
let totalShowsCount = 0;
let editingShowId = null;
let currentRole = '';
let seatPriceEditState = null;
let showComingSoon = false;

function toDateTimeLocalValue(isoDateTime) {
  var d = parseUtcDateTime(isoDateTime);
  if (!d || Number.isNaN(d.getTime())) return '';
  var pad = function (n) { return String(n).padStart(2, '0'); };
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

function isBackofficeShowPage() {
  return currentRole === 'cinemastaff' || currentRole === 'poweruser' || currentRole === 'admin';
}

function resolveIncludeHidden() {
  return isBackofficeShowPage() && document.getElementById('filter-include-hidden')?.checked === true;
}

function updatePublishInputsVisibility(scope) {
  var publishedCheckbox = document.getElementById(scope === 'plan' ? 'plan-is-published' : 'show-is-published');
  var publishAtInput = document.getElementById(scope === 'plan' ? 'plan-publish-at' : 'show-publish-at');
  if (!publishedCheckbox || !publishAtInput) return;
  publishAtInput.disabled = publishedCheckbox.checked;
}

function getFilmByIdLocal(filmId) {
  return allFilms.find(function (film) { return Number(film?.id) === Number(filmId); }) || null;
}

async function ensureFilmOptionAvailable(selectId, filmId) {
  var select = document.getElementById(selectId);
  if (!select || !filmId || select.querySelector(`option[value="${filmId}"]`)) return;

  try {
    var film = await API.getFilm(filmId);
    if (!film) return;
    if (!getFilmByIdLocal(filmId)) {
      allFilms.push(film);
    }
    select.appendChild(createOption(film.id, film.titolo));
  } catch (error) {
    console.error('Error loading missing film option:', error);
  }
}

function applyShowPublishDefaultsFromFilm(filmId) {
  if (editingShowId) return;
  var film = getFilmByIdLocal(filmId);
  if (!film) return;
  var publishCheckbox = document.getElementById('show-is-published');
  var publishAtInput = document.getElementById('show-publish-at');
  if (!publishCheckbox || !publishAtInput) return;

  if (film.stato === 'InArrivo') {
    publishCheckbox.checked = false;
  } else if (!publishAtInput.value) {
    publishCheckbox.checked = true;
  }

  updatePublishInputsVisibility('show');
}

function applyPlanPublishDefaultsFromFilm(filmId) {
  var film = getFilmByIdLocal(filmId);
  if (!film) return;
  var publishCheckbox = document.getElementById('plan-is-published');
  var publishAtInput = document.getElementById('plan-publish-at');
  if (!publishCheckbox || !publishAtInput) return;

  if (film.stato === 'InArrivo') {
    publishCheckbox.checked = false;
  } else if (!publishAtInput.value) {
    publishCheckbox.checked = true;
  }

  updatePublishInputsVisibility('plan');
}

const TIPO_SALA_LABELS = { 0: '2D', 1: '3D', 2: 'ISENSE', 3: 'XL' };
const SEAT_PRICE_FIELDS = [
  { key: 'platea', id: 'show-price-platea', name: 'Platea' },
  { key: 'galleria', id: 'show-price-galleria', name: 'Galleria' },
  { key: 'vip', id: 'show-price-vip', name: 'Vip' },
  { key: 'access', id: 'show-price-access', name: 'Access' }
];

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

function createElement(tagName, className, textContent) {
  const element = document.createElement(tagName);
  if (className) element.className = className;
  if (textContent != null) element.textContent = String(textContent);
  return element;
}

function createIcon(className) {
  return createElement('i', className);
}

function createOption(value, label) {
  const option = document.createElement('option');
  option.value = value == null ? '' : String(value);
  option.textContent = label;
  return option;
}

function replaceElementChildren(element, ...children) {
  if (!element) return;
  element.replaceChildren(...children.filter(Boolean));
}

function setSelectOptions(select, options) {
  replaceElementChildren(select, ...options);
}

function createTextCell(className, textContent) {
  const cell = createElement('td', className);
  cell.textContent = textContent == null ? '' : String(textContent);
  return cell;
}

function createMessageRow(colSpan, message, textClassName) {
  const row = createElement('tr');
  const cell = createTextCell(`px-6 py-4 text-center ${textClassName}`, message);
  cell.colSpan = colSpan;
  row.appendChild(cell);
  return row;
}

function formatCurrencyAmount(value) {
  return `€${Number(value || 0).toFixed(2)}`;
}

function normalizePriceValue(value) {
  if (value == null || value === '') return null;
  var number = Number(value);
  if (!Number.isFinite(number)) return null;
  return Math.round(number * 100) / 100;
}

function samePriceValue(left, right) {
  return normalizePriceValue(left) === normalizePriceValue(right);
}

function buildDefaultSeatPriceMap(basePrice) {
  var normalizedBasePrice = normalizePriceValue(basePrice) || 0;
  return {
    platea: normalizedBasePrice,
    galleria: normalizedBasePrice,
    vip: Math.round(normalizedBasePrice * 120) / 100,
    access: Math.round(normalizedBasePrice * 80) / 100
  };
}

function buildPlanSeatPriceMap(basePrice, vipPct, accessPct) {
  var normalizedBasePrice = normalizePriceValue(basePrice) || 0;
  var vipMultiplier = 1 + (Number(vipPct) || 20) / 100;
  var accessMultiplier = 1 - (Number(accessPct) || 20) / 100;
  if (accessMultiplier < 0) accessMultiplier = 0;
  return {
    platea: normalizedBasePrice,
    galleria: normalizedBasePrice,
    vip: Math.round(normalizedBasePrice * vipMultiplier * 100) / 100,
    access: Math.round(normalizedBasePrice * accessMultiplier * 100) / 100
  };
}

function buildResolvedSeatPriceMap(seatPrices, basePrice) {
  var resolved = buildDefaultSeatPriceMap(basePrice);
  if (!Array.isArray(seatPrices)) return resolved;

  seatPrices.forEach(function(seatPrice) {
    var key = String(seatPrice?.seatCategory || '').toLowerCase();
    if (!Object.prototype.hasOwnProperty.call(resolved, key)) return;

    var normalizedValue = normalizePriceValue(seatPrice?.prezzoBase);
    if (normalizedValue != null) {
      resolved[key] = normalizedValue;
    }
  });

  return resolved;
}

function formatPriceRange(prezzoMinimo, prezzoMassimo) {
  var min = Number(prezzoMinimo || 0);
  var max = Number(prezzoMassimo || 0);
  if (min === max) {
    return createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant', formatCurrencyAmount(min));
  }
  var cell = createElement('td', 'px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant');
  cell.textContent = 'da ' + formatCurrencyAmount(min) + ' a ' + formatCurrencyAmount(max);
  return cell;
}

function createActionButton(options) {
  const button = createElement('button', options.className);
  button.type = 'button';
  if (options.title) {
    button.title = options.title;
    button.setAttribute('aria-label', options.title);
  }
  if (options.action) button.dataset.showAction = options.action;
  if (options.showId != null) button.dataset.showId = String(options.showId);
  if (options.showTitle) button.dataset.showTitle = options.showTitle;
  if (options.cancellationId != null) button.dataset.cancellationId = String(options.cancellationId);
  if (options.disabled) button.disabled = true;
  if (options.iconClassName) button.appendChild(createIcon(options.iconClassName));
  return button;
}

function createActionLink(href, className, title, iconClassName, textContent) {
  const link = createElement('a', className);
  link.href = href;
  if (title) {
    link.title = title;
    link.setAttribute('aria-label', title);
  }
  if (iconClassName) link.appendChild(createIcon(iconClassName));
  if (textContent) link.appendChild(document.createTextNode(textContent));
  return link;
}

function createDetailCard(label, value, extraText) {
  const card = createElement('div', 'p-3 rounded-lg bg-brand-surface-container');
  card.append(
    createElement('div', 'text-xs text-brand-on-surface-variant', label),
    createElement('div', 'font-semibold', value)
  );
  if (extraText) {
    card.appendChild(createElement('div', 'text-xs text-brand-on-surface-variant', extraText));
  }
  return card;
}

function createMetricCard(value, label, valueClassName) {
  const card = createElement('div', 'p-2 rounded bg-brand-surface-container');
  const metricValue = createElement('div', `text-lg font-bold ${valueClassName}`.trim(), value);
  const metricLabel = createElement('div', 'text-xs', label);
  card.append(metricValue, metricLabel);
  return card;
}

function renderTextMessage(container, text, className) {
  if (!container) return;
  container.replaceChildren();
  const element = createElement('p', className, text);
  container.appendChild(element);
}

document.addEventListener('DOMContentLoaded', async () => {
  currentRole = getCurrentRole();
  setupStaticControls();
  await Promise.all([loadCinemas(), loadFilms(), loadPlanSettings()]);
  populateFilterCinemas();
  populateShowCinemaSelect();
  setupFilters();
  setupShowForm();
  setupCascadingCinema();
  setupPlanModal();
  document.getElementById('show-coming-soon')?.addEventListener('change', async (e) => {
    showComingSoon = e.target.checked;
    await loadFilms();
  });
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
  resetSeatPriceEditState();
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
  const params = { pageSize: 500 };
  if (!showComingSoon) params.stato = 'InCartellone';
  try { allFilms = normalizeCollection(await API.getFilms(params)); } catch (e) { console.error('Error loading films:', e); }
  populateShowFilmSelect();
  populatePlanFilmSelect();
  const filterFilm = document.getElementById('filter-film');
  if (filterFilm) {
    const options = [createOption('', 'Tutti i film')];
    allFilms.forEach((film) => { options.push(createOption(film.id, film.titolo)); });
    setSelectOptions(filterFilm, options);
  }
}

function populateFilterCinemas() {
  const select = document.getElementById('filter-cinema');
  if (!select) return;

  if (allCinemas.length === 0) {
    setSelectOptions(select, [createOption('', 'Nessun cinema autorizzato')]);
    select.disabled = true;
    return;
  }

  const allLabel = currentRole === 'cinemastaff' ? 'Tutti i cinema autorizzati' : 'Tutti i cinema';
  const options = [createOption('', allLabel)];
  allCinemas.forEach((cinema) => {
    options.push(createOption(cinema.id, `${cinema.nome} - ${cinema.citta}`));
  });
  setSelectOptions(select, options);
}

function populateShowCinemaSelect() {
  const select = document.getElementById('show-cinema');
  if (!select) return;

  if (allCinemas.length === 0) {
    setSelectOptions(select, [createOption('', 'Nessun cinema autorizzato')]);
    select.disabled = true;
    return;
  }

  select.disabled = false;
  const options = [createOption('', 'Seleziona Cinema')];
  allCinemas.forEach((cinema) => {
    options.push(createOption(cinema.id, `${cinema.nome} - ${cinema.citta}`));
  });
  setSelectOptions(select, options);
}

function populateShowFilmSelect() {
  const select = document.getElementById('show-film');
  if (!select) return;
  const options = [createOption('', 'Seleziona Film')];
  allFilms.forEach((film) => {
    options.push(createOption(film.id, film.titolo));
  });
  setSelectOptions(select, options);
}

function populateShowSalaSelect(sale) {
  const select = document.getElementById('show-sala');
  if (!select) return;
  const options = [createOption('', 'Seleziona Sala')];
  sale.forEach((sala) => {
    const seatCount = Array.isArray(sala.posti) ? sala.posti.length : 0;
    options.push(createOption(sala.id, `Sala ${sala.numeroProgressivo} - ${TIPO_SALA_LABELS[sala.tipoSala] || sala.tipoSala} (${seatCount} posti)`));
  });
  setSelectOptions(select, options);
}

function setupCascadingCinema() {
  const cinemaSelect = document.getElementById('show-cinema');
  const salaSelect = document.getElementById('show-sala');
  if (!cinemaSelect || !salaSelect) return;

  cinemaSelect.addEventListener('change', async () => {
    const cinemaId = cinemaSelect.value;
    setSelectOptions(salaSelect, [createOption('', 'Caricamento sale...')]);
    salaSelect.disabled = !cinemaId;

    if (!cinemaId) {
      setSelectOptions(salaSelect, [createOption('', 'Seleziona prima il cinema')]);
      return;
    }

    try {
      const sale = normalizeCollection(await API.getSale(Number(cinemaId)));
      populateShowSalaSelect(sale);
      salaSelect.disabled = false;
    } catch (e) {
      setSelectOptions(salaSelect, [createOption('', 'Errore caricamento sale')]);
    }
  });

  // Also handle the filter cascading
  const filterCinema = document.getElementById('filter-cinema');
  const filterSala = document.getElementById('filter-sala');
  if (!filterCinema || !filterSala) return;

  filterCinema.addEventListener('change', async () => {
    const cinemaId = filterCinema.value;
    if (!cinemaId) {
      setSelectOptions(filterSala, [createOption('', 'Tutte le sale')]);
      filterSala.disabled = true;
    } else {
      try {
        const sale = normalizeCollection(await API.getSale(Number(cinemaId)));
        const options = [createOption('', 'Tutte le sale')];
        sale.forEach((sala) => {
          options.push(createOption(sala.id, `Sala ${sala.numeroProgressivo} - ${TIPO_SALA_LABELS[sala.tipoSala] || sala.tipoSala}`));
        });
        setSelectOptions(filterSala, options);
        filterSala.disabled = false;
      } catch (e) {
        setSelectOptions(filterSala, [createOption('', 'Errore')]);
      }
    }
    currentPage = 1;
    await loadShows();
  });
}

function setupFilters() {
  const filterSala = document.getElementById('filter-sala');
  const filterFilm = document.getElementById('filter-film');
  const filterDateFrom = document.getElementById('filter-date-from');
  const filterDateTo = document.getElementById('filter-date-to');

  if (filterDateFrom && !filterDateFrom.value) {
    const today = new Date();
    const pad = (n) => String(n).padStart(2, '0');
    filterDateFrom.value = `${today.getFullYear()}-${pad(today.getMonth() + 1)}-${pad(today.getDate())}`;
  }

  if (filterSala) {
    filterSala.addEventListener('change', async () => { currentPage = 1; await loadShows(); });
  }
  if (filterFilm) {
    filterFilm.addEventListener('change', async () => { currentPage = 1; await loadShows(); });
  }
  if (filterDateFrom) {
    filterDateFrom.addEventListener('change', async () => { currentPage = 1; await loadShows(); });
  }
  if (filterDateTo) {
    filterDateTo.addEventListener('change', async () => { currentPage = 1; await loadShows(); });
  }
  const includeHidden = document.getElementById('filter-include-hidden');
  if (includeHidden) {
    includeHidden.checked = isBackofficeShowPage();
    includeHidden.addEventListener('change', async () => { currentPage = 1; await loadShows(); });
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
    const dateFrom = document.getElementById('filter-date-from')?.value;
    const dateTo = document.getElementById('filter-date-to')?.value;

    if (cinemaId) params.cinemaId = Number(cinemaId);
    if (salaId) params.salaId = Number(salaId);
    if (filmId) params.filmId = Number(filmId);
    if (dateFrom) params.dateFrom = dateFrom;
    if (dateTo) params.dateTo = dateTo;
    if (resolveIncludeHidden()) params.includeHidden = true;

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
    tableBody.replaceChildren(createMessageRow(9, 'Errore nel caricamento degli show', 'text-brand-error'));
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
    cinemaId: Number(cinema.id),
    includeHidden: resolveIncludeHidden()
  }));

  const responses = await Promise.all(requests);
  const shows = responses
    .flatMap(response => normalizePaged(response).items)
    .sort((a, b) => (parseUtcDateTime(a.startAtUtc) || 0) - (parseUtcDateTime(b.startAtUtc) || 0));

  totalShowsCount = shows.length;
  totalPages = Math.max(1, Math.ceil(totalShowsCount / pageSize));
  if (currentPage > totalPages) currentPage = totalPages;

  const start = (currentPage - 1) * pageSize;
  const pageItems = shows.slice(start, start + pageSize);
  renderShows(pageItems);
  renderPagination(pageItems.length);

  if (tableBody && shows.length === 0) {
    tableBody.replaceChildren(createMessageRow(9, 'Nessuno show trovato nei cinema autorizzati', 'text-brand-on-surface-variant'));
  }
}

function resolveName(id, collection, nameField) {
  if (!id) return '-';
  const item = collection.find(i => Number(i.id) === Number(id));
  return item ? item[nameField] : `ID ${id}`;
}

function createShowRow(show) {
  const filmTitle = show.filmTitolo || resolveName(show.filmId, allFilms, 'titolo');
  const cinemaNome = show.cinemaNome || resolveName(show.cinemaId, allCinemas, 'nome');
  const salaNome = show.salaNome || `Sala (ID ${show.salaId})`;
  const tipoLabel = TIPO_SALA_LABELS[show.salaTipo] || '-';
  const salaIsDisabled = show.salaIsAttiva === false;
  const startDate = show.startAtUtc ? formatDate(show.startAtUtc) : '-';
  const startTime = show.startAtUtc ? formatTime(show.startAtUtc) : '-';
  const isCancelled = show.state === 'Cancelled';
  const isPublished = show.isPublished !== false;
  const cancellationId = Number(show.cancellationId || 0);
  const manualReviewCount = Number(show.manualReviewCount || 0);
  const refundIssueCount = Number(show.refundsPendingCount || 0) + Number(show.refundsFailedCount || 0) + Number(show.emailsFailedCount || 0);
  const canCancel = !isCancelled && (currentRole === 'admin' || currentRole === 'poweruser');

  const row = createElement('tr', `row-hover${isCancelled ? ' opacity-60' : ''}`);
  row.append(
    createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant', show.id),
    createShowTitleCell(filmTitle, isCancelled, cancellationId, manualReviewCount, refundIssueCount),
    createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface', cinemaNome),
    createSalaNameCell(salaNome, salaIsDisabled),
    createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant', tipoLabel),
    createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant', `${startDate} ${startTime}`),
    createPublicationCell(isPublished, show.publishAtUtc),
    formatPriceRange(show.prezzoMinimo, show.prezzoMassimo),
    createShowActionsCell(show, filmTitle, canCancel, isCancelled, cancellationId, manualReviewCount)
  );

  return row;
}

function createPublicationCell(isPublished, publishAtUtc) {
  const cell = createElement('td', 'px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface');
  if (isPublished) {
    cell.appendChild(createElement('span', 'inline-block px-2 py-0.5 text-xs rounded-full bg-emerald-100 text-emerald-800 dark:bg-emerald-900 dark:text-emerald-200', 'Pubblicato'));
    return cell;
  }

  cell.appendChild(createElement('span', 'inline-block px-2 py-0.5 text-xs rounded-full bg-amber-100 text-amber-800 dark:bg-amber-900 dark:text-amber-200', 'Non pubblico'));
  if (publishAtUtc) {
    const publishDate = parseUtcDateTime(publishAtUtc);
    cell.appendChild(createElement('div', 'mt-1 text-xs text-brand-on-surface-variant', `Dal ${publishDate ? publishDate.toLocaleString('it-IT') : publishAtUtc}`));
  }
  return cell;
}

function createSalaNameCell(salaNome, isDisabled) {
  const cell = createElement('td', 'px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface');
  cell.appendChild(document.createTextNode(salaNome));
  if (isDisabled) {
    const warnIcon = createElement('span', 'ml-1', '');
    warnIcon.setAttribute('title', 'Sala non attiva');
    const icon = document.createElement('i');
    icon.className = 'fa-solid fa-triangle-exclamation text-amber-500 text-xs';
    warnIcon.appendChild(icon);
    cell.appendChild(warnIcon);
  }
  return cell;
}

function createShowTitleCell(filmTitle, isCancelled, cancellationId, manualReviewCount, refundIssueCount) {
  const cell = createElement('td', 'px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface');
  const titleWrapper = createElement('div');
  titleWrapper.appendChild(document.createTextNode(filmTitle));

  if (isCancelled) {
    titleWrapper.appendChild(createElement('span', 'inline-block px-2 py-0.5 text-xs rounded-full bg-red-100 text-red-800 dark:bg-red-900 dark:text-red-200 ml-2', 'Annullato'));
  }

  cell.appendChild(titleWrapper);

  if (isCancelled && cancellationId > 0 && (manualReviewCount > 0 || refundIssueCount > 0)) {
    const summary = [
      manualReviewCount > 0 ? `${manualReviewCount} revisioni manuali` : '',
      refundIssueCount > 0 ? `${refundIssueCount} azioni rimborso/email` : ''
    ].filter(Boolean).join(' · ');
    cell.appendChild(createElement('div', 'mt-1 text-xs text-brand-on-surface-variant', summary));
  }

  return cell;
}

function createShowActionsCell(show, filmTitle, canCancel, isCancelled, cancellationId, manualReviewCount) {
  const cell = createElement('td', 'px-6 py-4 whitespace-nowrap text-sm font-medium');
  const editButton = createActionButton({
    action: 'edit',
    showId: show.id,
    className: 'text-brand-gold hover:text-brand-gold-dark mr-3',
    title: 'Modifica show',
    iconClassName: 'fa-solid fa-pencil'
  });
  editButton.addEventListener('click', () => {
    void editShow(Number(show.id));
  });
  cell.appendChild(editButton);

  if (canCancel) {
    const cancelButton = createActionButton({
      action: 'cancel',
      showId: show.id,
      showTitle: filmTitle,
      className: 'text-orange-600 hover:text-orange-900 mr-3',
      title: 'Annulla show',
      iconClassName: 'fa-solid fa-ban'
    });
    cancelButton.addEventListener('click', () => {
      void cancelShow(Number(show.id), filmTitle);
    });
    cell.appendChild(cancelButton);
  }

  if (isCancelled && cancellationId > 0) {
    const detailButton = createActionButton({
      action: 'detail',
      cancellationId,
      className: 'text-blue-600 hover:text-blue-900 mr-3',
      title: 'Dettaglio annullamento e retry',
      iconClassName: 'fa-solid fa-clipboard-list'
    });
    detailButton.addEventListener('click', () => {
      openCancellationDetail(cancellationId);
    });
    cell.appendChild(detailButton);
  }

  if (isCancelled && cancellationId > 0 && manualReviewCount > 0) {
    cell.appendChild(createActionLink(
      getRefundReviewPath(cancellationId),
      'text-purple-600 hover:text-purple-900 mr-3',
      'Apri revisioni manuali',
      'fa-solid fa-rotate-left'
    ));
  }

  if (isCancelled) {
    cell.appendChild(createActionButton({
      className: 'text-gray-400 cursor-not-allowed mr-3',
      title: 'Show annullato, usa Annulla',
      iconClassName: 'fa-solid fa-trash',
      disabled: true
    }));
  } else {
    const deleteButton = createActionButton({
      action: 'delete',
      showId: show.id,
      showTitle: filmTitle,
      className: 'text-red-600 hover:text-red-900 mr-3',
      title: 'Elimina show',
      iconClassName: 'fa-solid fa-trash'
    });
    deleteButton.addEventListener('click', () => {
      void deleteShow(Number(show.id), filmTitle);
    });
    cell.appendChild(deleteButton);
  }

  return cell;
}

function renderShows(shows) {
  const tableBody = document.getElementById('shows-table-body');
  if (!tableBody) return;

  if (!shows.length) {
    tableBody.replaceChildren(createMessageRow(9, 'Nessuno show trovato', 'text-brand-on-surface-variant'));
    return;
  }

  const fragment = document.createDocumentFragment();
  shows.forEach((show) => {
    fragment.appendChild(createShowRow(show));
  });
  tableBody.replaceChildren(fragment);
}

function escapeHtml(text) {
  if (!text) return '';
  return String(text).replace(/&/g, '&amp;').replace(/'/g, '&#39;').replace(/"/g, '&quot;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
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

function clearSeatPriceFields() {
  SEAT_PRICE_FIELDS.forEach(function(field) {
    var el = document.getElementById(field.id);
    if (el) el.value = '';
  });
}

function getSeatPriceFieldMap() {
  return SEAT_PRICE_FIELDS.reduce(function(map, field) {
    map[field.key] = normalizePriceValue(document.getElementById(field.id)?.value);
    return map;
  }, {});
}

function populateSeatPriceFields(seatPrices, basePrice) {
  clearSeatPriceFields();
  var priceMap = buildResolvedSeatPriceMap(seatPrices, basePrice);
  SEAT_PRICE_FIELDS.forEach(function(field) {
    var el = document.getElementById(field.id);
    if (el && priceMap[field.key] != null) {
      el.value = priceMap[field.key];
    }
  });
}

function collectSeatPrices() {
  var prices = [];
  SEAT_PRICE_FIELDS.forEach(function(field) {
    var el = document.getElementById(field.id);
    if (!el || el.value === '') return;
    var val = normalizePriceValue(el.value);
    if (val != null && val >= 0) {
      prices.push({ seatCategory: field.name, prezzoBase: val });
    }
  });
  return prices;
}

function resetSeatPriceEditState() {
  seatPriceEditState = null;
}

function captureSeatPriceEditState(basePrice, seatPrices) {
  seatPriceEditState = {
    basePrice: normalizePriceValue(basePrice) || 0,
    fieldMap: buildResolvedSeatPriceMap(seatPrices, basePrice)
  };
}

function buildSeatPricePayload(basePrice) {
  if (!seatPriceEditState) {
    var createSeatPrices = collectSeatPrices();
    return createSeatPrices.length > 0 ? createSeatPrices : null;
  }

  var effectiveBasePrice = normalizePriceValue(basePrice);
  if (effectiveBasePrice == null) {
    effectiveBasePrice = seatPriceEditState.basePrice;
  }

  var initialFieldMap = seatPriceEditState.fieldMap;
  var currentFieldMap = getSeatPriceFieldMap();
  var initialDefaultMap = buildDefaultSeatPriceMap(seatPriceEditState.basePrice);
  var nextDefaultMap = buildDefaultSeatPriceMap(effectiveBasePrice);
  var baseChanged = !samePriceValue(effectiveBasePrice, seatPriceEditState.basePrice);
  var seatFieldsChanged = SEAT_PRICE_FIELDS.some(function(field) {
    return !samePriceValue(currentFieldMap[field.key], initialFieldMap[field.key]);
  });

  if (!baseChanged && !seatFieldsChanged) {
    return null;
  }

  return SEAT_PRICE_FIELDS.map(function(field) {
    var currentValue = currentFieldMap[field.key];
    var initialValue = initialFieldMap[field.key];
    var initialWasCustom = !samePriceValue(initialValue, initialDefaultMap[field.key]);
    var nextValue = nextDefaultMap[field.key];

    if (currentValue == null) {
      nextValue = nextDefaultMap[field.key];
    } else if (!samePriceValue(currentValue, initialValue)) {
      nextValue = currentValue;
    } else if (!baseChanged || initialWasCustom) {
      nextValue = currentValue;
    }

    return {
      seatCategory: field.name,
      prezzoBase: nextValue
    };
  });
}

function openShowModal() {
  const form = document.getElementById('show-form');
  if (!form) return;

  if (allCinemas.length === 0) {
    showToast('Non hai cinema autorizzati per gestire gli show', 'warning');
    return;
  }

  form.reset();
  clearSeatPriceFields();
  resetSeatPriceEditState();
  editingShowId = null;
  document.getElementById('modal-title').textContent = 'Aggiungi Show';
  document.getElementById('show-sala').disabled = true;
  setSelectOptions(document.getElementById('show-sala'), [createOption('', 'Seleziona prima il cinema')]);
  document.getElementById('show-is-published').checked = true;
  document.getElementById('show-publish-at').value = '';
  updatePublishInputsVisibility('show');
  document.getElementById('show-modal').classList.remove('hidden');
}

async function editShow(id) {
  try {
    const show = await API.getShow(id, { includeHidden: true });
    if (!show) { showToast('Show non trovato', 'danger'); return; }

    const form = document.getElementById('show-form');
    if (!form) return;
    editingShowId = id;

    await ensureFilmOptionAvailable('show-film', show.filmId);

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
      const d = parseUtcDateTime(show.startAtUtc);
      if (d) {
        const pad = (n) => String(n).padStart(2, '0');
        document.getElementById('show-start').value =
          `${d.getFullYear()}-${pad(d.getMonth()+1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
      }
    }

    document.getElementById('show-durata').value = show.durataMinutiSnapshot || '';
    document.getElementById('show-prezzo').value = show.prezzoBase != null ? show.prezzoBase : '';
    document.getElementById('show-is-published').checked = show.isPublished !== false;
    document.getElementById('show-publish-at').value = toDateTimeLocalValue(show.publishAtUtc);
    updatePublishInputsVisibility('show');

    populateSeatPriceFields(show.seatPrices, show.prezzoBase);
    captureSeatPriceEditState(show.prezzoBase, show.seatPrices);

    document.getElementById('show-modal').classList.remove('hidden');
  } catch (error) {
    handleApiError(error);
  }
}

function setupShowForm() {
  const form = document.getElementById('show-form');
  if (!form) return;

   form.filmId?.addEventListener('change', function () {
    applyShowPublishDefaultsFromFilm(form.filmId.value);
  });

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

    data.isPublished = form.isPublished.checked;
    if (!data.isPublished && form.publishAtUtc.value) data.publishAtUtc = new Date(form.publishAtUtc.value).toISOString();

    var seatPrices = buildSeatPricePayload(data.prezzoBase);
    if (seatPrices !== null) data.seatPrices = seatPrices;

    try {
      if (editingShowId) {
        await API.updateShow(editingShowId, {
          cinemaId: data.cinemaId,
          salaId: data.salaId,
          filmId: data.filmId,
          startAtUtc: data.startAtUtc,
          durataMinutiSnapshot: data.durataMinutiSnapshot,
          prezzoBase: data.prezzoBase,
          isPublished: data.isPublished,
          publishAtUtc: data.publishAtUtc,
          seatPrices: seatPrices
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

function createCancellationBlockingPreview(preview) {
  const wrapper = createElement('div', 'p-3 bg-red-50 dark:bg-red-900/30 rounded-lg text-red-700 dark:text-red-300');
  wrapper.appendChild(createElement('p', 'font-semibold', 'Annullamento non consentito'));

  const list = createElement('ul', 'list-disc pl-5 mt-1');
  normalizeCollection(preview.blockingReasons).forEach((reason) => {
    list.appendChild(createElement('li', null, reason));
  });
  wrapper.appendChild(list);
  return wrapper;
}

function createCancellationWarningBox(preview, mustUseManualReview) {
  const messages = [
    ...normalizeCollection(preview.warnings).map((warning) => `Attenzione: ${warning}`),
    ...(mustUseManualReview ? ['Revisione manuale obbligatoria: biglietti validati o show già iniziato/passato.'] : [])
  ];

  if (!messages.length) return null;

  const warningBox = createElement('div', 'p-2 bg-yellow-50 dark:bg-yellow-900/30 rounded text-yellow-800 dark:text-yellow-200 text-xs');
  messages.forEach((message, index) => {
    if (index > 0) warningBox.appendChild(document.createElement('br'));
    warningBox.appendChild(document.createTextNode(message));
  });
  return warningBox;
}

function createCancellationMetric(label, value, extraClassName) {
  const metric = createElement('div', `p-2 bg-brand-surface-container rounded${extraClassName ? ` ${extraClassName}` : ''}`);
  const labelElement = createElement('span', 'font-semibold', `${label}:`);
  metric.append(labelElement, document.createTextNode(` ${value}`));
  return metric;
}

function createCancellationPreviewContent(preview, mustUseManualReview) {
  const fragment = document.createDocumentFragment();
  const warningBox = createCancellationWarningBox(preview, mustUseManualReview);
  if (warningBox) fragment.appendChild(warningBox);

  const grid = createElement('div', 'grid grid-cols-2 gap-2 text-xs');
  grid.append(
    createCancellationMetric('Ordini pagati', preview.paidOrdersCount),
    createCancellationMetric('Ordini in attesa', preview.pendingOrdersCount),
    createCancellationMetric('Checkout aperti', preview.checkoutInProgressOrdersCount),
    createCancellationMetric('Biglietti emessi', preview.issuedTicketsCount),
    createCancellationMetric('Biglietti validati', preview.validatedTicketsCount),
    createCancellationMetric('Rimborso carta', formatCurrencyAmount(preview.cardRefundTotal)),
    createCancellationMetric('Rimborso credito', formatCurrencyAmount(preview.creditRefundTotal)),
    createCancellationMetric('Totale rimborso', formatCurrencyAmount(preview.totalRefundAmount), 'col-span-2')
  );
  fragment.appendChild(grid);

  fragment.appendChild(createElement('div', 'text-xs text-brand-on-surface-variant', `${preview.emailRecipientsCount} destinatari email | ${preview.manualReviewCount} casi in revisione manuale`));
  return fragment;
}

function createRefundRow(refund) {
  const row = createElement('tr');
  row.append(
    createTextCell('px-3 py-2', refund.codiceOrdine || '-'),
    createTextCell('px-3 py-2', refund.userEmail || '-'),
    createTextCell('px-3 py-2', refund.status || '-'),
    createTextCell('px-3 py-2 text-right', formatCurrencyAmount(refund.importoTotale || 0)),
    createTextCell('px-3 py-2', refund.failureMessage || refund.emailLastError || '-')
  );
  return row;
}

function createCancellationDetailContent(detail, summary) {
  const fragment = document.createDocumentFragment();

  const topGrid = createElement('div', 'grid grid-cols-1 sm:grid-cols-2 gap-3');
  topGrid.append(
    createDetailCard('Show', detail.filmTitolo || 'Show', detail.cinemaNome || '-'),
    createDetailCard('Annullamento', summary.cancelledAt, detail.cancelledByName || '-')
  );
  fragment.appendChild(topGrid);

  const detailsBox = createElement('div', 'p-3 rounded-lg bg-brand-surface-container text-sm');
  detailsBox.appendChild(createCancellationDetailLine('Motivo', detail.reason || '-'));
  if (detail.publicMessage) detailsBox.appendChild(createCancellationDetailLine('Messaggio pubblico', detail.publicMessage, 'mt-1'));
  if (detail.internalNotes) detailsBox.appendChild(createCancellationDetailLine('Note interne', detail.internalNotes, 'mt-1'));
  fragment.appendChild(detailsBox);

  const metricsGrid = createElement('div', 'grid grid-cols-2 sm:grid-cols-5 gap-2 text-center');
  metricsGrid.append(
    createMetricCard(summary.pendingRefunds, 'Pending', 'text-yellow-600'),
    createMetricCard(summary.completedRefunds, 'Completati', 'text-green-600'),
    createMetricCard(summary.failedRefunds, 'Falliti', 'text-red-600'),
    createMetricCard(summary.manualReviewCount, 'Manuali', 'text-purple-600'),
    createMetricCard(summary.failedEmails, 'Email fallite', 'text-orange-600')
  );
  fragment.appendChild(metricsGrid);

  const tableWrapper = createElement('div', 'overflow-x-auto border border-brand-outline-variant/20 rounded-lg');
  const table = createElement('table', 'min-w-full divide-y divide-brand-outline-variant/10 text-xs');
  const thead = createElement('thead', 'bg-brand-surface-container');
  const headRow = createElement('tr');
  [
    ['Ordine', 'px-3 py-2 text-left'],
    ['Utente', 'px-3 py-2 text-left'],
    ['Stato', 'px-3 py-2 text-left'],
    ['Totale', 'px-3 py-2 text-right'],
    ['Errore', 'px-3 py-2 text-left']
  ].forEach(([text, className]) => {
    headRow.appendChild(createElement('th', className, text));
  });
  thead.appendChild(headRow);

  const tbody = createElement('tbody', 'divide-y divide-brand-outline-variant/10');
  if (summary.refunds.length) {
    summary.refunds.forEach((refund) => {
      tbody.appendChild(createRefundRow(refund));
    });
  } else {
    const emptyRow = createElement('tr');
    const emptyCell = createTextCell('px-3 py-3 text-center text-brand-on-surface-variant', 'Nessun rimborso automatico collegato');
    emptyCell.colSpan = 5;
    emptyRow.appendChild(emptyCell);
    tbody.appendChild(emptyRow);
  }

  table.append(thead, tbody);
  tableWrapper.appendChild(table);
  fragment.appendChild(tableWrapper);

  return fragment;
}

function createCancellationDetailLine(label, value, className) {
  const line = createElement('div', className);
  line.append(
    createElement('span', 'font-semibold', `${label}:`),
    document.createTextNode(` ${value}`)
  );
  return line;
}

function renderCancellationActions(actions, detail, summary) {
  const buttons = [
    createActionButton({
      className: 'btn-outline-brand px-4 py-2 rounded-lg text-sm font-medium',
      title: 'Chiudi'
    })
  ];
  buttons[0].dataset.cancellationAction = 'close';
  buttons[0].textContent = 'Chiudi';

  if (summary.manualReviewCount > 0) {
    buttons.unshift(createActionLink(
      getRefundReviewPath(detail.id),
      'px-4 py-2 rounded-lg text-sm font-medium bg-purple-600 text-white hover:bg-purple-700',
      'Apri revisioni manuali',
      null,
      'Apri revisioni manuali'
    ));
  }
  if (summary.pendingRefunds > 0) {
    const button = createActionButton({
      className: 'px-4 py-2 rounded-lg text-sm font-medium bg-green-600 text-white hover:bg-green-700',
      title: 'Processa pending'
    });
    button.dataset.cancellationAction = 'process';
    button.textContent = 'Processa pending';
    buttons.unshift(button);
  }
  if (summary.failedRefunds > 0) {
    const button = createActionButton({
      className: 'px-4 py-2 rounded-lg text-sm font-medium bg-red-600 text-white hover:bg-red-700',
      title: 'Retry refund'
    });
    button.dataset.cancellationAction = 'refunds';
    button.textContent = 'Retry refund';
    buttons.unshift(button);
  }
  if (summary.failedEmails > 0) {
    const button = createActionButton({
      className: 'px-4 py-2 rounded-lg text-sm font-medium bg-orange-600 text-white hover:bg-orange-700',
      title: 'Retry email'
    });
    button.dataset.cancellationAction = 'emails';
    button.textContent = 'Retry email';
    buttons.unshift(button);
  }

  replaceElementChildren(actions, ...buttons);
}

async function cancelShow(id, title) {
  cancelShowId = id;
  resetCancelModal();
  document.getElementById('cancel-show-title').textContent = title;
  renderTextMessage(document.getElementById('cancel-preview'), 'Caricamento anteprima...', 'text-brand-on-surface-variant');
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
  if (!el) return;

  if (!preview.canCancel) {
    replaceElementChildren(el, createCancellationBlockingPreview(preview));
    document.getElementById('cancel-preview-btn').classList.add('hidden');
    return;
  }

  const mustUseManualReview = requiresManualCancellation(preview);
  replaceElementChildren(el, createCancellationPreviewContent(preview, mustUseManualReview));

  document.getElementById('cancel-step2').classList.remove('hidden');
  document.getElementById('cancel-preview-btn').classList.add('hidden');
  document.getElementById('cancel-confirm-btn').classList.remove('hidden');
  document.getElementById('cancel-confirm-check-label').classList.toggle('hidden', preview.paidOrdersCount <= 0);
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
  renderTextMessage(content, 'Caricamento dettaglio annullamento...', 'text-brand-on-surface-variant');
  renderCancellationActions(actions, { id: cancellationId }, {
    pendingRefunds: 0,
    failedRefunds: 0,
    failedEmails: 0,
    manualReviewCount: 0
  });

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
  const summary = {
    refunds,
    pendingRefunds: refunds.filter(r => r.status === 'Pending').length,
    failedRefunds: refunds.filter(r => r.status === 'Failed').length,
    completedRefunds: refunds.filter(r => r.status === 'Completed').length,
    failedEmails: refunds.filter(r => !r.emailSent && r.emailLastError).length,
    manualReviewCount: Number(detail.manualReviewCount || 0),
    cancelledAt: detail.cancelledAtUtc ? parseUtcDateTime(detail.cancelledAtUtc).toLocaleString('it-IT') : '-'
  };

  replaceElementChildren(content, createCancellationDetailContent(detail, summary));
  renderCancellationActions(actions, detail, summary);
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

let plannerConfirmCallback = null;

function openPlannerConfirmModal(message, onConfirm) {
  plannerConfirmCallback = onConfirm;
  document.getElementById('planner-confirm-message').textContent = message;
  document.getElementById('planner-confirm-modal')?.classList.remove('hidden');
}

function closePlannerConfirmModal() {
  document.getElementById('planner-confirm-modal')?.classList.add('hidden');
  plannerConfirmCallback = null;
}

let planOccupancyData = {};
let planShowsPerSala = {};
let planPricingPerSala = {};

function setupPlanModal() {
  document.getElementById('open-plan-modal-btn')?.addEventListener('click', openPlanModal);
  document.getElementById('close-plan-modal-btn')?.addEventListener('click', closePlanModal);
  document.getElementById('cancel-plan-modal-btn')?.addEventListener('click', closePlanModal);
  document.getElementById('show-is-published')?.addEventListener('change', function () { updatePublishInputsVisibility('show'); });
  document.getElementById('plan-is-published')?.addEventListener('change', function () { updatePublishInputsVisibility('plan'); });

  document.getElementById('cancel-planner-confirm-btn')?.addEventListener('click', closePlannerConfirmModal);
  document.getElementById('confirm-planner-confirm-btn')?.addEventListener('click', async () => {
    var cb = plannerConfirmCallback;
    closePlannerConfirmModal();
    if (typeof cb === 'function') {
      try {
        await cb();
      } catch (error) {
        handleApiError(error);
      }
    }
  });

  const planPrezzoInput = document.getElementById('plan-prezzo');
  planPrezzoInput?.addEventListener('focus', () => {
    if (planPrezzoInput.value === '' && planPrezzoInput.placeholder) {
      planPrezzoInput.value = planPrezzoInput.placeholder;
    }
  });
  planPrezzoInput?.addEventListener('change', () => {
    if (allSelectedSaleIds().length > 0) loadPlanGrids();
  });

  document.getElementById('plan-vip-pct')?.addEventListener('change', () => {
    if (allSelectedSaleIds().length > 0) loadPlanGrids();
  });

  document.getElementById('plan-access-pct')?.addEventListener('change', () => {
    if (allSelectedSaleIds().length > 0) loadPlanGrids();
  });

  document.getElementById('plan-reset-pricing-btn')?.addEventListener('click', () => {
    planPricingPerSala = {};
    document.getElementById('plan-prezzo').value = '';
    document.getElementById('plan-vip-pct').value = '20';
    document.getElementById('plan-access-pct').value = '20';
    if (allSelectedSaleIds().length > 0) loadPlanGrids();
  });

  document.getElementById('plan-cinema')?.addEventListener('change', () => {
    loadPlanSale();
    clearPlanGrids();
  });

  document.getElementById('plan-film')?.addEventListener('change', () => {
    applyPlanPublishDefaultsFromFilm(document.getElementById('plan-film')?.value || 0);
    clearPlanGrids();
  });

  document.getElementById('plan-date-from')?.addEventListener('change', () => {
    if (allSelectedSaleIds().length > 0) loadPlanGrids();
  });
  document.getElementById('plan-date-to')?.addEventListener('change', () => {
    if (allSelectedSaleIds().length > 0) loadPlanGrids();
  });
  document.getElementById('plan-time-from')?.addEventListener('change', () => {
    if (allSelectedSaleIds().length > 0) loadPlanGrids();
  });
  document.getElementById('plan-time-to')?.addEventListener('change', () => {
    if (allSelectedSaleIds().length > 0) loadPlanGrids();
  });
  document.getElementById('plan-buffer')?.addEventListener('change', () => {
    if (allSelectedSaleIds().length > 0) loadPlanGrids();
  });

  document.getElementById('plan-select-all-sale')?.addEventListener('click', () => {
    document.querySelectorAll('#plan-sale-checkboxes input[type="checkbox"]').forEach(cb => { cb.checked = true; });
    loadPlanGrids();
  });
  document.getElementById('plan-deselect-all-sale')?.addEventListener('click', () => {
    document.querySelectorAll('#plan-sale-checkboxes input[type="checkbox"]').forEach(cb => { cb.checked = false; });
    clearPlanGrids();
  });

  document.getElementById('plan-sale-checkboxes')?.addEventListener('change', (e) => {
    if (e.target?.type === 'checkbox') {
      const salaId = Number(e.target.value);
      if (!e.target.checked) {
        delete planShowsPerSala[salaId];
      }
      loadPlanGrids();
    }
  });

  document.getElementById('plan-form')?.addEventListener('submit', async (e) => {
    e.preventDefault();
    await submitPlan();
  });
}

function openPlanModal() {
  document.getElementById('plan-modal')?.classList.remove('hidden');
  populatePlanFilmSelect();
  populatePlanCinemaSelect();
  planOccupancyData = {};
  planShowsPerSala = {};
  planPricingPerSala = {};
  document.getElementById('plan-submit-btn').disabled = true;
  document.getElementById('plan-date-from').value = '';
  document.getElementById('plan-date-to').value = '';
  document.getElementById('plan-buffer').value = planSettingsCache ? planSettingsCache.defaultBufferMinutes : '15';
  document.getElementById('plan-prezzo').value = planSettingsCache && planSettingsCache.defaultBaseTicketPrice
    ? String(planSettingsCache.defaultBaseTicketPrice) : '';
  document.getElementById('plan-vip-pct').value = planSettingsCache ? planSettingsCache.vipSurchargePercent : '20';
  document.getElementById('plan-access-pct').value = planSettingsCache ? planSettingsCache.accessDiscountPercent : '20';
  document.getElementById('plan-is-published').checked = true;
  document.getElementById('plan-publish-at').value = '';
  updatePublishInputsVisibility('plan');
  applyPlanPublishDefaultsFromFilm(document.getElementById('plan-film')?.value || 0);
}

async function loadPlanSettings() {
  try {
    planSettingsCache = await API.getSettings();
  } catch {
    planSettingsCache = null;
  }
}

function closePlanModal() {
  document.getElementById('plan-modal')?.classList.add('hidden');
}

function populatePlanFilmSelect() {
  const select = document.getElementById('plan-film');
  if (!select) return;
  select.replaceChildren(createOption('', 'Seleziona Film'));
  allFilms.forEach(f => select.appendChild(createOption(f.id, `${f.titolo || ''} (${f.durata || 0} min)`)));
}

function populatePlanCinemaSelect() {
  const select = document.getElementById('plan-cinema');
  if (!select) return;
  select.replaceChildren(createOption('', 'Seleziona Cinema'));
  getOperationalCinemas().forEach(c => select.appendChild(createOption(c.id, c.nome || '')));
}

function buildPlanTimeSlots(timeFrom, timeTo) {
  const slots = [];
  const [fh, fm] = timeFrom.split(':').map(Number);
  const [th, tm] = timeTo.split(':').map(Number);
  let current = fh * 60 + fm;
  const end = th * 60 + tm;
  const dayEnd = 24 * 60;

  if (current > end) {
    // Fascia notturna che attraversa la mezzanotte (es. 22:00 - 02:00)
    while (current < dayEnd) {
      const h = Math.floor(current / 60);
      const m = current % 60;
      slots.push(`${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`);
      current += 10;
    }
    current = 0;
    while (current <= end) {
      const h = Math.floor(current / 60);
      const m = current % 60;
      slots.push(`${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`);
      current += 10;
    }
  } else {
    while (current <= end) {
      const h = Math.floor(current / 60);
      const m = current % 60;
      slots.push(`${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`);
      current += 10;
    }
  }

  return slots;
}

function getOperationalCinemas() {
  if (currentRole === 'admin' || currentRole === 'poweruser') return allCinemas;
  return allCinemas.filter(c => c.isOperational !== false);
}

function allSelectedSaleIds() {
  const checkboxes = document.querySelectorAll('#plan-sale-checkboxes input[type="checkbox"]:checked');
  return Array.from(checkboxes).map(cb => Number(cb.value)).filter(id => !Number.isNaN(id));
}

function allSelectedSaleNames() {
  const checkboxes = document.querySelectorAll('#plan-sale-checkboxes input[type="checkbox"]:checked');
  return Array.from(checkboxes).map(cb => cb.dataset.name || '').filter(Boolean);
}

async function loadPlanSale() {
  const cinemaId = Number(document.getElementById('plan-cinema')?.value || 0);
  const container = document.getElementById('plan-sale-container');
  const checkboxesContainer = document.getElementById('plan-sale-checkboxes');
  if (!container || !checkboxesContainer || !cinemaId) {
    container?.classList.add('hidden');
    return;
  }

  try {
    const sale = normalizeCollection(await API.getSale(cinemaId));
    checkboxesContainer.replaceChildren();
    sale.forEach(sala => {
      const label = createElement('label', 'inline-flex items-center gap-2 cursor-pointer');
      const input = createElement('input', 'w-4 h-4 rounded border-brand-outline text-brand-gold focus:ring-brand-gold');
      input.type = 'checkbox';
      input.value = String(sala.id);
      input.dataset.name = sala.nome || '';
      const span = createElement('span', 'text-sm text-brand-on-surface', `${sala.nome || `Sala ${sala.numeroProgressivo}`} (${TIPO_SALA_LABELS[sala.tipoSala] || '2D'})`);
      label.append(input, span);
      checkboxesContainer.appendChild(label);
    });
    container.classList.remove('hidden');
  } catch (error) {
    handleApiError(error);
  }
}

function clearPlanGrids() {
  document.getElementById('plan-grids-container')?.classList.add('hidden');
  document.getElementById('plan-grids-container').replaceChildren();
  document.getElementById('plan-summary')?.classList.add('hidden');
  document.getElementById('plan-submit-btn').disabled = true;
  planOccupancyData = {};
  planShowsPerSala = {};
}

async function loadPlanGrids() {
  const salaIds = allSelectedSaleIds();
  if (salaIds.length === 0) {
    clearPlanGrids();
    return;
  }

  const dateFrom = document.getElementById('plan-date-from')?.value;
  const dateTo = document.getElementById('plan-date-to')?.value;
  if (!dateFrom || !dateTo) return;

  const from = new Date(dateFrom + 'T00:00:00');
  const to = new Date(dateTo + 'T23:59:59');

  planOccupancyData = {};
  const promises = salaIds.map(async (salaId) => {
    try {
      const data = await API.getShowsOccupancy(salaId, from, to);
      planOccupancyData[salaId] = normalizeCollection(data?.occupiedSlots || data?.OccupiedSlots || []);
    } catch {
      planOccupancyData[salaId] = [];
    }
  });
  await Promise.all(promises);

  for (const salaId of salaIds) {
    if (!planShowsPerSala[salaId]) {
      planShowsPerSala[salaId] = [];
    }
  }

  renderPlanGrids();
}

function getPlanConfig() {
  const filmId = Number(document.getElementById('plan-film')?.value || 0);
  const filmOption = document.getElementById('plan-film')?.selectedOptions?.[0];
  const filmText = filmOption?.textContent || '';
  const durataMatch = filmText.match(/\((\d+)\s*min\)/);
  const durata = durataMatch ? Number(durataMatch[1]) : 0;
  const buffer = Number(document.getElementById('plan-buffer')?.value || 15);
  const dateFrom = document.getElementById('plan-date-from')?.value || '';
  const dateTo = document.getElementById('plan-date-to')?.value || '';
  const timeFrom = document.getElementById('plan-time-from')?.value || '10:00';
  const timeTo = document.getElementById('plan-time-to')?.value || '23:00';
  return { filmId, durata, buffer, dateFrom, dateTo, timeFrom, timeTo };
}

function buildPlanDates(dateFrom, dateTo) {
  const dates = [];
  const current = new Date(dateFrom + 'T00:00:00');
  const end = new Date(dateTo + 'T00:00:00');
  while (current <= end) {
    const y = current.getFullYear();
    const m = String(current.getMonth() + 1).padStart(2, '0');
    const d = String(current.getDate()).padStart(2, '0');
    dates.push(`${y}-${m}-${d}`);
    current.setDate(current.getDate() + 1);
  }
  return dates;
}

function isSlotOccupied(salaId, date, time, durataMin, bufferMin) {
  const slotStart = new Date(date + 'T' + time + ':00');
  const cellEnd = new Date(slotStart.getTime() + 10 * 60000);

  const occupancy = planOccupancyData[salaId] || [];
  for (const occ of occupancy) {
    const occStart = parseUtcDateTime(occ.startAtUtc || occ.StartAtUtc);
    const occEnd = parseUtcDateTime(occ.endAtUtc || occ.EndAtUtc);
    if (slotStart < occEnd && cellEnd > occStart) return true;
  }

  const planned = planShowsPerSala[salaId] || [];
  for (const p of planned) {
    const pStart = new Date(p.date + 'T' + p.time + ':00');
    const pTotalMin = (p.durata || durataMin) + (p.buffer || bufferMin || 0);
    const pEnd = new Date(pStart.getTime() + pTotalMin * 60000);
    if (slotStart < pEnd && cellEnd > pStart) return true;
  }

  return false;
}

function getExistingOccupant(salaId, date, time) {
  const slotStart = new Date(date + 'T' + time + ':00');
  const cellEnd = new Date(slotStart.getTime() + 10 * 60000);

  const occupancy = planOccupancyData[salaId] || [];
  for (const occ of occupancy) {
    const occStart = parseUtcDateTime(occ.startAtUtc || occ.StartAtUtc);
    const occEnd = parseUtcDateTime(occ.endAtUtc || occ.EndAtUtc);
    if (slotStart < occEnd && cellEnd > occStart) {
      return {
        showId: occ.showId || occ.ShowId,
        filmTitolo: occ.filmTitolo || occ.FilmTitolo || 'Show sconosciuto',
        startAtUtc: occ.startAtUtc || occ.StartAtUtc,
        endAtUtc: occ.endAtUtc || occ.EndAtUtc,
        isPublished: occ.isPublished !== false
      };
    }
  }
  return null;
}

function renderPlanGrids() {
  const config = getPlanConfig();
  if (!config.durata || !config.dateFrom || !config.dateTo) return;

  const saleIds = allSelectedSaleIds();
  const saleNames = allSelectedSaleNames();
  const timeSlots = buildPlanTimeSlots(config.timeFrom, config.timeTo);
  const dates = buildPlanDates(config.dateFrom, config.dateTo);

  if (dates.length === 0 || timeSlots.length === 0) return;

  const container = document.getElementById('plan-grids-container');
  container.replaceChildren();
  container.classList.remove('hidden');

  saleIds.forEach((salaId, idx) => {
    const section = document.createElement('div');
    const title = document.createElement('p');
    title.className = 'text-sm font-medium text-brand-on-surface mb-2';
    title.textContent = 'Sala: ' + (saleNames[idx] || ('Sala ' + salaId));
    section.appendChild(title);

    const pricingRow = document.createElement('div');
    pricingRow.className = 'flex flex-wrap items-center gap-2 mb-2 text-xs';
    const globalBase = normalizePriceValue(document.getElementById('plan-prezzo')?.value);
    const vipPct = Number(document.getElementById('plan-vip-pct')?.value || 20);
    const accessPct = Number(document.getElementById('plan-access-pct')?.value || 20);
    const defaults = buildPlanSeatPriceMap(globalBase || 10, vipPct, accessPct);
    if (!planPricingPerSala[salaId]) planPricingPerSala[salaId] = { platea: null, galleria: null, vip: null, access: null };

    const makePriceInput = (label, key) => {
      const wrap = document.createElement('label');
      wrap.className = 'flex items-center gap-1';
      const span = document.createElement('span');
      span.className = 'text-brand-on-surface-variant';
      span.textContent = label + ':';
      const input = document.createElement('input');
      input.type = 'number';
      input.step = '0.10';
      input.min = '0';
      input.className = 'ghost-input w-16 px-2 py-1 text-xs';
      input.placeholder = defaults[key] ? defaults[key].toFixed(2) : '';
      input.value = planPricingPerSala[salaId][key] != null ? planPricingPerSala[salaId][key] : '';
      input.addEventListener('focus', () => {
        if (input.value === '' && input.placeholder) {
          input.value = input.placeholder;
          planPricingPerSala[salaId][key] = normalizePriceValue(input.value);
        }
      });
      input.addEventListener('change', () => {
        planPricingPerSala[salaId][key] = normalizePriceValue(input.value);
      });
      wrap.append(span, input);
      return wrap;
    };

    pricingRow.appendChild(makePriceInput('Platea', 'platea'));
    pricingRow.appendChild(makePriceInput('Galleria', 'galleria'));
    pricingRow.appendChild(makePriceInput('Vip', 'vip'));
    pricingRow.appendChild(makePriceInput('Access', 'access'));

    const pricingHelp = document.createElement('p');
    pricingHelp.className = 'text-xs text-brand-on-surface-variant mt-1';
    pricingHelp.textContent = 'Lascia vuoti per usare i default basati sul Prezzo Base (Platea/Galleria=base, Vip=+' + vipPct + '%, Access=-' + accessPct + '%).';
    section.appendChild(pricingRow);
    section.appendChild(pricingHelp);

    const wrapper = document.createElement('div');
    wrapper.className = 'overflow-x-auto border border-brand-outline-variant/20 rounded-lg';

    const table = document.createElement('table');
    table.className = 'border-collapse text-xs';

    const thead = document.createElement('thead');
    const headerRow = document.createElement('tr');
    const cornerTh = document.createElement('th');
    cornerTh.className = 'bg-brand-surface-container px-2 py-1 text-left font-medium text-brand-on-surface-variant sticky left-0 z-10';
    cornerTh.textContent = '';
    headerRow.appendChild(cornerTh);

    dates.forEach(date => {
      const d = new Date(date + 'T00:00:00');
      const dayLabel = d.toLocaleDateString('it-IT', { weekday: 'short', day: 'numeric', month: 'numeric' });
      const th = document.createElement('th');
      th.className = 'bg-brand-surface-container px-1 py-1 text-center font-medium text-brand-on-surface-variant whitespace-nowrap';
      th.textContent = dayLabel;
      headerRow.appendChild(th);
    });
    thead.appendChild(headerRow);
    table.appendChild(thead);

    const tbody = document.createElement('tbody');
    timeSlots.forEach(time => {
      const row = document.createElement('tr');
      const timeCell = document.createElement('td');
      timeCell.className = 'bg-brand-surface-container px-2 py-1 text-right text-brand-on-surface-variant font-medium sticky left-0';
      timeCell.textContent = time;
      row.appendChild(timeCell);

      dates.forEach(date => {
        const occupied = isSlotOccupied(salaId, date, time, config.durata, config.buffer);
        const isPlanned = (planShowsPerSala[salaId] || []).some(p => p.date === date && p.time === time);
        const cell = document.createElement('td');
        cell.className = 'px-1 py-1 text-center border border-brand-outline-variant/10';

        if (isPlanned) {
          cell.className += ' bg-brand-gold/40 cursor-pointer hover:bg-brand-gold/60';
          const showEnd = new Date(new Date(date + 'T' + time + ':00').getTime() + (config.durata + config.buffer) * 60000);
          const endTime = showEnd.getHours().toString().padStart(2, '0') + ':' + showEnd.getMinutes().toString().padStart(2, '0');
          cell.title = `Show: ${time}-${endTime} (${config.durata} min + ${config.buffer} min buffer). Clicca per rimuovere.`;
          const icon = document.createElement('i');
          icon.className = 'fa-solid fa-film text-brand-on-surface';
          cell.appendChild(icon);
          cell.addEventListener('click', () => { togglePlanSlot(salaId, date, time); });
        } else if (occupied) {
          const occupant = getExistingOccupant(salaId, date, time);
          if (occupant) {
            const isUnpublished = !occupant.isPublished;
            if (isUnpublished) {
              cell.className += ' bg-violet-100 dark:bg-violet-950/50 cursor-pointer hover:bg-violet-200 dark:hover:bg-violet-900/60';
            } else {
              cell.className += ' bg-red-100 dark:bg-red-950/40 cursor-pointer hover:bg-red-200 dark:hover:bg-red-900/60';
            }
            const startLabel = formatTime(occupant.startAtUtc);
            const endLabel = formatTime(occupant.endAtUtc);
            const unpublishedLabel = isUnpublished ? ' [NON PUBBLICO]' : '';
            cell.title = `${occupant.filmTitolo} (${startLabel}-${endLabel})${unpublishedLabel}. Clicca per cancellare e liberare lo slot.`;
            const icon = document.createElement('i');
            icon.className = isUnpublished
              ? 'fa-solid fa-eye-slash text-violet-500 dark:text-violet-400 text-xs'
              : 'fa-solid fa-xmark text-red-400 dark:text-red-500/60 text-xs';
            cell.appendChild(icon);
            cell.addEventListener('click', () => {
              openPlannerConfirmModal(
                `Cancellare lo show "${occupant.filmTitolo}" (${startLabel}-${endLabel})?\n\nQuesto libererà lo slot per una nuova pianificazione.`,
                async () => {
                  await API.deleteShow(occupant.showId);
                  showToast('Show cancellato');
                  await loadPlanGrids();
                }
              );
            });
          } else {
            cell.className += ' bg-red-100 dark:bg-red-950/40 cursor-not-allowed';
            cell.title = 'Slot occupato da una proiezione pianificata';
            const icon = document.createElement('i');
            icon.className = 'fa-solid fa-xmark text-red-400 dark:text-red-500/60 text-xs';
            cell.appendChild(icon);
          }
        } else {
          cell.className += ' bg-brand-surface cursor-pointer hover:bg-brand-gold/20';
          cell.title = `Aggiungi show alle ${time}`;
          cell.addEventListener('click', () => { togglePlanSlot(salaId, date, time); });
        }

        row.appendChild(cell);
      });
      tbody.appendChild(row);
    });
    table.appendChild(tbody);
    wrapper.appendChild(table);
    section.appendChild(wrapper);
    container.appendChild(section);
  });

  updatePlanSummary(config);
}

function togglePlanSlot(salaId, date, time) {
  const config = getPlanConfig();
  if (!config.durata) return;

  if (!planShowsPerSala[salaId]) planShowsPerSala[salaId] = [];

  const existing = planShowsPerSala[salaId].findIndex(p => p.date === date && p.time === time);
  if (existing >= 0) {
    planShowsPerSala[salaId].splice(existing, 1);
  } else {
    const slotStart = new Date(date + 'T' + time + ':00');
    const showTotalMin = config.durata + (config.buffer || 0);
    const showEnd = new Date(slotStart.getTime() + showTotalMin * 60000);

    const occupancy = planOccupancyData[salaId] || [];
    for (const occ of occupancy) {
      const occStart = parseUtcDateTime(occ.startAtUtc || occ.StartAtUtc);
      const occEnd = parseUtcDateTime(occ.endAtUtc || occ.EndAtUtc);
      if (slotStart < occEnd && showEnd > occStart) {
        showToast('Sovrapposizione con uno show esistente. Seleziona un altro orario.', 'warning');
        return;
      }
    }

    for (const p of planShowsPerSala[salaId]) {
      const pStart = new Date(p.date + 'T' + p.time + ':00');
      const pTotalMin = (p.durata || config.durata) + (p.buffer || config.buffer || 0);
      const pEnd = new Date(pStart.getTime() + pTotalMin * 60000);
      if (slotStart < pEnd && showEnd > pStart) {
        showToast('Sovrapposizione con uno show già pianificato. Seleziona un altro orario.', 'warning');
        return;
      }
    }

    planShowsPerSala[salaId].push({ date, time, durata: config.durata, buffer: config.buffer });
  }

  planShowsPerSala[salaId].sort((a, b) => {
    if (a.date !== b.date) return a.date.localeCompare(b.date);
    return a.time.localeCompare(b.time);
  });

  renderPlanGrids();
}

function updatePlanSummary(config) {
  const total = Object.values(planShowsPerSala).reduce((sum, arr) => sum + arr.length, 0);
  const summary = document.getElementById('plan-summary');
  const summaryList = document.getElementById('plan-summary-list');
  const summaryCount = document.getElementById('plan-summary-count');
  const submitBtn = document.getElementById('plan-submit-btn');

  if (!summary || !summaryList || !summaryCount || !submitBtn) return;

  if (total === 0) {
    summary.classList.add('hidden');
    submitBtn.disabled = true;
    return;
  }

  summary.classList.remove('hidden');
  submitBtn.disabled = false;

  const saleNames = {};
  document.querySelectorAll('#plan-sale-checkboxes input[type="checkbox"]:checked').forEach(cb => {
    saleNames[Number(cb.value)] = cb.dataset.name || `Sala ${cb.value}`;
  });

  summaryList.replaceChildren();
  Object.entries(planShowsPerSala).forEach(([salaId, shows]) => {
    if (shows.length === 0) return;
    const salaName = saleNames[Number(salaId)] || `Sala ${salaId}`;
    const showsText = shows.map(s => `${s.date} ${s.time}`).join(', ');
    const item = createElement('p', 'mb-1', `${salaName}: ${shows.length} show`);
    item.title = showsText;
    summaryList.appendChild(item);
  });

  summaryCount.textContent = `Totale: ${total} proiezioni da pianificare`;
}

async function submitPlan() {
  const config = getPlanConfig();
  if (!config.filmId || config.durata <= 0) {
    showToast('Seleziona un film valido.', 'danger');
    return;
  }

  const cinemaId = Number(document.getElementById('plan-cinema')?.value || 0);
  if (!cinemaId) {
    showToast('Seleziona un cinema.', 'danger');
    return;
  }

  const entries = [];
  Object.entries(planShowsPerSala).forEach(([salaId, shows]) => {
    const pricing = planPricingPerSala[Number(salaId)] || {};
    const seatPrices = [];
    const seatCatKeys = ['platea', 'galleria', 'vip', 'access'];
    seatCatKeys.forEach(key => {
      const val = pricing[key];
      if (val != null) {
        const catName = key.charAt(0).toUpperCase() + key.slice(1);
        if (key === 'vip') seatPrices.push({ seatCategory: 'Vip', prezzoBase: val });
        else if (key === 'platea') seatPrices.push({ seatCategory: 'Platea', prezzoBase: val });
        else if (key === 'galleria') seatPrices.push({ seatCategory: 'Galleria', prezzoBase: val });
        else if (key === 'access') seatPrices.push({ seatCategory: 'Access', prezzoBase: val });
      }
    });

    const globalPrezzoBase = normalizePriceValue(document.getElementById('plan-prezzo')?.value) || null;

    shows.forEach(s => {
      const startAtUtc = new Date(s.date + 'T' + s.time + ':00');
      const entry = {
        salaId: Number(salaId),
        startAtUtc: startAtUtc.toISOString(),
        prezzoBase: globalPrezzoBase
      };
      if (seatPrices.length > 0) {
        entry.seatPrices = seatPrices;
      }
      entries.push(entry);
    });
  });

  if (entries.length === 0) {
    showToast('Nessuna proiezione da pianificare.', 'danger');
    return;
  }

  const submitBtn = document.getElementById('plan-submit-btn');
  const originalText = submitBtn?.textContent || 'Pianifica';
  if (submitBtn) {
    submitBtn.disabled = true;
    submitBtn.textContent = 'Pianificazione in corso...';
  }

  try {
    const result = await API.planBatchShows({
      filmId: config.filmId,
      cinemaId: cinemaId,
      isPublished: document.getElementById('plan-is-published')?.checked === true,
      publishAtUtc: document.getElementById('plan-is-published')?.checked === true
        ? null
        : (document.getElementById('plan-publish-at')?.value ? new Date(document.getElementById('plan-publish-at').value).toISOString() : null),
      entries: entries
    });

    const created = normalizeCollection(result?.created || result?.Created || []);
    const conflicts = normalizeCollection(result?.conflicts || result?.Conflicts || []);

    if (created.length > 0) {
      showToast(`${created.length} show creati con successo.`);
    }

    if (conflicts.length > 0) {
      const conflictMsgs = conflicts.map(c => {
        const entry = c.entry || c.Entry || {};
        const start = entry.startAtUtc || entry.StartAtUtc || '';
        return `Sala ${entry.salaId || entry.SalaId} ${start}: ${c.reason || c.Reason}`;
      }).join('\n');
      showToast(`Conflitti rilevati (${conflicts.length}):\n${conflictMsgs}`, 'danger');
    }

    closePlanModal();
    await loadShows();
  } catch (error) {
    handleApiError(error);
  } finally {
    if (submitBtn) {
      submitBtn.disabled = false;
      submitBtn.textContent = originalText;
    }
  }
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
