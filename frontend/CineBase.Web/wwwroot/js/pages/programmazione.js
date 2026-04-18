// Programmazione Page JavaScript - Film-centric v2

const CinemaManager = {
  STORAGE_KEY: 'cb_selected_cinema',

  getLocalCinemaId() {
    const val = localStorage.getItem(this.STORAGE_KEY);
    return val ? parseInt(val, 10) : null;
  },

  setLocalCinemaId(cinemaId) {
    if (cinemaId == null) {
      localStorage.removeItem(this.STORAGE_KEY);
    } else {
      localStorage.setItem(this.STORAGE_KEY, String(cinemaId));
    }
  },

  async syncCinemaPreferito() {
    const auth = getAuthSafe();
    if (!auth || !auth.isLoggedIn()) {
      return this.getLocalCinemaId();
    }

    try {
      const result = await API.getCinemaPreferito();
      const backendCinemaId = result?.cinemaId ? parseInt(result.cinemaId, 10) : null;
      const localCinemaId = this.getLocalCinemaId();

      if (backendCinemaId != null) {
        if (localCinemaId !== backendCinemaId) {
          this.setLocalCinemaId(backendCinemaId);
        }
        return backendCinemaId;
      }

      if (localCinemaId != null) {
        try {
          await API.setCinemaPreferito(localCinemaId);
        } catch {
          // ignore sync errors
        }
        return localCinemaId;
      }

      return null;
    } catch {
      return this.getLocalCinemaId();
    }
  },

  async setCinema(cinemaId) {
    this.setLocalCinemaId(cinemaId);

    const auth = getAuthSafe();
    if (auth && auth.isLoggedIn()) {
      try {
        await API.setCinemaPreferito(cinemaId);
      } catch {
        // ignore errors, localStorage is still updated
      }
    }

    const cinema = allCinemas.find(c => Number(c.id) === Number(cinemaId));
    window.dispatchEvent(new CustomEvent('cinema:changed', {
      detail: { cinemaId, cinemaName: cinema?.nome || null }
    }));
  }
};

function getAuthSafe() {
  return typeof window !== 'undefined' && window.Auth ? window.Auth : null;
}

function normalizeCollection(data) {
  if (Array.isArray(data)) return data;
  if (Array.isArray(data?.$values)) return data.$values;
  if (Array.isArray(data?.items)) return data.items;
  return [];
}

// State
let currentTab = 'evidenza';
let currentSearch = '';
let currentCategoriaId = '';
let selectedCinemaId = null;
let allCategorie = [];
let allCinemas = [];
let userLocation = null;

document.addEventListener('DOMContentLoaded', async () => {
  selectedCinemaId = await CinemaManager.syncCinemaPreferito();

  try {
    userLocation = await getUserLocation();
  } catch {
    // geolocation not available
  }

  setupTabs();
  setupSearch();
  setupCategoriaFilter();
  setupCinemaModal();

  await Promise.all([
    loadCategorie(),
    loadCinemas()
  ]);

  populateCategoriaFilter();
  renderCinemaHeader();
  await loadFilms();
});

function setupTabs() {
  document.querySelectorAll('.tab-btn').forEach(btn => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('.tab-btn').forEach(b => b.classList.remove('active-tab'));
      btn.classList.add('active-tab');
      currentTab = btn.dataset.tab;
      loadFilms();
    });
  });
}

function setupSearch() {
  const input = document.getElementById('search-input');
  let debounceTimer;
  input?.addEventListener('input', (e) => {
    clearTimeout(debounceTimer);
    debounceTimer = setTimeout(() => {
      currentSearch = e.target.value.trim();
      loadFilms();
    }, 300);
  });
}

function setupCategoriaFilter() {
  const select = document.getElementById('categoria-filter');
  select?.addEventListener('change', (e) => {
    currentCategoriaId = e.target.value;
    loadFilms();
  });
}

async function loadCategorie() {
  try {
    allCategorie = normalizeCollection(await API.getCategorie());
  } catch (error) {
    console.error('Errore caricamento categorie:', error);
  }
}

