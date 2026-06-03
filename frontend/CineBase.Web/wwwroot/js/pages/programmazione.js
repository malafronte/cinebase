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
        this.setLocalCinemaId(null);
        return null;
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

function formatTipoSalaLabel(tipoSala) {
  const normalized = String(tipoSala || '').trim().toUpperCase();
  if (normalized === 'TRED' || normalized === '3D') return '3D';
  if (normalized === 'DUED' || normalized === '2D') return '2D';
  if (normalized === 'ISENSE') return 'ISENSE';
  if (normalized === 'XL') return 'XL';
  return tipoSala || '';
}

function createIcon(className) {
  const icon = document.createElement('i');
  icon.className = className;
  return icon;
}

function setButtonContent(button, iconClass, text) {
  if (!button) return;
  button.replaceChildren(createIcon(iconClass), document.createTextNode(text));
}

function createTextMessageBlock(iconClass, text, containerClass) {
  const wrapper = document.createElement('div');
  wrapper.className = containerClass;

  const icon = createIcon(iconClass);
  const paragraph = document.createElement('p');
  paragraph.textContent = text;

  wrapper.append(icon, paragraph);
  return wrapper;
}

function createTipoSalaBadge(tipoSala) {
  const badge = document.createElement('span');
  badge.className = `tipo-sala-badge ${getTipoSalaClass(tipoSala)}`;
  badge.textContent = formatTipoSalaLabel(tipoSala);
  return badge;
}

function createCinemaTypeBadges(tipologie) {
  const fragment = document.createDocumentFragment();
  tipologie.forEach((tipologia) => {
    const badge = document.createElement('span');
    badge.className = 'inline-block bg-brand-surface-container text-brand-on-surface text-xs px-2 py-0.5 rounded-full';
    badge.textContent = formatTipoSalaLabel(tipologia);
    fragment.appendChild(badge);
  });
  return fragment;
}

function createAvailabilityBadge(film) {
  const wrapper = document.createElement('div');

  if (film.disponibileNelCinemaSelezionato) {
    const prossimoShow = film.prossimoShowNelCinemaSelezionato;
    const nextShowLabel = prossimoShow ? ` - Prossimo: ${formatDateTimeLocal(prossimoShow)}` : '';
    wrapper.className = 'flex items-center gap-1 text-emerald-600 dark:text-emerald-400 text-xs font-medium';
    wrapper.append(createIcon('fa-solid fa-circle-check'), document.createTextNode(`Disponibile${nextShowLabel}`));
    return wrapper;
  }

  if (film.inUscita) {
    const releaseLabel = film.dataRilascio ? ` - ${formatDateOnly(film.dataRilascio)}` : '';
    wrapper.className = 'flex items-center gap-1 text-amber-600 dark:text-amber-400 text-xs font-medium';
    wrapper.append(createIcon('fa-solid fa-clock'), document.createTextNode(`In uscita${releaseLabel}`));
    return wrapper;
  }

  wrapper.className = 'flex items-center gap-1 text-brand-on-surface-variant text-xs';
  wrapper.append(createIcon('fa-solid fa-circle-xmark'), document.createTextNode('Non disponibile in questo cinema'));
  return wrapper;
}

