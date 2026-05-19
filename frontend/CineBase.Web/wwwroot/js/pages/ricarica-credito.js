let selectedUserId = null;
let selectedUserEmail = '';
let allCinemas = [];

function normalizeCollection(data) {
  if (Array.isArray(data)) return data;
  if (Array.isArray(data?.$values)) return data.$values;
  if (Array.isArray(data?.items)) return data.items;
  return [];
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

document.addEventListener('DOMContentLoaded', async () => {
  await loadCinemas();
  populateCinemaSelect();
  setupSearchControls();
  setupRicaricaForm();
  await loadRicaricheHistory();
});

function setupSearchControls() {
  document.getElementById('btn-search-user')?.addEventListener('click', () => {
    searchUser();
  });

  document.getElementById('user-search-input')?.addEventListener('keydown', (event) => {
    if (event.key !== 'Enter') return;
    event.preventDefault();
    searchUser();
  });

  document.getElementById('search-results')?.addEventListener('click', (event) => {
    const card = event.target.closest('[data-select-user-id]');
    if (!card) return;

    const id = Number(card.getAttribute('data-select-user-id'));
    const email = card.getAttribute('data-select-user-email') || '';
    const name = card.getAttribute('data-select-user-name') || '';
    const saldo = Number(card.getAttribute('data-select-user-saldo') || 0);
    if (!Number.isFinite(id)) return;

    selectUser(id, email, name, saldo);
  });
}

async function loadCinemas() {
  try { allCinemas = normalizeCollection(await API.getCinemas()); } catch (e) { console.error('Error loading cinemas:', e); }
}

function populateCinemaSelect() {
  const select = document.getElementById('ricarica-cinema');
  if (!select) return;

  const options = document.createDocumentFragment();
  const emptyOption = document.createElement('option');
  emptyOption.value = '';
  emptyOption.textContent = 'Nessuno';
  options.appendChild(emptyOption);

  allCinemas.forEach((cinema) => {
    const option = document.createElement('option');
    option.value = String(cinema.id ?? '');
    option.textContent = `${cinema.nome || ''} - ${cinema.citta || ''}`;
    options.appendChild(option);
  });

  select.replaceChildren(options);
}

async function searchUser() {
  const input = document.getElementById('user-search-input');
  const email = input?.value?.trim();
  if (!email) {
    showToast('Inserisci un indirizzo email', 'warning');
    return;
  }

  const resultsArea = document.getElementById('search-results-area');
  const results = document.getElementById('search-results');

  try {
    const users = normalizeCollection(await API.getUserByEmail(email));
    if (!users.length) {
      showToast('Nessun utente trovato con questa email', 'warning');
      resultsArea.classList.add('hidden');
      return;
    }

    resultsArea.classList.remove('hidden');
    const fragment = document.createDocumentFragment();

    users.forEach((user) => {
      const fullName = `${user.nome || ''} ${user.cognome || ''}`.trim();
      const saldo = Number(user.creditoResiduo || 0).toFixed(2);

      const card = document.createElement('div');
      card.className = 'card-elevated p-4 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 cursor-pointer hover:ring-2 hover:ring-brand-gold/30 transition-all';
      card.dataset.selectUserId = String(user.id ?? '');
      card.dataset.selectUserEmail = user.email || '';
      card.dataset.selectUserName = fullName;
      card.dataset.selectUserSaldo = saldo;

      const info = document.createElement('div');
      const name = document.createElement('p');
      name.className = 'text-sm font-medium text-brand-on-surface';
      name.textContent = fullName;
      const emailElement = document.createElement('p');
      emailElement.className = 'text-xs text-brand-on-surface-variant';
      emailElement.textContent = user.email || '';
      info.append(name, emailElement);

      const balance = document.createElement('div');
      balance.className = 'text-right';
      const balanceLabel = document.createElement('p');
      balanceLabel.className = 'text-xs text-brand-on-surface-variant';
      balanceLabel.textContent = 'Saldo attuale';
      const balanceValue = document.createElement('p');
      balanceValue.className = 'text-lg font-bold text-brand-gold';
      balanceValue.textContent = `\u20AC${saldo}`;
      balance.append(balanceLabel, balanceValue);

      card.append(info, balance);
      fragment.appendChild(card);
    });

    results.replaceChildren(fragment);
  } catch (error) {
    handleApiError(error);
  }
}

function selectUser(id, email, name, saldo) {
  selectedUserId = id;
  selectedUserEmail = email;

  document.getElementById('selected-user-name').textContent = name || 'Utente';
  document.getElementById('selected-user-email').textContent = email;
  document.getElementById('selected-user-saldo').textContent = `\u20AC${Number(saldo).toFixed(2)}`;
  document.getElementById('selected-user-panel').classList.remove('hidden');

  loadRicaricheHistory(email);
}

function setupRicaricaForm() {
  const form = document.getElementById('ricarica-form');
  if (!form) return;

  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    if (!selectedUserId) {
      showToast('Seleziona prima un utente dai risultati di ricerca', 'warning');
      return;
    }

    const importo = Number(form.importo.value);
    if (!importo || importo <= 0) {
      showToast('Inserisci un importo valido', 'warning');
      return;
    }

    const data = {
      userId: selectedUserId,
      importo: importo,
      note: form.note.value || null
    };

    const cinemaId = document.getElementById('ricarica-cinema')?.value;
    if (cinemaId) data.cinemaId = Number(cinemaId);

    try {
      const result = await API.ricaricaCredito(data);
      showToast('Ricarica effettuata con successo');

      const nuovoSaldo = result?.movimento?.saldoPost;
      if (nuovoSaldo != null) {
        document.getElementById('selected-user-saldo').textContent = `\u20AC${Number(nuovoSaldo).toFixed(2)}`;
      }

      form.reset();
      await loadRicaricheHistory(selectedUserEmail);
    } catch (error) {
      handleApiError(error);
    }
  });
}

async function loadRicaricheHistory(email) {
  const tableBody = document.getElementById('history-table-body');
  if (!tableBody) return;

  try {
    const movimenti = normalizeCollection(await API.getRicariche(email || undefined));
    const ricariche = movimenti.filter(m => m.tipo === 'Ricarica' || m.tipo === 'TopUp' || m.importo > 0);

    if (!ricariche.length) {
      tableBody.replaceChildren(createMessageRow(5, 'Nessuna ricarica trovata', 'text-brand-on-surface-variant'));
      return;
    }

    const fragment = document.createDocumentFragment();

    ricariche.slice(0, 20).forEach((movimento) => {
      const row = document.createElement('tr');
      row.className = 'row-hover';
      row.append(
        createTextCell('px-6 py-3 whitespace-nowrap text-sm text-brand-on-surface-variant', movimento.createdAtUtc ? formatDate(movimento.createdAtUtc) : '-'),
        createTextCell('px-6 py-3 whitespace-nowrap text-sm text-brand-on-surface', movimento.userEmail || '-'),
        createTextCell('px-6 py-3 whitespace-nowrap text-sm font-medium text-brand-emerald', `\u20AC${(movimento.importo || 0).toFixed(2)}`),
        createTextCell('px-6 py-3 whitespace-nowrap text-sm text-brand-on-surface-variant', movimento.operatoreEmail || '-'),
        createTextCell('px-6 py-3 text-sm text-brand-on-surface-variant max-w-xs truncate', movimento.note || '-')
      );
      fragment.appendChild(row);
    });

    tableBody.replaceChildren(fragment);
  } catch (error) {
    handleApiError(error);
    tableBody.replaceChildren(createMessageRow(5, 'Errore nel caricamento storico', 'text-brand-error'));
  }
}
