let allCinemas = [];
let selectedCinemaId = null;
let allSale = [];
let editingSalaId = null;
let editingSalaCinemaId = null;
let seatLayoutSeats = [];
let editorSalaId = null;
let editorSalaName = '';
let wheelchairMode = false;
let toggleActiveMode = false;

const TIPO_SALA_LABELS = { 0: '2D', 1: '3D', 2: 'ISENSE', 3: 'XL' };

function normalizeCollection(data) {
  if (Array.isArray(data)) return data;
  if (Array.isArray(data?.$values)) return data.$values;
  if (Array.isArray(data?.items)) return data.items;
  return [];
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

function createSalaStatusBadge(isActive) {
  const badge = document.createElement('span');
  badge.className = isActive
    ? 'chip-active inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium'
    : 'chip-past inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium';
  badge.textContent = isActive ? 'Attiva' : 'Non attiva';
  return badge;
}

document.addEventListener('DOMContentLoaded', async () => {
  setupStaticControls();
  await loadCinemas();
  setupCinemaFilter();
  setupSalaForm();
});

function setupStaticControls() {
  document.getElementById('btn-add-sala')?.addEventListener('click', openCreateSalaModal);
  document.getElementById('close-sala-modal-btn')?.addEventListener('click', closeSalaModal);
  document.getElementById('cancel-sala-modal-btn')?.addEventListener('click', closeSalaModal);
  document.getElementById('close-seat-editor-btn')?.addEventListener('click', closeSeatEditor);
  document.getElementById('generate-seat-grid-btn')?.addEventListener('click', generateSeatGrid);
  document.getElementById('clear-seat-grid-btn')?.addEventListener('click', clearSeatGrid);
  document.getElementById('toggle-wheelchair-seat-btn')?.addEventListener('click', toggleWheelchairSeat);
  document.getElementById('toggle-seat-active-btn')?.addEventListener('click', toggleSeatActive);
  document.getElementById('cancel-seat-editor-btn')?.addEventListener('click', closeSeatEditor);
  document.getElementById('save-seat-layout-btn')?.addEventListener('click', saveSeatLayout);
  document.getElementById('cancel-delete-modal-btn')?.addEventListener('click', closeDeleteModal);
}

function closeSalaModal() {
  document.getElementById('sala-modal')?.classList.add('hidden');
}

function closeSeatEditor() {
  document.getElementById('seat-editor-modal')?.classList.add('hidden');
}

function closeDeleteModal() {
  document.getElementById('delete-modal')?.classList.add('hidden');
}

async function loadCinemas() {
  try {
    allCinemas = normalizeCollection(await API.getCinemas());
    populateCinemaSelect();
  } catch (error) {
    console.error('Error loading cinemas:', error);
  }
}

function populateCinemaSelect() {
  const select = document.getElementById('cinema-filter-select');
  if (!select) return;

  const options = document.createDocumentFragment();
  const placeholderOption = document.createElement('option');
  placeholderOption.value = '';
  placeholderOption.textContent = 'Seleziona un cinema...';
  options.appendChild(placeholderOption);

  allCinemas.forEach((cinema) => {
    const option = document.createElement('option');
    option.value = String(cinema.id ?? '');
    option.textContent = `${cinema.nome || ''} - ${cinema.citta || ''}`;
    options.appendChild(option);
  });

  select.replaceChildren(options);
}

function setupCinemaFilter() {
  const select = document.getElementById('cinema-filter-select');
  const addBtn = document.getElementById('btn-add-sala');
  if (!select) return;

  select.addEventListener('change', async () => {
    selectedCinemaId = select.value ? Number(select.value) : null;
    if (addBtn) addBtn.disabled = !selectedCinemaId;
    if (selectedCinemaId) {
      await loadSale();
    } else {
      const tableBody = document.getElementById('sale-table-body');
      if (tableBody) {
        tableBody.replaceChildren(createMessageRow(7, 'Seleziona un cinema per visualizzare le sale', 'text-brand-on-surface-variant'));
      }
    }
  });
}

async function loadSale() {
  const tableBody = document.getElementById('sale-table-body');
  if (!tableBody || !selectedCinemaId) return;

  try {
    allSale = normalizeCollection(await API.getSale(selectedCinemaId));
    renderSale(allSale);
  } catch (error) {
    handleApiError(error);
    if (tableBody) {
      tableBody.replaceChildren(createMessageRow(7, 'Errore nel caricamento delle sale', 'text-brand-error'));
    }
  }
}

function renderSale(sale) {
  const tableBody = document.getElementById('sale-table-body');
  if (!tableBody) return;

  if (!sale.length) {
    tableBody.replaceChildren(createMessageRow(7, 'Nessuna sala configurata per questo cinema', 'text-brand-on-surface-variant'));
    return;
  }

  const fragment = document.createDocumentFragment();

  sale.forEach((s) => {
    const tipoLabel = TIPO_SALA_LABELS[s.tipoSala] || s.tipoSala;
    const postoCount = s.posti ? s.posti.length : 0;
    const salaName = s.nome || `Sala ${s.numeroProgressivo}`;

    const row = document.createElement('tr');
    row.className = 'row-hover';

    const statusCell = document.createElement('td');
    statusCell.className = 'px-6 py-4 whitespace-nowrap';
    statusCell.appendChild(createSalaStatusBadge(s.isAttiva));

    const actionsCell = document.createElement('td');
    actionsCell.className = 'px-6 py-4 whitespace-nowrap text-sm font-medium';

    const editButton = document.createElement('button');
    editButton.type = 'button';
    editButton.dataset.salaAction = 'edit';
    editButton.dataset.salaId = String(s.id ?? '');
    editButton.className = 'text-brand-gold hover:text-brand-gold-dark mr-3';
    editButton.title = 'Modifica sala';
    editButton.appendChild(createIcon('fa-solid fa-pencil'));

    const editorButton = document.createElement('button');
    editorButton.type = 'button';
    editorButton.dataset.salaAction = 'editor';
    editorButton.dataset.salaId = String(s.id ?? '');
    editorButton.dataset.salaName = salaName;
    editorButton.className = 'text-brand-cyan hover:text-brand-cyan-light mr-3';
    editorButton.title = 'Editor piantina';
    editorButton.appendChild(createIcon('fa-solid fa-chair'));

    const deleteButton = document.createElement('button');
    deleteButton.type = 'button';
    deleteButton.dataset.salaAction = 'delete';
    deleteButton.dataset.salaId = String(s.id ?? '');
    deleteButton.dataset.salaName = salaName;
    deleteButton.className = 'text-red-600 hover:text-red-900';
    deleteButton.title = 'Elimina sala';
    deleteButton.appendChild(createIcon('fa-solid fa-trash'));

    actionsCell.append(editButton, editorButton, deleteButton);

    row.append(
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface font-medium', s.numeroProgressivo),
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface', salaName),
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface', tipoLabel),
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface', `€${(s.supplemento || 0).toFixed(2)}`),
      statusCell,
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant', postoCount),
      actionsCell
    );

    fragment.appendChild(row);
  });

  tableBody.replaceChildren(fragment);

  if (tableBody.dataset.bound !== 'true') {
    tableBody.addEventListener('click', (event) => {
      const button = event.target.closest('[data-sala-action]');
      if (!button || !tableBody.contains(button)) return;

      const action = button.getAttribute('data-sala-action');
      const salaId = Number(button.getAttribute('data-sala-id'));
      const salaName = button.getAttribute('data-sala-name') || '';
      if (!Number.isFinite(salaId)) return;

      if (action === 'edit') {
        editSala(salaId);
        return;
      }

      if (action === 'editor') {
        openSeatEditor(salaId, salaName);
        return;
      }

      if (action === 'delete') {
        deleteSala(salaId, salaName);
      }
    });

    tableBody.dataset.bound = 'true';
  }
}

function openCreateSalaModal() {
  if (!selectedCinemaId) return;
  const form = document.getElementById('sala-form');
  if (!form) return;
  form.reset();
  editingSalaId = null;
  editingSalaCinemaId = selectedCinemaId;
  document.getElementById('modal-title').textContent = 'Aggiungi Sala';
  document.getElementById('sala-attiva').checked = true;
  document.getElementById('sala-modal').classList.remove('hidden');
}

async function editSala(salaId) {
  try {
    const sala = await API.getSala(salaId);
    if (!sala) { showToast('Sala non trovata', 'danger'); return; }
    const form = document.getElementById('sala-form');
    if (!form) return;
    editingSalaId = salaId;
    editingSalaCinemaId = sala.cinemaId;
    document.getElementById('modal-title').textContent = 'Modifica Sala';
    document.getElementById('sala-numero').value = sala.numeroProgressivo || '';
    document.getElementById('sala-tipo').value = sala.tipoSala != null ? sala.tipoSala : 0;
    document.getElementById('sala-nome').value = sala.nome || '';
    document.getElementById('sala-supplemento').value = sala.supplemento || 0;
    document.getElementById('sala-attiva').checked = sala.isAttiva !== false;
    document.getElementById('sala-modal').classList.remove('hidden');
  } catch (error) {
    handleApiError(error);
  }
}

function setupSalaForm() {
  const form = document.getElementById('sala-form');
  if (!form) return;

  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    const data = {
      cinemaId: editingSalaCinemaId,
      numeroProgressivo: Number(form.numeroProgressivo.value),
      tipoSala: Number(form.tipoSala.value),
      nome: form.nome.value || null,
      supplemento: Number(form.supplemento.value) || 0,
      isAttiva: form.isAttiva.checked
    };

    try {
      if (editingSalaId) {
        await API.updateSala(editingSalaId, {
          tipoSala: data.tipoSala,
          nome: data.nome,
          supplemento: data.supplemento,
          isAttiva: data.isAttiva
        });
        showToast('Sala aggiornata con successo');
      } else {
        await API.createSala(editingSalaCinemaId, data);
        showToast('Sala creata con successo');
      }
      closeSalaModal();
      await loadSale();
    } catch (error) {
      handleApiError(error);
    }
  });
}