function populateCategoriaFilter() {
  const select = document.getElementById('categoria-filter');
  if (!select || !allCategorie.length) return;

  allCategorie.forEach(cat => {
    const option = document.createElement('option');
    option.value = String(cat.id);
    option.textContent = cat.nome;
    select.appendChild(option);
  });
}

async function loadCinemas() {
  try {
    const params = {};
    if (userLocation) {
      params.lat = userLocation.lat;
      params.lng = userLocation.lng;
    }
    allCinemas = normalizeCollection(await API.getProgrammazioneCinemas(params));
  } catch (error) {
    console.error('Errore caricamento cinema:', error);
  }
}

function renderCinemaHeader() {
  const nameEl = document.getElementById('selected-cinema-name');
  const detailEl = document.getElementById('selected-cinema-detail');
  const noCinemaState = document.getElementById('no-cinema-state');
  const filmsGrid = document.getElementById('films-grid');
  const emptyState = document.getElementById('empty-state');

  if (selectedCinemaId == null) {
    if (nameEl) nameEl.textContent = 'Nessun cinema selezionato';
    if (detailEl) detailEl.classList.add('hidden');
    if (noCinemaState) noCinemaState.classList.remove('hidden');
    if (filmsGrid) filmsGrid.classList.add('hidden');
    if (emptyState) emptyState.classList.add('hidden');
    updateNavbarCinemaDisplay(null);
    return;
  }

  if (noCinemaState) noCinemaState.classList.add('hidden');
  if (filmsGrid) filmsGrid.classList.remove('hidden');

  const cinema = allCinemas.find(c => Number(c.id) === Number(selectedCinemaId));
  if (cinema) {
    if (nameEl) nameEl.textContent = cinema.nome;
    if (detailEl) {
      detailEl.textContent = `${cinema.citta} - ${cinema.indirizzo}`;
      detailEl.classList.remove('hidden');
    }
    updateNavbarCinemaDisplay(cinema.nome);
  } else {
    if (nameEl) nameEl.textContent = 'Cinema selezionato';
    if (detailEl) detailEl.classList.add('hidden');
    updateNavbarCinemaDisplay(null);
  }
}

function updateNavbarCinemaDisplay(cinemaName) {
  if (typeof window.updateNavbarCinema === 'function') {
    window.updateNavbarCinema(cinemaName);
  }
}

async function loadFilms() {
  const grid = document.getElementById('films-grid');
  const emptyState = document.getElementById('empty-state');
  const noCinemaState = document.getElementById('no-cinema-state');

  if (selectedCinemaId == null) {
    if (grid) grid.classList.add('hidden');
    if (emptyState) emptyState.classList.add('hidden');
    if (noCinemaState) noCinemaState.classList.remove('hidden');
    return;
  }

  if (noCinemaState) noCinemaState.classList.add('hidden');
  if (grid) grid.classList.remove('hidden');

  if (grid) {
    grid.innerHTML = `
      <div class="col-span-full text-center py-16 text-brand-on-surface-variant">
        <i class="fa-solid fa-spinner fa-spin text-4xl mb-4"></i>
        <p>Caricamento film...</p>
      </div>
    `;
  }

  try {
    const params = {
      tab: currentTab,
      cinemaId: selectedCinemaId
    };
    if (currentSearch) params.search = currentSearch;
    if (currentCategoriaId) params.categoriaId = parseInt(currentCategoriaId, 10);

    const films = normalizeCollection(await API.getProgrammazioneFilms(params));
    renderFilms(films);
  } catch (error) {
    handleApiError(error);
    if (grid) {
      grid.innerHTML = `
        <div class="col-span-full text-center py-16 text-brand-error">
          <i class="fa-solid fa-circle-exclamation text-4xl mb-4"></i>
          <p>Errore nel caricamento dei film</p>
        </div>
      `;
    }
  }
}

