// Films Page JavaScript
let catalogFilms = [];
let allRegisti = [];
let allCategorie = [];
let isUploading = false;
let currentPage = 1;
const pageSize = 10;
let totalPages = 1;
let currentSearch = '';
let currentGenre = 'all';
let pendingFuoriCartelloneData = null;
let pendingFuoriCartelloneEditId = null;
let currentStato = 'InCartellone';

document.addEventListener('DOMContentLoaded', async () => {
  bindStaticActions();
  await Promise.all([
    loadRegistiList(),
    loadCategorieList()
  ]);
  populateRegistiSelect();
  populateCategorieCheckboxes();
  setupFilters();
  setupFormSubmit();
  setupCoverFilePreview();
  setupCoverUrlSync();
  setupCoverRemoveButton();
  setupTmdbImport();
  await loadFilms();
});

function normalizeCollection(data) {
  if (Array.isArray(data)) return data;
  if (Array.isArray(data?.$values)) return data.$values;
  if (Array.isArray(data?.items)) return data.items;
  return [];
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

function createFilmActionButton(action, filmId, className, title, iconClassName, filmTitle = '') {
  const button = document.createElement('button');
  button.type = 'button';
  button.className = className;
  button.title = title;
  button.setAttribute('aria-label', title);
  button.dataset.filmAction = action;
  button.dataset.filmId = String(filmId ?? '');

  if (filmTitle) {
    button.dataset.filmTitle = filmTitle;
  }

  button.appendChild(createIcon(iconClassName));
  return button;
}

function getFilmCoverImage(copertinaPath) {
  if (!copertinaPath) return '/assets/images/defaults/cover-default.jpg';
  return window.CineBaseRuntime?.buildMediaUrl?.(copertinaPath) || copertinaPath;
}

async function loadFilms() {
  const tableBody = document.getElementById('films-table-body');
  if (!tableBody) return;

  try {
    const filmsResponse = await API.getFilms();

    catalogFilms = sortFilmsById(normalizeCollection(filmsResponse));
    renderCurrentPage();
  } catch (error) {
    handleApiError(error);
    tableBody.replaceChildren(createMessageRow(9, 'Errore nel caricamento dei film', 'text-brand-error'));
    updateStats([]);
    renderPagination(0);
  }
}

function sortFilmsById(films) {
  return [...films].sort((left, right) => Number(left?.id || 0) - Number(right?.id || 0));
}

function normalizeTotalCount(data) {
  const resolvedTotalCount = Number(data?.totalCount ?? data?.TotalCount ?? normalizeCollection(data?.items ?? data?.Items ?? data).length);
  return Number.isFinite(resolvedTotalCount) && resolvedTotalCount >= 0 ? resolvedTotalCount : 0;
}

function renderCurrentPage() {
  const filteredFilms = getFilteredFilms(catalogFilms);
  const totalFilmsCount = filteredFilms.length;

  totalPages = Math.max(1, Math.ceil(totalFilmsCount / pageSize));
  currentPage = totalFilmsCount === 0
    ? 1
    : Math.min(currentPage, totalPages);

  const startIndex = (currentPage - 1) * pageSize;
  const pageFilms = filteredFilms.slice(startIndex, startIndex + pageSize);

  renderFilms(pageFilms);
  updateStats(catalogFilms);
  renderPagination(totalFilmsCount);
}

function getFilteredFilms(films) {
  let filteredFilms = films;

  if (currentStato && currentStato !== 'all') {
    filteredFilms = filteredFilms.filter(film => String(film?.stato || '') === currentStato);
  }

  if (currentSearch) {
    const normalizedSearch = normalizeSearchText(currentSearch);
    filteredFilms = filteredFilms.filter(film => matchesFilmSearch(film, normalizedSearch));
  }

  if (!currentGenre || currentGenre === 'all') {
    return filteredFilms;
  }

  return filteredFilms.filter(film => {
    const categorie = Array.isArray(film?.categorie) ? film.categorie : [];
    return categorie.some(categoria => {
      const categoriaId = String(categoria?.id ?? '');
      const categoriaNome = normalizeSearchText(categoria?.nome || '');
      return categoriaId === currentGenre || categoriaNome === normalizeSearchText(currentGenre);
    });
  });
}

function matchesFilmSearch(film, normalizedSearch) {
  if (!normalizedSearch) return true;

  const title = normalizeSearchText(film?.titolo || '');
  const directorName = normalizeSearchText(getRegistaName(film));
  return title.includes(normalizedSearch) || directorName.includes(normalizedSearch);
}

function normalizeSearchText(value) {
  return String(value || '').trim().toLowerCase();
}

async function loadRegistiList() {
  try {
    allRegisti = normalizeCollection(await API.getRegisti());
  } catch (error) {
    console.error('Error loading registi:', error);
  }
}

async function loadCategorieList() {
  try {
    allCategorie = normalizeCollection(await API.getCategorie());
  } catch (error) {
    console.error('Error loading categorie:', error);
  }
}

function populateRegistiSelect() {
  const select = document.getElementById('regista-select');
  if (!select) return;

  const options = document.createDocumentFragment();
  const placeholderOption = document.createElement('option');
  placeholderOption.value = '';
  placeholderOption.textContent = 'Seleziona regista';
  options.appendChild(placeholderOption);

  allRegisti.forEach(regista => {
    const option = document.createElement('option');
    option.value = String(regista.id);
    option.textContent = `${regista.nome} ${regista.cognome}`;
    options.appendChild(option);
  });

  select.replaceChildren(options);
}

function populateCategorieCheckboxes() {
  const container = document.getElementById('categorie-checkboxes');
  if (!container) return;

  const fragment = document.createDocumentFragment();

  allCategorie.forEach(cat => {
    const label = document.createElement('label');
    label.className = 'inline-flex items-center gap-1 cursor-pointer';

    const input = document.createElement('input');
    input.type = 'checkbox';
    input.name = 'categoria';
    input.value = String(cat.id ?? '');
    input.className = 'w-4 h-4 rounded border-brand-outline text-brand-gold focus:ring-brand-gold';

    const text = document.createElement('span');
    text.className = 'text-sm text-brand-on-surface';
    text.textContent = cat.nome || '';

    label.append(input, text);
    fragment.appendChild(label);
  });

  container.replaceChildren(fragment);
}

function createStatoCell(stato) {
  const cell = document.createElement('td');
  cell.className = 'px-6 py-4 whitespace-nowrap';

  const badge = document.createElement('span');
  badge.className = 'inline-flex items-center px-2 py-0.5 rounded-full text-xs font-medium';

  const statoValue = String(stato || '');
  switch (statoValue) {
    case 'InArrivo':
      badge.classList.add('bg-blue-100', 'text-blue-800', 'dark:bg-blue-900/30', 'dark:text-blue-300');
      badge.textContent = 'In arrivo';
      break;
    case 'InCartellone':
      badge.classList.add('bg-emerald-100', 'text-emerald-800', 'dark:bg-emerald-900/30', 'dark:text-emerald-300');
      badge.textContent = 'In cartellone';
      break;
    case 'FuoriCartellone':
      badge.classList.add('bg-gray-200', 'text-gray-600', 'dark:bg-gray-700', 'dark:text-gray-400');
      badge.textContent = 'Fuori cartellone';
      break;
    default:
      badge.classList.add('bg-gray-100', 'text-gray-500');
      badge.textContent = (statoValue) || '-';
  }

  cell.appendChild(badge);
  return cell;
}

function renderFilms(films) {
  const tableBody = document.getElementById('films-table-body');
  if (!tableBody) return;
  if (!films.length) {
    tableBody.replaceChildren(createMessageRow(9, 'Nessun film trovato', 'text-brand-on-surface-variant'));
    return;
  }

  const fragment = document.createDocumentFragment();

  films.forEach(film => {
    const row = document.createElement('tr');
    row.className = 'row-hover';

    const coverCell = document.createElement('td');
    coverCell.className = 'px-6 py-4 whitespace-nowrap';
    const coverWrapper = document.createElement('div');
    coverWrapper.className = 'h-10 w-8 flex-shrink-0 bg-brand-surface-container rounded overflow-hidden';
    const coverImage = document.createElement('img');
    coverImage.className = 'h-full w-full object-cover';
    coverImage.src = getFilmCoverImage(film.copertinaPath);
    coverImage.alt = film.titolo || '';
    coverWrapper.appendChild(coverImage);
    coverCell.appendChild(coverWrapper);

    const durationValue = film.durata != null && film.durata !== '' ? `${film.durata} min` : '- min';

    const categoriesCell = document.createElement('td');
    categoriesCell.className = 'px-6 py-4 whitespace-nowrap';
    const categories = Array.isArray(film.categorie) ? film.categorie : [];
    if (categories.length) {
      categories.forEach(categoria => {
        const badge = document.createElement('span');
        badge.className = 'inline-block bg-brand-surface-container text-brand-on-surface text-xs px-1.5 py-0.5 rounded mr-1';
        badge.textContent = categoria?.nome || '';
        categoriesCell.appendChild(badge);
      });
    } else {
      const emptyValue = document.createElement('span');
      emptyValue.className = 'text-brand-on-surface-variant text-xs';
      emptyValue.textContent = '-';
      categoriesCell.appendChild(emptyValue);
    }

    const actionsCell = document.createElement('td');
    actionsCell.className = 'px-6 py-4 whitespace-nowrap text-sm font-medium';

    const editButton = createFilmActionButton(
      'edit',
      film.id,
      'inline-flex items-center justify-center rounded-lg p-2 text-brand-gold hover:text-brand-gold-dark hover:bg-brand-surface-container mr-1',
      `Modifica film ${film.titolo || ''}`.trim(),
      'fa-solid fa-pencil'
    );
    editButton.addEventListener('click', () => {
      void editFilm(Number(film.id));
    });

    const deleteButton = createFilmActionButton(
      'delete',
      film.id,
      'inline-flex items-center justify-center rounded-lg p-2 text-red-600 hover:text-red-900 hover:bg-red-50 dark:hover:bg-red-950/30',
      `Elimina film ${film.titolo || ''}`.trim(),
      'fa-solid fa-trash',
      film.titolo || ''
    );
    deleteButton.addEventListener('click', () => {
      void deleteFilm(Number(film.id), film.titolo || '');
    });

    actionsCell.append(editButton, deleteButton);

    row.append(
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant', film.id),
      coverCell,
      createTextCell('px-6 py-4 whitespace-nowrap text-sm font-medium text-brand-on-surface', film.titolo),
      createStatoCell(film.stato),
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant', formatDate(film.dataProduzione)),
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant', getRegistaName(film)),
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant', durationValue),
      categoriesCell,
      actionsCell
    );

    fragment.appendChild(row);
  });

  tableBody.replaceChildren(fragment);
}

function getRegistaName(film) {
  if (film.registaNome || film.registaCognome) {
    return `${film.registaNome || ''} ${film.registaCognome || ''}`.trim();
  }

  const regista = allRegisti.find(r => Number(r.id) === Number(film.registaId));
  return regista ? `${regista.nome} ${regista.cognome}` : `ID ${film.registaId}`;
}

function updateStats(films) {
  const totalFilmsEl = document.getElementById('total-films');
  if (totalFilmsEl) totalFilmsEl.textContent = String(films.length);

  let inArrivo = 0;
  let inCartellone = 0;
  let fuoriCartellone = 0;

  films.forEach(film => {
    const stato = String(film?.stato || '');
    if (stato === 'InArrivo') inArrivo++;
    else if (stato === 'FuoriCartellone') fuoriCartellone++;
    else inCartellone++;
  });

  const cartelloneEl = document.getElementById('stat-in-cartellone');
  if (cartelloneEl) cartelloneEl.textContent = String(inCartellone);

  const arrivoEl = document.getElementById('stat-in-arrivo');
  if (arrivoEl) arrivoEl.textContent = String(inArrivo);

  const fuoriEl = document.getElementById('stat-fuori-cartellone');
  if (fuoriEl) fuoriEl.textContent = String(fuoriCartellone);
}

function setupFilters() {
  const searchInput = document.getElementById('search-input');
  const categoriaFilter = document.getElementById('categoria-filter');
  
  populateCategoriaFilter();

  searchInput?.addEventListener('input', async (e) => {
    currentSearch = (e.target.value || '').trim();
    currentPage = 1;
    renderCurrentPage();
  });

  categoriaFilter?.addEventListener('change', async (e) => {
    currentGenre = e.target.value || 'all';
    currentPage = 1;
    renderCurrentPage();
  });

  const statoFilter = document.getElementById('stato-filter');
  statoFilter?.addEventListener('change', async (e) => {
    currentStato = e.target.value || 'InCartellone';
    currentPage = 1;
    renderCurrentPage();
  });
}

function populateCategoriaFilter() {
  const select = document.getElementById('categoria-filter');
  if (!select || !allCategorie.length) return;

  const options = document.createDocumentFragment();
  const defaultOption = document.createElement('option');
  defaultOption.value = 'all';
  defaultOption.textContent = 'Tutte le Categorie';
  options.appendChild(defaultOption);

  allCategorie.forEach(cat => {
    const option = document.createElement('option');
    option.value = String(cat.id);
    option.textContent = cat.nome;
    options.appendChild(option);
  });

  select.replaceChildren(options);
  select.value = currentGenre;
}

function renderPagination(totalFilmsCount) {
  const paginationInfo = document.getElementById('pagination-info');
  const pageIndicator = document.getElementById('page-indicator');
  const firstBtn = document.getElementById('pagination-first');
  const prevBtn = document.getElementById('pagination-prev');
  const nextBtn = document.getElementById('pagination-next');
  const lastBtn = document.getElementById('pagination-last');

  if (!paginationInfo || !pageIndicator || !firstBtn || !prevBtn || !nextBtn || !lastBtn) return;

  if (totalFilmsCount === 0) {
    paginationInfo.textContent = 'Nessun risultato';
    pageIndicator.textContent = 'Pagina 1 di 1';
    firstBtn.disabled = true;
    prevBtn.disabled = true;
    nextBtn.disabled = true;
    lastBtn.disabled = true;
    return;
  }

  const startItem = ((currentPage - 1) * pageSize) + 1;
  const endItem = Math.min(currentPage * pageSize, totalFilmsCount);

  paginationInfo.textContent = `Mostrando ${startItem}-${endItem} di ${totalFilmsCount} film`;
  pageIndicator.textContent = `Pagina ${currentPage} di ${totalPages}`;

  firstBtn.disabled = currentPage <= 1;
  prevBtn.disabled = currentPage <= 1;
  nextBtn.disabled = currentPage >= totalPages;
  lastBtn.disabled = currentPage >= totalPages;
}

async function goToPage(page) {
  if (page < 1 || page > totalPages || page === currentPage) return;
  currentPage = page;
  renderCurrentPage();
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
  const openButton = document.getElementById('open-film-modal-btn');
  const closeButton = document.getElementById('close-film-modal-btn');
  const cancelButton = document.getElementById('cancel-film-modal-btn');
  const cancelDeleteButton = document.getElementById('cancel-delete-modal-btn');

  if (openButton) {
    openButton.onclick = () => openModal('film-modal', 'Aggiungi Film');
  }

  document.getElementById('pagination-first')?.addEventListener('click', goToFirstPage);
  document.getElementById('pagination-prev')?.addEventListener('click', goToPrevPage);
  document.getElementById('pagination-next')?.addEventListener('click', goToNextPage);
  document.getElementById('pagination-last')?.addEventListener('click', goToLastPage);

  if (closeButton) {
    closeButton.onclick = () => closeModal('film-modal');
  }

  if (cancelButton) {
    cancelButton.onclick = () => closeModal('film-modal');
  }

  if (cancelDeleteButton) {
    cancelDeleteButton.onclick = closeDeleteModal;
  }
}

function openModal(modalId, title = 'Aggiungi') {
  document.getElementById('modal-title').textContent = title;
  document.getElementById(modalId)?.classList.remove('hidden');
  const form = document.getElementById('film-form');
  form?.reset();
  if (form) {
    form.dataset.editId = '';
  }
  const statoSelect = document.getElementById('film-stato');
  if (statoSelect) {
    statoSelect.value = 'InArrivo';
    statoSelect.dataset.prevValue = 'InArrivo';
  }
  updateCoverPreview(null);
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
    const form = document.getElementById('film-form');
    if (!form) return;

    form.addEventListener('submit', async (e) => {
        e.preventDefault();

        if (isUploading) return;

        const submitBtn = document.querySelector('#film-modal button[form="film-form"]');
        const originalBtnText = submitBtn?.textContent?.trim() || 'Salva';
        const copertinaFile = document.getElementById('copertina-file')?.files[0];
        const copertinaPathInput = document.getElementById('copertina-path');

        try {
            let copertinaPath = copertinaPathInput?.value || '';

            if (copertinaFile) {
                isUploading = true;
                if (submitBtn) {
                    submitBtn.disabled = true;
                    submitBtn.replaceChildren(
                      createIcon('fa-solid fa-spinner fa-spin mr-2'),
                      document.createTextNode('Caricamento...')
                    );
                }

                try {
                    const uploadResult = await API.uploadCover(copertinaFile);
                    copertinaPath = uploadResult.path;
                    if (copertinaPathInput) copertinaPathInput.value = copertinaPath;
                } catch (uploadError) {
                    handleApiError(uploadError);
                    return;
                }
            }

            const data = serializeForm('film-form');
            data.copertinaPath = copertinaPath;
            if (data.registaId) data.registaId = Number(data.registaId);
            if (data.durata) data.durata = Number(data.durata);
            delete data.copertinaFile;
            delete data.categoria;

            const statoSelect = document.getElementById('film-stato');
            if (statoSelect) data.stato = statoSelect.value;

            const dataRilascioInput = document.getElementById('film-data-rilascio');
            data.dataRilascio = (dataRilascioInput?.value?.trim?.() || '').length > 0 ? dataRilascioInput.value : null;

            const descrizioneInput = document.getElementById('film-descrizione');
            data.descrizioneLunga = (descrizioneInput?.value?.trim?.() || '').length > 0 ? descrizioneInput.value.trim() : null;

            const castInput = document.getElementById('film-cast');
            data.castText = (castInput?.value?.trim?.() || '').length > 0 ? castInput.value.trim() : null;

            const selectedCats = Array.from(form.querySelectorAll('input[name="categoria"]:checked'))
              .map(cb => Number(cb.value));
            if (selectedCats.length > 0) {
              data.categorieIds = selectedCats;
            } else {
              data.categorieIds = [];
            }

            const editId = form.dataset.editId;

            try {
                if (editId) {
                    await API.updateFilm(editId, data);
                    showToast('Film aggiornato con successo');
                } else {
                    await API.createFilm(data);
                    showToast('Film creato con successo');
                }

                closeModal('film-modal');
                await loadFilms();
            } catch (error) {
                if (error.status === 409 && error.body && error.body.codice === 'SHOW_ATTIVI') {
                    const statoSelect = document.getElementById('film-stato');
                    const prevStato = statoSelect?.dataset?.prevValue || '';

                    pendingFuoriCartelloneData = data;
                    pendingFuoriCartelloneEditId = editId;
                    showFuoriCartelloneConfirmModal(error.body.showFuturi, prevStato);
                } else {
                    handleApiError(error);
                }
            }
        } finally {
            isUploading = false;
            if (submitBtn) {
                submitBtn.disabled = false;
                submitBtn.textContent = originalBtnText;
            }
        }
    });
}

async function editFilm(id) {
    try {
        const film = await API.getFilm(id);
        openModal('film-modal', 'Modifica Film');

        const form = document.getElementById('film-form');
        form.dataset.editId = id;

        form.querySelector('[name="titolo"]').value = film.titolo || '';
        form.querySelector('[name="dataProduzione"]').value = formatDateForInput(film.dataProduzione);
        form.querySelector('[name="durata"]').value = film.durata || '';
        form.querySelector('[name="registaId"]').value = film.registaId || '';
        form.querySelector('[name="filmatoPath"]').value = film.filmatoPath || '';

        const statoSelect = document.getElementById('film-stato');
        if (statoSelect) {
            statoSelect.value = film.stato || 'InArrivo';
            statoSelect.dataset.prevValue = film.stato || 'InArrivo';
        }

        const dataRilascioInput = document.getElementById('film-data-rilascio');
        if (dataRilascioInput) dataRilascioInput.value = film.dataRilascio || '';

        const descrizioneInput = document.getElementById('film-descrizione');
        if (descrizioneInput) descrizioneInput.value = film.descrizioneLunga || '';

        const castInput = document.getElementById('film-cast');
        if (castInput) castInput.value = film.castText || '';
        
        const copertinaPathInput = document.getElementById('copertina-path');
        if (copertinaPathInput) copertinaPathInput.value = film.copertinaPath || '';
        
        const copertinaFileInput = document.getElementById('copertina-file');
        if (copertinaFileInput) copertinaFileInput.value = '';

        updateCoverPreview(film.copertinaPath);

        const filmCats = film.categorie || [];
        const filmCatIds = filmCats.map(c => Number(c.id));
        form.querySelectorAll('input[name="categoria"]').forEach(cb => {
          cb.checked = filmCatIds.includes(Number(cb.value));
        });
    } catch (error) {
        handleApiError(error);
    }
}

function updateCoverPreview(copertinaPath) {
    const previewContainer = document.getElementById('current-cover-preview');
    const coverImg = document.getElementById('current-cover-img');
    const coverUrl = document.getElementById('current-cover-url');
    const removeBtn = document.getElementById('remove-cover-btn');
    const hiddenPath = document.getElementById('copertina-path');

    if (!previewContainer || !coverImg || !coverUrl) return;

    if (!copertinaPath) {
        coverImg.classList.add('hidden');
        coverUrl.value = '';
        if (hiddenPath) hiddenPath.value = '';
        if (removeBtn) removeBtn.classList.add('hidden');
        previewContainer.classList.remove('hidden');
        return;
    }

    const fullUrl = getFilmCoverImage(copertinaPath);
    coverImg.src = fullUrl;
    coverImg.classList.remove('hidden');
    coverUrl.value = copertinaPath;
    if (hiddenPath) hiddenPath.value = copertinaPath;
    previewContainer.classList.remove('hidden');

    if (removeBtn) {
        removeBtn.classList.remove('hidden');
    }
}

function hideCoverPreview() {
    const previewContainer = document.getElementById('current-cover-preview');
    const coverImg = document.getElementById('current-cover-img');
    const coverUrl = document.getElementById('current-cover-url');
    const removeBtn = document.getElementById('remove-cover-btn');
    const hiddenPath = document.getElementById('copertina-path');

    if (previewContainer) previewContainer.classList.add('hidden');
    if (coverImg) coverImg.classList.add('hidden');
    if (coverUrl) coverUrl.value = '';
    if (removeBtn) removeBtn.classList.add('hidden');
    if (hiddenPath) hiddenPath.value = '';
}

function setupCoverFilePreview() {
    const fileInput = document.getElementById('copertina-file');
    if (!fileInput) return;

    fileInput.addEventListener('change', () => {
        const file = fileInput.files[0];
        const previewContainer = document.getElementById('current-cover-preview');
        const coverImg = document.getElementById('current-cover-img');
        const coverUrl = document.getElementById('current-cover-url');
        const removeBtn = document.getElementById('remove-cover-btn');
        const hiddenPath = document.getElementById('copertina-path');

        if (!file || !previewContainer || !coverImg || !coverUrl) return;

        const reader = new FileReader();
        reader.onload = (e) => {
            coverImg.src = e.target.result;
            coverImg.classList.remove('hidden');
            coverUrl.value = file.name;
            previewContainer.classList.remove('hidden');
            if (removeBtn) removeBtn.classList.add('hidden');
            if (hiddenPath) hiddenPath.value = '';
        };
        reader.readAsDataURL(file);
    });
}

function setupCoverRemoveButton() {
    const removeBtn = document.getElementById('remove-cover-btn');
    if (!removeBtn) return;
    removeBtn.addEventListener('click', () => {
        const coverImg = document.getElementById('current-cover-img');
        const coverUrl = document.getElementById('current-cover-url');
        const hiddenPath = document.getElementById('copertina-path');
        if (coverImg) coverImg.classList.add('hidden');
        if (coverUrl) coverUrl.value = '';
        if (hiddenPath) hiddenPath.value = '';
        removeBtn.classList.add('hidden');
        const fileInput = document.getElementById('copertina-file');
        if (fileInput) fileInput.value = '';
    });
}

function setupCoverUrlSync() {
    const coverUrl = document.getElementById('current-cover-url');
    const hiddenPath = document.getElementById('copertina-path');
    if (!coverUrl || !hiddenPath) return;

    coverUrl.addEventListener('input', () => {
        hiddenPath.value = coverUrl.value;
        const coverImg = document.getElementById('current-cover-img');
        const removeBtn = document.getElementById('remove-cover-btn');
        const previewContainer = document.getElementById('current-cover-preview');
        const fileInput = document.getElementById('copertina-file');

        if (coverUrl.value.trim()) {
            if (fileInput) fileInput.value = '';
            if (previewContainer) previewContainer.classList.remove('hidden');
            if (removeBtn) removeBtn.classList.remove('hidden');
            if (coverImg) {
                const fullUrl = getFilmCoverImage(coverUrl.value.trim());
                coverImg.src = fullUrl;
                coverImg.classList.remove('hidden');
            }
        } else {
            if (coverImg) coverImg.classList.add('hidden');
            if (removeBtn) removeBtn.classList.add('hidden');
        }
    });
}

async function deleteFilm(id, title) {
  openDeleteModal(title, async () => {
    try {
      await API.deleteFilm(id);
      showToast('Film eliminato con successo');
      await loadFilms();
      return true;
    } catch (error) {
      handleApiError(error);
      return false;
    }
  });
}

function setupTmdbImport() {
  const modal = document.getElementById('tmdb-import-modal');
  const openBtn = document.getElementById('open-tmdb-import-modal-btn');
  const closeBtn = document.getElementById('close-tmdb-import-modal-btn');
  const cancelBtn = document.getElementById('cancel-tmdb-import-btn');
  const searchInput = document.getElementById('tmdb-search-input');
  const searchSpinner = document.getElementById('tmdb-search-spinner');
  const resultsContainer = document.getElementById('tmdb-search-results');
  const previewContainer = document.getElementById('tmdb-preview');
  const previewPoster = document.getElementById('tmdb-preview-poster');
  const previewTitle = document.getElementById('tmdb-preview-title');
  const previewMeta = document.getElementById('tmdb-preview-meta');
  const previewPlot = document.getElementById('tmdb-preview-plot');
  const previewGenres = document.getElementById('tmdb-preview-genres');
  const errorContainer = document.getElementById('tmdb-error');
  const importBtn = document.getElementById('import-tmdb-btn');

  let selectedTmdbId = null;
  let searchDebounce = null;

  function openModal() {
    modal.classList.remove('hidden');
    searchInput.value = '';
    resultsContainer.classList.add('hidden');
    while (resultsContainer.firstChild) {
      resultsContainer.removeChild(resultsContainer.firstChild);
    }
    previewContainer.classList.add('hidden');
    errorContainer.classList.add('hidden');
    importBtn.disabled = true;
    selectedTmdbId = null;
    searchInput.focus();
  }

  function closeModal() {
    modal.classList.add('hidden');
  }

  openBtn.addEventListener('click', openModal);
  closeBtn.addEventListener('click', closeModal);
  cancelBtn.addEventListener('click', closeModal);
  modal.addEventListener('click', (e) => {
    if (e.target === modal) closeModal();
  });

  searchInput.addEventListener('input', () => {
    const query = searchInput.value.trim();
    if (query.length < 2) {
      resultsContainer.classList.add('hidden');
      previewContainer.classList.add('hidden');
      importBtn.disabled = true;
      selectedTmdbId = null;
      return;
    }

    if (searchDebounce) clearTimeout(searchDebounce);

    searchDebounce = setTimeout(async () => {
      searchSpinner.classList.remove('hidden');
      resultsContainer.classList.add('hidden');
      errorContainer.classList.add('hidden');

      try {
        const results = await API.searchTmdb(query);
        renderResults(results);
      } catch (error) {
        showError(error);
      } finally {
        searchSpinner.classList.add('hidden');
      }
    }, 300);
  });

  function renderResults(results) {
    while (resultsContainer.firstChild) {
      resultsContainer.removeChild(resultsContainer.firstChild);
    }
    if (!results || results.length === 0) {
      const empty = document.createElement('div');
      empty.className = 'p-4 text-sm text-brand-on-surface-variant text-center';
      empty.textContent = 'Nessun risultato trovato.';
      resultsContainer.appendChild(empty);
      resultsContainer.classList.remove('hidden');
      return;
    }

    results.forEach((result) => {
      const item = document.createElement('div');
      item.className = 'flex items-center gap-3 p-3 hover:bg-brand-surface-container-low cursor-pointer transition-colors';

      const poster = document.createElement('div');
      poster.className = 'w-10 h-14 flex-shrink-0 rounded overflow-hidden bg-brand-surface-container-low';
      if (result.posterUrl) {
        const img = document.createElement('img');
        img.src = result.posterUrl;
        img.alt = result.titolo;
        img.className = 'w-full h-full object-cover';
        poster.appendChild(img);
      } else {
        const placeholder = document.createElement('div');
        placeholder.className = 'w-full h-full flex items-center justify-center text-brand-on-surface-variant';
        const icon = document.createElement('i');
        icon.className = 'fa-solid fa-image text-xs';
        placeholder.appendChild(icon);
        poster.appendChild(placeholder);
      }

      const info = document.createElement('div');
      info.className = 'flex-1 min-w-0';

      const titleDiv = document.createElement('div');
      titleDiv.className = 'text-sm font-medium text-brand-on-surface truncate';
      titleDiv.textContent = result.titolo;

      const yearDiv = document.createElement('div');
      yearDiv.className = 'text-xs text-brand-on-surface-variant';
      yearDiv.textContent = result.anno ? String(result.anno) : '—';

      info.appendChild(titleDiv);
      info.appendChild(yearDiv);

      item.appendChild(poster);
      item.appendChild(info);

      item.addEventListener('click', () => selectResult(result));
      resultsContainer.appendChild(item);
    });

    resultsContainer.classList.remove('hidden');
  }

  async function selectResult(result) {
    selectedTmdbId = result.tmdbId;
    importBtn.disabled = false;
    errorContainer.classList.add('hidden');

    previewTitle.textContent = result.titolo;
    previewMeta.textContent = result.anno ? String(result.anno) : '';
    previewPlot.textContent = result.overviewBrief || '';
    previewGenres.textContent = '';

    const posterContainer = document.getElementById('tmdb-preview-poster');
    while (posterContainer.firstChild) {
      posterContainer.removeChild(posterContainer.firstChild);
    }

    const posterWrapper = document.createElement('div');
    posterWrapper.className = 'aspect-[2/3] rounded bg-brand-surface-container-low overflow-hidden';
    posterContainer.appendChild(posterWrapper);

    if (result.posterUrl) {
      const img = document.createElement('img');
      img.src = result.posterUrl;
      img.alt = result.titolo;
      img.className = 'w-full h-full object-cover';
      posterWrapper.appendChild(img);
    } else {
      const placeholder = document.createElement('div');
      placeholder.className = 'w-full h-full flex items-center justify-center text-brand-on-surface-variant text-sm';
      const icon = document.createElement('i');
      icon.className = 'fa-solid fa-image text-2xl';
      placeholder.appendChild(icon);
      posterWrapper.appendChild(placeholder);
    }

    previewContainer.classList.remove('hidden');

    try {
      const preview = await API.getTmdbMovie(selectedTmdbId);
      if (preview) {
        if (preview.regista) {
          previewMeta.textContent = (preview.anno || '') + ' — ' + preview.regista;
        }
        if (preview.trama) {
          previewPlot.textContent = preview.trama.length > 300 ? preview.trama.slice(0, 300) + '…' : preview.trama;
        }
        if (preview.cast) {
          previewPlot.textContent = (previewPlot.textContent ? previewPlot.textContent + '\n\n' : '') + 'Cast: ' + preview.cast;
        }
        if (preview.genereNomi && preview.genereNomi.length > 0) {
          previewGenres.textContent = 'Generi: ' + preview.genereNomi.join(', ');
        }
        if (preview.durata) {
          previewMeta.textContent = previewMeta.textContent + ' — ' + preview.durata + ' min';
        }
      }
    } catch (error) {
      // preview is optional; keep basic info from search
    }
  }

  importBtn.addEventListener('click', async () => {
    if (!selectedTmdbId) return;

    importBtn.disabled = true;
    const loadingIcon = document.createElement('i');
    loadingIcon.className = 'fa-solid fa-spinner fa-spin mr-2';
    const loadingText = document.createTextNode('Importando...');
    while (importBtn.firstChild) {
      importBtn.removeChild(importBtn.firstChild);
    }
    importBtn.appendChild(loadingIcon);
    importBtn.appendChild(loadingText);
    errorContainer.classList.add('hidden');

    try {
      await API.importTmdb(selectedTmdbId);
      showToast('Film importato con successo!');
      closeModal();
      await loadFilms();
    } catch (error) {
      showError(error);
      importBtn.disabled = false;
      while (importBtn.firstChild) {
        importBtn.removeChild(importBtn.firstChild);
      }
      const restoreIcon = document.createElement('i');
      restoreIcon.className = 'fa-solid fa-clapperboard mr-2';
      const restoreText = document.createTextNode('Importa');
      importBtn.appendChild(restoreIcon);
      importBtn.appendChild(restoreText);
    }
  });

  function showError(error) {
    let message = 'Errore di connessione.';
    if (error?.message) {
      message = error.message;
    }
    if (error?.status === 503) {
      message = 'Servizio TMDB non configurato. Impostare TMDB_BEARER_TOKEN.';
    }
    if (error?.status === 409) {
      message = error.message || 'Film già presente nel database.';
    }
    errorContainer.textContent = message;
    errorContainer.classList.remove('hidden');
  }
}

function showFuoriCartelloneConfirmModal(showFuturi, prevStato) {
  const modal = document.getElementById('fuori-cartellone-confirm-modal');
  const messageEl = document.getElementById('fuori-cartellone-message');
  if (!modal || !messageEl) return;

  messageEl.textContent =
    `Questo film ha ${showFuturi} show futuri programmati. Mettendolo fuori cartellone:\n\n` +
    '• Non potrai più creare nuovi show per questo film\n' +
    '• Le prenotazioni per gli show esistenti saranno bloccate (seat map non accessibile)\n' +
    '• Il film e i suoi show scompariranno dalle schedule pubbliche\n' +
    '• I biglietti già emessi restano validi\n' +
    '• Potrai rimetterlo in cartellone in qualsiasi momento.\n\n' +
    'Vuoi procedere?';

  modal.classList.remove('hidden');

  const cancelBtn = document.getElementById('cancel-fuori-cartellone-btn');
  const confirmBtn = document.getElementById('confirm-fuori-cartellone-btn');

  const handleCancel = () => {
    modal.classList.add('hidden');
    cancelBtn.removeEventListener('click', handleCancel);
    confirmBtn.removeEventListener('click', handleConfirm);

    const statoSelect = document.getElementById('film-stato');
    if (statoSelect && prevStato) {
      statoSelect.value = prevStato;
    }
    pendingFuoriCartelloneData = null;
    pendingFuoriCartelloneEditId = null;
  };

  const handleConfirm = async () => {
    modal.classList.add('hidden');
    cancelBtn.removeEventListener('click', handleCancel);
    confirmBtn.removeEventListener('click', handleConfirm);

    if (!pendingFuoriCartelloneData) return;

    const data = pendingFuoriCartelloneData;
    const editId = pendingFuoriCartelloneEditId;
    data.forceFuoriCartellone = true;

    pendingFuoriCartelloneData = null;
    pendingFuoriCartelloneEditId = null;

    try {
      if (editId) {
        await API.updateFilm(editId, data);
        showToast('Film aggiornato con successo');
      } else {
        await API.createFilm(data);
        showToast('Film creato con successo');
      }
      closeModal('film-modal');
      await loadFilms();
    } catch (error) {
      handleApiError(error);
    }
  };

  cancelBtn.addEventListener('click', handleCancel);
  confirmBtn.addEventListener('click', handleConfirm);
}

window.goToPage = goToPage;
window.goToFirstPage = goToFirstPage;
window.goToPrevPage = goToPrevPage;
window.goToNextPage = goToNextPage;
window.goToLastPage = goToLastPage;
