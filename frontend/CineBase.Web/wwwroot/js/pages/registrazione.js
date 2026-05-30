document.addEventListener('DOMContentLoaded', () => {
  if (!window.Auth) return;

  const homePath = window.Routes?.getPath?.(window.Routes.NAMES.HOME) || '/';

  const form = document.getElementById('register-form');
  const loginPath = window.Routes?.getPath?.(window.Routes.NAMES.ACCEDI) || '/accedi';
  const nomeInput = document.getElementById('nome');
  const cognomeInput = document.getElementById('cognome');
  const emailInput = document.getElementById('email');
  const telefonoInput = document.getElementById('telefono');
  const passwordInput = document.getElementById('password');
  const confirmPasswordInput = document.getElementById('confirm-password');
  const submitBtn = document.getElementById('submit-btn');
  const btnText = document.getElementById('btn-text');
  const btnLoader = document.getElementById('btn-loader');
  const errorAlert = document.getElementById('error-alert');
  const errorMessage = document.getElementById('error-message');
  const successModal = document.getElementById('registration-success-modal');
  const successModalMessage = document.getElementById('success-modal-message');
  const successModalEmail = document.getElementById('success-modal-email');
  const successModalEmailPill = document.getElementById('success-modal-email-pill');
  const successModalLoginBtn = document.getElementById('success-modal-login-btn');
  const togglePasswordBtn = document.getElementById('toggle-password');
  const toggleConfirmPasswordBtn = document.getElementById('toggle-confirm-password');
  const strengthBar = document.getElementById('strength-bar');
  const strengthText = document.getElementById('strength-text');
  const confirmError = document.getElementById('confirm-error');
  const acceptPrivacy = document.getElementById('accept-privacy');
  const acceptTerms = document.getElementById('accept-terms');
  const legalError = document.getElementById('legal-error');

  if (Auth.isLoggedIn()) {
    window.location.href = homePath;
    return;
  }

  const btnGoogle = document.getElementById('btn-google');
  const btnMicrosoft = document.getElementById('btn-microsoft');
  const socialAuthSection = document.getElementById('social-auth-section');
  const socialButtons = [
    { provider: 'google', element: btnGoogle },
    { provider: 'microsoft', element: btnMicrosoft }
  ];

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

  if (btnGoogle) {
    btnGoogle.addEventListener('click', () => {
      Auth.startExternalLogin('google', homePath);
    });
  }

  if (btnMicrosoft) {
    btnMicrosoft.addEventListener('click', () => {
      Auth.startExternalLogin('microsoft', homePath);
    });
  }

  if (!form) return;

  function showSuccessModal(email) {
    if (successModalMessage) {
      successModalMessage.textContent = 'Ti abbiamo inviato un link di conferma. Verifica la tua email prima di accedere.';
    }

    if (successModalEmail && successModalEmailPill) {
      successModalEmail.textContent = email || '';
      successModalEmailPill.classList.toggle('hidden', !email);
    }

    if (successModal) {
      successModal.classList.remove('hidden');
      successModal.setAttribute('aria-hidden', 'false');
      document.body.classList.add('body-scroll-locked');
      successModalLoginBtn?.focus();
    }
  }

  function hideSuccessModal() {
    if (!successModal) return;
    successModal.classList.add('hidden');
    successModal.setAttribute('aria-hidden', 'true');
    document.body.classList.remove('body-scroll-locked');
  }

  if (successModal) {
    successModal.addEventListener('click', (event) => {
      const closeTrigger = event.target instanceof Element
        ? event.target.closest('[data-success-modal-close="true"]')
        : null;

      if (closeTrigger) {
        hideSuccessModal();
      }
    });
  }

  if (successModalLoginBtn) {
    successModalLoginBtn.addEventListener('click', () => {
      window.location.href = loginPath;
    });
  }

  document.addEventListener('keydown', (event) => {
    if (event.key === 'Escape' && successModal && !successModal.classList.contains('hidden')) {
      hideSuccessModal();
    }
  });

  function togglePasswordVisibility(input, btn) {
    if (!input || !btn) return;
    const type = input.type === 'password' ? 'text' : 'password';
    input.type = type;
    const icon = btn.querySelector('i');
    if (icon) icon.className = type === 'password' ? 'fa-solid fa-eye' : 'fa-solid fa-eye-slash';
  }

  if (togglePasswordBtn && passwordInput) {
    togglePasswordBtn.addEventListener('click', () => {
      togglePasswordVisibility(passwordInput, togglePasswordBtn);
    });
  }

  if (toggleConfirmPasswordBtn && confirmPasswordInput) {
    toggleConfirmPasswordBtn.addEventListener('click', () => {
      togglePasswordVisibility(confirmPasswordInput, toggleConfirmPasswordBtn);
    });
  }

  function checkPasswordStrength(password) {
    let strength = 0;
    let feedback = [];

    if (password.length >= 8) {
      strength += 25;
    } else {
      feedback.push('almeno 8 caratteri');
    }

    if (/[a-z]/.test(password)) {
      strength += 25;
    } else {
      feedback.push('lettere minuscole');
    }

    if (/[A-Z]/.test(password)) {
      strength += 25;
    } else {
      feedback.push('lettere maiuscole');
    }

    if (/\d/.test(password)) {
      strength += 25;
    } else {
      feedback.push('numeri');
    }

    return { strength, feedback };
  }

  function updatePasswordStrength() {
    if (!strengthBar || !strengthText || !passwordInput) return;
    const { strength, feedback } = checkPasswordStrength(passwordInput.value);

    if (strength === 0) {
      strengthBar.className = 'h-full w-0 bg-brand-error transition-all';
      strengthText.textContent = '';
    } else if (strength === 25) {
      strengthBar.className = 'h-full w-1/4 bg-brand-error transition-all';
      strengthText.textContent = `Password debole: ${feedback.join(', ')}`;
    } else if (strength === 50) {
      strengthBar.className = 'h-full w-1/2 bg-brand-amber-500 transition-all';
      strengthText.textContent = 'Password discreta';
    } else if (strength === 75) {
      strengthBar.className = 'h-full w-3/4 bg-brand-emerald-500 transition-all';
      strengthText.textContent = 'Password buona';
    } else {
      strengthBar.className = 'h-full w-full bg-brand-emerald transition-all';
      strengthText.textContent = 'Password ottima';
    }
  }

  if (passwordInput) {
    passwordInput.addEventListener('input', updatePasswordStrength);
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

  function setLoading(loading) {
    if (submitBtn) submitBtn.disabled = loading;
    if (btnText) btnText.classList.toggle('hidden', loading);
    if (btnLoader) btnLoader.classList.toggle('hidden', !loading);
  }

  function validateEmail(email) {
    const emailRegex = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
    return emailRegex.test(email);
  }

  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    hideError();
    if (confirmError) confirmError.classList.add('hidden');

    const nome = nomeInput?.value.trim();
    const cognome = cognomeInput?.value.trim();
    const email = emailInput?.value.trim();
    const telefono = telefonoInput?.value.trim();
    const password = passwordInput?.value;
    const confirmPassword = confirmPasswordInput?.value;

    if (!nome) {
      showError('Inserisci il nome');
      nomeInput?.focus();
      return;
    }

    if (!cognome) {
      showError('Inserisci il cognome');
      cognomeInput?.focus();
      return;
    }

    if (!email) {
      showError('Inserisci l\'email');
      emailInput?.focus();
      return;
    }

    if (!validateEmail(email)) {
      showError('Inserisci un\'email valida');
      emailInput?.focus();
      return;
    }

    if (!password) {
      showError('Inserisci la password');
      passwordInput?.focus();
      return;
    }

    if (password.length < 8) {
      showError('La password deve essere di almeno 8 caratteri');
      passwordInput?.focus();
      return;
    }

    if (password !== confirmPassword) {
      if (confirmError) {
        confirmError.textContent = 'Le password non coincidono';
        confirmError.classList.remove('hidden');
      }
      confirmPasswordInput?.focus();
      return;
    }

    if (!acceptPrivacy || !acceptPrivacy.checked) {
      if (legalError) {
        legalError.textContent = 'Devi accettare l\'Informativa Privacy per registrarti.';
        legalError.classList.remove('hidden');
      }
      return;
    }

    if (!acceptTerms || !acceptTerms.checked) {
      if (legalError) {
        legalError.textContent = 'Devi accettare i Termini e Condizioni per registrarti.';
        legalError.classList.remove('hidden');
      }
      return;
    }

    if (legalError) legalError.classList.add('hidden');

    setLoading(true);

    try {
      const registerData = {
        email,
        password,
        nome,
        cognome,
        acceptedPrivacyPolicy: true,
        acceptedTerms: true
      };

      if (telefono) {
        registerData.telefono = telefono;
      }

      await Auth.register(registerData);

      form.reset();
      updatePasswordStrength();
      setLoading(false);
      showSuccessModal(email);
    } catch (err) {
      setLoading(false);
      showError(err.message || 'Errore durante la registrazione');
    }
  });
});
