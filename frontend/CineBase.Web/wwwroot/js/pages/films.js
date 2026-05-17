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
let upcomingFilmsCount = 0;

document.addEventListener('DOMContentLoaded', async () => {
  await Promise.all([
    loadRegistiList(),
    loadCategorieList()
  ]);
  populateRegistiSelect();
  populateCategorieCheckboxes();
  setupFilters();
  setupFormSubmit();
  await loadFilms();
});

function normalizeCollection(data) {
  if (Array.isArray(data)) return data;
  if (Array.isArray(data?.$values)) return data.$values;
  if (Array.isArray(data?.items)) return data.items;
  return [];
}

function getFilmCoverImage(copertinaPath) {
  if (!copertinaPath) return '/assets/images/defaults/cover-default.jpg';
  return window.CineBaseRuntime?.buildMediaUrl?.(copertinaPath) || copertinaPath;
}

async function loadFilms() {
  const tableBody = document.getElementById('films-table-body');
  if (!tableBody) return;

  try {
    const [filmsResponse, upcomingResponse] = await Promise.all([
      API.getFilms(),
      API.getProgrammazioneFilms({
        tab: 'uscita',
        page: 1,
        pageSize: 1
      })
    ]);

    catalogFilms = sortFilmsById(normalizeCollection(filmsResponse));
    upcomingFilmsCount = normalizeTotalCount(upcomingResponse);
    renderCurrentPage();
  } catch (error) {
    handleApiError(error);
    upcomingFilmsCount = 0;
    tableBody.innerHTML = '<tr><td colspan="8" class="px-6 py-4 text-center text-brand-error">Errore nel caricamento dei film</td></tr>';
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

  select.innerHTML = '<option value="">Seleziona regista</option>';
  allRegisti.forEach(regista => {
    const option = document.createElement('option');
    option.value = String(regista.id);
    option.textContent = `${regista.nome} ${regista.cognome}`;
    select.appendChild(option);
  });
}

function populateCategorieCheckboxes() {
  const container = document.getElementById('categorie-checkboxes');
  if (!container) return;

  container.innerHTML = allCategorie.map(cat => `
    <label class="inline-flex items-center gap-1 cursor-pointer">
      <input type="checkbox" name="categoria" value="${escapeHtml(cat.id)}" class="w-4 h-4 rounded border-brand-outline text-brand-gold focus:ring-brand-gold">
      <span class="text-sm text-brand-on-surface">${escapeHtml(cat.nome)}</span>
    </label>
  `).join('');
}

function renderFilms(films) {
  const tableBody = document.getElementById('films-table-body');
  if (!tableBody) return;
  if (!films.length) {
    tableBody.innerHTML = '<tr><td colspan="8" class="px-6 py-4 text-center text-brand-on-surface-variant">Nessun film trovato</td></tr>';
    return;
  }

  tableBody.innerHTML = films.map(film => {
    const categorie = film.categorie || [];
    const categorieBadges = categorie.length
      ? categorie.map(c => `<span class="inline-block bg-brand-surface-container text-brand-on-surface text-xs px-1.5 py-0.5 rounded mr-1">${escapeHtml(c.nome)}</span>`).join('')
      : '<span class="text-brand-on-surface-variant text-xs">-</span>';
    const safeId = escapeHtml(film.id);
    const safeTitle = escapeHtml(film.titolo);
    const safeCover = escapeHtml(getFilmCoverImage(film.copertinaPath));
    const safeDate = escapeHtml(formatDate(film.dataProduzione));
    const safeDirector = escapeHtml(getRegistaName(film));
    const safeDuration = escapeHtml(film.durata || '-');

    return `
      <tr class="row-hover">
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant">${safeId}</td>
        <td class="px-6 py-4 whitespace-nowrap">
          <div class="h-10 w-8 flex-shrink-0 bg-brand-surface-container rounded overflow-hidden">
            <img class="h-full w-full object-cover" src="${safeCover}" alt="${safeTitle}">
          </div>
        </td>
        <td class="px-6 py-4 whitespace-nowrap text-sm font-medium text-brand-on-surface">${safeTitle}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant">${safeDate}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant">${safeDirector}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant">${safeDuration} min</td>
        <td class="px-6 py-4 whitespace-nowrap">${categorieBadges}</td>
        <td class="px-6 py-4 whitespace-nowrap text-sm font-medium">
          <button type="button" data-film-action="edit" data-film-id="${safeId}" class="text-brand-gold hover:text-brand-gold-dark mr-3">
            <i class="fa-solid fa-pencil"></i>
          </button>
          <button type="button" data-film-action="delete" data-film-id="${safeId}" data-film-title="${safeTitle}" class="text-red-600 hover:text-red-900">
            <i class="fa-solid fa-trash"></i>
          </button>
        </td>
      </tr>
    `;
  }).join('');

  if (tableBody.dataset.bound !== 'true') {
    tableBody.addEventListener('click', (event) => {
      const button = event.target.closest('[data-film-action]');
      if (!button || !tableBody.contains(button)) return;

      const id = Number(button.getAttribute('data-film-id'));
      if (!Number.isFinite(id)) return;

      if (button.getAttribute('data-film-action') === 'edit') {
        editFilm(id);
        return;
      }

      if (button.getAttribute('data-film-action') === 'delete') {
        deleteFilm(id, button.getAttribute('data-film-title') || '');
      }
    });

    tableBody.dataset.bound = 'true';
  }
}

function escapeHtml(text) {
  const div = document.createElement('div');
  div.textContent = text;
  return div.innerHTML;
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

  const newReleasesEl = document.getElementById('new-releases');
  if (newReleasesEl) newReleasesEl.textContent = String(upcomingFilmsCount);

  const filmsWithTrailer = films.filter(film => typeof film?.filmatoPath === 'string' && film.filmatoPath.trim().length > 0).length;
  const filmsWithTrailerEl = document.getElementById('films-with-trailer');
  if (filmsWithTrailerEl) filmsWithTrailerEl.textContent = String(filmsWithTrailer);

  const activeCategories = new Set();
  films.forEach(film => {
    const categorie = Array.isArray(film?.categorie) ? film.categorie : [];
    categorie.forEach(categoria => {
      if (categoria?.id != null) {
        activeCategories.add(String(categoria.id));
      }
    });
  });

  const activeCategoriesEl = document.getElementById('active-categories');
  if (activeCategoriesEl) activeCategoriesEl.textContent = String(activeCategories.size);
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
}

function populateCategoriaFilter() {
  const select = document.getElementById('categoria-filter');
  if (!select || !allCategorie.length) return;

  select.innerHTML = '<option value="all">Tutte le Categorie</option>';
  allCategorie.forEach(cat => {
    const option = document.createElement('option');
    option.value = String(cat.id);
    option.textContent = cat.nome;
    select.appendChild(option);
  });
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

function setupFormSubmit() {
    const form = document.getElementById('film-form');
    if (!form) return;

    form.addEventListener('submit', async (e) => {
        e.preventDefault();

        if (isUploading) return;

        const submitBtn = document.querySelector('#film-modal button[form="film-form"]');
        const originalBtnText = submitBtn?.innerHTML;
        const copertinaFile = document.getElementById('copertina-file')?.files[0];
        const copertinaPathInput = document.getElementById('copertina-path');

        try {
            let copertinaPath = copertinaPathInput?.value || '';

            if (copertinaFile) {
                isUploading = true;
                if (submitBtn) {
                    submitBtn.disabled = true;
                    submitBtn.innerHTML = '<i class="fa-solid fa-spinner fa-spin mr-2"></i>Caricamento...';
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
                handleApiError(error);
            }
        } finally {
            isUploading = false;
            if (submitBtn) {
                submitBtn.disabled = false;
                submitBtn.innerHTML = originalBtnText || 'Salva';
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
        
        const copertinaPathInput = document.getElementById('copertina-path');
        if (copertinaPathInput) copertinaPathInput.value = film.copertinaPath || '';
        
        const copertinaFileInput = document.getElementById('copertina-file');
        if (copertinaFileInput) copertinaFileInput.value = '';

        const filmCats = film.categorie || [];
        const filmCatIds = filmCats.map(c => Number(c.id));
        form.querySelectorAll('input[name="categoria"]').forEach(cb => {
          cb.checked = filmCatIds.includes(Number(cb.value));
        });
    } catch (error) {
        handleApiError(error);
    }
}

async function deleteFilm(id, title) {
  openDeleteModal(title, async () => {
    try {
      await API.deleteFilm(id);
      showToast('Film eliminato con successo');
      await loadFilms();
    } catch (error) {
      handleApiError(error);
    }
  });
}

window.goToPage = goToPage;
window.goToFirstPage = goToFirstPage;
window.goToPrevPage = goToPrevPage;
window.goToNextPage = goToNextPage;
window.goToLastPage = goToLastPage;
