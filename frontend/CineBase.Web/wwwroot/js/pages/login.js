document.addEventListener('DOMContentLoaded', () => {
  if (!window.Auth) return;

  const form = document.getElementById('login-form');
  const emailInput = document.getElementById('email');
  const passwordInput = document.getElementById('password');
  const submitBtn = document.getElementById('submit-btn');
  const btnText = document.getElementById('btn-text');
  const btnLoader = document.getElementById('btn-loader');
  const errorAlert = document.getElementById('error-alert');
  const errorMessage = document.getElementById('error-message');
  const expiredAlert = document.getElementById('expired-alert');
  const togglePasswordBtn = document.getElementById('toggle-password');
  const btnGoogle = document.getElementById('btn-google');
  const btnMicrosoft = document.getElementById('btn-microsoft');
  const socialAuthSection = document.getElementById('social-auth-section');
  const socialButtons = [
    { provider: 'google', element: btnGoogle },
    { provider: 'microsoft', element: btnMicrosoft }
  ];
  const socialErrorAlert = document.getElementById('social-error-alert');
  const socialErrorMessage = document.getElementById('social-error-message');
  const verificationAlert = document.getElementById('verification-alert');
  const verificationMessage = document.getElementById('verification-message');
  const resendVerificationBtn = document.getElementById('resend-verification-btn');
  const resendVerificationBtnLabel = resendVerificationBtn?.textContent?.trim() || 'Reinvia link';
  let resendVerificationResetTimer = null;

  const params = new URLSearchParams(window.location.search);
  const expired = params.get('expired');
  const redirect = params.get('redirect');
  const socialError = params.get('error');

  if (expired === 'true' && expiredAlert) {
    expiredAlert.classList.remove('hidden');
  }

  if (socialError && socialErrorAlert && socialErrorMessage) {
    socialErrorMessage.textContent = decodeURIComponent(socialError);
    socialErrorAlert.classList.remove('hidden');
  }

  if (Auth.isLoggedIn()) {
    const safePath = Auth.sanitizeRedirectPath(redirect);
    window.location.href = safePath || Auth.getDefaultLandingPath();
    return;
  }

  async function syncExternalProviderButtons() {
    const availableProviders = new Set();

    try {
      const providers = await API.getExternalProviders();
      (Array.isArray(providers) ? providers : []).forEach((provider) => {
        const key = String(provider?.provider || '').trim().toLowerCase();
        if (key) {
          availableProviders.add(key);
        }
      });
    } catch {
      // Keep buttons hidden when the provider list cannot be loaded.
    }

    let visibleProviders = 0;
    socialButtons.forEach(({ provider, element }) => {
      if (!element) return;
      const isVisible = availableProviders.has(provider);
      element.hidden = !isVisible;
      if (isVisible) {
        visibleProviders += 1;
      }
    });

    if (socialAuthSection) {
      socialAuthSection.hidden = visibleProviders === 0;
    }
  }

  void syncExternalProviderButtons();

  if (togglePasswordBtn && passwordInput) {
    togglePasswordBtn.addEventListener('click', () => {
      const type = passwordInput.type === 'password' ? 'text' : 'password';
      passwordInput.type = type;
      const icon = togglePasswordBtn.querySelector('i');
      if (icon) {
        icon.className = type === 'password' ? 'fa-solid fa-eye' : 'fa-solid fa-eye-slash';
      }
    });
  }

  function showError(message) {
    if (errorAlert && errorMessage) {
      errorMessage.textContent = message;
      errorAlert.classList.remove('hidden');
    }
  }

  function hideError() {
    if (errorAlert) {
      errorAlert.classList.add('hidden');
    }
  }

  function showVerification(message) {
    if (verificationMessage) {
      verificationMessage.textContent = message;
    }
    if (verificationAlert) {
      verificationAlert.classList.remove('auth-inline-notice--success');
      verificationAlert.classList.add('auth-inline-notice--warning');
      verificationAlert.classList.remove('hidden');
    }
  }

  function showVerificationSuccess(message) {
    if (verificationMessage) {
      verificationMessage.textContent = message;
    }
    if (verificationAlert) {
      verificationAlert.classList.remove('auth-inline-notice--warning');
      verificationAlert.classList.add('auth-inline-notice--success');
      verificationAlert.classList.remove('hidden');
    }
  }

  function hideVerification() {
    if (verificationAlert) {
      verificationAlert.classList.add('hidden');
      verificationAlert.classList.remove('auth-inline-notice--success');
      verificationAlert.classList.add('auth-inline-notice--warning');
    }
  }

  function setResendVerificationState(state) {
    if (!resendVerificationBtn) return;

    const isSending = state === 'sending';
    const isSent = state === 'sent';

    resendVerificationBtn.disabled = isSending || isSent;
    resendVerificationBtn.textContent = isSending
      ? 'Invio...'
      : isSent
        ? 'Link inviato'
        : resendVerificationBtnLabel;

    resendVerificationBtn.setAttribute('aria-busy', isSending ? 'true' : 'false');
  }

  function scheduleResendVerificationReset() {
    if (resendVerificationResetTimer) {
      window.clearTimeout(resendVerificationResetTimer);
    }

    resendVerificationResetTimer = window.setTimeout(() => {
      setResendVerificationState('idle');
      resendVerificationResetTimer = null;
    }, 4000);
  }

  function setLoading(loading) {
    if (submitBtn) submitBtn.disabled = loading;
    if (btnText) btnText.classList.toggle('hidden', loading);
    if (btnLoader) btnLoader.classList.toggle('hidden', !loading);
  }

  if (btnGoogle) {
    btnGoogle.addEventListener('click', () => {
      const safeRedirect = Auth.sanitizeRedirectPath(redirect) || (window.Routes?.getPath?.(window.Routes.NAMES.HOME) || '/');
      Auth.startExternalLogin('google', safeRedirect);
    });
  }

  if (btnMicrosoft) {
    btnMicrosoft.addEventListener('click', () => {
      const safeRedirect = Auth.sanitizeRedirectPath(redirect) || (window.Routes?.getPath?.(window.Routes.NAMES.HOME) || '/');
      Auth.startExternalLogin('microsoft', safeRedirect);
    });
  }

  if (resendVerificationBtn) {
    resendVerificationBtn.addEventListener('click', async () => {
      const email = emailInput?.value.trim();
      if (!email) {
        showError('Inserisci la tua email per ricevere un nuovo link di verifica');
        emailInput?.focus();
        return;
      }

      setResendVerificationState('sending');
      try {
        const result = await Auth.resendEmailVerification(email);
        hideError();
        showVerificationSuccess(result.message || 'Se l\'indirizzo è associato a un account non ancora verificato, riceverai un nuovo link di conferma.');
        setResendVerificationState('sent');
        scheduleResendVerificationReset();
      } catch (err) {
        setResendVerificationState('idle');
        showError(err.message || 'Errore durante il reinvio del link di verifica');
      }
    });
  }

  if (!form) return;

  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    hideError();
    hideVerification();

    const email = emailInput?.value.trim();
    const password = passwordInput?.value;

    if (!email) {
      showError('Inserisci la tua email');
      emailInput?.focus();
      return;
    }

    if (!password) {
      showError('Inserisci la password');
      passwordInput?.focus();
      return;
    }

    setLoading(true);

    try {
      await Auth.login(email, password);

      const safePath = Auth.sanitizeRedirectPath(redirect);
      window.location.href = safePath || Auth.getDefaultLandingPath();
    } catch (err) {
      setLoading(false);
      if (err.code === 'email_verification_required') {
        showVerification(err.message || 'Verifica la tua email prima di accedere.');
        return;
      }
      showError(err.message || 'Credenziali non valide');
    }
  });
});
