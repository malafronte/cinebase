// Registi Page JavaScript
let currentPage = 1;
const pageSize = 10;
let totalPages = 1;
let totalRegistiCount = 0;
let currentSearch = '';

document.addEventListener('DOMContentLoaded', async () => {
  bindStaticActions();
  bindSearch();
  bindSort();
  setupFormSubmit();
  await loadRegisti();
});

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

function createActionButton(action, registaId, className, title, iconClassName, registaName = '') {
  const button = document.createElement('button');
  button.type = 'button';
  button.className = className;
  button.title = title;
  button.setAttribute('aria-label', title);
  button.dataset.registaAction = action;
  button.dataset.registaId = String(registaId ?? '');

  if (registaName) {
    button.dataset.registaName = registaName;
  }

  button.appendChild(createIcon(iconClassName));
  return button;
}

function getCurrentSort() {
  const select = document.getElementById('registi-sort');
  return select ? select.value : 'cartellone';
}

async function loadRegisti() {
  const tableBody = document.getElementById('registi-table-body');
  if (!tableBody) return;

  try {
    const sort = getCurrentSort();
    const params = {
      page: currentPage,
      pageSize
    };

    if (currentSearch) {
      params.search = currentSearch;
    }

    if (sort === 'cartellone') {
      params.filmStato = 'InCartellone';
    } else {
      params.sort = sort;
    }

    const registaResponse = await API.getRegisti(params);

    const paged = normalizePaged(registaResponse);
    totalPages = paged.totalPages;
    totalRegistiCount = paged.totalCount;
    currentPage = paged.page;

    renderRegisti(paged.items);
    updateStats(totalRegistiCount, paged.items);
    renderPagination(paged.items.length);
  } catch (error) {
    handleApiError(error);
    tableBody.replaceChildren(createMessageRow(6, 'Errore nel caricamento dei registi', 'text-brand-error'));
    renderPagination(0);
  }
}

function renderRegisti(registi) {
  const tableBody = document.getElementById('registi-table-body');
  if (!tableBody) return;

  if (!registi.length) {
    tableBody.replaceChildren(createMessageRow(6, 'Nessun regista trovato', 'text-brand-on-surface-variant'));
    return;
  }

  const fragment = document.createDocumentFragment();

  registi.forEach(regista => {
    const filmCount = regista.filmCount ?? 0;
    const fullName = `${regista.nome || ''} ${regista.cognome || ''}`.trim();

    const row = document.createElement('tr');
    row.className = 'row-hover';

    const nationalityCell = document.createElement('td');
    nationalityCell.className = 'px-6 py-4 whitespace-nowrap';
    const nationalityBadge = document.createElement('span');
    nationalityBadge.className = 'inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium chip-active';
    nationalityBadge.textContent = regista.nazionalita || '-';
    nationalityCell.appendChild(nationalityBadge);

    const actionsCell = document.createElement('td');
    actionsCell.className = 'px-6 py-4 whitespace-nowrap text-sm font-medium';

    const filmsButton = createActionButton(
      'films',
      regista.id,
      'inline-flex items-center justify-center rounded-lg p-2 text-brand-cyan hover:text-brand-cyan-dark hover:bg-brand-surface-container mr-1',
      `Elenco film di ${fullName}`.trim(),
      'fa-solid fa-film'
    );
    filmsButton.addEventListener('click', () => {
      void showRegistaFilms(Number(regista.id), fullName);
    });

    const editButton = createActionButton(
      'edit',
      regista.id,
      'inline-flex items-center justify-center rounded-lg p-2 text-brand-gold hover:text-brand-gold-dark hover:bg-brand-surface-container mr-1',
      `Modifica regista ${fullName}`.trim(),
      'fa-solid fa-pencil'
    );
    editButton.addEventListener('click', () => {
      void editRegista(Number(regista.id));
    });

    const deleteButton = createActionButton(
      'delete',
      regista.id,
      'inline-flex items-center justify-center rounded-lg p-2 text-red-600 hover:text-red-900 hover:bg-red-50 dark:hover:bg-red-950/30',
      `Elimina regista ${fullName}`.trim(),
      'fa-solid fa-trash',
      fullName
    );
    deleteButton.addEventListener('click', () => {
      void deleteRegista(Number(regista.id), fullName);
    });

    actionsCell.append(filmsButton, editButton, deleteButton);

    row.append(
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant', regista.id),
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface', regista.nome),
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface', regista.cognome),
      nationalityCell,
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant', filmCount),
      actionsCell
    );

    fragment.appendChild(row);
  });

  tableBody.replaceChildren(fragment);
}