function createFilmCardElement(film, wrapForCarousel = false) {
  const categorie = film.categorie || [];
  const card = document.createElement('div');
  card.className = 'card-elevated overflow-hidden card-hover cursor-pointer group h-full';
  card.dataset.filmCardId = String(film.id ?? '');
  card.dataset.filmCardTitle = film.titolo || 'Film';
  card.setAttribute('role', 'button');
  card.setAttribute('tabindex', '0');

  const imageWrapper = document.createElement('div');
  imageWrapper.className = 'aspect-[2/3] bg-slate-700 relative overflow-hidden';

  const image = document.createElement('img');
  image.src = getCoverImage(film.copertinaPath);
  image.alt = film.titolo || 'Film';
  image.className = 'w-full h-full object-cover group-hover:scale-105 transition-transform duration-300';
  image.loading = 'lazy';
  image.decoding = 'async';
  image.fetchPriority = 'low';
  image.referrerPolicy = 'no-referrer';

  const gradient = document.createElement('div');
  gradient.className = 'absolute inset-0 bg-gradient-to-t from-black/70 via-black/20 to-transparent';

  const badges = document.createElement('div');
  badges.className = 'absolute top-3 left-3 right-3 flex flex-wrap gap-1';
  categorie.slice(0, 3).forEach((categoria) => {
    const badge = document.createElement('span');
    badge.className = 'inline-block bg-brand-surface-container text-brand-on-surface text-xs px-2 py-0.5 rounded-full';
    badge.textContent = categoria.nome || '';
    badges.appendChild(badge);
  });

  const durationWrapper = document.createElement('div');
  durationWrapper.className = 'absolute bottom-3 left-3 right-3';
  const durationBadge = document.createElement('span');
  durationBadge.className = 'bg-brand-gold text-black text-xs font-bold px-2 py-1 rounded-full';
  durationBadge.textContent = `${film.durata || '-'} min`;
  durationWrapper.appendChild(durationBadge);

  imageWrapper.append(image, gradient, badges, durationWrapper);

  const content = document.createElement('div');
  content.className = 'p-4';
  const title = document.createElement('h3');
  title.className = 'text-brand-on-surface font-semibold text-lg mb-2 line-clamp-2';
  title.textContent = film.titolo || 'Film';
  content.append(title, createAvailabilityBadge(film));

  card.append(imageWrapper, content);

  if (!wrapForCarousel) return card;

  const wrapper = document.createElement('div');
  wrapper.className = 'programmazione-carousel-card';
  wrapper.appendChild(card);
  return wrapper;
}

function createShowTimeButton(time, show, showSalaBadge = false) {
  const button = document.createElement('button');
  button.className = 'show-time-btn';
  button.dataset.showId = String(show.showId);
  button.type = 'button';
  button.appendChild(document.createTextNode(time));

  if (showSalaBadge) {
    const badge = document.createElement('span');
    badge.className = 'sala-badge';
    badge.textContent = `Sala ${show.salaNumeroProgressivo}`;
    button.appendChild(badge);
  }

  return button;
}

// State
let currentTab = 'evidenza';
let currentSearch = '';
let currentCategoriaId = '';
let selectedCinemaId = null;
let allCategorie = [];
let allCinemas = [];
let userLocation = null;
let cinemasLoaded = false;
let modalSearchTerm = '';
let currentFilms = [];
const FILMS_PAGE_SIZE = 20;
const CAROUSEL_PAGE_SIZE = 8;
let currentPage = 1;
let currentPagedResult = null;
let isLoadingMoreCarousel = false;

document.addEventListener('DOMContentLoaded', async () => {
  selectedCinemaId = await CinemaManager.syncCinemaPreferito();

  setupTabs();
  setupSearch();
  setupCategoriaFilter();
  setupCinemaModal();
  setupCarouselControls();
  setupLoadMore();

  renderCinemaHeader();

  const geoRestorePromise = restoreUserLocationFromPreference();

  // Prioritize the visible content first.
  const filmsPromise = loadFilms();
  const categoriePromise = loadCategorie().then(populateCategoriaFilter);
  const cinemasPromise = geoRestorePromise
    .then(() => loadCinemas())
    .then(() => {
      cinemasLoaded = true;
      renderCinemaHeader();

      const modal = document.getElementById('cinema-modal');
      if (modal && !modal.classList.contains('hidden')) {
        renderCinemaList(modalSearchTerm);
      }
    });

  await Promise.all([
    filmsPromise,
    categoriePromise,
    cinemasPromise
  ]);

  showLocationButton();
});

function setupTabs() {
  document.querySelectorAll('.tab-btn').forEach(btn => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('.tab-btn').forEach(b => b.classList.remove('active-tab'));
      btn.classList.add('active-tab');
      currentTab = btn.dataset.tab;
      currentPage = 1;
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
      currentPage = 1;
      loadFilms();
    }, 300);
  });
}

function setupCategoriaFilter() {
  const select = document.getElementById('categoria-filter');
  select?.addEventListener('change', (e) => {
    currentCategoriaId = e.target.value;
    currentPage = 1;
    loadFilms();
  });
}

