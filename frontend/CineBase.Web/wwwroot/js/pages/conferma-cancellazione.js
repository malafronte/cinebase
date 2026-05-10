(function () {
  const params = new URLSearchParams(window.location.search);
  const token = params.get('token');

  const iconContainer = document.getElementById('icon-container');
  const statusIcon = document.getElementById('status-icon');
  const statusTitle = document.getElementById('status-title');
  const statusMessage = document.getElementById('status-message');

  if (!token) {
    showError('Link non valido', 'Il link di conferma non contiene un token. Richiedi una nuova cancellazione dal tuo profilo.');
    return;
  }

  confirmDeletion(token);

  async function confirmDeletion(tk) {
    try {
      const result = await API.confirmAccountDeletion(tk);
      showSuccess('Account cancellato', result.message || 'Account cancellato con successo. Grazie per aver usato CineBase.');
      Auth.logout().catch(() => {});
    } catch (err) {
      showError('Token non valido', err.message || 'Il token non è valido, scaduto o già utilizzato. Richiedi una nuova cancellazione dal tuo profilo.');
    }
  }

  function showSuccess(title, message) {
    iconContainer.className = 'w-16 h-16 rounded-full flex items-center justify-center mx-auto mb-4 bg-emerald-500/15';
    statusIcon.className = 'fa-solid fa-check-circle text-2xl text-emerald-500';
    statusTitle.textContent = title;
    statusMessage.textContent = message;
  }

  function showError(title, message) {
    iconContainer.className = 'w-16 h-16 rounded-full flex items-center justify-center mx-auto mb-4 bg-brand-error-container/50';
    statusIcon.className = 'fa-solid fa-circle-exclamation text-2xl text-brand-error';
    statusTitle.textContent = title;
    statusTitle.classList.add('text-brand-error');
    statusMessage.textContent = message;
  }
})();
