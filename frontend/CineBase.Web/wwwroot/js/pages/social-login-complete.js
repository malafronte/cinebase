document.addEventListener('DOMContentLoaded', async () => {
  if (!window.Auth) return;

  const params = new URLSearchParams(window.location.search);
  const code = params.get('code');
  const redirect = params.get('redirect');

  const loadingCard = document.getElementById('loading-card');
  const legalAcceptanceCard = document.getElementById('legal-acceptance-card');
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

  let responseData = null;

  try {
    const deviceId = Auth.getOrCreateDeviceId();
    responseData = await API.exchangeExternalCode(code, deviceId);
  } catch (err) {
    if (loadingCard) loadingCard.classList.add('hidden');
    if (errorCard) {
      if (errorMessage) {
        errorMessage.textContent = err.message || 'Codice di scambio non valido o scaduto. Riprova il login.';
      }
      errorCard.classList.remove('hidden');
    }
    return;
  }

  if (!responseData) return;

  function saveAuthSession() {
    Auth.setAccessToken(responseData.accessToken);
    if (responseData.user) {
      Auth.saveUser(responseData.user);
    }
    Auth.dispatchAuthChanged?.();
  }

  function finalizeAndRedirect(sessionSaved) {
    if (!sessionSaved) {
      saveAuthSession();
    }

    if (loadingCard) loadingCard.classList.add('hidden');
    if (legalAcceptanceCard) legalAcceptanceCard.classList.add('hidden');
    if (successCard) successCard.classList.remove('hidden');

    const safeRedirect = Auth.sanitizeRedirectPath(redirect) || (window.Routes?.getPath?.(window.Routes.NAMES.HOME) || '/');
    setTimeout(() => {
      window.location.href = safeRedirect;
    }, 800);
  }

  if (!responseData.requiresLegalAcceptance) {
    finalizeAndRedirect();
    return;
  }

  if (legalAcceptanceCard) {
    loadingCard.classList.add('hidden');
    legalAcceptanceCard.classList.remove('hidden');

    const acceptBtn = document.getElementById('legal-accept-btn');
    const acceptPrivacy = document.getElementById('legal-accept-privacy');
    const acceptTerms = document.getElementById('legal-accept-terms');
    const legalError = document.getElementById('legal-accept-error');

    acceptBtn.addEventListener('click', async () => {
      if (!acceptPrivacy || !acceptPrivacy.checked) {
        if (legalError) {
          legalError.textContent = 'Devi accettare l\'Informativa Privacy per continuare.';
          legalError.classList.remove('hidden');
        }
        return;
      }
      if (!acceptTerms || !acceptTerms.checked) {
        if (legalError) {
          legalError.textContent = 'Devi accettare i Termini e Condizioni per continuare.';
          legalError.classList.remove('hidden');
        }
        return;
      }
      if (legalError) legalError.classList.add('hidden');
      acceptBtn.disabled = true;
      acceptBtn.textContent = 'Salvataggio in corso...';

      try {
        saveAuthSession();
        await API.acceptLegalDocuments();
        finalizeAndRedirect(true);
      } catch {
        Auth.clearAuth();
        acceptBtn.disabled = false;
        acceptBtn.textContent = 'Continua';
        if (legalError) {
          legalError.textContent = 'Errore durante il salvataggio. Riprova.';
          legalError.classList.remove('hidden');
        }
      }
    });
  }
});
