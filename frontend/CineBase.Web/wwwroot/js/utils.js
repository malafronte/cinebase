// Interpreta una stringa ISO come UTC anche se manca il suffisso Z.
// Il backend serializza DateTime senza indicatore di timezone; noi assumiamo sempre UTC.
function parseUtcDateTime(value) {
  if (!value) return null;
  var str = String(value).trim();
  if (/^\d{4}-\d{2}-\d{2}(T\d{2}:\d{2}(:\d{2})?)?$/.test(str)) {
    return new Date(str + 'Z');
  }
  return new Date(str);
}

// Formattazione data ISO -> DD/MM/YYYY (con conversione timezone)
function formatDate(isoDate) {
  if (!isoDate) return '-';
  var d = parseUtcDateTime(isoDate);
  if (!d || Number.isNaN(d.getTime())) return '-';
  var day = String(d.getDate()).padStart(2, '0');
  var month = String(d.getMonth() + 1).padStart(2, '0');
  var year = d.getFullYear();
  return day + '/' + month + '/' + year;
}

// Formattazione data per input date (YYYY-MM-DD)
function formatDateForInput(isoDate) {
  if (!isoDate) return '';
  var d = parseUtcDateTime(isoDate);
  if (!d || Number.isNaN(d.getTime())) return '';
  return d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0');
}

// Formattazione ora (HH:MM)
function formatTime(timeString) {
  if (!timeString || timeString === '00:00:00') return '';
  var d = parseUtcDateTime(timeString);
  if (!d || Number.isNaN(d.getTime())) return '';
  var h = String(d.getHours()).padStart(2, '0');
  var m = String(d.getMinutes()).padStart(2, '0');
  return h + ':' + m;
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