function setupCarouselControls() {
  const prevBtn = document.getElementById('carousel-prev-btn');
  const nextBtn = document.getElementById('carousel-next-btn');

  prevBtn?.addEventListener('click', () => {
    const track = document.getElementById('films-carousel-track');
    if (!track) return;
    const card = track.querySelector('.programmazione-carousel-card');
    const step = card ? card.getBoundingClientRect().width + 24 : 320;
    track.scrollBy({ left: -step, behavior: 'smooth' });
  });

  nextBtn?.addEventListener('click', () => {
    const track = document.getElementById('films-carousel-track');
    if (!track) return;
    const card = track.querySelector('.programmazione-carousel-card');
    const step = card ? card.getBoundingClientRect().width + 24 : 320;
    track.scrollBy({ left: step, behavior: 'smooth' });
  });

  window.addEventListener('resize', () => {
    const track = document.getElementById('films-carousel-track');
    if (track) {
      updateCarouselUI(track, currentFilms.length);
    }
  });
}

function setupLoadMore() {
  const btn = document.getElementById('load-more-btn');
  btn?.addEventListener('click', async () => {
    if (currentTab !== 'tutti') return;
    if (!currentPagedResult?.hasNextPage) return;

    currentPage += 1;
    await loadFilms({ append: true });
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
    if (nameEl) nameEl.textContent = cinemasLoaded ? 'Cinema selezionato' : 'Caricamento cinema...';
    if (detailEl) {
      if (cinemasLoaded) {
        detailEl.classList.add('hidden');
      } else {
        detailEl.textContent = 'Aggiornamento dettagli in corso';
        detailEl.classList.remove('hidden');
      }
    }
    updateNavbarCinemaDisplay(null);
  }
}

function updateNavbarCinemaDisplay(cinemaName) {
  if (typeof window.updateNavbarCinema === 'function') {
    window.updateNavbarCinema(cinemaName);
  }
}

async function loadFilms(options = {}) {
  const grid = document.getElementById('films-grid');
  const emptyState = document.getElementById('empty-state');
  const noCinemaState = document.getElementById('no-cinema-state');
  const filmsHeader = document.getElementById('films-header');
  const loadMore = document.getElementById('films-load-more');
  const carouselControls = document.getElementById('carousel-controls');
  const append = options.append === true;

  if (selectedCinemaId == null) {
    if (grid) grid.classList.add('hidden');
    if (emptyState) emptyState.classList.add('hidden');
    if (noCinemaState) noCinemaState.classList.remove('hidden');
    if (filmsHeader) filmsHeader.classList.add('hidden');
    if (loadMore) loadMore.classList.add('hidden');
    if (carouselControls) carouselControls.classList.add('hidden');
    return;
  }

  if (noCinemaState) noCinemaState.classList.add('hidden');
  if (grid) grid.classList.remove('hidden');
  if (filmsHeader) filmsHeader.classList.remove('hidden');

  if (grid && !append) {
    grid.replaceChildren(createTextMessageBlock(
      'fa-solid fa-spinner fa-spin text-4xl mb-4',
      'Caricamento film...',
      'col-span-full text-center py-16 text-brand-on-surface-variant'
    ));
  }

  try {
    const params = {
      tab: currentTab,
      cinemaId: selectedCinemaId,
      page: currentPage,
      pageSize: currentTab === 'tutti' ? FILMS_PAGE_SIZE : CAROUSEL_PAGE_SIZE
    };
    if (currentSearch) params.search = currentSearch;
    if (currentCategoriaId) params.categoriaId = parseInt(currentCategoriaId, 10);

    const result = await API.getProgrammazioneFilms(params);
    currentPagedResult = result;
    const films = normalizeCollection(result?.items);

    if (append) {
      currentFilms = [...currentFilms, ...films];
    } else {
      currentFilms = films;
    }

    renderFilms(currentFilms);
  } catch (error) {
    handleApiError(error);
    if (grid) {
      grid.replaceChildren(createTextMessageBlock(
        'fa-solid fa-circle-exclamation text-4xl mb-4',
        'Errore nel caricamento dei film',
        'col-span-full text-center py-16 text-brand-error'
      ));
    }
  }
}

function renderFilms(films) {
  const grid = document.getElementById('films-grid');
  const emptyState = document.getElementById('empty-state');
  const titleEl = document.getElementById('films-section-title');
  const carouselControls = document.getElementById('carousel-controls');
  const carouselCounter = document.getElementById('carousel-counter');
  const loadMore = document.getElementById('films-load-more');

  if (!grid) return;

  if (titleEl) {
    titleEl.textContent = currentTab === 'evidenza'
      ? 'Film in evidenza'
      : currentTab === 'uscita'
        ? 'In uscita'
        : 'Tutti i film';
  }

  if (!films.length) {
    grid.replaceChildren();
    if (emptyState) emptyState.classList.remove('hidden');
    if (carouselControls) carouselControls.classList.add('hidden');
    if (loadMore) loadMore.classList.add('hidden');
    return;
  }

  if (emptyState) emptyState.classList.add('hidden');

  if (currentTab === 'tutti') {
    renderFilmsGridWithLoadMore(films, currentPagedResult);
    if (carouselControls) {
      carouselControls.classList.add('hidden');
      carouselControls.classList.remove('flex');
    }
    return;
  }

  renderFilmsCarousel(films);
  if (loadMore) loadMore.classList.add('hidden');
  if (carouselControls) {
    carouselControls.classList.remove('hidden');
    carouselControls.classList.add('flex');
  }
  if (carouselCounter) {
    const visibleCount = Math.min(films.length, getCarouselVisibleEstimate());
    carouselCounter.textContent = `${visibleCount} / ${films.length}`;
  }
}

function renderFilmsGridWithLoadMore(films, pagedResult) {
  const grid = document.getElementById('films-grid');
  const loadMore = document.getElementById('films-load-more');

  grid.className = 'grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-6';
  const fragment = document.createDocumentFragment();
  films.forEach((film) => {
    fragment.appendChild(createFilmCardElement(film));
  });
  grid.replaceChildren(fragment);
  bindFilmCardNavigation(grid);

  if (loadMore) {
    if (pagedResult?.hasNextPage) {
      loadMore.classList.remove('hidden');
    } else {
      loadMore.classList.add('hidden');
    }
  }
}

function renderFilmsCarousel(films) {
  const grid = document.getElementById('films-grid');

  grid.className = 'programmazione-carousel-shell';

  const track = document.createElement('div');
  track.id = 'films-carousel-track';
  track.className = 'programmazione-carousel-track';
  films.forEach((film) => {
    track.appendChild(createFilmCardElement(film, true));
  });

  grid.replaceChildren(track);
  bindFilmCardNavigation(grid);

  const sync = () => updateCarouselUI(track, films.length);
  track.addEventListener('scroll', sync, { passive: true });
  track.addEventListener('scroll', handleCarouselInfiniteLoad, { passive: true });
  requestAnimationFrame(sync);
}

function bindFilmCardNavigation(container) {
  if (!container || container.dataset.filmCardBound === 'true') return;

  const activateCard = (card) => {
    const filmId = Number(card.getAttribute('data-film-card-id'));
    const filmTitle = card.getAttribute('data-film-card-title') || '';
    if (Number.isFinite(filmId)) {
      goToSchedaFilm(filmId, filmTitle);
    }
  };

  container.addEventListener('click', (event) => {
    const card = event.target.closest('[data-film-card-id]');
    if (!card || !container.contains(card)) return;
    activateCard(card);
  });

  container.addEventListener('keydown', (event) => {
    const card = event.target.closest('[data-film-card-id]');
    if (!card || !container.contains(card)) return;
    if (event.key !== 'Enter' && event.key !== ' ') return;
    event.preventDefault();
    activateCard(card);
  });

  container.dataset.filmCardBound = 'true';
}

function getCarouselVisibleEstimate(track) {
  const carouselTrack = track || document.getElementById('films-carousel-track');
  if (!carouselTrack) return 1;
  const card = carouselTrack.querySelector('.programmazione-carousel-card');
  if (!card) return 1;
  const cardWidth = card.getBoundingClientRect().width;
  if (!cardWidth) return 1;
  const style = window.getComputedStyle(carouselTrack);
  const gap = parseFloat(style.columnGap || style.gap || '0') || 0;
  return Math.max(1, Math.floor((carouselTrack.clientWidth + gap) / (cardWidth + gap)));
}

function getCarouselCurrentIndex(track) {
  const card = track.querySelector('.programmazione-carousel-card');
  if (!card) return 0;
  const style = window.getComputedStyle(track);
  const gap = parseFloat(style.columnGap || style.gap || '0') || 0;
  const step = card.getBoundingClientRect().width + gap;
  if (!step) return 0;
  return Math.round(track.scrollLeft / step);
}

function updateCarouselUI(track, totalFilms) {
  const carouselCounter = document.getElementById('carousel-counter');
  const prevBtn = document.getElementById('carousel-prev-btn');
  const nextBtn = document.getElementById('carousel-next-btn');
  const carouselControls = document.getElementById('carousel-controls');

  if (!track || !carouselCounter || !prevBtn || !nextBtn || !carouselControls) return;

  const visibleCount = Math.min(totalFilms, getCarouselVisibleEstimate(track));
  const currentIndex = Math.min(getCarouselCurrentIndex(track), Math.max(0, totalFilms - visibleCount));
  const shownFrom = totalFilms === 0 ? 0 : currentIndex + 1;
  const shownUntil = Math.min(totalFilms, currentIndex + visibleCount);

  carouselCounter.textContent = `${shownFrom}-${shownUntil} / ${totalFilms}`;

  const canScroll = totalFilms > visibleCount;
  if (!canScroll) {
    carouselControls.classList.add('hidden');
    carouselControls.classList.remove('flex');
    return;
  }

  carouselControls.classList.remove('hidden');
  carouselControls.classList.add('flex');

  prevBtn.disabled = track.scrollLeft <= 4;
  nextBtn.disabled = track.scrollLeft + track.clientWidth >= track.scrollWidth - 4;
}

async function handleCarouselInfiniteLoad() {
  if (currentTab === 'tutti') return;
  if (isLoadingMoreCarousel) return;
  if (!currentPagedResult?.hasNextPage) return;

  const track = document.getElementById('films-carousel-track');
  if (!track) return;

  const remaining = track.scrollWidth - (track.scrollLeft + track.clientWidth);
  if (remaining > 240) return;

  isLoadingMoreCarousel = true;
  try {
    currentPage += 1;
    await loadFilms({ append: true });
  } finally {
    isLoadingMoreCarousel = false;
  }
}

function goToSchedaFilm(filmId, filmTitle) {
  const filmPath = window.Routes?.getPath?.(window.Routes.NAMES.FILM_DETAIL, { id: filmId, title: filmTitle }) || `/film/${encodeURIComponent(filmId)}`;
  const url = window.Routes?.appendQuery?.(filmPath, { cinema: selectedCinemaId }) || `${filmPath}${selectedCinemaId ? `?cinema=${encodeURIComponent(selectedCinemaId)}` : ''}`;
  window.location.href = url;
}

function getCoverImage(copertinaPath) {
  if (!copertinaPath) return '/assets/images/defaults/cover-default.jpg';
  return window.CineBaseRuntime?.buildMediaUrl?.(copertinaPath) || copertinaPath;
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
      document.body.classList.add('body-scroll-locked');
      if (!cinemasLoaded) {
        const list = document.getElementById('cinema-list');
        if (list) {
          list.replaceChildren(createTextMessageBlock(
            'fa-solid fa-spinner fa-spin text-2xl mb-2',
            'Caricamento cinema...',
            'text-center py-8 text-brand-on-surface-variant'
          ));
        }
      } else {
        renderCinemaList(modalSearchTerm);
      }
    }
  };

  const closeModal = () => {
    if (modal) {
      modal.classList.add('hidden');
      document.body.classList.remove('body-scroll-locked');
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
      modalSearchTerm = e.target.value.trim();
      if (cinemasLoaded) {
        renderCinemaList(modalSearchTerm);
      }
    }, 200);
  });
}