function renderFilms(films) {
  const grid = document.getElementById('films-grid');
  const emptyState = document.getElementById('empty-state');

  if (!grid) return;

  if (!films.length) {
    grid.innerHTML = '';
    if (emptyState) emptyState.classList.remove('hidden');
    return;
  }

  if (emptyState) emptyState.classList.add('hidden');

  grid.innerHTML = films.map(film => {
    const categorie = film.categorie || [];
    const categorieBadges = categorie.slice(0, 3).map(c =>
      `<span class="inline-block bg-brand-surface-container text-brand-on-surface text-xs px-2 py-0.5 rounded-full">${c.nome}</span>`
    ).join('');

    let availabilityBadge;
    if (film.disponibileNelCinemaSelezionato) {
      const prossimoShow = film.prossimoShowNelCinemaSelezionato;
      availabilityBadge = `
        <div class="flex items-center gap-1 text-emerald-600 dark:text-emerald-400 text-xs font-medium">
          <i class="fa-solid fa-circle-check"></i>
          <span>Disponibile${prossimoShow ? ` - Prossimo: ${formatDateTimeLocal(prossimoShow)}` : ''}</span>
        </div>
      `;
    } else if (film.inUscita) {
      availabilityBadge = `
        <div class="flex items-center gap-1 text-amber-600 dark:text-amber-400 text-xs font-medium">
          <i class="fa-solid fa-clock"></i>
          <span>In uscita${film.dataRilascio ? ` - ${formatDateOnly(film.dataRilascio)}` : ''}</span>
        </div>
      `;
    } else {
      availabilityBadge = `
        <div class="flex items-center gap-1 text-brand-on-surface-variant text-xs">
          <i class="fa-solid fa-circle-xmark"></i>
          <span>Non disponibile in questo cinema</span>
        </div>
      `;
    }

    return `
    <div class="card-elevated overflow-hidden card-hover cursor-pointer group" onclick="goToSchedaFilm(${film.id})">
      <div class="aspect-[2/3] bg-slate-700 relative overflow-hidden">
        <img src="${getCoverImage(film.copertinaPath)}"
              alt="${film.titolo}"
              class="w-full h-full object-cover group-hover:scale-105 transition-transform duration-300"
              loading="lazy">
        <div class="absolute inset-0 bg-gradient-to-t from-black/70 via-black/20 to-transparent"></div>
        <div class="absolute top-3 left-3 right-3 flex flex-wrap gap-1">
          ${categorieBadges}
        </div>
        <div class="absolute bottom-3 left-3 right-3">
          <span class="bg-brand-gold text-black text-xs font-bold px-2 py-1 rounded-full">${film.durata || '-'} min</span>
        </div>
      </div>
      <div class="p-4">
        <h3 class="text-brand-on-surface font-semibold text-lg mb-2 line-clamp-2">${film.titolo}</h3>
        ${availabilityBadge}
      </div>
    </div>
  `;
  }).join('');
}