function updateStats(totalCount, visibleItems) {
  const totalRegistiEl = document.getElementById('total-registi');
  if (totalRegistiEl) totalRegistiEl.textContent = String(totalCount);

  const nationalities = new Set(visibleItems.map(r => r.nazionalita).filter(Boolean));
  const totalNationalitiesEl = document.getElementById('total-nationalities');
  if (totalNationalitiesEl) totalNationalitiesEl.textContent = String(nationalities.size);

  const totalFilms = visibleItems.reduce((sum, r) => sum + (r.filmCount || 0), 0);
  const totalFilmsAssociatedEl = document.getElementById('total-films-associated');
  if (totalFilmsAssociatedEl) totalFilmsAssociatedEl.textContent = String(totalFilms);
}

function bindSearch() {
  const searchInput = document.getElementById('search-input');
  if (!searchInput) return;

  searchInput.addEventListener('input', async (e) => {
    currentSearch = (e.target.value || '').trim();
    currentPage = 1;
    await loadRegisti();
  });
}

function bindSort() {
  const sortSelect = document.getElementById('registi-sort');
  if (!sortSelect) return;

  sortSelect.addEventListener('change', async () => {
    currentPage = 1;
    await loadRegisti();
  });
}

function renderPagination(serverItemsCount) {
  const paginationInfo = document.getElementById('pagination-info');
  const pageIndicator = document.getElementById('page-indicator');
  const firstBtn = document.getElementById('pagination-first');
  const prevBtn = document.getElementById('pagination-prev');
  const nextBtn = document.getElementById('pagination-next');
  const lastBtn = document.getElementById('pagination-last');

  if (!paginationInfo || !pageIndicator || !firstBtn || !prevBtn || !nextBtn || !lastBtn) return;

  if (totalRegistiCount === 0 || serverItemsCount === 0) {
    paginationInfo.textContent = 'Nessun risultato';
    pageIndicator.textContent = 'Pagina 1 di 1';
    firstBtn.disabled = true;
    prevBtn.disabled = true;
    nextBtn.disabled = true;
    lastBtn.disabled = true;
    return;
  }

  const startItem = ((currentPage - 1) * pageSize) + 1;
  const endItem = Math.min(currentPage * pageSize, totalRegistiCount);

  paginationInfo.textContent = `Mostrando ${startItem}-${endItem} di ${totalRegistiCount} registi`;
  pageIndicator.textContent = `Pagina ${currentPage} di ${totalPages}`;

  firstBtn.disabled = currentPage <= 1;
  prevBtn.disabled = currentPage <= 1;
  nextBtn.disabled = currentPage >= totalPages;
  lastBtn.disabled = currentPage >= totalPages;
}

async function goToPage(page) {
  if (page < 1 || page > totalPages || page === currentPage) return;
  currentPage = page;
  await loadRegisti();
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
  const openButton = document.getElementById('open-regista-modal-btn');
  const closeButton = document.getElementById('close-regista-modal-btn');
  const cancelButton = document.getElementById('cancel-regista-modal-btn');
  const cancelDeleteButton = document.getElementById('cancel-delete-modal-btn');
  const closeFilmsBtn = document.getElementById('close-regista-films-modal-btn');
  const cancelFilmsBtn = document.getElementById('cancel-regista-films-modal-btn');

  if (openButton) {
    openButton.onclick = () => openModal('regista-modal', 'Aggiungi Regista');
  }

  document.getElementById('pagination-first')?.addEventListener('click', goToFirstPage);
  document.getElementById('pagination-prev')?.addEventListener('click', goToPrevPage);
  document.getElementById('pagination-next')?.addEventListener('click', goToNextPage);
  document.getElementById('pagination-last')?.addEventListener('click', goToLastPage);

  if (closeButton) {
    closeButton.onclick = () => closeModal('regista-modal');
  }

  if (cancelButton) {
    cancelButton.onclick = () => closeModal('regista-modal');
  }

  if (cancelDeleteButton) {
    cancelDeleteButton.onclick = closeDeleteModal;
  }

  if (closeFilmsBtn) {
    closeFilmsBtn.onclick = closeRegistaFilmsModal;
  }

  if (cancelFilmsBtn) {
    cancelFilmsBtn.onclick = closeRegistaFilmsModal;
  }
}

