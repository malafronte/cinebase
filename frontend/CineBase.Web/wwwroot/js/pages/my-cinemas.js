// My Cinemas Page JavaScript

function getAuthSafe() {
  return typeof window !== 'undefined' && window.Auth ? window.Auth : null;
}

function normalizeCollection(data) {
  if (Array.isArray(data)) return data;
  if (Array.isArray(data?.$values)) return data.$values;
  if (Array.isArray(data?.items)) return data.items;
  return [];
}

const SELECTED_CINEMA_STORAGE_KEY = 'cb_selected_cinema';

function formatTipoSalaLabel(tipoSala) {
  const normalized = String(tipoSala || '').trim().toUpperCase();
  if (normalized === 'TRED' || normalized === '3D') return '3D';
  if (normalized === 'DUED' || normalized === '2D') return '2D';
  if (normalized === 'ISENSE') return 'ISENSE';
  if (normalized === 'XL') return 'XL';
  return tipoSala || '';
}

function localDateKey(date) {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function escapeHtml(value) {
  return String(value == null ? '' : value)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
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

function createTipoSalaBadge(tipoSala) {
  const badge = document.createElement('span');
  badge.className = `tipo-sala-badge ${getTipoSalaClass(tipoSala)}`;
  badge.textContent = formatTipoSalaLabel(tipoSala);
  return badge;
}

function getTipoSalaClass(tipoSala) {
  const normalized = (tipoSala || '').toUpperCase();
  if (normalized === 'TRED' || normalized === '3D') return 'tipo-sala-badge-3d';
  if (normalized === 'ISENSE') return 'tipo-sala-badge-isense';
  if (normalized === 'XL') return 'tipo-sala-badge-xl';
  return 'tipo-sala-badge-2d';
}

// State
let cinemaId = null;
let allCinemas = [];
let scheduleData = null;
let dateRail = null;
let userLocation = null;
let preferredCinemaId = null;

document.addEventListener('DOMContentLoaded', async () => {
  const routeParams = window.Routes?.getParams?.(window.location.pathname)?.params || {};
  cinemaId = routeParams.id;

  setupStaticActions();

  if (cinemaId) {
    await loadCinemaDetail();
  } else {
    const geoPromise = restoreUserLocationFromPreference();
    await loadCinemaList();
    const geoRestored = await geoPromise;
    if (geoRestored) {
      await loadCinemaList();
    }
  }

  showLocationButton();
});

// Cinema List View
async function loadCinemaList() {
  showLoading();

  try {
    const cinemaParams = userLocation
      ? { lat: userLocation.lat, lng: userLocation.lng }
      : {};
    const [cinemas] = await Promise.all([
      API.getMyCinemas(cinemaParams),
      loadPreferredCinema()
    ]);
    allCinemas = normalizeCollection(cinemas);

    hideLoading();
    const listView = document.getElementById('cinema-list-view');
    if (listView) listView.classList.remove('hidden');

    renderCinemaList();
    updateCinemaListStructuredData();
  } catch (error) {
    console.error('Errore caricamento cinema:', error);
    showError(error.message || 'Errore nel caricamento dei cinema');
  }
}

function renderCinemaList() {
  const grid = document.getElementById('cinemas-grid');
  const noState = document.getElementById('no-cinemas-state');
  const searchWrapper = document.getElementById('cinema-search-wrapper');

  if (!grid) return;

  // Mostra/nasconde il filtro in base ai dati
  if (searchWrapper) {
    if (allCinemas.length > 0) {
      searchWrapper.classList.remove('hidden');
    } else {
      searchWrapper.classList.add('hidden');
    }
  }

  const searchInput = document.getElementById('cinema-search-input');
  const searchTerm = searchInput ? searchInput.value.trim().toLowerCase() : '';

  let cinemasToRender = allCinemas;
  if (searchTerm) {
    cinemasToRender = allCinemas.filter((cinema) => {
      const nome = (cinema.nome || '').toLowerCase();
      const citta = (cinema.citta || '').toLowerCase();
      const indirizzo = (cinema.indirizzo || '').toLowerCase();
      return nome.includes(searchTerm) || citta.includes(searchTerm) || indirizzo.includes(searchTerm);
    });
  }

  if (!cinemasToRender.length) {
    grid.replaceChildren();
    if (noState) {
      noState.classList.remove('hidden');
      const msg = noState.querySelector('p');
      if (msg) {
        msg.textContent = searchTerm
          ? 'Nessun cinema corrisponde alla ricerca'
          : 'Al momento non ci sono cinema nella rete';
      }
    }
    return;
  }

  if (noState) noState.classList.add('hidden');

  const fragment = document.createDocumentFragment();

  cinemasToRender.forEach((cinema) => {
    const isPreferred = Number(cinema.id) === Number(preferredCinemaId);
    const tipologie = cinema.tipologieSalePresenti || [];
    const distance = cinema.distanzaKm != null ? `${cinema.distanzaKm.toFixed(1)} km` : '';

    const card = document.createElement('div');
    card.className = 'card-elevated p-5 card-hover cursor-pointer group flex flex-col';
    card.dataset.openCinemaDetail = String(cinema.id ?? '');
    card.dataset.cinemaName = cinema.nome || 'Cinema';

    const header = document.createElement('div');
    header.className = 'flex items-start gap-3 mb-3';
    header.appendChild(createIcon('fa-solid fa-film text-brand-gold text-xl mt-1'));

    const info = document.createElement('div');
    info.className = 'flex-1 min-w-0';

    const title = document.createElement('h3');
    title.className = 'font-semibold text-lg text-brand-on-surface group-hover:text-brand-gold transition-colors truncate';
    title.textContent = cinema.nome || 'Cinema';

    const location = document.createElement('p');
    location.className = 'text-sm text-brand-on-surface-variant';
    location.append(
      createIcon('fa-solid fa-location-dot mr-1'),
      document.createTextNode(`${cinema.citta || ''}${cinema.indirizzo ? ` - ${cinema.indirizzo}` : ''}`)
    );

    info.append(title, location);

    if (distance) {
      const distanceElement = document.createElement('p');
      distanceElement.className = 'text-xs text-brand-on-surface-variant mt-1';
      distanceElement.append(
        createIcon('fa-solid fa-location-crosshairs mr-1'),
        document.createTextNode(distance)
      );
      info.appendChild(distanceElement);
    }

    header.appendChild(info);
    card.appendChild(header);

    if (tipologie.length) {
      const tipologieWrapper = document.createElement('div');
      tipologieWrapper.className = 'flex flex-wrap gap-1 mt-3 pt-3 border-t border-brand-outline-variant/20';
      tipologieWrapper.appendChild(createCinemaTypeBadges(tipologie));
      card.appendChild(tipologieWrapper);
    }

    const footer = document.createElement('div');
    footer.className = 'mt-auto pt-4 flex justify-end';

    if (isPreferred) {
      const preferredBadge = document.createElement('span');
      preferredBadge.className = 'inline-flex items-center gap-1 px-3 py-1.5 rounded-full text-xs font-semibold bg-emerald-500/15 text-emerald-500';
      preferredBadge.append(createIcon('fa-solid fa-star text-[10px]'), document.createTextNode('Preferito'));
      footer.appendChild(preferredBadge);
    } else {
      const preferredButton = document.createElement('button');
      preferredButton.type = 'button';
      preferredButton.dataset.setPreferredCinema = String(cinema.id ?? '');
      preferredButton.className = 'btn-gold-sm text-xs';
      preferredButton.append(createIcon('fa-solid fa-star mr-1'), document.createTextNode('Imposta preferito'));
      footer.appendChild(preferredButton);
    }

    card.appendChild(footer);
    fragment.appendChild(card);
  });

  grid.replaceChildren(fragment);

  if (grid.dataset.bound !== 'true') {
    grid.addEventListener('click', (event) => {
      const preferredButton = event.target.closest('[data-set-preferred-cinema]');
      if (preferredButton && grid.contains(preferredButton)) {
        event.stopPropagation();
        const cinemaId = Number(preferredButton.getAttribute('data-set-preferred-cinema'));
        if (Number.isFinite(cinemaId)) {
          setPreferredCinema(cinemaId);
        }
        return;
      }

      const card = event.target.closest('[data-open-cinema-detail]');
      if (!card || !grid.contains(card)) return;

      const cinemaId = Number(card.getAttribute('data-open-cinema-detail'));
      const cinemaName = card.getAttribute('data-cinema-name') || '';
      if (Number.isFinite(cinemaId)) {
        goToCinemaDetail(cinemaId, cinemaName);
      }
    });

    grid.dataset.bound = 'true';
  }
}

function goToCinemaList() {
  window.location.href = window.Routes?.getPath?.(window.Routes.NAMES.CINEMA_LIST) || '/cinema';
}

function setupStaticActions() {
  const backButton = document.getElementById('back-button');
  backButton?.addEventListener('click', () => {
    window.history.back();
  });

  const cinemaListButton = document.getElementById('back-to-cinema-list');
  cinemaListButton?.addEventListener('click', () => {
    goToCinemaList();
  });

  const searchInput = document.getElementById('cinema-search-input');
  if (searchInput) {
    let debounceTimer;
    searchInput.addEventListener('input', () => {
      clearTimeout(debounceTimer);
      debounceTimer = setTimeout(() => {
        renderCinemaList();
      }, 200);
    });
  }
}

function goToCinemaDetail(id, cinemaName) {
  const resolvedCinemaName = cinemaName || allCinemas.find(c => Number(c.id) === Number(id))?.nome || '';
  window.location.href = window.Routes?.getPath?.(window.Routes.NAMES.CINEMA_DETAIL, { id, name: resolvedCinemaName }) || `/cinema/${encodeURIComponent(id)}`;
}

// Cinema Detail View
async function loadCinemaDetail() {
  showLoading();

  try {
    const [cinemas] = await Promise.all([
      API.getMyCinemas(),
      loadPreferredCinema()
    ]);
    allCinemas = normalizeCollection(cinemas);

    const today = new Date();
    today.setHours(0, 0, 0, 0);
    const dateStr = localDateKey(today);
    scheduleData = await API.getCinemaSchedule(parseInt(cinemaId, 10), dateStr);

    if (!scheduleData) {
      showError('Cinema non trovato');
      return;
    }

    hideLoading();
    const detailView = document.getElementById('cinema-detail-view');
    if (detailView) detailView.classList.remove('hidden');

    renderCinemaDetail();
    setupDateRail();
    renderSchedule();
  } catch (error) {
    console.error('Errore caricamento dettaglio cinema:', error);
    showError(error.message || 'Errore nel caricamento del cinema');
  }
}

function renderCinemaDetail() {
  const cinema = scheduleData.cinema;
  if (!cinema) return;

  document.getElementById('seo-cinema-preface')?.classList.add('hidden');

  const nameEl = document.getElementById('cinema-name');
  if (nameEl) nameEl.textContent = cinema.nome;

  const addressEl = document.getElementById('cinema-address');
  if (addressEl) {
    const span = addressEl.querySelector('span');
    if (span) span.textContent = `${cinema.citta}${cinema.indirizzo ? ` - ${cinema.indirizzo}` : ''}`;
  }

  const cinemaFromList = allCinemas.find(c => Number(c.id) === Number(cinema.id));
  const tipologie = cinemaFromList?.tipologieSalePresenti || [];

  const tipologieEl = document.getElementById('cinema-tipologie');
  if (tipologieEl) {
    tipologieEl.replaceChildren(createCinemaTypeBadges(tipologie));
  }

  updatePreferredCinemaButton(cinema.id);
  updateCinemaSeo(cinema);
}

function updateCinemaSeo(cinema) {
  if (!window.SEO || !cinema) return;

  const canonicalPath = window.Routes?.getPath?.(window.Routes.NAMES.CINEMA_DETAIL, {
    id: cinema.id,
    name: cinema.nome
  }) || `/cinema/${encodeURIComponent(cinema.id)}`;
  const detailParts = [cinema.citta, cinema.indirizzo].filter(Boolean);
  let description = `Consulta programmazione, sale e servizi del cinema ${cinema.nome} su CineBase.`;

  if (detailParts.length) {
    description = `Scopri orari, sale e programmazione di ${cinema.nome} a ${detailParts.join(', ')} con la rete CineBase.`;
  }

  const filmsCount = Array.isArray(scheduleData?.films) ? scheduleData.films.length : 0;
  if (filmsCount > 0) {
    description = `Scopri ${filmsCount} film in programmazione al ${cinema.nome}${detailParts.length ? ` a ${detailParts.join(', ')}` : ''} con la rete CineBase.`;
  }

  window.SEO.update({
    title: `${cinema.nome} | Programmazione e sale | CineBase`,
    description,
    canonicalPath,
    robots: 'index,follow',
    structuredData: buildCinemaStructuredData(cinema, canonicalPath, description)
  });
}

function updateCinemaListStructuredData() {
  if (!window.SEO) return;

  const items = allCinemas
    .filter(cinema => cinema && cinema.id)
    .slice(0, 25)
    .map((cinema, index) => ({
      '@type': 'ListItem',
      position: index + 1,
      name: cinema.nome,
      url: window.SEO?.toAbsoluteUrl?.(
        window.Routes?.getPath?.(window.Routes.NAMES.CINEMA_DETAIL, { id: cinema.id, name: cinema.nome }) || `/cinema/${encodeURIComponent(cinema.id)}`
      ) || new URL(
        window.Routes?.getPath?.(window.Routes.NAMES.CINEMA_DETAIL, { id: cinema.id, name: cinema.nome }) || `/cinema/${encodeURIComponent(cinema.id)}`,
        window.location.origin
      ).toString()
    }));

  window.SEO.update({
    structuredData: {
      '@context': 'https://schema.org',
      '@type': 'CollectionPage',
      name: 'Cinema CineBase | Sale, servizi e programmazione',
      description: 'Esplora i cinema della rete CineBase, confronta città, servizi e accesso alla programmazione aggiornata.',
      url: window.SEO?.toAbsoluteUrl?.('/cinema') || new URL('/cinema', window.location.origin).toString(),
      mainEntity: items.length ? {
        '@type': 'ItemList',
        itemListElement: items
      } : undefined
    }
  });
}

function buildCinemaStructuredData(cinema, canonicalPath, description) {
  return {
    '@context': 'https://schema.org',
    '@type': 'MovieTheater',
    name: cinema.nome,
    description,
    url: window.SEO?.toAbsoluteUrl?.(canonicalPath) || new URL(canonicalPath, window.location.origin).toString(),
    address: {
      '@type': 'PostalAddress',
      streetAddress: cinema.indirizzo || undefined,
      addressLocality: cinema.citta || undefined,
      addressCountry: 'IT'
    }
  };
}

function getLocalPreferredCinemaId() {
  const value = localStorage.getItem(SELECTED_CINEMA_STORAGE_KEY);
  const parsed = value ? parseInt(value, 10) : null;
  return Number.isFinite(parsed) ? parsed : null;
}

function setLocalPreferredCinemaId(id) {
  if (id == null) {
    localStorage.removeItem(SELECTED_CINEMA_STORAGE_KEY);
  } else {
    localStorage.setItem(SELECTED_CINEMA_STORAGE_KEY, String(id));
  }
}

async function loadPreferredCinema() {
  preferredCinemaId = getLocalPreferredCinemaId();

  const auth = getAuthSafe();
  if (!auth || !auth.isLoggedIn()) return preferredCinemaId;

  try {
    const result = await API.getCinemaPreferito();
    const backendCinemaId = result?.cinemaId ? parseInt(result.cinemaId, 10) : null;
    if (Number.isFinite(backendCinemaId)) {
      preferredCinemaId = backendCinemaId;
      setLocalPreferredCinemaId(backendCinemaId);
    } else {
      preferredCinemaId = null;
      setLocalPreferredCinemaId(null);
    }
  } catch {
    // Keep the local selection if the profile endpoint is temporarily unavailable.
  }

  return preferredCinemaId;
}

function updatePreferredCinemaButton(id) {
  const btn = document.getElementById('preferred-cinema-btn');
  if (!btn) return;

  const isPreferred = Number(id) === Number(preferredCinemaId);
  const nextClassName = isPreferred
    ? 'inline-flex items-center justify-center gap-1 rounded-full bg-emerald-500/15 px-4 py-2 text-sm font-semibold text-emerald-500 cursor-default'
    : 'btn-gold-sm text-sm';

  const refreshedButton = btn.cloneNode(false);
  refreshedButton.id = btn.id;
  refreshedButton.type = 'button';
  refreshedButton.disabled = isPreferred;
  refreshedButton.className = nextClassName;
  setButtonContent(refreshedButton, 'fa-solid fa-star mr-1', isPreferred ? 'Cinema preferito' : 'Imposta preferito');
  if (!isPreferred) {
    refreshedButton.addEventListener('click', () => setPreferredCinema(id));
  }

  btn.replaceWith(refreshedButton);
}

async function setPreferredCinema(id) {
  const selectedId = parseInt(id, 10);
  if (!Number.isFinite(selectedId)) return;

  const auth = getAuthSafe();
  if (!auth || !auth.isLoggedIn()) {
    const redirectUrl = window.location.pathname + window.location.search;
    if (auth?.redirectToLogin) {
      auth.redirectToLogin(redirectUrl);
    } else {
      const loginPath = window.Routes?.getPath?.(window.Routes.NAMES.ACCEDI) || '/accedi';
      window.location.href = `${loginPath}?redirect=${encodeURIComponent(redirectUrl)}`;
    }
    return;
  }

  try {
    await API.setCinemaPreferito(selectedId);
    preferredCinemaId = selectedId;
    setLocalPreferredCinemaId(selectedId);

    const cinema = allCinemas.find(c => Number(c.id) === selectedId) || scheduleData?.cinema;
    showToast(`${cinema?.nome || 'Cinema'} impostato come preferito`);

    if (document.getElementById('cinema-list-view')?.classList.contains('hidden') === false) {
      renderCinemaList();
    }
    if (scheduleData?.cinema) {
      updatePreferredCinemaButton(scheduleData.cinema.id);
    }

    window.dispatchEvent(new CustomEvent('cinema:changed', {
      detail: { cinemaId: selectedId, cinemaName: cinema?.nome || null }
    }));
  } catch (error) {
    showToast(error.message || 'Errore durante il salvataggio del cinema preferito', 'danger');
  }
}

function setupDateRail() {
  const container = document.getElementById('date-rail-container');
  if (!container) return;

  dateRail = DateRail.create('date-rail-container', {
    days: 14,
    onDateSelected: async (date) => {
      await loadScheduleForDate(date);
    }
  });
}

async function loadScheduleForDate(date) {
  const dateStr = localDateKey(date);

  try {
    scheduleData = await API.getCinemaSchedule(parseInt(cinemaId, 10), dateStr);
    renderSchedule();
  } catch (error) {
    console.error('Errore caricamento programmazione:', error);
  }
}

function renderSchedule() {
  const container = document.getElementById('films-schedule');
  const noShowsState = document.getElementById('no-shows-state');

  if (!container) return;

  const films = scheduleData?.films || [];

  if (!films.length) {
    container.replaceChildren();
    if (noShowsState) noShowsState.classList.remove('hidden');
    return;
  }

  if (noShowsState) noShowsState.classList.add('hidden');

  const tipoSalaOrder = ['2D', '3D', 'ISENSE', 'XL'];

  const fragment = document.createDocumentFragment();

  films.forEach((film) => {
    const cover = getCoverImage(film.copertinaPath);
    const descrizione = film.descrizioneEstratto || '';

    const gruppiOrdinati = [...(film.gruppiPerTipoSala || [])].sort((a, b) => {
      const idxA = tipoSalaOrder.indexOf(a.tipoSala);
      const idxB = tipoSalaOrder.indexOf(b.tipoSala);
      return (idxA === -1 ? 999 : idxA) - (idxB === -1 ? 999 : idxB);
    });

    const showsContent = document.createDocumentFragment();

    gruppiOrdinati.forEach(gruppo => {
      const tipoSala = gruppo.tipoSala;
      const shows = gruppo.shows || [];

      if (shows.length === 0) return;

      const timeGroups = {};
      shows.forEach(show => {
        const time = formatLocalTime(show.startAtUtc);
        if (!timeGroups[time]) {
          timeGroups[time] = [];
        }
        timeGroups[time].push(show);
      });

      const gruppoWrapper = document.createElement('div');
      gruppoWrapper.className = 'mb-3';

      const header = document.createElement('div');
      header.className = 'tipo-sala-header';
      header.appendChild(createTipoSalaBadge(tipoSala));

      const buttonRow = document.createElement('div');
      buttonRow.className = 'flex flex-wrap gap-2';

      Object.keys(timeGroups).sort().forEach(time => {
        const showsAtTime = timeGroups[time];

        if (showsAtTime.length === 1) {
          const show = showsAtTime[0];
          buttonRow.appendChild(renderTimeButton(time, show));
        } else {
          showsAtTime.forEach(show => {
            buttonRow.appendChild(renderTimeButton(time, show, true));
          });
        }
      });

        gruppoWrapper.append(header, buttonRow);
        showsContent.appendChild(gruppoWrapper);
      });

    const filmId = film.filmId ?? film.id;
    const filmPath = window.Routes?.getPath?.(window.Routes.NAMES.FILM_DETAIL, { id: filmId, title: film.titolo }) || `/film/${encodeURIComponent(filmId)}`;
    const filmUrl = window.Routes?.appendQuery?.(filmPath, { cinema: cinemaId }) || `${filmPath}${cinemaId ? `?cinema=${encodeURIComponent(cinemaId)}` : ''}`;

    const card = document.createElement('div');
    card.className = 'film-schedule-card';

    const coverLink = document.createElement('a');
    coverLink.href = filmUrl;
    coverLink.className = 'film-schedule-cover-link';

    const image = document.createElement('img');
    image.src = cover;
    image.alt = film.titolo || 'Film';
    image.className = 'film-schedule-cover';
    image.loading = 'lazy';
    image.decoding = 'async';
    image.fetchPriority = 'low';
    image.referrerPolicy = 'no-referrer';
    coverLink.appendChild(image);

    const content = document.createElement('div');
    content.className = 'flex-1 min-w-0';

    const titleLink = document.createElement('a');
    titleLink.href = filmUrl;
    titleLink.className = 'film-schedule-title-link';

    const title = document.createElement('h3');
    title.className = 'font-semibold text-lg text-brand-on-surface mb-1';
    title.textContent = film.titolo || 'Film';
    titleLink.appendChild(title);
    content.appendChild(titleLink);

    if (descrizione) {
      const collapsed = document.createElement('p');
      collapsed.className = 'text-sm text-brand-on-surface-variant line-clamp-2 mb-1 film-desc-collapsed';
      collapsed.textContent = descrizione;

      const expanded = document.createElement('p');
      expanded.className = 'hidden text-sm text-brand-on-surface-variant mb-1 film-desc-expanded';
      expanded.textContent = descrizione;

      const toggle = document.createElement('button');
      toggle.type = 'button';
      toggle.className = 'hidden text-brand-gold hover:text-brand-gold-light text-xs underline cursor-pointer film-desc-toggle mb-2';
      toggle.textContent = 'Continua a leggere...';

      content.appendChild(collapsed);
      content.appendChild(expanded);
      content.appendChild(toggle);
    }

      content.appendChild(showsContent);
    card.append(coverLink, content);
    fragment.appendChild(card);
  });

  container.replaceChildren(fragment);

  container.querySelectorAll('.film-desc-toggle').forEach(toggle => {
    const parent = toggle.parentElement;
    const collapsed = parent.querySelector('.film-desc-collapsed');
    const expanded = parent.querySelector('.film-desc-expanded');
    if (!collapsed || !expanded) return;
    if (collapsed.scrollHeight > collapsed.clientHeight) {
      toggle.classList.remove('hidden');
      toggle.addEventListener('click', () => {
        if (expanded.classList.contains('hidden')) {
          collapsed.classList.add('hidden');
          expanded.classList.remove('hidden');
          toggle.textContent = 'Mostra meno';
        } else {
          collapsed.classList.remove('hidden');
          expanded.classList.add('hidden');
          toggle.textContent = 'Continua a leggere...';
        }
      });
    }
  });

  container.querySelectorAll('.show-time-btn').forEach(btn => {
    btn.addEventListener('click', () => {
      const showId = btn.dataset.showId;
      handleShowClick(parseInt(showId, 10));
    });
  });
}

function showLocationButton() {
  const listView = document.getElementById('cinema-list-view');
  const grid = document.getElementById('cinemas-grid');
  if (!listView || !grid || cinemaId) return;

  document.getElementById('geo-sort-control')?.remove();

  const btnEl = document.createElement('div');
  btnEl.id = 'geo-sort-control';
  btnEl.className = 'text-center text-sm mt-4 mb-2';

  const searchWrapper = document.getElementById('cinema-search-wrapper');
  const insertBeforeEl = searchWrapper || grid;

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

    btnEl.append(status, separator, disableButton);

    listView.insertBefore(btnEl, insertBeforeEl);

    disableButton.addEventListener('click', async function () {
      this.disabled = true;
      this.textContent = 'Disattivazione...';
      window.CineBaseGeoPreference?.disable();
      userLocation = null;
      await loadCinemaList();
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

  btnEl.append(useLocationButton, separator, infoLink);

  listView.insertBefore(btnEl, insertBeforeEl);

  useLocationButton.addEventListener('click', async function () {
    this.disabled = true;
    setButtonContent(this, 'fa-solid fa-spinner fa-spin text-xs', ' Rilevamento in corso...');

    try {
      userLocation = await getUserLocation();
      window.CineBaseGeoPreference?.enable();
      await loadCinemaList();
      btnEl.remove();
      showLocationButton();
    } catch {
      this.disabled = false;
      setButtonContent(this, 'fa-solid fa-triangle-exclamation text-xs', ' Posizione non disponibile.');
    }
  });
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

// Utilities
function showLoading() {
  const loading = document.getElementById('loading-state');
  const error = document.getElementById('error-state');
  const listView = document.getElementById('cinema-list-view');
  const detailView = document.getElementById('cinema-detail-view');
  if (loading) loading.classList.remove('hidden');
  if (error) error.classList.add('hidden');
  if (listView) listView.classList.add('hidden');
  if (detailView) detailView.classList.add('hidden');
}

function hideLoading() {
  const loading = document.getElementById('loading-state');
  if (loading) loading.classList.add('hidden');
}

function showError(message) {
  const loading = document.getElementById('loading-state');
  const error = document.getElementById('error-state');
  const listView = document.getElementById('cinema-list-view');
  const detailView = document.getElementById('cinema-detail-view');
  const msgEl = document.getElementById('error-message');
  if (loading) loading.classList.add('hidden');
  if (error) error.classList.remove('hidden');
  if (listView) listView.classList.add('hidden');
  if (detailView) detailView.classList.add('hidden');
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

window.goToCinemaList = goToCinemaList;
window.goToCinemaDetail = goToCinemaDetail;
window.setPreferredCinema = setPreferredCinema;