async function deleteSala(salaId, name) {
  document.getElementById('delete-message').textContent = `Sei sicuro di voler eliminare "${name}"?`;
  document.getElementById('delete-modal').classList.remove('hidden');
  setElementHandler(document.getElementById('confirm-delete-btn'), 'click', async () => {
    try {
      await API.deleteSala(salaId);
      showToast('Sala eliminata con successo');
      closeDeleteModal();
      await loadSale();
    } catch (error) {
      handleApiError(error);
      closeDeleteModal();
    }
  });
}

// ---- Seat Layout Editor ----

async function openSeatEditor(salaId, salaName) {
  editorSalaId = salaId;
  editorSalaName = salaName;
  document.getElementById('seat-editor-title').textContent = `Editor Piantina - ${salaName}`;
  document.getElementById('seat-editor-subtitle').textContent = 'Usa i controlli per generare la piantina. Clicca sui posti per selezionarli, poi usa i pulsanti per modificarne lo stato.';

  try {
    const posti = normalizeCollection(await API.getSalaPosti(salaId));
    seatLayoutSeats = posti.map(p => ({
      id: p.id,
      salaId: p.salaId,
      settore: p.settore || 'PLATEA',
      fila: p.fila,
      numero: p.numero,
      posX: p.posX || 0,
      posY: p.posY || 0,
      isWheelchair: p.isWheelchair || false,
      isAttivo: p.isAttivo !== false
    }));
    renderSeatGrid();
  } catch (error) {
    handleApiError(error);
  }

  document.getElementById('seat-editor-modal').classList.remove('hidden');
}

