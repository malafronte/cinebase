const MAX_SEATS = 10;
const KEEP_ALIVE_INTERVAL = 60000;
const SEAT_POLL_INTERVAL = 15000;
const ZOOM_LEVELS = [0.6, 0.75, 0.85, 0.95, 1, 1.1, 1.2, 1.35, 1.5];
const DEFAULT_ZOOM_INDEX = 4;

let showId = null;
let seatMap = null;
let holdToken = null;
let holdExpiresAt = null;
let selectedSeatIds = new Set();
let activeOrderId = null;
let activeOrderState = null;
let countdownInterval = null;
let keepAliveInterval = null;
let pollInterval = null;
let zoomIndex = DEFAULT_ZOOM_INDEX;

function parseUtcDate(value) {
  if (!value) return null;

  const rawValue = String(value).trim();
  if (!rawValue) return null;

  const normalizedValue = /(?:[zZ]|[+\-]\d{2}:\d{2})$/.test(rawValue)
    ? rawValue
    : `${rawValue}Z`;

  const parsed = new Date(normalizedValue);
  return Number.isFinite(parsed.getTime()) ? parsed : null;
}

function setElementIconText(elementId, iconClass, text) {
  const element = document.getElementById(elementId);
  if (!element) return;
  element.replaceChildren();
  const icon = document.createElement('i');
  icon.className = `${iconClass} mr-1`;
  element.append(icon, document.createTextNode(String(text ?? '')));
}

function setButtonIconText(button, iconClass, text) {
  if (!button) return;
  button.replaceChildren();
  const icon = document.createElement('i');
  icon.className = iconClass;
  button.append(icon, document.createTextNode(text));
}

function createSeatButtonClass(seat) {
  const statusClass = getSeatStatusClass(seat.stato);
  const wheelchairClass = seat.isWheelchair ? ' seat-wheelchair' : '';
  return isSeatSelected(seat.salaPostoId)
    ? `seat-btn seat-selected${wheelchairClass}`
    : `seat-btn ${statusClass}${wheelchairClass}`;
}

function isSeatSelected(seatId) {
  return selectedSeatIds.has(seatId);
}

function hasActiveSelection() {
  return selectedSeatIds.size > 0;
}

function hasActiveOrderResume() {
  return Number.isFinite(activeOrderId) && activeOrderId > 0 && typeof activeOrderState === 'string' && activeOrderState.length > 0;
}

function clearSeatSelectionState() {
  holdToken = null;
  holdExpiresAt = null;
  activeOrderId = null;
  activeOrderState = null;
  selectedSeatIds.clear();
  stopCountdown();
  stopKeepAlive();
  stopPolling();
}

function syncSeatStateFromSeatMap() {
  const heldByMeSeatIds = Array.isArray(seatMap?.posti)
    ? seatMap.posti
      .filter((seat) => Number(seat.stato) === 2)
      .map((seat) => Number(seat.salaPostoId))
    : [];

  selectedSeatIds = new Set(heldByMeSeatIds);
  holdToken = seatMap?.holdToken || null;
  holdExpiresAt = parseUtcDate(seatMap?.scadeAtUtc);
  activeOrderId = Number.isFinite(Number(seatMap?.ordineAttivoId)) ? Number(seatMap.ordineAttivoId) : null;
  activeOrderState = seatMap?.ordineAttivoStato || null;
}

function syncHoldLifecycle() {
  if (holdExpiresAt && !hasActiveOrderResume()) {
    startCountdown();
    startKeepAlive();
    startPolling();
    return;
  }

  stopCountdown();
  stopKeepAlive();
  stopPolling();
}

async function leaveSeatSelection() {
  if (!holdToken || hasActiveOrderResume()) return;

  try {
    await API.releaseHold(holdToken);
  } catch {
    // ignore
  }

  clearSeatSelectionState();
}

