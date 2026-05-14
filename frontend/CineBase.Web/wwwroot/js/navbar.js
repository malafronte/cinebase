function setActiveNavLink() {
  var currentPath = window.location.pathname;
  var R = (typeof Routes !== 'undefined') ? Routes : null;

  function matchActive(href) {
    if (href === currentPath) return true;
    if (R && typeof R.resolveName === 'function') {
      var currentName = R.resolveName(currentPath);
      var linkPath = href;
      try {
        linkPath = new URL(href, window.location.origin).pathname;
      } catch (e) {
        linkPath = href;
      }
      if (currentName && currentName === R.resolveName(linkPath)) return true;
    }
    if (currentPath === '/' && R && href === R.getPath(R.NAMES.HOME)) return true;
    if (currentPath === '/' && href === '/index.html') return true;
    return false;
  }

  var desktopLinks = document.querySelectorAll('nav .nav-link');
  desktopLinks.forEach(function (link) {
    var href = link.getAttribute('href');
    var isActive = matchActive(href);

    if (isActive) {
      link.classList.add('text-brand-gold', 'border-b-2', 'border-brand-gold');
      link.classList.remove('text-brand-on-surface-variant', 'hover:text-brand-gold');
    } else {
      link.classList.remove('text-brand-gold', 'border-b-2', 'border-brand-gold');
      link.classList.add('text-brand-on-surface-variant', 'hover:text-brand-gold');
    }
  });

  var mobileLinks = document.querySelectorAll('#mobile-menu a');
  mobileLinks.forEach(function (link) {
    var href = link.getAttribute('href');
    var isActive = matchActive(href);

    if (isActive) {
      link.classList.add('text-brand-gold', 'bg-brand-surface-container');
      link.classList.remove('text-brand-on-surface', 'hover:bg-brand-surface-container');
    } else {
      link.classList.remove('text-brand-gold', 'bg-brand-surface-container');
      link.classList.add('text-brand-on-surface', 'hover:bg-brand-surface-container');
    }
  });
}

function setupMobileMenu() {
  const menuToggle = document.getElementById('mobile-menu-toggle');
  const mobileMenu = document.getElementById('mobile-menu');

  if (!menuToggle || !mobileMenu) return;
  if (menuToggle.dataset.menuBound === 'true') return;

  menuToggle.addEventListener('click', () => {
    mobileMenu.classList.toggle('hidden');
  });

  const mobileLinks = mobileMenu.querySelectorAll('a');
  mobileLinks.forEach(link => {
    if (link.dataset.menuCloseBound === 'true') return;

    link.addEventListener('click', () => {
      mobileMenu.classList.add('hidden');
    });

    link.dataset.menuCloseBound = 'true';
  });

  menuToggle.dataset.menuBound = 'true';
}

function initializeNavbar() {
  setActiveNavLink();
  setupMobileMenu();

  if (typeof window.updateAuthUI === 'function') {
    window.updateAuthUI();
  }
}

window.initializeNavbar = initializeNavbar;

document.addEventListener('components:loaded', initializeNavbar);

document.addEventListener('DOMContentLoaded', () => {
  if (document.querySelector('nav')) {
    initializeNavbar();
  }
});