function openModal(modalId, title = 'Aggiungi') {
  document.getElementById('modal-title').textContent = title;
  document.getElementById(modalId)?.classList.remove('hidden');
  const form = document.getElementById('regista-form');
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

function closeRegistaFilmsModal() {
  document.getElementById('regista-films-modal')?.classList.add('hidden');
}

function createStatoBadge(stato) {
  const badge = document.createElement('span');
  badge.className = 'inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium';
  if (stato === 'InCartellone') {
    badge.className += ' bg-green-100 text-green-800 dark:bg-green-900/30 dark:text-green-400';
  } else if (stato === 'InArrivo') {
    badge.className += ' bg-amber-100 text-amber-800 dark:bg-amber-900/30 dark:text-amber-400';
  } else {
    badge.className += ' bg-gray-100 text-gray-800 dark:bg-gray-900/30 dark:text-gray-400';
  }
  badge.textContent = stato || '-';
  return badge;
}

async function showRegistaFilms(registaId, fullName) {
  const titleEl = document.getElementById('regista-films-modal-title');
  const tableBody = document.getElementById('regista-films-table-body');
  const modal = document.getElementById('regista-films-modal');

  if (!titleEl || !tableBody || !modal) return;

  titleEl.textContent = `Film di ${fullName}`;
  tableBody.replaceChildren(createMessageRow(4, 'Caricamento...', 'text-brand-on-surface-variant'));
  modal.classList.remove('hidden');

  try {
    const films = await API.getRegistaFilms(registaId);

    if (!films.length) {
      tableBody.replaceChildren(createMessageRow(4, 'Nessun film associato', 'text-brand-on-surface-variant'));
      return;
    }

    const fragment = document.createDocumentFragment();

    films.forEach(film => {
      const row = document.createElement('tr');
      row.className = 'row-hover';

      const yearCell = createTextCell('px-4 py-2 whitespace-nowrap text-sm text-brand-on-surface-variant',
        film.dataProduzione ? film.dataProduzione.substring(0, 4) : '-');

      const statoCell = document.createElement('td');
      statoCell.className = 'px-4 py-2 whitespace-nowrap';
      statoCell.appendChild(createStatoBadge(film.stato));

      row.append(
        createTextCell('px-4 py-2 whitespace-nowrap text-sm text-brand-on-surface-variant', film.id),
        createTextCell('px-4 py-2 whitespace-nowrap text-sm text-brand-on-surface', film.titolo),
        yearCell,
        statoCell
      );

      fragment.appendChild(row);
    });

    tableBody.replaceChildren(fragment);
  } catch (error) {
    handleApiError(error);
    tableBody.replaceChildren(createMessageRow(3, 'Errore nel caricamento dei film', 'text-brand-error'));
  }
}

function setupFormSubmit() {
  const form = document.getElementById('regista-form');
  if (!form) return;

  form.addEventListener('submit', async (e) => {
    e.preventDefault();

    const data = serializeForm('regista-form');
    const editId = form.dataset.editId;

    try {
      if (editId) {
        await API.updateRegista(editId, data);
        showToast('Regista aggiornato con successo');
      } else {
        await API.createRegista(data);
        showToast('Regista creato con successo');
      }

      closeModal('regista-modal');
      await loadRegisti();
    } catch (error) {
      handleApiError(error);
    }
  });
}

async function editRegista(id) {
  try {
    const regista = await API.getRegista(id);
    openModal('regista-modal', 'Modifica Regista');

    const form = document.getElementById('regista-form');
    form.dataset.editId = id;

    form.querySelector('[name="nome"]').value = regista.nome || '';
    form.querySelector('[name="cognome"]').value = regista.cognome || '';
    form.querySelector('[name="nazionalita"]').value = regista.nazionalita || '';
  } catch (error) {
    handleApiError(error);
  }
}

async function deleteRegista(id, name) {
  openDeleteModal(name, async () => {
    try {
      await API.deleteRegista(id);
      showToast('Regista eliminato con successo');
      await loadRegisti();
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