function createSectorBlock(name, rows, compact) {
  const maxSeatNumber = Math.max(...rows.map((row) => Math.max(...row.seats.map((seat) => seat.numero))));

  const sectorCard = document.createElement('div');
  sectorCard.className = `seat-sector-card ${compact ? 'seat-sector-card-compact' : ''}`.trim();

  const sectorName = document.createElement('div');
  sectorName.className = 'seat-sector-name';
  sectorName.textContent = name;

  const sectorGrid = document.createElement('div');
  sectorGrid.className = 'seat-sector-grid';

  const headerRow = document.createElement('div');
  headerRow.className = 'seat-row seat-row-numbers';
  headerRow.appendChild(Object.assign(document.createElement('span'), { className: 'fila-label fila-label-header' }));

  for (let n = 1; n <= maxSeatNumber; n++) {
    const numberLabel = document.createElement('span');
    numberLabel.className = 'seat-num-label';
    numberLabel.textContent = String(n);
    headerRow.appendChild(numberLabel);
  }

  sectorGrid.appendChild(headerRow);

  rows.forEach((row) => {
    const seatMapByNumber = {};
    row.seats.forEach((seat) => { seatMapByNumber[seat.numero] = seat; });

    const rowElement = document.createElement('div');
    rowElement.className = 'seat-row';

    const rowLabel = document.createElement('span');
    rowLabel.className = 'fila-label';
    rowLabel.textContent = `F${row.fila}`;
    rowElement.appendChild(rowLabel);

    for (let n = 1; n <= maxSeatNumber; n++) {
      const seat = seatMapByNumber[n];
      if (!seat) {
        rowElement.appendChild(Object.assign(document.createElement('span'), { className: 'seat-placeholder' }));
        continue;
      }

      const seatButton = document.createElement('button');
      seatButton.type = 'button';
      seatButton.className = createSeatButtonClass(seat);
      seatButton.dataset.seatId = String(seat.salaPostoId);
      seatButton.dataset.fila = String(seat.fila);
      seatButton.dataset.numero = String(seat.numero);
      seatButton.dataset.settore = seat.settore || '';
      seatButton.dataset.wheelchair = String(Boolean(seat.isWheelchair));
      seatButton.disabled = seat.stato === 1 || seat.stato === 3 || hasActiveOrderResume();
      seatButton.title = `${name} - Fila ${seat.fila}, Posto ${seat.numero}${seat.isWheelchair ? ' (disabile)' : ''}`;
      rowElement.appendChild(seatButton);
    }

    sectorGrid.appendChild(rowElement);
  });

  sectorCard.append(sectorName, sectorGrid);
  return sectorCard;
}

function createSelectedSeatItem(seat) {
  const wrapper = document.createElement('div');
  wrapper.className = 'flex items-center justify-between py-1.5 px-2 rounded-lg bg-brand-surface-container text-sm';

  const label = document.createElement('span');
  label.className = 'text-brand-on-surface';

  const sector = document.createElement('span');
  sector.className = 'text-brand-on-surface-variant text-xs';
  sector.textContent = seat.settore || '';
  label.appendChild(sector);

  const seatCategory = seat.seatCategory;
  if (seatCategory) {
    label.appendChild(document.createTextNode(` ${seatCategory}`));
  }
  label.appendChild(document.createTextNode(` Fila ${seat.fila}, Posto ${seat.numero}`));

  if (seat.isWheelchair) {
    const wheelchairIcon = document.createElement('i');
    wheelchairIcon.className = 'fa-solid fa-wheelchair text-xs text-brand-on-surface-variant';
    label.append(document.createTextNode(' '), wheelchairIcon);
  }

  const price = document.createElement('span');
  price.className = 'text-brand-gold font-semibold';
  price.textContent = formatCurrency(seat.prezzoTotale || 0);

  wrapper.append(label, price);
  return wrapper;
}

function setupStaticActions() {
  const backButton = document.getElementById('back-button');
  backButton?.addEventListener('click', async () => {
    await leaveSeatSelection();
    window.history.back();
  });
}

