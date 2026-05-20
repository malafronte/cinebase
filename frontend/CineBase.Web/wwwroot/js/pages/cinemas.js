// Cinemas Page JavaScript
let currentPage = 1;
const pageSize = 10;
let totalPages = 1;
let totalCinemasCount = 0;
let currentSearch = '';

function normalizeCollection(data) {
  if (Array.isArray(data)) return data;
  if (Array.isArray(data?.$values)) return data.$values;
  if (Array.isArray(data?.items)) return data.items;
  return [];
}

function normalizePaged(data) {
  if (Array.isArray(data) || Array.isArray(data?.$values)) {
    const items = normalizeCollection(data);
    return {
      items,
      page: 1,
      pageSize: items.length || pageSize,
      totalCount: items.length,
      totalPages: 1
    };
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

function createTextCell(className, text) {
  const cell = document.createElement('td');
  cell.className = className;
  cell.textContent = String(text ?? '');
  return cell;
}

function createMessageRow(colSpan, message, textClass) {
  const row = document.createElement('tr');
  const cell = createTextCell(`px-6 py-4 text-center ${textClass}`, message);
  cell.colSpan = colSpan;
  row.appendChild(cell);
  return row;
}

function createIcon(className) {
  const icon = document.createElement('i');
  icon.className = className;
  return icon;
}

function createActionButton(action, cinemaId, className, title, iconClassName, cinemaName = '') {
  const button = document.createElement('button');
  button.type = 'button';
  button.className = className;
  button.title = title;
  button.setAttribute('aria-label', title);
  button.dataset.cinemaAction = action;
  button.dataset.cinemaId = String(cinemaId ?? '');

  if (cinemaName) {
    button.dataset.cinemaName = cinemaName;
  }

  button.appendChild(createIcon(iconClassName));
  return button;
}

document.addEventListener('DOMContentLoaded', async () => {
  bindStaticActions();
  bindSearch();
  setupFormSubmit();
  await loadCinemas();
});

async function loadCinemas() {
  const tableBody = document.getElementById('cinemas-table-body');
  if (!tableBody) return;

  try {
    const response = await API.getCinemas({
      page: currentPage,
      pageSize,
      search: currentSearch || undefined
    });

    const paged = normalizePaged(response);
    totalPages = paged.totalPages;
    totalCinemasCount = paged.totalCount;
    currentPage = paged.page;

    renderCinemas(paged.items);
    updateStats(totalCinemasCount);
    renderPagination(paged.items.length);
  } catch (error) {
    handleApiError(error);
    tableBody.replaceChildren(createMessageRow(5, 'Errore nel caricamento dei cinema', 'text-brand-error'));
    renderPagination(0);
  }
}

function renderCinemas(cinemas) {
  const tableBody = document.getElementById('cinemas-table-body');
  if (!tableBody) return;

  if (!cinemas.length) {
    tableBody.replaceChildren(createMessageRow(5, 'Nessun cinema trovato', 'text-brand-on-surface-variant'));
    return;
  }

  const fragment = document.createDocumentFragment();

  cinemas.forEach(cinema => {
    const row = document.createElement('tr');
    row.className = 'row-hover';

    const actionsCell = document.createElement('td');
    actionsCell.className = 'px-6 py-4 whitespace-nowrap text-sm font-medium';

    const editButton = createActionButton(
      'edit',
      cinema.id,
      'inline-flex items-center justify-center rounded-lg p-2 text-brand-gold hover:text-brand-gold-dark hover:bg-brand-surface-container',
      `Modifica cinema ${cinema.nome || ''}`.trim(),
      'fa-solid fa-pencil'
    );
    editButton.addEventListener('click', () => {
      void editCinema(Number(cinema.id));
    });

    const deleteButton = createActionButton(
      'delete',
      cinema.id,
      'inline-flex items-center justify-center rounded-lg p-2 text-red-600 hover:text-red-900 hover:bg-red-50 dark:hover:bg-red-950/30',
      `Elimina cinema ${cinema.nome || ''}`.trim(),
      'fa-solid fa-trash',
      cinema.nome || ''
    );
    deleteButton.addEventListener('click', () => {
      void deleteCinema(Number(cinema.id), cinema.nome || '');
    });

    actionsCell.append(editButton, deleteButton);

    row.append(
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant', cinema.id),
      createTextCell('px-6 py-4 whitespace-nowrap text-sm font-medium text-brand-on-surface', cinema.nome),
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant', cinema.indirizzo || '-'),
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant', cinema.citta || '-'),
      actionsCell
    );

    fragment.appendChild(row);
  });

  tableBody.replaceChildren(fragment);
}

function renderPagination(serverItemsCount) {
  const paginationInfo = document.getElementById('pagination-info');
  const pageIndicator = document.getElementById('page-indicator');
  const firstBtn = document.getElementById('pagination-first');
  const prevBtn = document.getElementById('pagination-prev');
  const nextBtn = document.getElementById('pagination-next');
  const lastBtn = document.getElementById('pagination-last');

  if (!paginationInfo || !pageIndicator || !firstBtn || !prevBtn || !nextBtn || !lastBtn) return;

  if (totalCinemasCount === 0 || serverItemsCount === 0) {
    paginationInfo.textContent = 'Nessun risultato';
    pageIndicator.textContent = 'Pagina 1 di 1';
    firstBtn.disabled = true;
    prevBtn.disabled = true;
    nextBtn.disabled = true;
    lastBtn.disabled = true;
    return;
  }

  const startItem = ((currentPage - 1) * pageSize) + 1;
  const endItem = Math.min(currentPage * pageSize, totalCinemasCount);

  paginationInfo.textContent = `Mostrando ${startItem}-${endItem} di ${totalCinemasCount} cinema`;
  pageIndicator.textContent = `Pagina ${currentPage} di ${totalPages}`;

  firstBtn.disabled = currentPage <= 1;
  prevBtn.disabled = currentPage <= 1;
  nextBtn.disabled = currentPage >= totalPages;
  lastBtn.disabled = currentPage >= totalPages;
}

function updateStats(totalCount) {
  const totalCinemasEl = document.getElementById('total-cinemas');
  if (totalCinemasEl) totalCinemasEl.textContent = String(totalCount);
}

function bindSearch() {
  const searchInput = document.getElementById('search-input');
  if (!searchInput) return;

  searchInput.addEventListener('input', async (e) => {
    currentSearch = (e.target.value || '').trim();
    currentPage = 1;
    await loadCinemas();
  });
}

async function goToPage(page) {
  if (page < 1 || page > totalPages || page === currentPage) return;
  currentPage = page;
  await loadCinemas();
}

function goToFirstPage() {
  return goToPage(1);
}

function goToPrevPage() {
  return goToPage(currentPage - 1);
}

function goToNextPage() {
  return goToPage(currentPage + 1);
}

function goToLastPage() {
  return goToPage(totalPages);
}

function bindStaticActions() {
  document.getElementById('open-cinema-modal-btn')?.addEventListener('click', () => openModal('cinema-modal', 'Aggiungi Cinema'));
  document.getElementById('pagination-first')?.addEventListener('click', goToFirstPage);
  document.getElementById('pagination-prev')?.addEventListener('click', goToPrevPage);
  document.getElementById('pagination-next')?.addEventListener('click', goToNextPage);
  document.getElementById('pagination-last')?.addEventListener('click', goToLastPage);
  document.getElementById('close-cinema-modal-btn')?.addEventListener('click', () => closeModal('cinema-modal'));
  document.getElementById('cancel-cinema-modal-btn')?.addEventListener('click', () => closeModal('cinema-modal'));
  document.getElementById('cancel-delete-modal-btn')?.addEventListener('click', closeDeleteModal);
}

function openModal(modalId, title = 'Aggiungi') {
  document.getElementById('modal-title').textContent = title;
  document.getElementById(modalId)?.classList.remove('hidden');
  const form = document.getElementById('cinema-form');
  form?.reset();
  if (form) {
    form.dataset.editId = '';
  }
}

function closeModal(modalId) {
  document.getElementById(modalId)?.classList.add('hidden');
}

function openDeleteModal(itemName, callback) {
  document.getElementById('delete-message').textContent = `Sei sicuro di voler eliminare "${itemName}"?`;
  document.getElementById('delete-modal')?.classList.remove('hidden');
  const confirmButton = document.getElementById('confirm-delete-btn');
  if (!confirmButton) return;

  confirmButton.onclick = async () => {
    const shouldClose = await callback();
    if (shouldClose !== false) {
      closeDeleteModal();
    }
  };
}

function closeDeleteModal() {
  document.getElementById('delete-modal')?.classList.add('hidden');
}

function setupFormSubmit() {
  const form = document.getElementById('cinema-form');
  if (!form) return;

  form.addEventListener('submit', async (e) => {
    e.preventDefault();

    const data = serializeForm('cinema-form');
    delete data.telefono;
    const editId = form.dataset.editId;

    try {
      if (editId) {
        await API.updateCinema(editId, data);
        showToast('Cinema aggiornato con successo');
      } else {
        await API.createCinema(data);
        showToast('Cinema creato con successo');
      }

      closeModal('cinema-modal');
      await loadCinemas();
    } catch (error) {
      handleApiError(error);
    }
  });
}

async function editCinema(id) {
  try {
    const cinema = await API.getCinema(id);

    if (!cinema) {
      showToast('Cinema non trovato', 'danger');
      return;
    }

    openModal('cinema-modal', 'Modifica Cinema');

    const form = document.getElementById('cinema-form');
    if (!form) return;

    form.dataset.editId = id;

    const nomeInput = form.querySelector('[name="nome"]');
    const indirizzoInput = form.querySelector('[name="indirizzo"]');
    const cittaInput = form.querySelector('[name="citta"]');

    if (nomeInput) nomeInput.value = cinema.nome || '';
    if (indirizzoInput) indirizzoInput.value = cinema.indirizzo || '';
    if (cittaInput) cittaInput.value = cinema.citta || '';
  } catch (error) {
    handleApiError(error);
  }
}

async function deleteCinema(id, name) {
  openDeleteModal(name, async () => {
    try {
      await API.deleteCinema(id);
      showToast('Cinema eliminato con successo');
      await loadCinemas();
      return true;
    } catch (error) {
      handleApiError(error);
      return false;
    }
  });
}

window.goToPage = goToPage;
window.goToFirstPage = goToFirstPage;
window.goToPrevPage = goToPrevPage;
window.goToNextPage = goToNextPage;
window.goToLastPage = goToLastPage;
