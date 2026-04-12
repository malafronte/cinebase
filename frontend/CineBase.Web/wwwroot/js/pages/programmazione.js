// Programmazione Page JavaScript
let allProiezioni = [];
let allCinemas = [];
let allFilms = [];
let allCategorie = [];
let currentFilters = {
  citta: '',
  categoria: '',
  data: '',
  orario: ''
};

document.addEventListener('DOMContentLoaded', async () => {
  setupFilters();
  await Promise.all([
    loadProiezioni(),
    loadCinemas(),
    loadFilms(),
    loadCategorie()
  ]);
  populateFilters();
  applyFiltersAndRender();
});

function normalizeCollection(data) {
  if (Array.isArray(data)) return data;
  if (Array.isArray(data?.$values)) return data.$values;
  if (Array.isArray(data?.items)) return data.items;
  return [];
}

async function loadProiezioni() {
  try {
    allProiezioni = normalizeCollection(await API.getProiezioni());
  } catch (error) {
    handleApiError(error);
    showError('Errore nel caricamento delle proiezioni');
  }
}

async function loadCinemas() {
  try {
    allCinemas = normalizeCollection(await API.getCinemas());
  } catch (error) {
    console.error('Errore caricamento cinema:', error);
  }
}

async function loadFilms() {
  try {
    const firstPageResponse = await API.getFilms({ page: 1, pageSize: 100 });
    const firstPage = normalizePaged(firstPageResponse);

    const items = [...firstPage.items];
    for (let page = 2; page <= firstPage.totalPages; page++) {
      const pageResponse = await API.getFilms({ page, pageSize: 100 });
      const pageData = normalizePaged(pageResponse);
      items.push(...pageData.items);
    }

    allFilms = items;
  } catch (error) {
    console.error('Errore caricamento film:', error);
  }
}

function normalizePaged(data) {
  if (Array.isArray(data) || Array.isArray(data?.$values)) {
    const items = normalizeCollection(data);
    return { items, totalPages: 1 };
  }

  const items = normalizeCollection(data?.items ?? data?.Items ?? []);
  const totalPages = Number(data?.totalPages ?? data?.TotalPages ?? 1);

  return {
    items,
    totalPages: Number.isFinite(totalPages) && totalPages > 0 ? totalPages : 1
  };
}

async function loadCategorie() {
  try {
    allCategorie = normalizeCollection(await API.getCategorie());
  } catch (error) {
    console.error('Errore caricamento categorie:', error);
  }
}

function populateFilters() {
  const cittaSelect = document.getElementById('filter-citta');
  if (cittaSelect && allCinemas.length) {
    const cittaSet = new Set(allCinemas.map(c => c.citta).filter(Boolean));
    cittaSet.forEach(citta => {
      const option = document.createElement('option');
      option.value = citta;
      option.textContent = citta;
      cittaSelect.appendChild(option);
    });
  }

  const categoriaSelect = document.getElementById('filter-categoria');
  if (categoriaSelect && allCategorie.length) {
    allCategorie.forEach(cat => {
      const option = document.createElement('option');
      option.value = String(cat.id);
      option.textContent = cat.nome;
      categoriaSelect.appendChild(option);
    });
  }
}

function setupFilters() {
  const cittaSelect = document.getElementById('filter-citta');
  const categoriaSelect = document.getElementById('filter-categoria');
  const dataInput = document.getElementById('filter-data');
  const orarioSelect = document.getElementById('filter-orario');
  const resetBtn = document.getElementById('reset-filters');

  cittaSelect?.addEventListener('change', (e) => {
    currentFilters.citta = e.target.value;
    applyFiltersAndRender();
  });

  categoriaSelect?.addEventListener('change', (e) => {
    currentFilters.categoria = e.target.value;
    applyFiltersAndRender();
  });

  dataInput?.addEventListener('change', (e) => {
    currentFilters.data = e.target.value;
    applyFiltersAndRender();
  });

  orarioSelect?.addEventListener('change', (e) => {
    currentFilters.orario = e.target.value;
    applyFiltersAndRender();
  });

  resetBtn?.addEventListener('click', () => {
    currentFilters = { citta: '', categoria: '', data: '', orario: '' };
    if (cittaSelect) cittaSelect.value = '';
    if (categoriaSelect) categoriaSelect.value = '';
    if (dataInput) dataInput.value = '';
    if (orarioSelect) orarioSelect.value = '';
    applyFiltersAndRender();
  });
}

