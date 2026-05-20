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

function createActionButton(action, categoriaId, className, title, iconClassName, categoriaName = '') {
  const button = document.createElement('button');
  button.type = 'button';
  button.className = className;
  button.title = title;
  button.setAttribute('aria-label', title);
  button.dataset.categoriaAction = action;
  button.dataset.categoriaId = String(categoriaId ?? '');

  if (categoriaName) {
    button.dataset.categoriaName = categoriaName;
  }

  button.appendChild(createIcon(iconClassName));
  return button;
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

    const editButton = createActionButton(
      'edit',
      categoria.id,
      'inline-flex items-center justify-center rounded-lg p-2 text-brand-gold hover:text-brand-gold-dark hover:bg-brand-surface-container mr-1',
      `Modifica categoria ${categoria.nome || ''}`.trim(),
      'fa-solid fa-pencil',
      categoria.nome || ''
    );
    editButton.addEventListener('click', () => {
      void editCategoria(Number(categoria.id), categoria.nome || '');
    });

    const deleteButton = createActionButton(
      'delete',
      categoria.id,
      'inline-flex items-center justify-center rounded-lg p-2 text-red-600 hover:text-red-900 hover:bg-red-50 dark:hover:bg-red-950/30',
      `Elimina categoria ${categoria.nome || ''}`.trim(),
      'fa-solid fa-trash',
      categoria.nome || ''
    );
    deleteButton.addEventListener('click', () => {
      void deleteCategoria(Number(categoria.id), categoria.nome || '');
    });

    actionsCell.append(editButton, deleteButton);

    row.append(
      createTextCell('px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant', categoria.id),
      createTextCell('px-6 py-4 whitespace-nowrap text-sm font-medium text-brand-on-surface', categoria.nome),
      actionsCell
    );

    fragment.appendChild(row);
  });

  tableBody.replaceChildren(fragment);
}

function bindStaticActions() {
  const openButton = document.getElementById('open-categoria-modal-btn');
  const closeButton = document.getElementById('close-categoria-modal-btn');
  const cancelButton = document.getElementById('cancel-categoria-modal-btn');
  const cancelDeleteButton = document.getElementById('cancel-delete-modal-btn');

  if (openButton) {
    openButton.onclick = () => openModal('categoria-modal', 'Aggiungi Categoria');
  }

  if (closeButton) {
    closeButton.onclick = () => closeModal('categoria-modal');
  }

  if (cancelButton) {
    cancelButton.onclick = () => closeModal('categoria-modal');
  }

  if (cancelDeleteButton) {
    cancelDeleteButton.onclick = closeDeleteModal;
  }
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
    const shouldClose = await callback();
    if (shouldClose !== false) {
      closeDeleteModal();
    }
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
      return true;
    } catch (error) {
      handleApiError(error);
      return false;
    }
  });
}