function showLocationButton() {
  const header = document.querySelector('#cinema-header');
  if (!header) return;

  document.getElementById('geo-sort-control')?.remove();
  updateGeoStatus();

  const btnContainer = document.createElement('div');
  btnContainer.id = 'geo-sort-control';
  btnContainer.className = 'mt-2 text-sm';

  if (userLocation) {
    const status = document.createElement('span');
    status.className = 'text-brand-on-surface-variant inline-flex items-center gap-1';
    status.append(createIcon('fa-solid fa-location-crosshairs text-xs text-brand-gold'), document.createTextNode(' Ordinamento per distanza attivo'));

    const separator = document.createTextNode(' · ');

    const disableButton = document.createElement('button');
    disableButton.id = 'btn-disable-location';
    disableButton.type = 'button';
    disableButton.className = 'text-brand-on-surface-variant hover:underline text-xs';
    disableButton.textContent = 'Disattiva';

    btnContainer.append(status, separator, disableButton);

    header.appendChild(btnContainer);

    disableButton.addEventListener('click', async function () {
      this.disabled = true;
      this.textContent = 'Disattivazione...';
      window.CineBaseGeoPreference?.disable();
      userLocation = null;
      await loadCinemas();
      renderCinemaHeader();

      const modal = document.getElementById('cinema-modal');
      if (modal && !modal.classList.contains('hidden')) {
        renderCinemaList(modalSearchTerm);
      }

      showLocationButton();
    });
    return;
  }

  const useLocationButton = document.createElement('button');
  useLocationButton.id = 'btn-use-location';
  useLocationButton.className = 'text-brand-gold hover:text-brand-gold-light underline cursor-pointer inline-flex items-center gap-1';
  useLocationButton.type = 'button';
  useLocationButton.append(
    createIcon('fa-solid fa-location-crosshairs text-xs'),
    document.createTextNode(' Usa la mia posizione per ordinare i cinema per distanza')
  );

  const separator = document.createTextNode(' · ');

  const infoLink = document.createElement('a');
  infoLink.href = '/privacy#geolocalizzazione';
  infoLink.className = 'text-brand-on-surface-variant hover:underline text-xs';
  infoLink.textContent = 'Info';

  btnContainer.append(useLocationButton, separator, infoLink);

  header.appendChild(btnContainer);

  useLocationButton.addEventListener('click', async function () {
    this.disabled = true;
    setButtonContent(this, 'fa-solid fa-spinner fa-spin text-xs', ' Rilevamento in corso...');

    try {
      userLocation = await getUserLocation();
      window.CineBaseGeoPreference?.enable();
      await loadCinemas();
      cinemasLoaded = true;
      renderCinemaHeader();
      btnContainer.remove();
      showLocationButton();

      const modal = document.getElementById('cinema-modal');
      if (modal && !modal.classList.contains('hidden')) {
        renderCinemaList(modalSearchTerm);
      }
    } catch {
      this.disabled = false;
      setButtonContent(this, 'fa-solid fa-triangle-exclamation text-xs', ' Posizione non disponibile. I cinema sono ordinati per nome.');
    }
  });
}

