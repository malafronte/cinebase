(function () {
  const params = new URLSearchParams(window.location.search);
  const token = params.get('token');

  const iconContainer = document.getElementById('icon-container');
  const statusIcon = document.getElementById('status-icon');
  const statusTitle = document.getElementById('status-title');
  const statusMessage = document.getElementById('status-message');

  if (!token) {
    showError('Link non valido', 'Il link di verifica non contiene un token. Richiedi un nuovo invio dalla pagina di accesso.');
    return;
  }

  confirmEmail(token);

  async function confirmEmail(rawToken) {
    try {
      const result = await Auth.confirmEmailVerification(rawToken);
      showSuccess('Email verificata', result.message || 'Email verificata con successo. Ora puoi accedere.');
    } catch (err) {
      showError('Token non valido', err.message || 'Il token non è valido, è scaduto o è già stato utilizzato.');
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
