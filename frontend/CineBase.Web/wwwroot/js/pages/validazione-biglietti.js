let allCinemas = [];
let selectedCinemaId = null;
let currentLookupData = null;
let scannerStream = null;
let scannerAnimationId = null;
let scannerActive = false;
let recentValidations = [];
let validationMode = 'normal'; // 'normal' | 'auto'
let autoValidatePending = false;
let currentRole = '';

function escapeHtml(value) {
  return String(value == null ? '' : value)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function setButtonIconText(button, iconClass, text) {
  if (!button) return;
  button.replaceChildren();
  const icon = document.createElement('i');
  icon.className = iconClass;
  button.append(icon, document.createTextNode(text));
}

function createElement(tagName, className, textContent) {
  const element = document.createElement(tagName);
  if (className) element.className = className;
  if (textContent != null) element.textContent = String(textContent);
  return element;
}

function createIcon(className) {
  return createElement('i', className);
}

function createOption(value, label) {
  const option = document.createElement('option');
  option.value = value == null ? '' : String(value);
  option.textContent = label;
  return option;
}

function createParagraph(className, textContent) {
  return createElement('p', className, textContent);
}

function replaceElementChildren(element, ...children) {
  if (!element) return;
  element.replaceChildren(...children.filter(Boolean));
}

function createLookupInfoCard(label, value, valueClassName) {
  const card = createElement('div', 'p-3 bg-brand-surface-container rounded-xl');
  card.append(
    createParagraph('text-xs text-brand-on-surface-variant', label),
    createParagraph(valueClassName || 'text-sm font-semibold text-brand-on-surface', value)
  );
  return card;
}

function createValidationResultCard(options) {
  const card = createElement('div', `card-elevated p-6 mb-6 ${options.cardClassName} rounded-xl`);
  const header = createElement('div', `flex items-center gap-3${options.details ? ' mb-4' : ''}`);
  const icon = createIcon(`${options.iconClassName} text-2xl`);
  const textContainer = createElement('div');
  textContainer.append(
    createParagraph('text-lg font-bold', options.title),
    createParagraph('text-sm opacity-90', options.message)
  );
  header.append(icon, textContainer);
  card.appendChild(header);

  if (options.details) {
    const detailsGrid = createElement('div', 'grid grid-cols-2 sm:grid-cols-3 gap-2 text-sm opacity-90');
    options.details.forEach((detail) => {
      const detailCard = createElement('div');
      detailCard.append(
        createElement('span', 'text-xs opacity-70', detail.label),
        createParagraph('font-medium', detail.value)
      );
      detailsGrid.appendChild(detailCard);
    });
    card.appendChild(detailsGrid);
  }

  return card;
}

function createLookupErrorCard(message) {
  const wrapper = createElement('div', 'p-4 bg-brand-error-container rounded-xl');
  const title = createParagraph('text-sm font-medium text-brand-error');
  title.append(createIcon('fa-solid fa-circle-exclamation mr-2'), document.createTextNode('Biglietto non trovato o non valido'));
  wrapper.append(
    title,
    createParagraph('text-xs text-brand-on-surface-variant mt-1', message || 'Codice non riconosciuto')
  );
  return wrapper;
}

function renderValidationResult(target, content) {
  if (!target) return;
  target.classList.remove('hidden');
  replaceElementChildren(target, content);
}

function normalizeCollection(data) {
  if (Array.isArray(data)) return data;
  if (Array.isArray(data?.$values)) return data.$values;
  if (Array.isArray(data?.items)) return data.items;
  return [];
}

function getCurrentRole() {
  if (typeof Auth === 'undefined' || !Auth) return '';
  if (typeof Auth.normalizeRole === 'function') return Auth.normalizeRole(Auth.getUserRole?.());
  const value = String(Auth.getUserRole?.() ?? '').trim().toLowerCase();
  if (value === '3' || value === 'cinemastaff') return 'cinemastaff';
  if (value === '2' || value === 'admin') return 'admin';
  if (value === '1' || value === 'poweruser') return 'poweruser';
  if (value === '0' || value === 'user') return 'user';
  return value;
}

function normalizeOperationalCinemas(data, capability) {
  const cinemas = normalizeCollection(data?.cinemas ?? data?.Cinemas ?? data);
  const pascalCapability = capability.charAt(0).toUpperCase() + capability.slice(1);
  return cinemas
    .filter(c => c && (c[capability] ?? c[pascalCapability]) !== false)
    .map(c => ({
      id: c.cinemaId ?? c.CinemaId ?? c.id,
      nome: c.cinemaNome ?? c.CinemaNome ?? c.nome ?? '',
      citta: c.cinemaCitta ?? c.CinemaCitta ?? c.citta ?? ''
    }))
    .filter(c => c.id != null);
}

document.addEventListener('DOMContentLoaded', async () => {
  currentRole = getCurrentRole();
  loadValidationMode();
  await loadCinemas();
  populateCinemaSelect();
  setupStaticActions();
  setupInputListeners();
  updateModeUI();
  checkQueryCode();
});

function setupStaticActions() {
  document.getElementById('btn-mode-normal')?.addEventListener('click', () => setValidationMode('normal'));
  document.getElementById('btn-mode-auto')?.addEventListener('click', () => setValidationMode('auto'));
  document.getElementById('btn-scan-toggle')?.addEventListener('click', () => toggleScanner());
  document.getElementById('btn-lookup')?.addEventListener('click', () => lookupTicket());
  document.getElementById('btn-stop-scanner')?.addEventListener('click', () => stopScanner());
  document.getElementById('lookup-actions')?.addEventListener('click', (event) => {
    const action = event.target.closest('[data-ticket-action]');
    if (!action) return;
    if (action.getAttribute('data-ticket-action') === 'validate') {
      validateTicket();
    }
  });
}

function loadValidationMode() {
  try {
    const saved = localStorage.getItem('cb_validation_mode');
    if (saved === 'auto') validationMode = 'auto';
  } catch (e) { /* ignore */ }
}

function saveValidationMode() {
  try {
    localStorage.setItem('cb_validation_mode', validationMode);
  } catch (e) { /* ignore */ }
}

function setValidationMode(mode) {
  validationMode = mode;
  saveValidationMode();
  updateModeUI();
}

function updateModeUI() {
  const normalBtn = document.getElementById('btn-mode-normal');
  const autoBtn = document.getElementById('btn-mode-auto');
  const hint = document.getElementById('auto-mode-hint');
  const lookupBtn = document.getElementById('btn-lookup');
  const description = document.getElementById('mode-description');

  if (normalBtn && autoBtn) {
    if (validationMode === 'auto') {
      normalBtn.classList.remove('btn-gold');
      normalBtn.classList.add('btn-outline-brand');
      autoBtn.classList.remove('btn-outline-brand');
      autoBtn.classList.add('btn-gold');
    } else {
      normalBtn.classList.remove('btn-outline-brand');
      normalBtn.classList.add('btn-gold');
      autoBtn.classList.remove('btn-gold');
      autoBtn.classList.add('btn-outline-brand');
    }
  }

  if (hint) {
    hint.classList.toggle('hidden', validationMode !== 'auto');
  }

  if (lookupBtn) {
    if (validationMode === 'auto') {
      setButtonIconText(lookupBtn, 'fa-solid fa-bolt mr-2', 'Valida');
      lookupBtn.classList.add('bg-brand-emerald');
    } else {
      setButtonIconText(lookupBtn, 'fa-solid fa-search mr-2', 'Verifica');
      lookupBtn.classList.remove('bg-brand-emerald');
    }
  }

  if (description) {
    description.textContent = validationMode === 'auto'
      ? 'Modalità rapida: inserisci il codice e la validazione parte automaticamente'
      : 'Valida i biglietti all\'ingresso del cinema';
  }
}

async function loadCinemas() {
  try {
    if (currentRole === 'cinemastaff') {
      allCinemas = normalizeOperationalCinemas(await API.getOperationalCinemas(), 'canValidateTickets');
      return;
    }

    allCinemas = normalizeCollection(await API.getCinemas());
  } catch (e) {
    console.error('Error loading cinemas:', e);
  }
}

function populateCinemaSelect() {
  const select = document.getElementById('validazione-cinema');
  if (!select) return;

  if (allCinemas.length === 0) {
    replaceElementChildren(select, createOption('', 'Nessun cinema autorizzato'));
    select.disabled = true;
    selectedCinemaId = null;
    localStorage.removeItem('cb_validation_cinema');
    return;
  }

  select.disabled = false;
  const options = [createOption('', 'Seleziona cinema operativo...')];
  allCinemas.forEach((cinema) => {
    options.push(createOption(cinema.id, `${cinema.nome} - ${cinema.citta}`));
  });
  replaceElementChildren(select, ...options);

  const saved = localStorage.getItem('cb_validation_cinema');
  if (saved && allCinemas.some(c => String(c.id) === saved)) {
    select.value = saved;
    selectedCinemaId = Number(saved);
  } else if (currentRole === 'cinemastaff' && allCinemas.length === 1) {
    select.value = String(allCinemas[0].id);
    selectedCinemaId = Number(allCinemas[0].id);
    localStorage.setItem('cb_validation_cinema', String(selectedCinemaId));
  } else if (saved) {
    localStorage.removeItem('cb_validation_cinema');
  }

  select.addEventListener('change', () => {
    selectedCinemaId = select.value ? Number(select.value) : null;
    if (selectedCinemaId) {
      localStorage.setItem('cb_validation_cinema', String(selectedCinemaId));
    } else {
      localStorage.removeItem('cb_validation_cinema');
    }
  });
}

function setupInputListeners() {
  const input = document.getElementById('ticket-code-input');
  if (!input) return;

  input.addEventListener('keydown', (e) => {
    if (e.key === 'Enter') {
      e.preventDefault();
      if (validationMode === 'auto') {
        autoValidate();
      } else {
        lookupTicket();
      }
    }
  });
}

function checkQueryCode() {
  const params = new URLSearchParams(window.location.search);
  const code = params.get('codice');
  if (!code) return;

  const input = document.getElementById('ticket-code-input');
  if (!input) return;
  input.value = code;

  if (validationMode === 'auto') {
    if (selectedCinemaId) {
      // Cinema già noto — valida subito con un piccolo delay per stabilità DOM
      setTimeout(() => autoValidate(), 150);
    } else {
      // Auto mode ma cinema non ancora selezionato — avviso chiaro
      showToast('Seleziona il cinema operativo per attivare la validazione automatica', 'warning');
      document.getElementById('ticket-code-input')?.focus();
    }
  } else {
    lookupTicket();
  }
}

async function autoValidate() {
  if (autoValidatePending) return;

  if (!selectedCinemaId) {
    showToast('Seleziona il cinema operativo prima di validare', 'warning');
    return;
  }

  const code = document.getElementById('ticket-code-input')?.value?.trim();
  if (!code) {
    showToast('Inserisci un codice biglietto', 'warning');
    return;
  }

  autoValidatePending = true;
  const btn = document.getElementById('btn-lookup');
  const statusEl = document.getElementById('auto-validate-status');
  const lookupResult = document.getElementById('lookup-result');
  const validationResult = document.getElementById('validation-result');
  const input = document.getElementById('ticket-code-input');

  if (btn) {
    btn.disabled = true;
    setButtonIconText(btn, 'fa-solid fa-spinner fa-spin mr-2', 'Validazione...');
  }
  if (statusEl) statusEl.classList.remove('hidden');
  if (lookupResult) lookupResult.classList.add('hidden');
  if (validationResult) validationResult.classList.add('hidden');

  try {
    const result = await API.validateTicket({
      codiceBiglietto: code,
      cinemaId: selectedCinemaId
    });

    if (validationResult) {
      if (result.success) {
        const ticket = result.ticket;
        renderValidationResult(validationResult, renderValidationSuccess(result, ticket));
        if (ticket) addRecentValidation({
          codiceBiglietto: ticket.codiceBiglietto || code,
          filmTitolo: ticket.filmTitolo,
          salaNome: ticket.salaNome,
          fila: ticket.fila,
          numero: ticket.numero
        }, true);
      } else {
        renderValidationResult(validationResult, renderValidationError(result));
      }
    }

    if (input) {
      input.value = '';
      input.focus();
    }
    currentLookupData = null;
  } catch (error) {
    handleApiError(error);
    if (validationResult) {
      renderValidationResult(validationResult, renderExceptionError(error));
    }
  } finally {
    autoValidatePending = false;
    if (btn) {
      if (validationMode === 'auto') {
        setButtonIconText(btn, 'fa-solid fa-bolt mr-2', 'Valida');
        btn.classList.add('bg-brand-emerald');
      } else {
        setButtonIconText(btn, 'fa-solid fa-search mr-2', 'Verifica');
      }
      btn.disabled = false;
    }
    if (statusEl) statusEl.classList.add('hidden');
  }
}

async function lookupTicket() {
  if (validationMode === 'auto' && selectedCinemaId) {
    await autoValidate();
    return;
  }

  const code = document.getElementById('ticket-code-input')?.value?.trim();
  if (!code) {
    showToast('Inserisci un codice biglietto', 'warning');
    return;
  }

  if (currentRole === 'cinemastaff' && !selectedCinemaId) {
    showToast('Seleziona il cinema operativo prima di verificare il biglietto', 'warning');
    return;
  }

  const lookupResult = document.getElementById('lookup-result');
  const lookupDetail = document.getElementById('lookup-detail');
  const lookupActions = document.getElementById('lookup-actions');
  const validationResult = document.getElementById('validation-result');

  if (validationResult) validationResult.classList.add('hidden');
  replaceElementChildren(lookupDetail, createParagraph('text-sm text-brand-on-surface-variant', 'Caricamento...'));
  replaceElementChildren(lookupActions);
  if (lookupResult) lookupResult.classList.remove('hidden');

  try {
    const ticket = await API.lookupTicket(code, selectedCinemaId);
    currentLookupData = ticket;
    renderLookupDetail(ticket);
  } catch (error) {
    currentLookupData = null;
    if (lookupResult) lookupResult.classList.remove('hidden');
    replaceElementChildren(lookupDetail, createLookupErrorCard(error.message || 'Codice non riconosciuto'));
    replaceElementChildren(lookupActions);
  }
}

function renderLookupDetail(ticket) {
  const lookupDetail = document.getElementById('lookup-detail');
  const lookupActions = document.getElementById('lookup-actions');
  if (!lookupDetail || !lookupActions) return;

  const alreadyValidated = ticket.stato === 'Validated' || ticket.validatoAtUtc;
  const startDate = ticket.startAtUtc ? parseUtcDateTime(ticket.startAtUtc).toLocaleString('it-IT', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' }) : '-';

  const grid = createElement('div', 'grid grid-cols-1 sm:grid-cols-2 gap-4');
  grid.append(
    createLookupInfoCard('Film', ticket.filmTitolo || '-'),
    createLookupInfoCard('Cinema', `${ticket.cinemaNome || '-'} - ${ticket.cinemaCitta || ''}`),
    createLookupInfoCard('Data/Ora', startDate),
    createLookupInfoCard('Posto', `${ticket.salaNome || 'Sala'} - ${ticket.settore || ''} Fila ${ticket.fila} Posto ${ticket.numero}`),
    createLookupInfoCard('Codice Biglietto', ticket.codiceBiglietto || '-', 'text-sm font-mono font-semibold text-brand-on-surface'),
    createLookupInfoCard('Stato', alreadyValidated ? 'Già Validato' : 'Non Validato', `text-sm font-semibold ${alreadyValidated ? 'text-brand-emerald' : 'text-brand-gold'}`)
  );
  replaceElementChildren(lookupDetail, grid);

  if (alreadyValidated) {
    const wrapper = createElement('div', 'w-full p-4 bg-brand-surface-container rounded-xl');
    const message = createParagraph('text-sm text-brand-on-surface-variant');
    message.append(
      createIcon('fa-solid fa-circle-check text-brand-emerald mr-2'),
      document.createTextNode('Questo biglietto è già stato validato')
    );
    if (ticket.validatoAtUtc) {
      message.append(document.createTextNode(` il ${parseUtcDateTime(ticket.validatoAtUtc).toLocaleString('it-IT')}`));
    }
    wrapper.appendChild(message);
    replaceElementChildren(lookupActions, wrapper);
  } else {
    const button = createElement('button', 'btn-gold px-6 py-3 rounded-lg text-sm font-medium w-full sm:w-auto');
    button.type = 'button';
    button.id = 'btn-validate';
    button.setAttribute('data-ticket-action', 'validate');
    button.append(createIcon('fa-solid fa-check mr-2'), document.createTextNode('Valida Biglietto'));
    replaceElementChildren(
      lookupActions,
      button,
      createParagraph('text-xs text-brand-on-surface-variant self-end', 'Assicurati che il cinema operativo sia corretto')
    );
  }
}

async function validateTicket() {
  if (!currentLookupData) return;

  if (!selectedCinemaId) {
    showToast('Seleziona il cinema operativo prima di validare', 'warning');
    return;
  }

  const btn = document.getElementById('btn-validate');
  if (btn) {
    btn.disabled = true;
    setButtonIconText(btn, 'fa-solid fa-spinner fa-spin mr-2', 'Validazione...');
  }

  try {
    const result = await API.validateTicket({
      codiceBiglietto: currentLookupData.codiceBiglietto,
      cinemaId: selectedCinemaId
    });

    const validationResult = document.getElementById('validation-result');
    if (validationResult) {
      if (result.success) {
        renderValidationResult(validationResult, renderValidationSuccess(result, currentLookupData));
        addRecentValidation(currentLookupData, true);
      } else {
        renderValidationResult(validationResult, renderValidationError(result));
      }
    }

    document.getElementById('lookup-result').classList.add('hidden');
    document.getElementById('ticket-code-input').value = '';
    currentLookupData = null;
    document.getElementById('ticket-code-input').focus();
  } catch (error) {
    handleApiError(error);
    if (btn) {
      btn.disabled = false;
      setButtonIconText(btn, 'fa-solid fa-check mr-2', 'Valida Biglietto');
    }
  }
}

function renderValidationSuccess(result, ticket) {
  const startDate = ticket?.startAtUtc ? parseUtcDateTime(ticket.startAtUtc).toLocaleString('it-IT', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit' }) : '-';
  return createValidationResultCard({
    cardClassName: 'validazione-success',
    iconClassName: 'fa-solid fa-circle-check',
    title: 'Biglietto Validato',
    message: result.message || 'Validazione completata con successo',
    details: [
      { label: 'Film', value: ticket?.filmTitolo || '-' },
      { label: 'Posto', value: `F${ticket?.fila || '-'} P${ticket?.numero || '-'}` },
      { label: 'Data/Ora', value: startDate }
    ]
  });
}

function renderValidationError(result) {
  return createValidationResultCard({
    cardClassName: 'validazione-error',
    iconClassName: 'fa-solid fa-circle-xmark',
    title: 'Validazione Fallita',
    message: result.message || 'Impossibile validare il biglietto'
  });
}

function renderExceptionError(error) {
  return createValidationResultCard({
    cardClassName: 'validazione-error',
    iconClassName: 'fa-solid fa-circle-xmark',
    title: 'Validazione Fallita',
    message: error.message || 'Impossibile validare il biglietto'
  });
}

function addRecentValidation(ticket, success) {
  recentValidations.unshift({
    codice: ticket.codiceBiglietto || '-',
    film: ticket.filmTitolo || '-',
    posto: `${ticket.salaNome || '-'} - F${ticket.fila || '-'} P${ticket.numero || '-'}`,
    time: new Date().toLocaleTimeString('it-IT'),
    success
  });

  if (recentValidations.length > 10) recentValidations.pop();
  renderRecentValidations();
}

function renderRecentValidations() {
  const container = document.getElementById('recent-validations');
  if (!container) return;

  if (!recentValidations.length) {
    replaceElementChildren(container, createParagraph('text-sm text-brand-on-surface-variant', 'Nessuna validazione recente'));
    return;
  }

  const items = recentValidations.map((validation) => {
    const row = createElement('div', 'flex items-center justify-between py-2 border-b border-brand-outline-variant/10 last:border-0');
    const left = createElement('div', 'flex items-center gap-3');
    const icon = createIcon(`fa-solid ${validation.success ? 'fa-circle-check text-brand-emerald' : 'fa-circle-xmark text-brand-error'}`);
    const textBlock = createElement('div');
    textBlock.append(
      createParagraph('text-sm font-medium text-brand-on-surface', validation.film),
      createParagraph('text-xs text-brand-on-surface-variant', `${validation.posto} — ${validation.codice}`)
    );
    left.append(icon, textBlock);
    row.append(left, createElement('span', 'text-xs text-brand-on-surface-variant', validation.time));
    return row;
  });

  replaceElementChildren(container, ...items);
}

// ---- Scanner QR/Barcode ----

async function toggleScanner() {
  if (scannerActive) {
    stopScanner();
  } else {
    await startScanner();
  }
}

async function startScanner() {
  const container = document.getElementById('scanner-container');
  const video = document.getElementById('scanner-video');
  const toggleBtn = document.getElementById('btn-scan-toggle');
  if (!container || !video) return;

  if ('BarcodeDetector' in window) {
    try {
      const formats = await BarcodeDetector.getSupportedFormats();
      if (formats.length > 0) {
        scannerStream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment' } });
        video.srcObject = scannerStream;
        container.classList.remove('hidden');
        scannerActive = true;
        if (toggleBtn) {
          toggleBtn.replaceChildren();
          const icon = document.createElement('i');
          icon.className = 'fa-solid fa-stop text-brand-error text-xl';
          toggleBtn.appendChild(icon);
        }

        const detector = new BarcodeDetector({ formats });
        startBarcodeDetection(video, detector);
        return;
      }
    } catch (e) {
      console.warn('BarcodeDetector failed:', e);
    }
  }

  showToast('Scanner non supportato su questo browser. Inserisci il codice manualmente.', 'warning');
}

function startBarcodeDetection(video, detector) {
  const detect = async () => {
    if (!scannerActive) return;
    try {
      const barcodes = await detector.detect(video);
      if (barcodes.length > 0) {
        const code = barcodes[0].rawValue;
        const input = document.getElementById('ticket-code-input');
        if (input) input.value = code;
        stopScanner();
        if (validationMode === 'auto' && selectedCinemaId) {
          autoValidate();
        } else {
          lookupTicket();
        }
        return;
      }
    } catch (e) { /* retry */ }
    scannerAnimationId = requestAnimationFrame(detect);
  };
  detect();
}

function stopScanner() {
  scannerActive = false;
  if (scannerAnimationId) {
    cancelAnimationFrame(scannerAnimationId);
    scannerAnimationId = null;
  }
  if (scannerStream) {
    scannerStream.getTracks().forEach(track => track.stop());
    scannerStream = null;
  }
  const container = document.getElementById('scanner-container');
  const toggleBtn = document.getElementById('btn-scan-toggle');
  if (container) container.classList.add('hidden');
  if (toggleBtn) {
    toggleBtn.replaceChildren();
    const icon = document.createElement('i');
    icon.className = 'fa-solid fa-qrcode text-xl';
    toggleBtn.appendChild(icon);
  }
}