function buildCanonicalApiUrl(path) {
  if (!path) return path;
  if (window.CineBaseRuntime?.buildApiUrl) {
    return window.CineBaseRuntime.buildApiUrl(path);
  }

  const apiBaseUrl = typeof window.CineBaseRuntimeConfig?.apiBaseUrl === 'string'
    ? window.CineBaseRuntimeConfig.apiBaseUrl.trim().replace(/\/$/, '')
    : '';
  if (apiBaseUrl) {
    const normalizedPath = path.startsWith('/') ? path : `/${path}`;
    return `${apiBaseUrl}${normalizedPath}`;
  }

  throw new Error('CineBaseRuntimeConfig.apiBaseUrl non disponibile');
}

document.addEventListener('DOMContentLoaded', async () => {
  await (Auth?.whenReady?.() || Promise.resolve());
  if (!Auth?.isLoggedIn?.()) {
    const redirectUrl = window.location.pathname + window.location.search;
    if (Auth?.redirectToLogin) {
      Auth.redirectToLogin(redirectUrl);
    } else {
      const loginPath = window.Routes?.getPath?.(window.Routes.NAMES.ACCEDI) || '/accedi';
      window.location.replace(`${loginPath}?redirect=${encodeURIComponent(redirectUrl)}`);
    }
    return;
  }

  const routeParams = window.Routes?.getParams?.(window.location.pathname)?.params || {};
  showId = parseInt(routeParams.showId, 10);

  if (!showId) {
    showError('Parametro showId mancante');
    return;
  }

  await loadSeatMap();
  setupStaticActions();
  setupActions();
  setupZoomControls();
});

async function loadSeatMap() {
  showLoading();
  try {
    seatMap = await API.getSeatMap(showId);
    syncSeatStateFromSeatMap();
    renderShowInfo();
    renderSeatMap();
    updateSummary();
    syncHoldLifecycle();
    hideLoading();
    document.getElementById('main-content').classList.remove('hidden');
  } catch (error) {
    showError(error.message || 'Errore caricamento piantina');
  }
}

