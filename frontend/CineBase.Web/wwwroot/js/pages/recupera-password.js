document.addEventListener('DOMContentLoaded', () => {
  if (!window.Auth) return;

  const form = document.getElementById('forgot-form');
  const emailInput = document.getElementById('email');
  const submitBtn = document.getElementById('submit-btn');
  const btnText = document.getElementById('btn-text');
  const btnLoader = document.getElementById('btn-loader');
  const errorAlert = document.getElementById('error-alert');
  const errorMessage = document.getElementById('error-message');
  const successCard = document.getElementById('success-card');
  const successMessage = document.getElementById('success-message');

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

  function setLoading(loading) {
    if (submitBtn) submitBtn.disabled = loading;
    if (btnText) btnText.classList.toggle('hidden', loading);
    if (btnLoader) btnLoader.classList.toggle('hidden', !loading);
  }

  if (!form) return;

  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    hideError();

    const email = emailInput?.value.trim();

    if (!email) {
      showError('Inserisci la tua email');
      emailInput?.focus();
      return;
    }

    setLoading(true);

    try {
      const result = await Auth.forgotPassword(email);

      if (form) form.classList.add('hidden');
      if (successCard) {
        if (successMessage && result?.message) {
          successMessage.textContent = result.message;
        }
        successCard.classList.remove('hidden');
      }
    } catch (err) {
      setLoading(false);
      showError(err.message || 'Si è verificato un errore. Riprova più tardi.');
    }
  });
});
