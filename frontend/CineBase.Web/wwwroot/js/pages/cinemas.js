// Cinemas Page JavaScript
let allCinemas = [];

function normalizeCollection(data) {
  if (Array.isArray(data)) return data;
  if (Array.isArray(data?.$values)) return data.$values;
  if (Array.isArray(data?.items)) return data.items;
  return [];
}

document.addEventListener('DOMContentLoaded', async () => {
  await loadCinemas();
  setupFormSubmit();
});

async function loadCinemas() {
  const tableBody = document.getElementById('cinemas-table-body');
  if (!tableBody) return;
  
  try {
    const cinemas = normalizeCollection(await API.getCinemas());
    allCinemas = cinemas;
    renderCinemas(cinemas);
    updateStats(cinemas);
  } catch (error) {
    handleApiError(error);
    tableBody.innerHTML = '<tr><td colspan="5" class="px-6 py-4 text-center text-brand-error">Errore nel caricamento dei cinema</td></tr>';
  }
}

function renderCinemas(cinemas) {
  const tableBody = document.getElementById('cinemas-table-body');
  if (!tableBody) return;
  
  if (!cinemas.length) {
    tableBody.innerHTML = '<tr><td colspan="5" class="px-6 py-4 text-center text-brand-on-surface-variant">Nessun cinema trovato</td></tr>';
    return;
  }
  
  tableBody.innerHTML = cinemas.map(cinema => `
    <tr class="row-hover">
      <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant">${cinema.id}</td>
      <td class="px-6 py-4 whitespace-nowrap text-sm font-medium text-brand-on-surface">${cinema.nome}</td>
      <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant">${cinema.indirizzo || '-'}</td>
      <td class="px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant">${cinema.citta || '-'}</td>
      <td class="px-6 py-4 whitespace-nowrap text-sm font-medium">
        <button onclick="editCinema(${cinema.id})" class="text-brand-gold hover:text-brand-gold-dark mr-3">
          <i class="fa-solid fa-pencil"></i>
        </button>
        <button onclick="deleteCinema(${cinema.id}, '${cinema.nome}')" class="text-red-600 hover:text-red-900">
          <i class="fa-solid fa-trash"></i>
        </button>
      </td>
    </tr>
  `).join('');
}

function updateStats(cinemas) {
  const totalCinemasEl = document.getElementById('total-cinemas');
  if (totalCinemasEl) totalCinemasEl.textContent = String(cinemas.length);
}

function setupFormSubmit() {
  const form = document.getElementById('cinema-form');
  if (!form) return;
  
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    
    const data = serializeForm('cinema-form');
    delete data.telefono;
    const editId = form.dataset.editId;
    
    try {
      if (editId) {
        await API.updateCinema(editId, data);
        showToast('Cinema aggiornato con successo');
      } else {
        await API.createCinema(data);
        showToast('Cinema creato con successo');
      }
      
      closeModal('cinema-modal');
      loadCinemas();
    } catch (error) {
      handleApiError(error);
    }
  });
}

async function editCinema(id) {
  try {
    const cinema = await API.getCinema(id);
    
    if (!cinema) {
      showToast('Cinema non trovato', 'danger');
      return;
    }
    
    openModal('cinema-modal', 'Modifica Cinema');

    const form = document.getElementById('cinema-form');
    if (!form) return;
    
    form.dataset.editId = id;

    const nomeInput = form.querySelector('[name="nome"]');
    const indirizzoInput = form.querySelector('[name="indirizzo"]');
    const cittaInput = form.querySelector('[name="citta"]');

    if (nomeInput) nomeInput.value = cinema.nome || '';
    if (indirizzoInput) indirizzoInput.value = cinema.indirizzo || '';
    if (cittaInput) cittaInput.value = cinema.citta || '';
  } catch (error) {
    handleApiError(error);
  }
}

async function deleteCinema(id, name) {
  openDeleteModal(name, async () => {
    try {
      await API.deleteCinema(id);
      showToast('Cinema eliminato con successo');
      loadCinemas();
    } catch (error) {
      handleApiError(error);
    }
  });
}