function updateGeoStatus() {
  const status = document.getElementById('geo-status');
  if (!status) return;
  status.textContent = userLocation
    ? 'Cinema ordinati per distanza dalla tua posizione'
    : 'Ordinamento per distanza disponibile con geolocalizzazione';
}

async function restoreUserLocationFromPreference() {
  const geoPreference = window.CineBaseGeoPreference;
  if (!geoPreference?.isEnabled()) return false;

  const permissionState = await geoPreference.getPermissionState();
  if (permissionState === 'denied') {
    geoPreference.disable();
    return false;
  }
  if (permissionState !== 'granted') return false;

  const cached = geoPreference.getLastLocation();
  if (cached) {
    userLocation = cached;
    return true;
  }
  return false;
}

async function requestUserLocationInBackground() {
  showLocationButton();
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
    list.replaceChildren(createTextMessageBlock(
      'fa-solid fa-film text-3xl mb-2',
      'Nessun cinema trovato',
      'text-center py-8 text-brand-on-surface-variant'
    ));
    return;
  }

  const fragment = document.createDocumentFragment();

  cinemas.forEach((cinema) => {
    const isSelected = Number(cinema.id) === Number(selectedCinemaId);
    const distance = cinema.distanzaKm != null ? `${cinema.distanzaKm.toFixed(1)} km` : '';
    const tipologie = (cinema.tipologieSalePresenti || []).slice(0, 4);

    const button = document.createElement('button');
    button.type = 'button';
    button.dataset.selectCinema = String(cinema.id ?? '');
    button.className = `w-full text-left p-4 rounded-xl border transition-colors ${isSelected
      ? 'border-brand-gold bg-brand-surface-container-high'
      : 'border-brand-outline-variant/20 hover:border-brand-gold/50 hover:bg-brand-surface-container-low'
    }`;

    const content = document.createElement('div');
    content.className = 'flex items-start justify-between gap-3';

    const info = document.createElement('div');
    info.className = 'flex-1 min-w-0';

    const titleRow = document.createElement('div');
    titleRow.className = 'flex items-center gap-2 mb-1';
    const title = document.createElement('h3');
    title.className = 'font-semibold text-brand-on-surface truncate';
    title.textContent = cinema.nome || 'Cinema';
    titleRow.appendChild(title);
    if (isSelected) {
      titleRow.appendChild(createIcon('fa-solid fa-circle-check text-brand-gold'));
    }

    const location = document.createElement('p');
    location.className = 'text-sm text-brand-on-surface-variant';
    location.textContent = `${cinema.citta || ''}${cinema.indirizzo ? ` - ${cinema.indirizzo}` : ''}`;

    info.append(titleRow, location);

    if (distance) {
      const distanceElement = document.createElement('p');
      distanceElement.className = 'text-xs text-brand-on-surface-variant mt-1';
      distanceElement.append(createIcon('fa-solid fa-location-dot mr-1'), document.createTextNode(distance));
      info.appendChild(distanceElement);
    }

    if (tipologie.length) {
      const badgeContainer = document.createElement('div');
      badgeContainer.className = 'flex flex-wrap gap-1 mt-2';
      badgeContainer.appendChild(createCinemaTypeBadges(tipologie));
      info.appendChild(badgeContainer);
    }

    content.appendChild(info);
    button.appendChild(content);
    fragment.appendChild(button);
  });

  list.replaceChildren(fragment);

  if (list.dataset.bound !== 'true') {
    list.addEventListener('click', (event) => {
      const button = event.target.closest('[data-select-cinema]');
      if (!button || !list.contains(button)) return;

      const cinemaId = Number(button.getAttribute('data-select-cinema'));
      if (Number.isFinite(cinemaId)) {
        selectCinema(cinemaId);
      }
    });

    list.dataset.bound = 'true';
  }
}

