// Gestione stato attivo navbar
function setActiveNavLink() {
  const currentPath = window.location.pathname;

  const desktopLinks = document.querySelectorAll('nav .nav-link');
  desktopLinks.forEach(link => {
    const href = link.getAttribute('href');
    const isActive = href === currentPath || (currentPath === '/' && href === '/index.html');

    if (isActive) {
      link.classList.add('text-indigo-600', 'border-b-2', 'border-indigo-600');
      link.classList.remove('text-slate-500', 'hover:text-indigo-600');
    } else {
      link.classList.remove('text-indigo-600', 'border-b-2', 'border-indigo-600');
      link.classList.add('text-slate-500', 'hover:text-indigo-600');
    }
  });

  const mobileLinks = document.querySelectorAll('#mobile-menu a');
  mobileLinks.forEach(link => {
    const href = link.getAttribute('href');
    const isActive = href === currentPath || (currentPath === '/' && href === '/index.html');

    if (isActive) {
      link.classList.add('text-indigo-600', 'bg-indigo-50');
      link.classList.remove('text-slate-700', 'hover:bg-slate-50');
    } else {
      link.classList.remove('text-indigo-600', 'bg-indigo-50');
      link.classList.add('text-slate-700', 'hover:bg-slate-50');
    }
  });
}

// Mobile menu toggle
function setupMobileMenu() {
  const menuToggle = document.getElementById('mobile-menu-toggle');
  const mobileMenu = document.getElementById('mobile-menu');
  
  if (menuToggle && mobileMenu) {
    menuToggle.addEventListener('click', () => {
      mobileMenu.classList.toggle('hidden');
    });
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
