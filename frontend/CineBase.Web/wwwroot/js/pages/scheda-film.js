// Scheda Film Page JavaScript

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
        // ignore errors
      }
    }

    window.dispatchEvent(new CustomEvent('cinema:changed', {
      detail: { cinemaId }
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

function createTextMessageBlock(iconClass, text, containerClass = 'text-center py-8 text-brand-on-surface-variant') {
  const wrapper = document.createElement('div');
  wrapper.className = containerClass;

  const icon = createIcon(iconClass);
  icon.classList.add('mb-2');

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

function localDateKey(date) {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function cinemaIdsEqual(a, b) {
  if (a == null && b == null) return true;
  if (a == null || b == null) return false;
  return Number(a) === Number(b);
}

// State
let filmId = null;
let selectedCinemaId = null;
let filmData = null;
let allCinemas = [];
let userLocation = null;
let dateRail = null;
let showCalendar = [];
let cinemasLoaded = false;
let modalSearchTerm = '';
let trailerEmbedUrl = null;
let trailerSourceUrl = null;
let loadFilmRequestId = 0;

document.addEventListener('DOMContentLoaded', async () => {
  const params = new URLSearchParams(window.location.search);
  const routeParams = window.Routes?.getParams?.(window.location.pathname)?.params || {};
  filmId = routeParams.id;
  const cinemaParam = params.get('cinema');

  if (!filmId) {
    window.SEO?.setNoindex?.();
    showError('ID film non specificato');
    return;
  }

  selectedCinemaId = cinemaParam ? parseInt(cinemaParam, 10) : await CinemaManager.syncCinemaPreferito();

  setupStaticActions();
  setupCinemaModal();

  const geoRestorePromise = restoreUserLocationFromPreference();
  const filmPromise = loadFilm();
  const cinemasPromise = geoRestorePromise
    .then(() => loadCinemas())
    .then(() => {
      cinemasLoaded = true;
      renderCinemaInfo();
    });

  await Promise.all([filmPromise, cinemasPromise]);
  showLocationButton();
});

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

async function loadFilm() {
  const requestId = ++loadFilmRequestId;
  showLoading();

  try {
    const payload = await API.getFilmScheda(filmId, selectedCinemaId);

    if (requestId !== loadFilmRequestId) {
      return;
    }

    filmData = payload;

    if (!filmData) {
      showError('Film non trovato');
      return;
    }

    renderFilm();
    setupDateRail();
    renderShows();
  } catch (error) {
    if (requestId !== loadFilmRequestId) {
      return;
    }

    console.error('Errore caricamento film:', error);
    showError(error.message || 'Errore nel caricamento della scheda film');
  }
}

function renderFilm() {
  hideLoading();

  document.getElementById('seo-film-preface')?.classList.add('hidden');

  const content = document.getElementById('film-content');
  if (content) content.classList.remove('hidden');

  // Cover
  const cover = document.getElementById('film-cover');
  if (cover) {
    cover.loading = 'eager';
    cover.decoding = 'async';
    cover.fetchPriority = 'high';
    cover.referrerPolicy = 'no-referrer';
    cover.src = getCoverImage(filmData.copertinaPath);
    cover.alt = filmData.titolo;
  }

  // Title
  const title = document.getElementById('film-title');
  if (title) title.textContent = filmData.titolo;

  updateFilmSeo();

  // Duration
  const duration = document.getElementById('film-duration');
  if (duration) {
    const span = duration.querySelector('span');
    if (span) span.textContent = `${filmData.durata || '-'} min`;
  }

  // Release date
  const release = document.getElementById('film-release');
  if (release && filmData.dataRilascio) {
    release.classList.remove('hidden');
    const span = release.querySelector('span');
    if (span) span.textContent = formatDateOnly(filmData.dataRilascio);
  }

  // Categories
  const categories = document.getElementById('film-categories');
  if (categories) {
    const cats = filmData.categorie || [];
    const fragment = document.createDocumentFragment();
    cats.forEach((category) => {
      const badge = document.createElement('span');
      badge.className = 'inline-block bg-brand-surface-container text-brand-on-surface text-xs px-2 py-0.5 rounded-full';
      badge.textContent = category.nome || '';
      fragment.appendChild(badge);
    });
    categories.replaceChildren(fragment);
  }

  // Director
  const director = document.getElementById('film-director');
  if (director) {
    const nome = filmData.registaNome || '';
    const cognome = filmData.registaCognome || '';
    if (nome || cognome) {
      director.classList.remove('hidden');
      const p = director.querySelector('p.font-medium');
      if (p) p.textContent = `${nome} ${cognome}`.trim();
    }
  }

  // Cast
  const cast = document.getElementById('film-cast');
  if (cast && filmData.castList && filmData.castList.length) {
    cast.classList.remove('hidden');
    const p = cast.querySelector('p.text-sm');
    if (p) p.textContent = filmData.castList.join(', ');
  }

  // Description
  const description = document.getElementById('film-description');
  if (description && filmData.descrizioneLunga) {
    const text = filmData.descrizioneLunga;
    description.classList.remove('hidden');
    const collapsed = document.getElementById('description-collapsed');
    const expanded = document.getElementById('description-expanded');
    const toggle = document.getElementById('toggle-description');
    if (collapsed) collapsed.textContent = text;
    if (expanded) expanded.textContent = text;
    if (toggle && collapsed && collapsed.scrollHeight > collapsed.clientHeight) {
      toggle.classList.remove('hidden');
      setElementHandler(toggle, 'click', () => {
        const isExpanded = !expanded.classList.contains('hidden');
        if (isExpanded) {
          collapsed.classList.remove('hidden');
          expanded.classList.add('hidden');
          toggle.textContent = 'Continua a leggere...';
        } else {
          collapsed.classList.add('hidden');
          expanded.classList.remove('hidden');
          toggle.textContent = 'Mostra meno';
        }
      });
    }
  }

  renderTrailer();

  // Go to shows button
  const goToShowsBtn = document.getElementById('go-to-shows-btn');
  if (goToShowsBtn) {
    goToShowsBtn.type = 'button';
    setElementHandler(goToShowsBtn, 'click', () => {
      var target = document.getElementById('shows-section');
      if (!target || target.classList.contains('hidden')) {
        target = document.getElementById('no-shows-state');
      }
      if (!target || target.classList.contains('hidden')) {
        target = document.getElementById('no-cinema-warning');
      }
      if (!target || target.classList.contains('hidden')) {
        target = document.getElementById('date-rail-container');
      }
      if (target && !target.classList.contains('hidden')) {
        target.scrollIntoView({ behavior: 'smooth' });
      }
    });
  }

  // Cinema info
  renderCinemaInfo();

  // Store show calendar
  showCalendar = filmData.showCalendar || [];
}

function renderTrailer() {
  const trailerSection = document.getElementById('film-trailer');
  const trailerButton = document.getElementById('film-trailer-button');
  const trailerPlayer = document.getElementById('film-trailer-player');
  const trailerFrame = document.getElementById('film-trailer-iframe');
  const trailerClose = document.getElementById('film-trailer-close');

  trailerSourceUrl = typeof filmData?.filmatoPath === 'string' ? filmData.filmatoPath.trim() : null;
  trailerEmbedUrl = getTrailerEmbedUrl(trailerSourceUrl);

  if (!trailerPlayer || !trailerFrame || !trailerSection || !trailerButton || !trailerClose) {
    return;
  }

  trailerPlayer.classList.add('hidden');
  trailerFrame.classList.add('hidden');
  trailerFrame.removeAttribute('src');

  if (!trailerSourceUrl) {
    trailerSection.classList.add('hidden');
    return;
  }

  trailerSection.classList.remove('hidden');
  setButtonIconText(
    trailerButton,
    trailerEmbedUrl ? 'fa-solid fa-play mr-1' : 'fa-solid fa-arrow-up-right-from-square mr-1',
    trailerEmbedUrl ? 'Guarda trailer' : 'Apri trailer'
  );

  setElementHandler(trailerButton, 'click', () => {
    if (!trailerSourceUrl) return;

    if (!trailerEmbedUrl) {
      window.open(trailerSourceUrl, '_blank', 'noopener,noreferrer');
      return;
    }

    trailerFrame.src = trailerEmbedUrl;
    trailerFrame.classList.remove('hidden');
    trailerPlayer.classList.remove('hidden');
    trailerPlayer.scrollIntoView({ behavior: 'smooth', block: 'start' });
  });

  setElementHandler(trailerClose, 'click', () => {
    trailerFrame.removeAttribute('src');
    trailerFrame.classList.add('hidden');
    trailerPlayer.classList.add('hidden');
  });
}

function setButtonIconText(button, iconClass, text) {
  if (!button) return;
  button.replaceChildren();
  const icon = document.createElement('i');
  icon.className = iconClass;
  button.append(icon, document.createTextNode(text));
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

function setupStaticActions() {
  const backButton = document.getElementById('back-button');
  backButton?.addEventListener('click', () => {
    window.history.back();
  });
}

function updateFilmSeo() {
  if (!window.SEO || !filmData) return;

  const resolvedFilmId = filmData.id || filmId;
  const canonicalPath = window.Routes?.getPath?.(window.Routes.NAMES.FILM_DETAIL, {
    id: resolvedFilmId,
    title: filmData.titolo
  }) || `/film/${encodeURIComponent(resolvedFilmId)}`;
  const categoryLabel = (filmData.categorie || []).map(c => c.nome).filter(Boolean).slice(0, 3).join(', ');
  const directorLabel = [filmData.registaNome, filmData.registaCognome].filter(Boolean).join(' ').trim();
  const summaryParts = [];

  if (categoryLabel) summaryParts.push(categoryLabel);
  if (filmData.durata) summaryParts.push(`${filmData.durata} min`);
  if (directorLabel) summaryParts.push(`regia di ${directorLabel}`);

  let description = `Consulta trama, cast e spettacoli di ${filmData.titolo} su CineBase.`;
  if (filmData.descrizioneLunga) {
    description = truncateSeoText(filmData.descrizioneLunga, 155);
  } else if (summaryParts.length) {
    description = `Scopri ${filmData.titolo} su CineBase: ${summaryParts.join(' · ')}.`;
  }

  window.SEO.update({
    title: `${filmData.titolo} | Trama, orari e spettacoli | CineBase`,
    description,
    canonicalPath,
    imagePath: getCoverImage(filmData.copertinaPath),
    robots: resolvedFilmId ? 'index,follow' : 'noindex,nofollow',
    ogType: 'video.movie',
    structuredData: buildFilmStructuredData(canonicalPath, description)
  });
}

function buildFilmStructuredData(canonicalPath, description) {
  if (!filmData) return null;

  const directorName = [filmData.registaNome, filmData.registaCognome].filter(Boolean).join(' ').trim();
  const genres = (filmData.categorie || []).map(c => c.nome).filter(Boolean);

  return {
    '@context': 'https://schema.org',
    '@type': 'Movie',
    name: filmData.titolo,
    description,
    url: window.SEO?.toAbsoluteUrl?.(canonicalPath) || new URL(canonicalPath, window.location.origin).toString(),
    image: getCoverImage(filmData.copertinaPath),
    duration: filmData.durata ? `PT${filmData.durata}M` : undefined,
    datePublished: filmData.dataRilascio || undefined,
    director: directorName ? {
      '@type': 'Person',
      name: directorName
    } : undefined,
    genre: genres.length ? genres : undefined
  };
}

function truncateSeoText(text, maxLength) {
  const normalized = String(text || '').replace(/\s+/g, ' ').trim();
  if (normalized.length <= maxLength) return normalized;
  return normalized.slice(0, maxLength - 1).trimEnd() + '…';
}

function getTrailerEmbedUrl(url) {
  if (!url) return null;

  try {
    const parsed = new URL(url);
    const host = parsed.hostname.toLowerCase();

    if (host === 'youtu.be') {
      const videoId = parsed.pathname.replace(/^\//, '').trim();
      return videoId ? `https://www.youtube-nocookie.com/embed/${encodeURIComponent(videoId)}?rel=0` : null;
    }

    if (host === 'youtube.com' || host === 'www.youtube.com' || host === 'm.youtube.com') {
      const watchId = parsed.searchParams.get('v');
      if (watchId) {
        return `https://www.youtube-nocookie.com/embed/${encodeURIComponent(watchId)}?rel=0`;
      }

      const shortsMatch = parsed.pathname.match(/^\/shorts\/([^/?#]+)/i);
      if (shortsMatch?.[1]) {
        return `https://www.youtube-nocookie.com/embed/${encodeURIComponent(shortsMatch[1])}?rel=0`;
      }

      const embedMatch = parsed.pathname.match(/^\/embed\/([^/?#]+)/i);
      if (embedMatch?.[1]) {
        return `https://www.youtube-nocookie.com/embed/${encodeURIComponent(embedMatch[1])}?rel=0`;
      }
    }

    if (host === 'vimeo.com' || host === 'www.vimeo.com') {
      const videoId = parsed.pathname.replace(/^\//, '').trim();
      return videoId ? `https://player.vimeo.com/video/${encodeURIComponent(videoId)}` : null;
    }
  } catch {
    return null;
  }

  return null;
}

function renderCinemaInfo() {
  const cinemaInfo = document.getElementById('cinema-info');
  const noCinemaWarning = document.getElementById('no-cinema-warning');
  const dateRailContainer = document.getElementById('date-rail-container');

  if (selectedCinemaId == null) {
    if (cinemaInfo) cinemaInfo.classList.add('hidden');
    if (noCinemaWarning) noCinemaWarning.classList.remove('hidden');
    if (dateRailContainer) dateRailContainer.classList.add('hidden');
    return;
  }

  if (noCinemaWarning) noCinemaWarning.classList.add('hidden');
  if (cinemaInfo) cinemaInfo.classList.remove('hidden');
  if (dateRailContainer) dateRailContainer.classList.remove('hidden');

  const cinema = allCinemas.find(c => Number(c.id) === Number(selectedCinemaId)) || filmData.cinemaSelezionato;
  if (cinema) {
    const nameEl = document.getElementById('cinema-name');
    const detailEl = document.getElementById('cinema-detail');
    if (nameEl) nameEl.textContent = cinema.nome;
    if (detailEl) detailEl.textContent = `${cinema.citta}${cinema.indirizzo ? ` - ${cinema.indirizzo}` : ''}`;
  }
}

function setupDateRail() {
  const container = document.getElementById('date-rail-container');
  if (!container) return;

  // Calculate how many days of shows we have
  let days = 14;
  if (showCalendar.length > 0) {
    const firstDate = new Date(showCalendar[0].data + 'T00:00:00');
    const lastDate = new Date(showCalendar[showCalendar.length - 1].data + 'T00:00:00');
    const span = Math.ceil((lastDate - firstDate) / (1000 * 60 * 60 * 24)) + 1;
    days = Math.max(span, 7);
  }

  dateRail = DateRail.create('date-rail-container', {
    days: Math.min(days, 30),
    onDateSelected: () => {
      renderShows();
    }
  });
}

function renderShows() {
  const showsSection = document.getElementById('shows-section');
  const noShowsState = document.getElementById('no-shows-state');
  const container = document.getElementById('shows-container');

  if (!container || selectedCinemaId == null) {
    if (showsSection) showsSection.classList.add('hidden');
    if (noShowsState) noShowsState.classList.add('hidden');
    return;
  }

  const selectedDate = dateRail?.getSelectedDate();
  if (!selectedDate) {
    if (showsSection) showsSection.classList.add('hidden');
    if (noShowsState) noShowsState.classList.add('hidden');
    return;
  }

  const selectedKey = localDateKey(selectedDate);

  // Match backend DateOnly string directly (backend returns "YYYY-MM-DD" as local date)
  const dayGroup = showCalendar.find(g => g.data === selectedKey);

  if (!dayGroup || !dayGroup.gruppiPerTipoSala || dayGroup.gruppiPerTipoSala.length === 0) {
    if (showsSection) showsSection.classList.add('hidden');
    if (noShowsState) noShowsState.classList.remove('hidden');
    return;
  }

  if (noShowsState) noShowsState.classList.add('hidden');
  if (showsSection) showsSection.classList.remove('hidden');

  const tipoSalaOrder = ['2D', '3D', 'ISENSE', 'XL'];
  const gruppiOrdinati = [...dayGroup.gruppiPerTipoSala].sort((a, b) => {
    const idxA = tipoSalaOrder.indexOf(a.tipoSala);
    const idxB = tipoSalaOrder.indexOf(b.tipoSala);
    return (idxA === -1 ? 999 : idxA) - (idxB === -1 ? 999 : idxB);
  });

  const fragment = document.createDocumentFragment();

  gruppiOrdinati.forEach(gruppo => {
    const tipoSala = gruppo.tipoSala;
    const shows = gruppo.shows || [];

    if (shows.length === 0) return;

    // Group by local time, aggregate sala badges for same-time shows
    const timeGroups = {};
    shows.forEach(show => {
      const time = formatLocalTime(show.startAtUtc);
      if (!timeGroups[time]) {
        timeGroups[time] = [];
      }
      timeGroups[time].push(show);
    });

    const block = document.createElement('div');
    block.className = 'mb-6';

    const header = document.createElement('div');
    header.className = 'tipo-sala-header';
    header.appendChild(createTipoSalaBadge(tipoSala));

    const buttonContainer = document.createElement('div');
    buttonContainer.className = 'flex flex-wrap gap-2';

    Object.keys(timeGroups).sort().forEach(time => {
      const showsAtTime = timeGroups[time];

      if (showsAtTime.length === 1) {
        const show = showsAtTime[0];
        buttonContainer.appendChild(renderTimeButton(time, show));
      } else {
        showsAtTime.forEach(show => {
          buttonContainer.appendChild(renderTimeButton(time, show, true));
        });
      }
    });

    block.append(header, buttonContainer);
    fragment.appendChild(block);
  });

  container.replaceChildren(fragment);

  container.querySelectorAll('.show-time-btn').forEach(btn => {
    btn.addEventListener('click', () => {
      const showId = btn.dataset.showId;
      handleShowClick(parseInt(showId, 10));
    });
  });
}

function renderTimeButton(time, show, showSalaBadge = false) {
  const button = document.createElement('button');
  button.className = 'show-time-btn';
  button.dataset.showId = String(show.showId);
  button.type = 'button';
  button.appendChild(document.createTextNode(time));

  if (show.isPast) {
    button.disabled = true;
    button.classList.add('show-time-btn--past');
    button.title = 'Spettacolo già iniziato';
  }

  if (showSalaBadge) {
    const badge = document.createElement('span');
    badge.className = 'sala-badge';
    badge.textContent = `Sala ${show.salaNumeroProgressivo}`;
    button.appendChild(badge);
  }

  return button;
}

function handleShowClick(showId) {
  const auth = getAuthSafe();
  const targetUrl = window.Routes?.getPath?.(window.Routes.NAMES.PRENOTAZIONE_POSTI, { showId }) || `/prenotazione/posti/${encodeURIComponent(showId)}`;
  if (auth && auth.isLoggedIn()) {
    window.location.href = targetUrl;
  } else {
    if (auth?.redirectToLogin) {
      auth.redirectToLogin(targetUrl);
    } else {
      const loginPath = window.Routes?.getPath?.(window.Routes.NAMES.ACCEDI) || '/accedi';
      window.location.href = `${loginPath}?redirect=${encodeURIComponent(targetUrl)}`;
    }
  }
}

function getTipoSalaClass(tipoSala) {
  const normalized = (tipoSala || '').toUpperCase();
  if (normalized === 'TRED' || normalized === '3D') return 'tipo-sala-badge-3d';
  if (normalized === 'ISENSE') return 'tipo-sala-badge-isense';
  if (normalized === 'XL') return 'tipo-sala-badge-xl';
  return 'tipo-sala-badge-2d';
}

// Cinema Modal
function setupCinemaModal() {
  const modal = document.getElementById('cinema-modal');
  const closeBtn = document.getElementById('cinema-modal-close');
  const ctaBtn = document.getElementById('select-cinema-cta');
  const searchInput = document.getElementById('cinema-search-input');

  const openModal = () => {
    if (modal) {
      modal.classList.remove('hidden');
      document.body.classList.add('body-scroll-locked');
      if (!cinemasLoaded) {
        const list = document.getElementById('cinema-list');
        if (list) {
          list.replaceChildren(createTextMessageBlock('fa-solid fa-spinner fa-spin text-2xl', 'Caricamento cinema...'));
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

  window.addEventListener('cinema:changed', (e) => {
    const nextCinemaId = e.detail?.cinemaId ?? null;
    if (cinemaIdsEqual(nextCinemaId, selectedCinemaId)) {
      return;
    }

    selectedCinemaId = nextCinemaId;
    renderCinemaInfo();
    loadFilm();
  });
}

function showLocationButton() {
  const cinemaInfo = document.getElementById('cinema-info');
  if (!cinemaInfo) return;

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

    cinemaInfo.appendChild(btnContainer);

    disableButton.addEventListener('click', async function () {
      this.disabled = true;
      this.textContent = 'Disattivazione...';
      window.CineBaseGeoPreference?.disable();
      userLocation = null;
      await loadCinemas();
      renderCinemaInfo();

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

  cinemaInfo.appendChild(btnContainer);

  useLocationButton.addEventListener('click', async function () {
    this.disabled = true;
    setButtonContent(this, 'fa-solid fa-spinner fa-spin text-xs', ' Rilevamento in corso...');

    try {
      userLocation = await getUserLocation();
      window.CineBaseGeoPreference?.enable();
      await loadCinemas();
      cinemasLoaded = true;
      renderCinemaInfo();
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
    list.replaceChildren(createTextMessageBlock('fa-solid fa-film text-3xl', 'Nessun cinema trovato'));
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
  const modal = document.getElementById('cinema-modal');
  if (modal) {
    modal.classList.add('hidden');
    document.body.classList.remove('body-scroll-locked');
  }

  if (cinemaIdsEqual(cinemaId, selectedCinemaId)) {
    return;
  }

  selectedCinemaId = cinemaId;
  renderCinemaInfo();
  loadFilm();
  CinemaManager.setCinema(cinemaId);
}

// Utilities
function showLoading() {
  const loading = document.getElementById('loading-state');
  const error = document.getElementById('error-state');
  const content = document.getElementById('film-content');
  if (loading) loading.classList.remove('hidden');
  if (error) error.classList.add('hidden');
  if (content) content.classList.add('hidden');
}

function hideLoading() {
  const loading = document.getElementById('loading-state');
  if (loading) loading.classList.add('hidden');
}

function showError(message) {
  const loading = document.getElementById('loading-state');
  const error = document.getElementById('error-state');
  const content = document.getElementById('film-content');
  const msgEl = document.getElementById('error-message');
  if (loading) loading.classList.add('hidden');
  if (error) error.classList.remove('hidden');
  if (content) content.classList.add('hidden');
  if (msgEl) msgEl.textContent = message;
}

function getCoverImage(copertinaPath) {
  if (!copertinaPath) return '/assets/images/defaults/cover-default.jpg';
  return window.CineBaseRuntime?.buildMediaUrl?.(copertinaPath) || copertinaPath;
}

function formatLocalTime(dateTimeStr) {
  if (!dateTimeStr) return '';
  const d = parseUtcDateTime(dateTimeStr);
  const hours = String(d.getHours()).padStart(2, '0');
  const minutes = String(d.getMinutes()).padStart(2, '0');
  return `${hours}:${minutes}`;
}

function formatDateOnly(dateStr) {
  if (!dateStr) return '';
  if (typeof dateStr === 'string' && dateStr.includes('-')) {
    const parts = dateStr.split('-');
    return `${parts[2]}/${parts[1]}/${parts[0]}`;
  }
  return dateStr;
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

window.selectCinema = selectCinema;
