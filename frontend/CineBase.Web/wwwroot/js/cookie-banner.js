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

    var wrapper = document.createElement('div');
    wrapper.className = 'max-w-7xl mx-auto flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4';

    var content = document.createElement('div');
    content.className = 'flex-1 text-sm text-brand-on-surface-variant';

    var paragraph = document.createElement('p');
    paragraph.appendChild(document.createTextNode(
      'CineBase usa tecnologie tecniche/funzionali necessarie al funzionamento, alcune preferenze browser e alcune risorse esterne di presentazione attualmente in uso. '
    ));

    var strong = document.createElement('strong');
    strong.textContent = 'Non utilizziamo cookie di profilazione, analytics o marketing.';
    paragraph.appendChild(strong);
    paragraph.appendChild(document.createTextNode(' Per maggiori dettagli, consulta la nostra '));

    var cookieLink = document.createElement('a');
    cookieLink.href = '/cookie';
    cookieLink.className = 'text-brand-gold hover:underline font-medium';
    cookieLink.textContent = 'Cookie Policy';
    paragraph.appendChild(cookieLink);
    paragraph.appendChild(document.createTextNode(' e la '));

    var privacyLink = document.createElement('a');
    privacyLink.href = '/privacy';
    privacyLink.className = 'text-brand-gold hover:underline font-medium';
    privacyLink.textContent = 'Privacy Policy';
    paragraph.appendChild(privacyLink);
    paragraph.appendChild(document.createTextNode('.'));

    content.appendChild(paragraph);

    var dismissButton = document.createElement('button');
    dismissButton.id = 'cookie-notice-dismiss';
    dismissButton.className = 'btn-gold px-5 py-2 rounded-xl text-sm font-semibold whitespace-nowrap';
    dismissButton.textContent = 'Ho capito';

    wrapper.append(content, dismissButton);
    banner.appendChild(wrapper);

    document.body.appendChild(banner);

    dismissButton.addEventListener('click', function () {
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
