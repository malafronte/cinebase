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
    await restoreUserLocationFromPreference();
    await loadCinemaList();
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

  if (!grid) return;

  if (!allCinemas.length) {
    grid.innerHTML = '';
    if (noState) noState.classList.remove('hidden');
    return;
  }

  if (noState) noState.classList.add('hidden');

  grid.innerHTML = allCinemas.map(cinema => {
    const isPreferred = Number(cinema.id) === Number(preferredCinemaId);
    const tipologie = (cinema.tipologieSalePresenti || []).map(t =>
      `<span class="inline-block bg-brand-surface-container text-brand-on-surface text-xs px-2 py-0.5 rounded-full">${escapeHtml(formatTipoSalaLabel(t))}</span>`
    ).join('');

    const distance = cinema.distanzaKm != null ? `${cinema.distanzaKm.toFixed(1)} km` : '';
    const safeCinemaId = escapeHtml(cinema.id);
    const safeCinemaName = escapeHtml(cinema.nome || 'Cinema');
    const safeLocation = escapeHtml(`${cinema.citta || ''}${cinema.indirizzo ? ` - ${cinema.indirizzo}` : ''}`);
    const safeDistance = escapeHtml(distance);
    const preferredAction = isPreferred
      ? `<span class="inline-flex items-center gap-1 px-3 py-1.5 rounded-full text-xs font-semibold bg-emerald-500/15 text-emerald-500"><i class="fa-solid fa-star text-[10px]"></i>Preferito</span>`
      : `<button type="button" data-set-preferred-cinema="${safeCinemaId}" class="btn-gold-sm text-xs"><i class="fa-solid fa-star mr-1"></i>Imposta preferito</button>`;

    return `
      <div class="card-elevated p-5 card-hover cursor-pointer group flex flex-col" data-open-cinema-detail="${safeCinemaId}" data-cinema-name="${safeCinemaName}">
        <div class="flex items-start gap-3 mb-3">
          <i class="fa-solid fa-film text-brand-gold text-xl mt-1"></i>
          <div class="flex-1 min-w-0">
            <h3 class="font-semibold text-lg text-brand-on-surface group-hover:text-brand-gold transition-colors truncate">${safeCinemaName}</h3>
            <p class="text-sm text-brand-on-surface-variant">
              <i class="fa-solid fa-location-dot mr-1"></i>${safeLocation}
            </p>
            ${distance ? `<p class="text-xs text-brand-on-surface-variant mt-1"><i class="fa-solid fa-location-crosshairs mr-1"></i>${safeDistance}</p>` : ''}
          </div>
        </div>
        ${tipologie ? `<div class="flex flex-wrap gap-1 mt-3 pt-3 border-t border-brand-outline-variant/20">${tipologie}</div>` : ''}
        <div class="mt-auto pt-4 flex justify-end">
          ${preferredAction}
        </div>
      </div>
    `;
  }).join('');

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
  const tipologie = (cinemaFromList?.tipologieSalePresenti || []).map(t =>
    `<span class="inline-block bg-brand-surface-container text-brand-on-surface text-xs px-2 py-0.5 rounded-full">${t}</span>`
  ).join('');

  const tipologieEl = document.getElementById('cinema-tipologie');
  if (tipologieEl) tipologieEl.innerHTML = tipologie;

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
  const nextHtml = isPreferred
    ? '<i class="fa-solid fa-star mr-1"></i>Cinema preferito'
    : '<i class="fa-solid fa-star mr-1"></i>Imposta preferito';

  const refreshedButton = btn.cloneNode(false);
  refreshedButton.id = btn.id;
  refreshedButton.type = 'button';
  refreshedButton.disabled = isPreferred;
  refreshedButton.className = nextClassName;
  refreshedButton.innerHTML = nextHtml;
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
    container.innerHTML = '';
    if (noShowsState) noShowsState.classList.remove('hidden');
    return;
  }

  if (noShowsState) noShowsState.classList.add('hidden');

  const tipoSalaOrder = ['2D', '3D', 'ISENSE', 'XL'];

  container.innerHTML = films.map(film => {
    const cover = getCoverImage(film.copertinaPath);
    const descrizione = film.descrizioneEstratto || '';

    const gruppiOrdinati = [...(film.gruppiPerTipoSala || [])].sort((a, b) => {
      const idxA = tipoSalaOrder.indexOf(a.tipoSala);
      const idxB = tipoSalaOrder.indexOf(b.tipoSala);
      return (idxA === -1 ? 999 : idxA) - (idxB === -1 ? 999 : idxB);
    });

    let showsHtml = '';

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

      showsHtml += `
        <div class="mb-3">
          <div class="tipo-sala-header">
            <span class="tipo-sala-badge ${getTipoSalaClass(tipoSala)}">${formatTipoSalaLabel(tipoSala)}</span>
          </div>
          <div class="flex flex-wrap gap-2">
      `;

      Object.keys(timeGroups).sort().forEach(time => {
        const showsAtTime = timeGroups[time];

        if (showsAtTime.length === 1) {
          const show = showsAtTime[0];
          showsHtml += renderTimeButton(time, show);
        } else {
          showsAtTime.forEach(show => {
            showsHtml += renderTimeButton(time, show, true);
          });
        }
      });

      showsHtml += `
          </div>
        </div>
      `;
    });

    return `
      <div class="film-schedule-card">
        <img src="${cover}" alt="${film.titolo}" class="film-schedule-cover" loading="lazy" decoding="async" fetchpriority="low" referrerpolicy="no-referrer">
        <div class="flex-1 min-w-0">
          <h3 class="font-semibold text-lg text-brand-on-surface mb-1">${film.titolo}</h3>
          ${descrizione ? `<p class="text-sm text-brand-on-surface-variant line-clamp-2 mb-3">${descrizione}</p>` : ''}
          ${showsHtml}
        </div>
      </div>
    `;
  }).join('');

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

  if (userLocation) {
    btnEl.innerHTML = '<span class="text-brand-on-surface-variant inline-flex items-center gap-1">' +
      '<i class="fa-solid fa-location-crosshairs text-xs text-brand-gold"></i> Ordinamento per distanza attivo' +
      '</span> &middot; <button id="btn-disable-location" type="button" class="text-brand-on-surface-variant hover:underline text-xs">Disattiva</button>';

    listView.insertBefore(btnEl, grid);

    document.getElementById('btn-disable-location').addEventListener('click', async function () {
      this.disabled = true;
      this.textContent = 'Disattivazione...';
      window.CineBaseGeoPreference?.disable();
      userLocation = null;
      await loadCinemaList();
      showLocationButton();
    });
    return;
  }

  btnEl.innerHTML = '<button id="btn-use-location" class="text-brand-gold hover:text-brand-gold-light underline cursor-pointer inline-flex items-center gap-1">' +
    '<i class="fa-solid fa-location-crosshairs text-xs"></i> Usa la mia posizione per ordinare i cinema per distanza' +
    '</button> &middot; <a href="/privacy#geolocalizzazione" class="text-brand-on-surface-variant hover:underline text-xs">Info</a>';

  listView.insertBefore(btnEl, grid);

  document.getElementById('btn-use-location').addEventListener('click', async function () {
    this.disabled = true;
    this.innerHTML = '<i class="fa-solid fa-spinner fa-spin text-xs"></i> Rilevamento in corso...';

    try {
      userLocation = await getUserLocation();
      window.CineBaseGeoPreference?.enable();
      await loadCinemaList();
      btnEl.remove();
      showLocationButton();
    } catch {
      this.disabled = false;
      this.innerHTML = '<i class="fa-solid fa-triangle-exclamation text-xs"></i> Posizione non disponibile.';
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

  try {
    userLocation = await getUserLocation();
    return true;
  } catch {
    return false;
  }
}

async function requestUserLocationInBackground() {
  showLocationButton();
}

function renderTimeButton(time, show, showSalaBadge = false) {
  const showId = show.showId;
  const salaNumero = show.salaNumeroProgressivo;

  let badgeHtml = '';
  if (showSalaBadge) {
    badgeHtml = `<span class="sala-badge">Sala ${salaNumero}</span>`;
  }

  return `
    <button class="show-time-btn" data-show-id="${showId}" type="button">
      ${time}${badgeHtml}
    </button>
  `;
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
  const d = new Date(dateTimeStr);
  const hours = String(d.getHours()).padStart(2, '0');
  const minutes = String(d.getMinutes()).padStart(2, '0');
  return `${hours}:${minutes}`;
}

async function getUserLocation() {
  if (!navigator.geolocation) {
    throw new Error('Geolocation not available');
  }

  let timeout = 10000;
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
