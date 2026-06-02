(function () {
  'use strict';

  async function loadSettings() {
    var priceInput = document.getElementById('settings-ticket-price');
    var bufferInput = document.getElementById('settings-buffer');
    var vipInput = document.getElementById('settings-vip-pct');
    var accessInput = document.getElementById('settings-access-pct');
    var lockInput = document.getElementById('settings-lock-minutes');
    var updatedAtEl = document.getElementById('settings-updated-at');

    try {
      var settings = await API.getSettings();

      if (priceInput) priceInput.value = settings.defaultBaseTicketPrice || '8.50';
      if (bufferInput) bufferInput.value = settings.defaultBufferMinutes ?? 15;
      if (vipInput) vipInput.value = settings.vipSurchargePercent ?? 20;
      if (accessInput) accessInput.value = settings.accessDiscountPercent ?? 20;
      if (lockInput) lockInput.value = settings.showPurchaseLockMinutes ?? 0;

      if (updatedAtEl && settings.updatedAtUtc) {
        var date = parseUtcDateTime(settings.updatedAtUtc);
        updatedAtEl.textContent = 'Ultima modifica: ' + date.toLocaleString('it-IT');
        updatedAtEl.classList.remove('hidden');
      }
    } catch (error) {
      console.error('Errore caricamento impostazioni:', error);
      showToast('Errore nel caricamento delle impostazioni.', 'error');
    }
  }

  function getFormValues() {
    return {
      defaultBaseTicketPrice: parseFloat(document.getElementById('settings-ticket-price')?.value || 0),
      defaultBufferMinutes: parseInt(document.getElementById('settings-buffer')?.value || 0, 10),
      vipSurchargePercent: parseFloat(document.getElementById('settings-vip-pct')?.value || 0),
      accessDiscountPercent: parseFloat(document.getElementById('settings-access-pct')?.value || 0),
      showPurchaseLockMinutes: parseInt(document.getElementById('settings-lock-minutes')?.value || 0, 10)
    };
  }

  function validate(values) {
    if (!values.defaultBaseTicketPrice || values.defaultBaseTicketPrice <= 0) {
      showToast('Il prezzo base deve essere maggiore di zero.', 'error');
      return false;
    }
    if (values.defaultBufferMinutes < 0 || values.defaultBufferMinutes > 120) {
      showToast('Il buffer deve essere compreso tra 0 e 120 minuti.', 'error');
      return false;
    }
    if (values.vipSurchargePercent < 0 || values.vipSurchargePercent > 100) {
      showToast('La percentuale VIP deve essere compresa tra 0 e 100.', 'error');
      return false;
    }
    if (values.accessDiscountPercent < 0 || values.accessDiscountPercent > 100) {
      showToast('La percentuale Access deve essere compresa tra 0 e 100.', 'error');
      return false;
    }
    if (values.showPurchaseLockMinutes < 0 || values.showPurchaseLockMinutes > 120) {
      showToast('Il blocco acquisto deve essere compreso tra 0 e 120 minuti.', 'error');
      return false;
    }
    return true;
  }

  async function saveSettings(e) {
    e.preventDefault();

    var values = getFormValues();
    if (!validate(values)) return;

    var saveBtn = document.getElementById('settings-save-btn');

    function setSavingState() {
      if (!saveBtn) return;
      saveBtn.disabled = true;
      while (saveBtn.firstChild) saveBtn.removeChild(saveBtn.firstChild);
      var icon = document.createElement('i');
      icon.className = 'fa-solid fa-spinner fa-spin mr-2';
      saveBtn.appendChild(icon);
      saveBtn.appendChild(document.createTextNode('Salvataggio...'));
    }

    function restoreButton() {
      if (!saveBtn) return;
      saveBtn.disabled = false;
      while (saveBtn.firstChild) saveBtn.removeChild(saveBtn.firstChild);
      var icon = document.createElement('i');
      icon.className = 'fa-solid fa-floppy-disk mr-2';
      saveBtn.appendChild(icon);
      saveBtn.appendChild(document.createTextNode('Salva Impostazioni'));
    }

    try {
      setSavingState();

      var result = await API.updateSettings(values);

      var updatedAtEl = document.getElementById('settings-updated-at');
      if (updatedAtEl && result.updatedAtUtc) {
        var date = parseUtcDateTime(result.updatedAtUtc);
        updatedAtEl.textContent = 'Ultima modifica: ' + date.toLocaleString('it-IT');
        updatedAtEl.classList.remove('hidden');
      }

      showToast('Impostazioni salvate con successo.', 'success');
    } catch (error) {
      console.error('Errore salvataggio impostazioni:', error);
      var msg = 'Errore durante il salvataggio.';
      if (error && error.error) msg = error.error;
      showToast(msg, 'error');
    } finally {
      restoreButton();
    }
  }

  function bindEvents() {
    var form = document.getElementById('settings-form');
    if (form) {
      form.addEventListener('submit', saveSettings);
    }
  }

  document.addEventListener('DOMContentLoaded', function () {
    bindEvents();
    loadSettings();
  });
})();