function goToSchedaFilm(filmId) {
  const url = `/scheda-film.html?id=${filmId}${selectedCinemaId ? `&cinema=${selectedCinemaId}` : ''}`;
  window.location.href = url;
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

// Cinema Modal
function setupCinemaModal() {
  const modal = document.getElementById('cinema-modal');
  const closeBtn = document.getElementById('cinema-modal-close');
  const changeBtn = document.getElementById('change-cinema-btn');
  const ctaBtn = document.getElementById('select-cinema-cta');
  const searchInput = document.getElementById('cinema-search-input');

  const openModal = () => {
    if (modal) {
      modal.classList.remove('hidden');
      document.body.style.overflow = 'hidden';
      renderCinemaList();
    }
  };

  const closeModal = () => {
    if (modal) {
      modal.classList.add('hidden');
      document.body.style.overflow = '';
    }
  };

  changeBtn?.addEventListener('click', openModal);
  ctaBtn?.addEventListener('click', openModal);
  closeBtn?.addEventListener('click', closeModal);

  modal?.addEventListener('click', (e) => {
    if (e.target === modal) closeModal();
  });

  document.addEventListener('keydown', (e) => {
    if (e.key === 'Escape' && modal && !modal.classList.contains('hidden')) {
      closeModal();
    }
  });

  let debounceTimer;
  searchInput?.addEventListener('input', (e) => {
    clearTimeout(debounceTimer);
    debounceTimer = setTimeout(() => {
      renderCinemaList(e.target.value.trim());
    }, 200);
  });
}

function renderCinemaList(search = '') {
  const list = document.getElementById('cinema-list');
  if (!list) return;

  let cinemas = [...allCinemas];

  if (search) {
    const s = search.toLowerCase();
    cinemas = cinemas.filter(c =>
      (c.nome && c.nome.toLowerCase().includes(s)) ||
      (c.citta && c.citta.toLowerCase().includes(s)) ||
      (c.indirizzo && c.indirizzo.toLowerCase().includes(s))
    );
  }

  if (!cinemas.length) {
    list.innerHTML = `
      <div class="text-center py-8 text-brand-on-surface-variant">
        <i class="fa-solid fa-film text-3xl mb-2"></i>
        <p>Nessun cinema trovato</p>
      </div>
    `;
    return;
  }

  list.innerHTML = cinemas.map(cinema => {
    const isSelected = Number(cinema.id) === Number(selectedCinemaId);
    const distance = cinema.distanzaKm != null ? `${cinema.distanzaKm.toFixed(1)} km` : '';
    const tipologie = (cinema.tipologieSalePresenti || []).slice(0, 4).map(t =>
      `<span class="inline-block bg-brand-surface-container text-brand-on-surface text-xs px-2 py-0.5 rounded-full">${t}</span>`
    ).join('');

    return `
    <button onclick="selectCinema(${cinema.id})"
      class="w-full text-left p-4 rounded-xl border transition-colors ${isSelected
        ? 'border-brand-gold bg-brand-surface-container-high'
        : 'border-brand-outline-variant/20 hover:border-brand-gold/50 hover:bg-brand-surface-container-low'
      }">
      <div class="flex items-start justify-between gap-3">
        <div class="flex-1 min-w-0">
          <div class="flex items-center gap-2 mb-1">
            <h3 class="font-semibold text-brand-on-surface truncate">${cinema.nome}</h3>
            ${isSelected ? '<i class="fa-solid fa-circle-check text-brand-gold"></i>' : ''}
          </div>
          <p class="text-sm text-brand-on-surface-variant">${cinema.citta}${cinema.indirizzo ? ` - ${cinema.indirizzo}` : ''}</p>
          ${distance ? `<p class="text-xs text-brand-on-surface-variant mt-1"><i class="fa-solid fa-location-dot mr-1"></i>${distance}</p>` : ''}
          ${tipologie ? `<div class="flex flex-wrap gap-1 mt-2">${tipologie}</div>` : ''}
        </div>
      </div>
    </button>
  `;
  }).join('');
}

function selectCinema(cinemaId) {
  CinemaManager.setCinema(cinemaId);
  selectedCinemaId = cinemaId;

  const modal = document.getElementById('cinema-modal');
  if (modal) {
    modal.classList.add('hidden');
    document.body.style.overflow = '';
  }

  renderCinemaHeader();
  loadFilms();
}

function getUserLocation() {
  return new Promise((resolve, reject) => {
    if (!navigator.geolocation) {
      reject(new Error('Geolocation not available'));
      return;
    }

    navigator.geolocation.getCurrentPosition(
      (position) => {
        resolve({
          lat: position.coords.latitude,
          lng: position.coords.longitude
        });
      },
      () => {
        reject(new Error('Geolocation permission denied'));
      },
      { enableHighAccuracy: false, timeout: 5000, maximumAge: 300000 }
    );
  });
}

function formatDateTimeLocal(dateTimeStr) {
  if (!dateTimeStr) return '';
  const d = new Date(dateTimeStr);
  const day = String(d.getDate()).padStart(2, '0');
  const month = String(d.getMonth() + 1).padStart(2, '0');
  const hours = String(d.getHours()).padStart(2, '0');
  const minutes = String(d.getMinutes()).padStart(2, '0');
  return `${day}/${month} ${hours}:${minutes}`;
}

function formatDateOnly(dateStr) {
  if (!dateStr) return '';
  if (typeof dateStr === 'string' && dateStr.includes('-')) {
    const parts = dateStr.split('-');
    return `${parts[2]}/${parts[1]}/${parts[0]}`;
  }
  return dateStr;
}

// Expose functions to window
window.goToSchedaFilm = goToSchedaFilm;
window.selectCinema = selectCinema;

// Update navbar when cinema changes
window.addEventListener('cinema:changed', (e) => {
  selectedCinemaId = e.detail?.cinemaId ?? selectedCinemaId;
  renderCinemaHeader();
});