function generateSeatGrid() {
  const sectorName = document.getElementById('seat-sector').value || 'PLATEA';
  const rows = parseInt(document.getElementById('seat-rows').value) || 5;
  const cols = parseInt(document.getElementById('seat-cols').value) || 10;

  const existingIds = new Set(seatLayoutSeats.map(s => s.id));
  const maxId = seatLayoutSeats.reduce((max, s) => Math.max(max, s.id || 0), 0);

  let nextId = maxId + 1;
  const newSeats = [];

  for (let r = 0; r < rows; r++) {
    for (let c = 0; c < cols; c++) {
      const fila = r + 1;
      const numero = c + 1;
      const exists = seatLayoutSeats.find(s => s.settore === sectorName && s.fila === fila && s.numero === numero);
      if (!exists) {
        newSeats.push({
          id: nextId++,
          salaId: editorSalaId || 0,
          settore: sectorName,
          fila: fila,
          numero: numero,
          posX: c,
          posY: r,
          isWheelchair: false,
          isAttivo: true
        });
      }
    }
  }

  seatLayoutSeats = [...seatLayoutSeats, ...newSeats];
  renderSeatGrid();
}

function clearSeatGrid() {
  seatLayoutSeats = [];
  renderSeatGrid();
}

function toggleWheelchairSeat() {
  wheelchairMode = !wheelchairMode;
  toggleActiveMode = false;
  updateToolButtons();
}

function toggleSeatActive() {
  toggleActiveMode = !toggleActiveMode;
  wheelchairMode = false;
  updateToolButtons();
}

function updateToolButtons() {
  const whBtn = document.querySelector('#seat-editor-modal button[title*="disabile"]');
  const actBtn = document.querySelector('#seat-editor-modal button[title*="Attiva"]');
  if (whBtn) {
    whBtn.classList.toggle('btn-gold', wheelchairMode);
    whBtn.classList.toggle('btn-outline-brand', !wheelchairMode);
  }
  if (actBtn) {
    actBtn.classList.toggle('btn-gold', toggleActiveMode);
    actBtn.classList.toggle('btn-outline-brand', !toggleActiveMode);
  }
}

