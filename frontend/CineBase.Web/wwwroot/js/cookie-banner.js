// Cookie/tech notice banner for CineBase
// Lightweight notice (not a full CMP) - describes current tech usage transparently
(function () {
  var DISMISS_KEY = 'cb_cookie_notice_dismissed';

  if (localStorage.getItem(DISMISS_KEY) === '1') return;

  function createBanner() {
    var banner = document.createElement('div');
    banner.id = 'cookie-notice-banner';
    banner.className = 'fixed bottom-0 left-0 right-0 z-50 bg-brand-surface-container border-t border-brand-outline-variant/20 p-4 animate-slide-up';
    banner.setAttribute('role', 'dialog');
    banner.setAttribute('aria-label', 'Informativa su cookie e tecnologie');

    banner.innerHTML = '<div class="max-w-7xl mx-auto flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4">' +
      '<div class="flex-1 text-sm text-brand-on-surface-variant">' +
        '<p>' +
          'CineBase usa tecnologie tecniche/funzionali necessarie al funzionamento, ' +
          'alcune preferenze browser e alcune risorse esterne di presentazione attualmente in uso. ' +
          '<strong>Non utilizziamo cookie di profilazione, analytics o marketing.</strong> ' +
          'Per maggiori dettagli, consulta la nostra ' +
          '<a href="/cookie.html" class="text-brand-gold hover:underline font-medium">Cookie Policy</a> e ' +
          'la <a href="/privacy.html" class="text-brand-gold hover:underline font-medium">Privacy Policy</a>.' +
        '</p>' +
      '</div>' +
      '<button id="cookie-notice-dismiss" class="btn-gold px-5 py-2 rounded-xl text-sm font-semibold whitespace-nowrap">' +
        'Ho capito' +
      '</button>' +
    '</div>';

    document.body.appendChild(banner);

    document.getElementById('cookie-notice-dismiss').addEventListener('click', function () {
      localStorage.setItem(DISMISS_KEY, '1');
      banner.remove();
    });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', createBanner);
  } else {
    createBanner();
  }
})();
