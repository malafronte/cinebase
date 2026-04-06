// Gestione stato attivo navbar
function setActiveNavLink() {
  const desktopLinks = document.querySelectorAll('nav .nav-link');
  if (!desktopLinks.length) return;

  const currentPath = window.location.pathname;
  desktopLinks.forEach(link => {
    const href = link.getAttribute('href');
    const isActive = href === currentPath || (currentPath === '/' && href === '/index.html');

    if (isActive) {
      link.classList.add('text-brand-gold', 'border-b-2', 'border-brand-gold');
      link.classList.remove('text-brand-on-surface-variant', 'hover:text-brand-gold');
    } else {
      link.classList.remove('text-brand-gold', 'border-b-2', 'border-brand-gold');
      link.classList.add('text-brand-on-surface-variant', 'hover:text-brand-gold');
    }
  });

  const mobileLinks = document.querySelectorAll('#mobile-menu a');
  mobileLinks.forEach(link => {
    const href = link.getAttribute('href');
    const isActive = href === currentPath || (currentPath === '/' && href === '/index.html');

    if (isActive) {
      link.classList.add('text-brand-gold', 'bg-brand-surface-container');
      link.classList.remove('text-brand-on-surface', 'hover:bg-brand-surface-container');
    } else {
      link.classList.remove('text-brand-gold', 'bg-brand-surface-container');
      link.classList.add('text-brand-on-surface', 'hover:bg-brand-surface-container');
    }
  });
}

// Mobile menu toggle
function setupMobileMenu() {
  const menuToggle = document.getElementById('mobile-menu-toggle');
  const mobileMenu = document.getElementById('mobile-menu');
  
  if (menuToggle && mobileMenu) {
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
}

// Mock auth state
function updateAuthUI() {
  const user = JSON.parse(sessionStorage.getItem('user') || 'null');
  const loginBtn = document.getElementById('login-btn');
  const userDropdown = document.getElementById('user-dropdown');
  
  if (user) {
    if (loginBtn) loginBtn.classList.add('hidden');
    if (userDropdown) {
      userDropdown.classList.remove('hidden');
      document.getElementById('user-name').textContent = user.name;
    }
  } else {
    if (loginBtn) loginBtn.classList.remove('hidden');
    if (userDropdown) userDropdown.classList.add('hidden');
  }
}

function mockLogin() {
  sessionStorage.setItem('user', JSON.stringify({ 
    id: 1, 
    name: 'Admin', 
    role: 'administrator' 
  }));
  updateAuthUI();
}

function mockLogout() {
  sessionStorage.removeItem('user');
  window.location.href = '/index.html';
}

function initializeNavbar() {
  setActiveNavLink();
  setupMobileMenu();
  updateAuthUI();
}

document.addEventListener('components:loaded', initializeNavbar);

document.addEventListener('DOMContentLoaded', () => {
  if (document.querySelector('nav')) {
    initializeNavbar();
  }
});