function onSeatClick(seatIndex) {
  if (wheelchairMode) {
    seatLayoutSeats[seatIndex].isWheelchair = !seatLayoutSeats[seatIndex].isWheelchair;
    wheelchairMode = false;
    updateToolButtons();
  } else if (toggleActiveMode) {
    seatLayoutSeats[seatIndex].isAttivo = !seatLayoutSeats[seatIndex].isAttivo;
    toggleActiveMode = false;
    updateToolButtons();
  }
  renderSeatGrid();
}

function renderSeatGrid() {
  const container = document.getElementById('seat-grid-container');
  const countLabel = document.getElementById('seat-count-label');
  if (!container) return;

  if (!seatLayoutSeats.length) {
    const emptyMessage = document.createElement('p');
    emptyMessage.className = 'text-sm text-brand-on-surface-variant text-center';
    emptyMessage.textContent = 'Usa "Genera" per creare la piantina';
    container.replaceChildren(emptyMessage);
    if (countLabel) countLabel.textContent = '';
    return;
  }

  const groups = {};
  seatLayoutSeats.forEach((seat, idx) => {
    const key = seat.settore;
    if (!groups[key]) groups[key] = [];
    groups[key].push({ ...seat, _idx: idx });
  });

  const activeCount = seatLayoutSeats.filter(s => s.isAttivo).length;

  const fragment = document.createDocumentFragment();

  for (const [settore, seats] of Object.entries(groups)) {
    const maxFila = Math.max(...seats.map(s => s.fila));
    const maxNumero = Math.max(...seats.map(s => s.numero));

    const settoreBlock = document.createElement('div');
    settoreBlock.className = 'mb-4';

    const settoreTitle = document.createElement('p');
    settoreTitle.className = 'text-xs font-semibold text-brand-on-surface-variant mb-2 uppercase tracking-wider';
    settoreTitle.textContent = settore;

    const settoreGrid = document.createElement('div');
    settoreGrid.className = 'flex flex-col items-center gap-2';

    for (let r = 1; r <= maxFila; r++) {
      const row = document.createElement('div');
      row.className = 'flex items-center gap-2';

      const rowLabel = document.createElement('span');
      rowLabel.className = 'text-xs text-brand-on-surface-variant w-6 text-right';
      rowLabel.textContent = String.fromCharCode(64 + r);
      row.appendChild(rowLabel);

      for (let c = 1; c <= maxNumero; c++) {
        const seat = seats.find(s => s.fila === r && s.numero === c);
        if (seat) {
          let seatClass = 'seat-available';
          if (!seat.isAttivo) seatClass = 'seat-inactive';
          else if (seat.isWheelchair) seatClass = 'seat-wheelchair';

          const seatButton = document.createElement('button');
          seatButton.type = 'button';
          seatButton.dataset.seatIndex = String(seat._idx);
          seatButton.className = `seat-btn ${seatClass} w-7 h-7 rounded text-[10px] font-medium transition-colors`;
          seatButton.title = `Fila ${seat.fila} Posto ${seat.numero}${seat.isWheelchair ? ' ♿' : ''}${!seat.isAttivo ? ' (disattivato)' : ''}`;
          seatButton.textContent = String(seat.numero);
          row.appendChild(seatButton);
        } else {
          const placeholder = document.createElement('span');
          placeholder.className = 'w-7 h-7';
          row.appendChild(placeholder);
        }
      }

      settoreGrid.appendChild(row);
    }

    settoreBlock.append(settoreTitle, settoreGrid);
    fragment.appendChild(settoreBlock);
  }

  container.replaceChildren(fragment);
  if (countLabel) countLabel.textContent = `Totale posti: ${seatLayoutSeats.length} (attivi: ${activeCount})`;

  if (container.dataset.bound !== 'true') {
    container.addEventListener('click', (event) => {
      const seatButton = event.target.closest('[data-seat-index]');
      if (!seatButton || !container.contains(seatButton)) return;

      const seatIndex = Number(seatButton.getAttribute('data-seat-index'));
      if (Number.isFinite(seatIndex)) {
        onSeatClick(seatIndex);
      }
    });

    container.dataset.bound = 'true';
  }
}

async function saveSeatLayout() {
  if (!editorSalaId) return;
  const posti = seatLayoutSeats.map(s => ({
    settore: s.settore || 'PLATEA',
    fila: s.fila,
    numero: s.numero,
    posX: s.posX || null,
    posY: s.posY || null,
    isWheelchair: s.isWheelchair || false,
    isAttivo: s.isAttivo !== false
  }));

  try {
    await API.saveSalaPosti(editorSalaId, { posti });
    showToast('Piantina salvata con successo');
    closeSeatEditor();
    await loadSale();
  } catch (error) {
    handleApiError(error);
  }
}
