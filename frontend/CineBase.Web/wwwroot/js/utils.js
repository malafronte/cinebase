// Formattazione data ISO -> DD/MM/YYYY
function formatDate(isoDate) {
  if (!isoDate) return '-';
  // Estrai solo la parte data dall'ISO per evitare problemi timezone
  const datePart = isoDate.split('T')[0];
  const [year, month, day] = datePart.split('-');
  return `${day}/${month}/${year}`;
}

// Formattazione data per input date (YYYY-MM-DD)
function formatDateForInput(isoDate) {
  if (!isoDate) return '';
  return isoDate.split('T')[0];
}

// Formattazione ora (HH:MM)
function formatTime(timeString) {
  if (!timeString || timeString === '00:00:00') return '';
  // Se contiene 'T', estrai l'ora dalla parte dopo la T
  if (timeString.includes('T')) {
    return timeString.split('T')[1].substring(0, 5);
  }
  return timeString.substring(0, 5);
}

// Troncamento testo
function truncateText(text, maxLength = 50) {
  if (!text) return '';
  return text.length > maxLength ? text.substring(0, maxLength) + '...' : text;
}

// Gestione errori API
function handleApiError(error) {
  console.error('API Error:', error);
  
  let message = 'Si è verificato un errore';

  if (error.status === 0) {
    message = error.message || 'Backend non raggiungibile';
    showToast(message, 'danger');
    return message;
  }
  
  switch (error.status) {
    case 400:
      message = error.errors ? Object.values(error.errors).flat().join(', ') : (error.message || 'Dati non validi');
      break;
    case 404:
      message = error.message || 'Elemento non trovato';
      break;
    case 409:
      message = error.message || 'Elemento già esistente (conflitto)';
      break;
    case 500:
      message = error.message || 'Errore del server';
      break;
    default:
      message = error.message || message;
      break;
  }
  
  showToast(message, 'danger');
  return message;
}

// Toast notification (Tailwind version)
function showToast(message, type = 'success') {
  const toastContainer = document.getElementById('toast-container');
  if (!toastContainer) return;
  toastContainer.style.zIndex = '9999';
  toastContainer.setAttribute('aria-live', 'polite');
  
  const colors = {
    success: 'bg-emerald-500',
    danger: 'bg-red-500',
    warning: 'bg-amber-500',
    info: 'bg-blue-500'
  };
  
  const toastId = 'toast-' + Date.now();
  const toast = document.createElement('div');
  toast.id = toastId;
  toast.className = `${colors[type] || colors.success} text-white px-6 py-3 rounded-lg shadow-lg flex items-center gap-3 animate-fade-in`;

  const text = document.createElement('span');
  text.textContent = String(message ?? '');

  const closeButton = document.createElement('button');
  closeButton.type = 'button';
  closeButton.className = 'hover:bg-white/20 rounded p-1';
  closeButton.setAttribute('aria-label', 'Chiudi notifica');
  closeButton.addEventListener('click', () => {
    toast.remove();
  });

  const closeIcon = document.createElement('i');
  closeIcon.className = 'fa-solid fa-xmark';
  closeButton.appendChild(closeIcon);

  toast.append(text, closeButton);
  toastContainer.appendChild(toast);
  
  // Auto-remove after 3 seconds
  setTimeout(() => {
    const toast = document.getElementById(toastId);
    if (toast) toast.remove();
  }, 3000);
}

// Conferma eliminazione
function confirmDelete(itemName, callback) {
  const confirmed = confirm(`Sei sicuro di voler eliminare "${itemName}"?`);
  if (confirmed) callback();
}
