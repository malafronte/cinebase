// Categorie Page JavaScript
let allCategorie = [];

document.addEventListener('DOMContentLoaded', async () => {
  bindStaticActions();
  setupFormSubmit();
  await loadCategorie();
});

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

function createIcon(className) {
  const icon = document.createElement('i');
  icon.className = className;
  return icon;
}

async function loadCategorie() {
  const tableBody = document.getElementById('categorie-table-body');
  if (!tableBody) return;

  try {
    allCategorie = normalizeCollection(await API.getCategorie());
    renderCategorie(allCategorie);
  } catch (error) {
    handleApiError(error);
    tableBody.replaceChildren(createMessageRow(3, 'Errore nel caricamento delle categorie', 'text-brand-error'));
  }
}

function renderCategorie(categorie) {
  const tableBody = document.getElementById('categorie-table-body');
  if (!tableBody) return;

  if (!categorie.length) {
    tableBody.replaceChildren(createMessageRow(3, 'Nessuna categoria trovata', 'text-brand-on-surface-variant'));
    return;
  }

  const fragment = document.createDocumentFragment();

  categorie.forEach(categoria => {
    const row = document.createElement('tr');
    row.className = 'row-hover';

    const actionsCell = document.createElement('td');
    actionsCell.className = 'px-6 py-4 whitespace-nowrap text-sm font-medium';

    const editButton = document.createElement('button');
    editButton.type = 'button';
    editButton.dataset.categoriaAction = 'edit';
    editButton.dataset.categoriaId = String(categoria.id ?? '');
    editButton.dataset.categoriaName = categoria.nome || '';
    editButton.className = 'text-brand-gold hover:text-brand-gold-dark mr-3';
    editButton.appendChild(createIcon('fa-solid fa-pencil'));

    const deleteButton = document.createElement('button');
    deleteButton.type = 'button';
    deleteButton.dataset.categoriaAction = 'delete';
    deleteButton.dataset.categoriaId = String(categoria.id ?? '');
    deleteButton.dataset.categoriaName = categoria.nome || '';
    deleteButton.className = 'text-red-600 hover:text-red-900';
    deleteButton.appendChild(createIcon('fa-solid fa-trash'));

    actionsCell.append(editButton, deleteButton);

    row.append(
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant', categoria.id),
      createTextCell('px-6 py-4 whitespace-nowrap text-sm font-medium text-brand-on-surface', categoria.nome),
      actionsCell
    );

    fragment.appendChild(row);
  });

  tableBody.replaceChildren(fragment);

  if (tableBody.dataset.bound !== 'true') {
    tableBody.addEventListener('click', (event) => {
      const button = event.target.closest('[data-categoria-action]');
      if (!button || !tableBody.contains(button)) return;

      const id = Number(button.getAttribute('data-categoria-id'));
      const nome = button.getAttribute('data-categoria-name') || '';
      if (!Number.isFinite(id)) return;

      if (button.getAttribute('data-categoria-action') === 'edit') {
        editCategoria(id, nome);
        return;
      }

      if (button.getAttribute('data-categoria-action') === 'delete') {
        deleteCategoria(id, nome);
      }
    });

    tableBody.dataset.bound = 'true';
  }
}

function bindStaticActions() {
  document.getElementById('open-categoria-modal-btn')?.addEventListener('click', () => openModal('categoria-modal', 'Aggiungi Categoria'));
  document.getElementById('close-categoria-modal-btn')?.addEventListener('click', () => closeModal('categoria-modal'));
  document.getElementById('cancel-categoria-modal-btn')?.addEventListener('click', () => closeModal('categoria-modal'));
  document.getElementById('cancel-delete-modal-btn')?.addEventListener('click', closeDeleteModal);
}

function openModal(modalId, title = 'Aggiungi') {
  document.getElementById('modal-title').textContent = title;
  document.getElementById(modalId)?.classList.remove('hidden');
  const form = document.getElementById('categoria-form');
  form?.reset();
  if (form) {
    form.dataset.editId = '';
  }
}

function closeModal(modalId) {
  document.getElementById(modalId)?.classList.add('hidden');
}

function openDeleteModal(itemName, callback) {
  document.getElementById('delete-message').textContent = `Sei sicuro di voler eliminare la categoria "${itemName}"?`;
  document.getElementById('delete-modal')?.classList.remove('hidden');
  const confirmButton = document.getElementById('confirm-delete-btn');
  if (!confirmButton) return;

  confirmButton.onclick = async () => {
    await callback();
    closeDeleteModal();
  };
}

function closeDeleteModal() {
  document.getElementById('delete-modal')?.classList.add('hidden');
}

function setupFormSubmit() {
  const form = document.getElementById('categoria-form');
  if (!form) return;

  form.addEventListener('submit', async (e) => {
    e.preventDefault();

    const formData = new FormData(form);
    const nome = formData.get('nome')?.toString().trim();
    const editId = form.dataset.editId;

    if (!nome) {
      showToast('Il nome della categoria e obbligatorio', 'error');
      return;
    }

    try {
      if (editId) {
        await API.updateCategoria(editId, { nome });
        showToast('Categoria aggiornata con successo');
      } else {
        await API.createCategoria({ nome });
        showToast('Categoria creata con successo');
      }

      closeModal('categoria-modal');
      await loadCategorie();
    } catch (error) {
      handleApiError(error);
    }
  });
}

async function editCategoria(id, nome) {
  openModal('categoria-modal', 'Modifica Categoria');
  const form = document.getElementById('categoria-form');
  form.dataset.editId = id;
  form.querySelector('[name="nome"]').value = nome;
}

async function deleteCategoria(id, nome) {
  openDeleteModal(nome, async () => {
    try {
      await API.deleteCategoria(id);
      showToast('Categoria eliminata con successo');
      await loadCategorie();
    } catch (error) {
      handleApiError(error);
    }
  });
}