function applyFiltersAndRender() {
  let filtered = [...allProiezioni];

  if (currentFilters.citta) {
    filtered = filtered.filter(p => {
      const cinema = allCinemas.find(c => Number(c.id) === Number(p.cinemaId));
      return cinema && cinema.citta === currentFilters.citta;
    });
  }

  if (currentFilters.categoria) {
    filtered = filtered.filter(p => {
      const film = allFilms.find(f => Number(f.id) === Number(p.filmId));
      if (!film || !film.categorie) return false;
      return film.categorie.some(c => Number(c.id) === Number(currentFilters.categoria));
    });
  }

  if (currentFilters.data) {
    const filterDate = new Date(currentFilters.data).toDateString();
    filtered = filtered.filter(p => {
      const proiezDate = new Date(p.data).toDateString();
      return proiezDate === filterDate;
    });
  }

  if (currentFilters.orario) {
    filtered = filtered.filter(p => {
      if (!p.ora) return false;
      const normalizedTime = formatTime(p.ora);
      const hour = parseInt(normalizedTime.split(':')[0], 10);
      if (Number.isNaN(hour)) return false;
      if (currentFilters.orario === 'mattina') return hour < 12;
      if (currentFilters.orario === 'pomeriggio') return hour >= 12 && hour < 18;
      if (currentFilters.orario === 'sera') return hour >= 18;
      return true;
    });
  }

  renderProiezioni(filtered);
}

function renderProiezioni(proiezioni) {
  const grid = document.getElementById('proiezioni-grid');
  const emptyState = document.getElementById('empty-state');

  if (!grid) return;

  if (!proiezioni.length) {
    grid.innerHTML = '';
    if (emptyState) emptyState.classList.remove('hidden');
    return;
  }

  if (emptyState) emptyState.classList.add('hidden');

  grid.innerHTML = proiezioni.map(proiezione => {
    const film = allFilms.find(f => Number(f.id) === Number(proiezione.filmId));
    const cinema = allCinemas.find(c => Number(c.id) === Number(proiezione.cinemaId));

    if (!film || !cinema) return '';

    const categorie = film.categorie || [];
    const categorieBadges = categorie.map(c =>
      `<span class="inline-block bg-brand-surface-container text-brand-on-surface text-xs px-2 py-0.5 rounded">${c.nome}</span>`
    ).join('');

    const isLoggedIn = Auth?.isLoggedIn?.() || false;
    const prenotaBtn = isLoggedIn
      ? `<button onclick="handlePrenota(${proiezione.id})" class="btn-gold text-sm">
           <i class="fa-solid fa-ticket mr-1"></i>Prenota
         </button>`
      : `<a href="/login.html?redirect=${encodeURIComponent('/profilo.html?prenota=' + proiezione.id)}" class="btn-outline-brand text-sm">
           <i class="fa-solid fa-right-to-bracket mr-1"></i>Accedi per prenotare
         </a>`;

    return `
    <div class="card-elevated overflow-hidden">
      <div class="aspect-[2/3] bg-slate-700 relative overflow-hidden">
        <img src="${getCoverImage(film.copertinaPath)}"
              alt="${film.titolo}"
              class="w-full h-full object-cover">
        <div class="absolute inset-0 bg-gradient-to-t from-black/60 via-transparent to-transparent"></div>
        <div class="absolute top-3 left-3 right-3 flex flex-wrap gap-1">
          ${categorieBadges}
        </div>
        <div class="absolute bottom-3 left-3 right-3">
          <span class="bg-brand-gold text-xs font-bold px-2 py-1 rounded">${film.durata || '-'} min</span>
        </div>
      </div>
      <div class="p-4">
        <h3 class="text-brand-on-surface font-semibold text-lg mb-1 truncate">${film.titolo}</h3>
        <p class="text-brand-on-surface-variant text-sm mb-1">
          <i class="fa-solid fa-location-dot mr-1"></i>${cinema.nome} - ${cinema.citta}
        </p>
        <p class="text-brand-on-surface-variant text-sm mb-3">
          <i class="fa-regular fa-calendar mr-1"></i>${formatDate(proiezione.data)} alle ${formatTime(proiezione.ora)}
        </p>
        <div class="flex justify-between items-center">
          ${prenotaBtn}
        </div>
      </div>
    </div>
  `;
  }).join('');

  if (!grid.innerHTML.trim()) {
    if (emptyState) emptyState.classList.remove('hidden');
  }
}

function handlePrenota(proiezioneId) {
  window.location.href = `/profilo.html?prenota=${proiezioneId}`;
}

function getCoverImage(copertinaPath) {
  if (!copertinaPath) return '/assets/images/defaults/cover-default.jpg';
  if (copertinaPath.startsWith('/media/')) {
    return `http://localhost:5000${copertinaPath}`;
  }
  if (!copertinaPath.includes('/') && !copertinaPath.startsWith('http')) {
    return `http://localhost:5000/media/${copertinaPath}`;
  }
  if (copertinaPath.startsWith('http')) {
    return copertinaPath;
  }
  return '/assets/images/defaults/cover-default.jpg';
}

function showError(message) {
  const grid = document.getElementById('proiezioni-grid');
  if (grid) {
    grid.innerHTML = `
      <div class="col-span-full text-center py-12 text-brand-error">
        <i class="fa-solid fa-circle-exclamation text-4xl mb-4"></i>
        <p>${message}</p>
      </div>
    `;
  }
}

window.handlePrenota = handlePrenota;
