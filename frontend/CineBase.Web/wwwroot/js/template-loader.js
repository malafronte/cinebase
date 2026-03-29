// Cache per i template caricati
const templateCache = {};

async function loadComponent(elementId, componentPath) {
  if (templateCache[componentPath]) {
    document.getElementById(elementId).innerHTML = templateCache[componentPath];
    return;
  }
  
  try {
    const response = await fetch(componentPath);
    if (!response.ok) throw new Error(`Errore caricamento ${componentPath}`);
    
    const html = await response.text();
    templateCache[componentPath] = html;
    document.getElementById(elementId).innerHTML = html;
    
    // Esegui script inline se presenti
    const scripts = document.getElementById(elementId).querySelectorAll('script');
    scripts.forEach(script => {
      const newScript = document.createElement('script');
      newScript.textContent = script.textContent;
      script.parentNode.replaceChild(newScript, script);
    });
  } catch (error) {
    console.error('Errore caricamento componente:', error);
  }
}

// Carica navbar e footer all'avvio
document.addEventListener('DOMContentLoaded', async () => {
  await Promise.all([
    loadComponent('navbar-container', '/components/navbar-admin.html'),
    loadComponent('footer-container', '/components/footer-admin.html')
  ]);

  document.dispatchEvent(new Event('components:loaded'));
});
