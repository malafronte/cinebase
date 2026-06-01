// Disclaimer banner for CineBase — "app dimostrativa didattica"
// Controlled by SHOW_DISCLAIMER env var (exposed via runtime-config.js)
(function () {
  'use strict';

  var DISMISS_KEY = 'cb_disclaimer_accepted';
  var CHECK_DELAY_MS = 100;
  var MAX_WAIT_MS = 3000;

  function isEnabled() {
    var rt = window.CineBaseRuntime || window.CineBaseRuntimeConfig;
    return rt && String(rt.showDisclaimer).toLowerCase() === 'true';
  }

  function showBanner() {
    if (localStorage.getItem(DISMISS_KEY) === '1') return;

    var backdrop = document.createElement('div');
    backdrop.id = 'disclaimer-backdrop';
    backdrop.className = 'disclaimer-backdrop';

    var dialog = document.createElement('div');
    dialog.id = 'disclaimer-dialog';
    dialog.className = 'disclaimer-dialog';
    dialog.setAttribute('role', 'dialog');
    dialog.setAttribute('aria-label', 'Informativa: app dimostrativa didattica');
    dialog.setAttribute('aria-modal', 'true');

    var icon = document.createElement('div');
    icon.className = 'disclaimer-icon';
    var iconEl = document.createElement('i');
    iconEl.className = 'fa-solid fa-circle-info text-3xl';
    icon.appendChild(iconEl);

    var title = document.createElement('h2');
    title.className = 'disclaimer-title';
    title.textContent = 'App dimostrativa didattica';

    var message = document.createElement('p');
    message.className = 'disclaimer-message';
    message.textContent = 'CineBase è un\'applicazione dimostrativa a scopo didattico. I cinema, i film e la programmazione presentati sono puramente fittizi e non corrispondono a sale o spettacoli reali. Non è possibile effettuare acquisti reali: il sistema di pagamento opera esclusivamente in modalità test.';

    var button = document.createElement('button');
    button.id = 'disclaimer-dismiss';
    button.className = 'disclaimer-button';
    button.textContent = 'Ho capito';
    button.addEventListener('click', function () {
      localStorage.setItem(DISMISS_KEY, '1');
      backdrop.remove();
    });

    dialog.append(icon, title, message, button);
    backdrop.appendChild(dialog);
    document.body.appendChild(backdrop);
  }

  function tryShow() {
    if (isEnabled()) {
      showBanner();
      return true;
    }
    return false;
  }

  if (document.readyState === 'loading') {
    var waited = 0;
    var interval = setInterval(function () {
      if (tryShow() || waited >= MAX_WAIT_MS) {
        clearInterval(interval);
      }
      waited += CHECK_DELAY_MS;
    }, CHECK_DELAY_MS);
  } else {
    tryShow();
  }
})();
