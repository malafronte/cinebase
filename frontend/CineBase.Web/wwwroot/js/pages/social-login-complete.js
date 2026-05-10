document.addEventListener('DOMContentLoaded', async () => {
  if (!window.Auth) return;

  const params = new URLSearchParams(window.location.search);
  const code = params.get('code');
  const redirect = params.get('redirect');

  const loadingCard = document.getElementById('loading-card');
  const errorCard = document.getElementById('error-card');
  const errorMessage = document.getElementById('error-message');
  const successCard = document.getElementById('success-card');

  if (!code) {
    if (loadingCard) loadingCard.classList.add('hidden');
    if (errorCard) {
      if (errorMessage) errorMessage.textContent = 'Codice di scambio mancante. Riprova il login.';
      errorCard.classList.remove('hidden');
    }
    return;
  }

  try {
    const deviceId = Auth.getOrCreateDeviceId();
    const data = await API.exchangeExternalCode(code, deviceId);

    Auth.saveTokens(data.accessToken, data.refreshToken);
    if (data.user) {
      Auth.saveUser(data.user);
    }

    if (loadingCard) loadingCard.classList.add('hidden');
    if (successCard) successCard.classList.remove('hidden');

    const safeRedirect = Auth.sanitizeRedirectPath(redirect) || '/index.html';
    setTimeout(() => {
      window.location.href = safeRedirect;
    }, 800);
  } catch (err) {
    if (loadingCard) loadingCard.classList.add('hidden');
    if (errorCard) {
      if (errorMessage) {
        errorMessage.textContent = err.message || 'Codice di scambio non valido o scaduto. Riprova il login.';
      }
      errorCard.classList.remove('hidden');
    }
  }
});
