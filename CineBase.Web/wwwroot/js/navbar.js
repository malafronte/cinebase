// Gestione stato attivo navbar
function setActiveNavLink() {
  const currentPath = window.location.pathname;
  const navLinks = document.querySelectorAll('nav a');
  
  navLinks.forEach(link => {
    const href = link.getAttribute('href');
    if (href === currentPath || (currentPath === '/' && href === '/index.html')) {
      link.classList.add('bg-slate-800', 'text-white');
      link.classList.remove('text-slate-500', 'hover:bg-slate-800', 'hover:text-white');
    } else {
      link.classList.remove('bg-slate-800', 'text-white');
      link.classList.add('text-slate-500', 'hover:bg-slate-800', 'hover:text-white');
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