function renderShowInfo() {
  document.getElementById('show-film-title').textContent = seatMap.filmTitolo;
  setElementIconText('show-cinema', 'fa-solid fa-location-dot', seatMap.cinemaNome);
  setElementIconText('show-sala', 'fa-solid fa-door-open', seatMap.salaNome);

  const startDate = new Date(seatMap.startAtUtc);
  const options = { weekday: 'long', day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' };
  const dateStr = startDate.toLocaleDateString('it-IT', options);
  setElementIconText('show-datetime', 'fa-regular fa-calendar', dateStr);

  const prezzoMinimo = Number(seatMap.prezzoMinimo ?? 0);
  const prezzoMassimo = Number(seatMap.prezzoMassimo ?? 0);
  if (prezzoMinimo !== prezzoMassimo) {
    document.getElementById('show-prezzo').textContent = `Prezzo: da ${formatCurrency(prezzoMinimo)} a ${formatCurrency(prezzoMassimo)}/posto`;
  } else {
    document.getElementById('show-prezzo').textContent = `Prezzo: ${formatCurrency(prezzoMinimo)}/posto`;
  }
}

function renderSeatMap() {
  const container = document.getElementById('seat-map');
  if (!container || !seatMap) return;

  const posti = seatMap.posti || [];

  const grouped = buildSectorGroups(posti);
  const levelGroups = buildVisualLevels(grouped);

  const layout = document.createElement('div');
  layout.className = 'seat-map-layout';

  levelGroups.forEach((level) => {
    const section = document.createElement('section');
    section.className = 'seat-level-block';

    const header = document.createElement('div');
    header.className = 'seat-level-header';
    const title = document.createElement('span');
    title.className = 'seat-level-title';
    title.textContent = level.label;
    header.appendChild(title);

    const sectors = document.createElement('div');
    sectors.className = `seat-level-sectors ${level.columnsClass}`;
    level.sectors.forEach((sector) => {
      sectors.appendChild(createSectorBlock(sector.name, sector.rows, sector.compact));
    });

    section.append(header, sectors);
    layout.appendChild(section);
  });

  container.replaceChildren(layout);
  applySeatMapZoom();

  container.querySelectorAll('.seat-btn:not([disabled])').forEach(btn => {
    btn.addEventListener('click', () => toggleSeat(btn));
  });
}

function setupZoomControls() {
  const zoomOutBtn = document.getElementById('seat-zoom-out');
  const zoomInBtn = document.getElementById('seat-zoom-in');
  const zoomResetBtn = document.getElementById('seat-zoom-reset');
  const wrapper = document.getElementById('seat-map-container');
  if (!zoomOutBtn || !zoomInBtn || !zoomResetBtn || !wrapper) return;

  zoomOutBtn.addEventListener('click', () => changeSeatMapZoom(-1));
  zoomInBtn.addEventListener('click', () => changeSeatMapZoom(1));
  zoomResetBtn.addEventListener('click', resetSeatMapZoom);

  wrapper.addEventListener('wheel', handleSeatMapWheelZoom, { passive: false });

  updateZoomUi();
}

function changeSeatMapZoom(direction) {
  const nextIndex = Math.max(0, Math.min(ZOOM_LEVELS.length - 1, zoomIndex + direction));
  if (nextIndex === zoomIndex) return;
  zoomIndex = nextIndex;
  applySeatMapZoom();
  updateZoomUi();
}

function resetSeatMapZoom() {
  zoomIndex = DEFAULT_ZOOM_INDEX;
  applySeatMapZoom();
  updateZoomUi();
}

function handleSeatMapWheelZoom(event) {
  if (window.innerWidth < 1024) return;
  if (!event.ctrlKey) return;

  event.preventDefault();
  if (event.deltaY < 0) {
    changeSeatMapZoom(1);
  } else if (event.deltaY > 0) {
    changeSeatMapZoom(-1);
  }
}

function applySeatMapZoom() {
  const wrapper = document.getElementById('seat-map-container');
  if (!wrapper) return;

  wrapper.dataset.zoomIndex = String(zoomIndex);
}

function updateZoomUi() {
  const zoomOutBtn = document.getElementById('seat-zoom-out');
  const zoomInBtn = document.getElementById('seat-zoom-in');
  const zoomResetBtn = document.getElementById('seat-zoom-reset');
  const label = document.getElementById('seat-zoom-label');
  if (!zoomOutBtn || !zoomInBtn || !zoomResetBtn || !label) return;

  label.textContent = `${Math.round(ZOOM_LEVELS[zoomIndex] * 100)}%`;
  zoomOutBtn.disabled = zoomIndex === 0;
  zoomInBtn.disabled = zoomIndex === ZOOM_LEVELS.length - 1;
  zoomResetBtn.disabled = zoomIndex === DEFAULT_ZOOM_INDEX;
}

function buildSectorGroups(posti) {
  const grouped = {};
  posti.forEach((p) => {
    if (!grouped[p.settore]) grouped[p.settore] = {};
    if (!grouped[p.settore][p.fila]) grouped[p.settore][p.fila] = [];
    grouped[p.settore][p.fila].push(p);
  });

  const result = {};
  Object.keys(grouped).forEach((settore) => {
    const rows = Object.keys(grouped[settore])
      .sort((a, b) => Number(a) - Number(b))
      .map((fila) => ({
        fila: Number(fila),
        seats: grouped[settore][fila].sort((a, b) => a.numero - b.numero)
      }));

    result[settore] = rows;
  });

  return result;
}

function buildVisualLevels(grouped) {
  const sectorNames = Object.keys(grouped);
  const normalized = sectorNames.map((name) => ({
    name,
    upper: name.toUpperCase(),
    rows: grouped[name]
  }));

  const access = normalized.filter((s) => s.upper.startsWith('ACCESS'));
  const galleria = normalized.filter((s) => s.upper.startsWith('GALLERIA'));
  const platea = normalized.filter((s) => s.upper.startsWith('PLATEA'));
  const vip = normalized.filter((s) => !access.includes(s) && !galleria.includes(s) && !platea.includes(s));

  const levels = [];

  if (access.length) {
    levels.push({
      label: 'Accessibilità',
      columnsClass: access.length > 1 ? 'seat-level-cols-2' : 'seat-level-cols-1',
      sectors: access.map((s) => ({ name: prettifySettoreName(s.name), rows: s.rows, compact: true }))
    });
  }

  if (galleria.length) {
    levels.push({
      label: 'Galleria',
      columnsClass: getColumnsClass(galleria.length),
      sectors: sortSectorsForVisualOrder(galleria).map((s) => ({ name: prettifySettoreName(s.name), rows: s.rows, compact: false }))
    });
  }

  if (platea.length) {
    levels.push({
      label: 'Platea',
      columnsClass: getColumnsClass(platea.length),
      sectors: sortSectorsForVisualOrder(platea).map((s) => ({ name: prettifySettoreName(s.name), rows: s.rows, compact: false }))
    });
  }

  if (vip.length) {
    levels.push({
      label: 'Altri settori',
      columnsClass: getColumnsClass(vip.length),
      sectors: vip.map((s) => ({ name: prettifySettoreName(s.name), rows: s.rows, compact: false }))
    });
  }

  return levels;
}

function sortSectorsForVisualOrder(sectors) {
  const rank = (name) => {
    const upper = name.toUpperCase();
    if (upper.endsWith('-SX')) return 0;
    if (upper.endsWith('-CENTRO')) return 1;
    if (upper.endsWith('-DX')) return 2;
    return 3;
  };

  return [...sectors].sort((a, b) => rank(a.name) - rank(b.name));
}

function getColumnsClass(count) {
  if (count <= 1) return 'seat-level-cols-1';
  if (count === 2) return 'seat-level-cols-2';
  return 'seat-level-cols-3';
}

function prettifySettoreName(name) {
  return String(name || '')
    .toUpperCase()
    .replace(/-/g, ' ')
    .replace(/\bSX\b/g, 'Sinistra')
    .replace(/\bDX\b/g, 'Destra')
    .replace(/\bCENTRO\b/g, 'Centro')
    .replace(/\bVIP\b/g, 'Vip')
    .replace(/\bACCESS\b/g, 'Access');
}

function getSeatStatusClass(stato) {
  switch (stato) {
    case 0: return 'seat-available';
    case 1: return 'seat-held-other';
    case 2: return 'seat-held-me';
    case 3: return 'seat-sold';
    default: return 'seat-available';
  }
}

async function toggleSeat(btn) {
  const seatId = parseInt(btn.dataset.seatId);

  if (selectedSeatIds.has(seatId)) {
    selectedSeatIds.delete(seatId);
    btn.classList.remove('seat-selected');
    btn.classList.add(getSeatStatusClass(getOriginalStatus(seatId)));
    updateSummary();

    if (selectedSeatIds.size === 0 && holdToken) {
      await releaseCurrentHold();
    } else if (holdToken) {
      await refreshHoldSeats();
    }
    return;
  }

  if (selectedSeatIds.size >= MAX_SEATS) {
    showToast(`Massimo ${MAX_SEATS} posti per ordine`, 'warning');
    return;
  }

  const newSelected = new Set([...selectedSeatIds, seatId]);
  const seatIdsArray = Array.from(newSelected);

  try {
    const result = await API.createHold(showId, seatIdsArray);

    if (result.conflitti && result.conflitti.length > 0) {
      showToast('Alcuni posti non sono più disponibili', 'warning');
    }

    holdToken = result.holdToken;
    holdExpiresAt = parseUtcDate(result.scadeAtUtc);
    activeOrderId = null;
    activeOrderState = null;

    selectedSeatIds = new Set(result.salaPostoIds);

    await refreshSeatMap();
  } catch (error) {
    if (error.status === 409) {
      showToast('Posto non più disponibile. La piantina verrà aggiornata.', 'warning');
      await refreshSeatMap();
    } else {
      handleApiError(error);
    }
  }
}

function getOriginalStatus(seatId) {
  if (!seatMap || !seatMap.posti) return 0;
  const posto = seatMap.posti.find(p => p.salaPostoId === seatId);
  return posto ? posto.stato : 0;
}

async function refreshHoldSeats() {
  if (!holdToken) return;

  try {
    const seatIdsArray = Array.from(selectedSeatIds);
    const result = await API.createHold(showId, seatIdsArray);

    holdToken = result.holdToken;
    holdExpiresAt = parseUtcDate(result.scadeAtUtc);
    activeOrderId = null;
    activeOrderState = null;
    selectedSeatIds = new Set(result.salaPostoIds);

    await refreshSeatMap();
  } catch (error) {
    if (error.status === 409) {
      showToast('Conflitto sui posti. La piantina verrà aggiornata.', 'warning');
      clearSeatSelectionState();
      await refreshSeatMap();
    }
  }
}

async function releaseCurrentHold() {
  if (!holdToken) return;
  try {
    await API.releaseHold(holdToken);
  } catch {
    // ignore
  }
  clearSeatSelectionState();
  await refreshSeatMap();
}

async function refreshSeatMap() {
  try {
    seatMap = await API.getSeatMap(showId);
    syncSeatStateFromSeatMap();
    renderSeatMap();
    updateSummary();
    syncHoldLifecycle();
  } catch {
    // ignore
  }
}

function updateSummary() {
  const list = document.getElementById('selected-seats-list');
  const countEl = document.getElementById('summary-count');
  const totalEl = document.getElementById('summary-total');
  const btnContinue = document.getElementById('btn-continue');
  const countdownCard = document.getElementById('countdown-card');

  const selected = getSelectedSeats();
  countEl.textContent = selected.length;

  const total = selected.reduce((sum, seat) => sum + (seat.prezzoTotale || 0), 0);
  totalEl.textContent = formatCurrency(total);

  if (selected.length > 0) {
    const fragment = document.createDocumentFragment();
    selected.forEach((seat) => {
      fragment.appendChild(createSelectedSeatItem(seat));
    });
    list.replaceChildren(fragment);
    btnContinue.disabled = false;
    btnContinue.classList.remove('opacity-50', 'cursor-not-allowed');
    if (hasActiveOrderResume()) {
      setButtonIconText(btnContinue, 'fa-solid fa-rotate-right mr-2', 'Riprendi pagamento');
      countdownCard.classList.add('hidden');
    } else {
      setButtonIconText(btnContinue, 'fa-solid fa-credit-card mr-2', 'Continua al pagamento');
      countdownCard.classList.remove('hidden');
    }
  } else {
    const emptyMessage = document.createElement('p');
    emptyMessage.className = 'text-sm text-brand-on-surface-variant text-center py-4';
    emptyMessage.textContent = 'Seleziona almeno un posto dalla piantina';
    list.replaceChildren(emptyMessage);
    btnContinue.disabled = true;
    btnContinue.classList.add('opacity-50', 'cursor-not-allowed');
    countdownCard.classList.add('hidden');
  }
}

function getSelectedSeats() {
  if (!seatMap || !seatMap.posti) return [];
  return seatMap.posti.filter(p => isSeatSelected(p.salaPostoId));
}

function startCountdown() {
  stopCountdown();
  if (!holdExpiresAt) return;

  document.getElementById('countdown-card').classList.remove('hidden');
  updateCountdownDisplay();

  countdownInterval = setInterval(() => {
    updateCountdownDisplay();
  }, 1000);
}

function updateCountdownDisplay() {
  if (!holdExpiresAt) return;

  const now = new Date();
  const diff = holdExpiresAt - now;

  if (diff <= 0) {
    document.getElementById('countdown-timer').textContent = '00:00';
    stopCountdown();
    stopKeepAlive();
    stopPolling();
    if (hasActiveSelection() && !hasActiveOrderResume()) {
      showToast('Tempo scaduto! I posti sono stati rilasciati.', 'warning');
    }
    clearSeatSelectionState();
    refreshSeatMap();
    updateSummary();
    return;
  }

  const minutes = Math.floor(diff / 60000);
  const seconds = Math.floor((diff % 60000) / 1000);
  document.getElementById('countdown-timer').textContent =
    `${String(minutes).padStart(2, '0')}:${String(seconds).padStart(2, '0')}`;
}

function stopCountdown() {
  if (countdownInterval) {
    clearInterval(countdownInterval);
    countdownInterval = null;
  }
}

function startKeepAlive() {
  stopKeepAlive();
  keepAliveInterval = setInterval(async () => {
    if (!holdToken) return;
    try {
      const result = await API.refreshHold(holdToken);
      holdExpiresAt = parseUtcDate(result.scadeAtUtc);
    } catch {
      // hold may have expired
    }
  }, KEEP_ALIVE_INTERVAL);
}

function stopKeepAlive() {
  if (keepAliveInterval) {
    clearInterval(keepAliveInterval);
    keepAliveInterval = null;
  }
}

function startPolling() {
  stopPolling();
  pollInterval = setInterval(async () => {
    try {
      seatMap = await API.getSeatMap(showId);
      syncSeatStateFromSeatMap();
      renderSeatMap();
      updateSummary();
    } catch {
      // ignore
    }
  }, SEAT_POLL_INTERVAL);
}

function stopPolling() {
  if (pollInterval) {
    clearInterval(pollInterval);
    pollInterval = null;
  }
}

function setupActions() {
  const btnContinue = document.getElementById('btn-continue');
  const btnBack = document.getElementById('btn-back');

  btnContinue.addEventListener('click', async () => {
    if (hasActiveOrderResume()) {
      window.location.href = window.Routes?.getPath?.(window.Routes.NAMES.PRENOTAZIONE_PAGAMENTO, { orderId: activeOrderId }) || `/prenotazione/pagamento/${encodeURIComponent(activeOrderId)}`;
      return;
    }

    if (selectedSeatIds.size === 0 || !holdToken) {
      showToast('Seleziona almeno un posto', 'warning');
      return;
    }

    btnContinue.disabled = true;
    setButtonIconText(btnContinue, 'fa-solid fa-spinner fa-spin mr-2', 'Creazione ordine...');

    try {
      const idempotencyKey = `order-${holdToken}-${Date.now()}`;
      const ordine = await API.createOrdine(holdToken, idempotencyKey);

      stopPolling();
      stopKeepAlive();
      stopCountdown();
      activeOrderId = ordine.id;
      activeOrderState = ordine.stato || 'Pending';

      window.location.href = window.Routes?.getPath?.(window.Routes.NAMES.PRENOTAZIONE_PAGAMENTO, { orderId: ordine.id }) || `/prenotazione/pagamento/${encodeURIComponent(ordine.id)}`;
    } catch (error) {
      handleApiError(error);
      btnContinue.disabled = false;
      setButtonIconText(btnContinue, 'fa-solid fa-credit-card mr-2', 'Continua al pagamento');
    }
  });

  btnBack.addEventListener('click', async () => {
    await leaveSeatSelection();
    window.history.back();
  });
}

function formatCurrency(amount) {
  return new Intl.NumberFormat('it-IT', { style: 'currency', currency: 'EUR' }).format(amount);
}

function showLoading() {
  document.getElementById('loading-state').classList.remove('hidden');
  document.getElementById('error-state').classList.add('hidden');
  document.getElementById('main-content').classList.add('hidden');
}

function hideLoading() {
  document.getElementById('loading-state').classList.add('hidden');
}

function showError(message) {
  document.getElementById('loading-state').classList.add('hidden');
  document.getElementById('error-state').classList.remove('hidden');
  document.getElementById('main-content').classList.add('hidden');
  const msgEl = document.getElementById('error-message');
  if (msgEl) msgEl.textContent = message;
}

window.addEventListener('beforeunload', async () => {
  if (holdToken && selectedSeatIds.size > 0 && !hasActiveOrderResume()) {
    const token = holdToken;
    const accessToken = Auth?.getAccessToken?.();
    try {
      fetch(buildCanonicalApiUrl(`/checkout/holds/${encodeURIComponent(token)}`), {
        method: 'DELETE',
        headers: accessToken ? { Authorization: `Bearer ${accessToken}` } : {},
        keepalive: true
      });
    } catch {
      // best effort
    }
  }
});