function selectCinema(cinemaId) {
  CinemaManager.setCinema(cinemaId);
  selectedCinemaId = cinemaId;

  const modal = document.getElementById('cinema-modal');
  if (modal) {
    modal.classList.add('hidden');
    document.body.classList.remove('body-scroll-locked');
  }

  renderCinemaHeader();
  loadFilms();
}

async function getUserLocation() {
  if (!navigator.geolocation) {
    throw new Error('Geolocation not available');
  }

  let timeout = 20000;
  try {
    const permission = await navigator.permissions?.query({ name: 'geolocation' });
    if (!permission || permission.state === 'prompt') {
      timeout = 30000;
    }
  } catch {
    timeout = 30000;
  }

  return new Promise((resolve, reject) => {
    navigator.geolocation.getCurrentPosition(
      (position) => {
        window.CineBaseGeoPreference?.setLastLocation(position.coords.latitude, position.coords.longitude);
        resolve({
          lat: position.coords.latitude,
          lng: position.coords.longitude
        });
      },
      () => {
        reject(new Error('Geolocation permission denied'));
      },
      { enableHighAccuracy: false, timeout, maximumAge: 300000 }
    );
  });
}

function formatDateTimeLocal(dateTimeStr) {
  if (!dateTimeStr) return '';
  const d = parseUtcDateTime(dateTimeStr);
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
