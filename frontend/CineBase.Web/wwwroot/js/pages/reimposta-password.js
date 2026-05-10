document.addEventListener('DOMContentLoaded', () => {
  if (!window.Auth) return;

  const params = new URLSearchParams(window.location.search);
  const token = params.get('token');

  const form = document.getElementById('reset-form');
  const passwordInput = document.getElementById('password');
  const confirmPasswordInput = document.getElementById('confirm-password');
  const submitBtn = document.getElementById('submit-btn');
  const btnText = document.getElementById('btn-text');
  const btnLoader = document.getElementById('btn-loader');
  const errorAlert = document.getElementById('error-alert');
  const errorMessage = document.getElementById('error-message');
  const successCard = document.getElementById('success-card');
  const invalidTokenCard = document.getElementById('invalid-token-card');
  const togglePasswordBtn = document.getElementById('toggle-password');
  const toggleConfirmPasswordBtn = document.getElementById('toggle-confirm-password');
  const strengthBar = document.getElementById('strength-bar');
  const strengthText = document.getElementById('strength-text');
  const confirmError = document.getElementById('confirm-error');

  if (!token) {
    if (form) form.classList.add('hidden');
    if (invalidTokenCard) invalidTokenCard.classList.remove('hidden');
    return;
  }

  if (togglePasswordBtn && passwordInput) {
    togglePasswordBtn.addEventListener('click', () => {
      const type = passwordInput.type === 'password' ? 'text' : 'password';
      passwordInput.type = type;
      const icon = togglePasswordBtn.querySelector('i');
      if (icon) icon.className = type === 'password' ? 'fa-solid fa-eye' : 'fa-solid fa-eye-slash';
    });
  }

  if (toggleConfirmPasswordBtn && confirmPasswordInput) {
    toggleConfirmPasswordBtn.addEventListener('click', () => {
      const type = confirmPasswordInput.type === 'password' ? 'text' : 'password';
      confirmPasswordInput.type = type;
      const icon = toggleConfirmPasswordBtn.querySelector('i');
      if (icon) icon.className = type === 'password' ? 'fa-solid fa-eye' : 'fa-solid fa-eye-slash';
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

    if (/[a-z]/.test(password)) strength += 25;
    else feedback.push('lettere minuscole');

    if (/[A-Z]/.test(password)) strength += 25;
    else feedback.push('lettere maiuscole');

    if (/\d/.test(password)) strength += 25;
    else feedback.push('numeri');

    return { strength, feedback };
  }

  function updatePasswordStrength() {
    if (!strengthBar || !strengthText || !passwordInput) return;
    const { strength, feedback } = checkPasswordStrength(passwordInput.value);

    strengthBar.style.width = strength + '%';

    if (strength === 0) {
      strengthBar.className = 'h-full bg-brand-error transition-all';
      strengthText.textContent = '';
    } else if (strength === 25) {
      strengthBar.className = 'h-full bg-brand-error transition-all';
      strengthText.textContent = 'Password debole: ' + feedback.join(', ');
    } else if (strength === 50) {
      strengthBar.className = 'h-full bg-brand-amber-500 transition-all';
      strengthText.textContent = 'Password discreta';
    } else if (strength === 75) {
      strengthBar.className = 'h-full bg-brand-emerald-500 transition-all';
      strengthText.textContent = 'Password buona';
    } else {
      strengthBar.className = 'h-full bg-brand-emerald transition-all';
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

  if (!form) return;

  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    hideError();
    if (confirmError) confirmError.classList.add('hidden');

    const password = passwordInput?.value;
    const confirmPassword = confirmPasswordInput?.value;

    if (!password || password.length < 8) {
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

    if (password.length >= 8 && !(/[a-z]/.test(password) && /[A-Z]/.test(password) && /\d/.test(password))) {
      showError('La password deve contenere almeno una maiuscola, una minuscola e un numero');
      passwordInput?.focus();
      return;
    }

    setLoading(true);

    try {
      await Auth.resetPassword(token, password);

      form.classList.add('hidden');
      if (successCard) successCard.classList.remove('hidden');
    } catch (err) {
      setLoading(false);
      if (err.status === 400 || err.status === 404) {
        form.classList.add('hidden');
        if (invalidTokenCard) invalidTokenCard.classList.remove('hidden');
      } else {
        showError(err.message || 'Errore durante la reimpostazione della password.');
      }
    }
  });
});
