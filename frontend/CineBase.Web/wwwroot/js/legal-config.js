// ============================================================================
// Centralized legal configuration for CineBase
// NOTE: All data below are PLACEHOLDERS. Replace with real values before production.
// ============================================================================

window.CineBaseLegal = {
  effectiveDate: '2026-05-10',

  documents: {
    privacyPolicy: {
      version: '2026-05-10-draft-01',
      title: 'Informativa Privacy',
      path: '/privacy'
    },
    cookiePolicy: {
      version: '2026-05-10-draft-01',
      title: 'Cookie Policy',
      path: '/cookie'
    },
    termsConditions: {
      version: '2026-05-10-draft-01',
      title: 'Termini e Condizioni',
      path: '/termini-e-condizioni'
    }
  },

  titolare: {
    ragioneSociale: 'CineBase S.r.l.',
    sede: 'Via delle Arti 25, 20121 Milano (MI), Italia',
    piva: 'IT00000000000',
    email: 'privacy@cinebase.example',
    pec: 'cinebase@pec.example'
  },

  privacyOffice: {
    referente: 'Dott.ssa Martina Rinaldi',
    email: 'diritti@cinebase.example',
    telefono: '+39 02 0000 0000'
  },

  dpo: {
    enabled: false,
    referente: 'Avv. Luca Ferri',
    email: 'dpo@cinebase.example'
  },

  responsabiliEsterni: [
    { nome: 'CineCloud Hosting S.r.l.', ruolo: 'Hosting e backup' },
    { nome: 'MailRelay Italia S.r.l.', ruolo: 'Email transazionali' },
    { nome: 'PayFlow Europe S.r.l.', ruolo: 'Gestione pagamenti' }
  ],

  localStorageKeys: [
    { key: 'cb_access_token', purpose: 'Autenticazione', category: 'Tecnica necessaria', retention: 'Sessione / fino a logout' },
    { key: 'cb_refresh_token', purpose: 'Rinnovo sessione', category: 'Tecnica necessaria', retention: '7 giorni o fino a revoca' },
    { key: 'cb_user', purpose: 'Cache profilo utente', category: 'Funzionale UX', retention: 'Sessione' },
    { key: 'cb_device_id', purpose: 'Identificatore dispositivo', category: 'Tecnica di sicurezza', retention: 'Persistente tra sessioni' },
    { key: 'cinebase-theme', purpose: 'Preferenza tema chiaro/scuro', category: 'Funzionale/preferenza', retention: 'Persistente' },
    { key: 'cb_selected_cinema', purpose: 'Cinema preferito', category: 'Funzionale/preferenza', retention: 'Persistente' },
    { key: 'cb_geo_sort_enabled_until', purpose: 'Scadenza preferenza ordinamento cinema per distanza', category: 'Funzionale/preferenza', retention: '7 giorni o fino a disattivazione' },
    { key: 'cb_validation_mode', purpose: 'Modalità validazione biglietti', category: 'Funzionale operativa', retention: 'Persistente' },
    { key: 'cb_validation_cinema', purpose: 'Cinema operativo validazione', category: 'Funzionale operativa', retention: 'Persistente' },
    { key: 'cb_cookie_notice_dismissed', purpose: 'Chiusura informativa cookie', category: 'Tecnica/funzionale', retention: 'Persistente' }
  ],

  thirdPartyResources: [
    { url: 'cdn.tailwindcss.com', type: 'CDN script/style', scope: 'Presentazione UI' },
    { url: 'fonts.googleapis.com', type: 'Font remoto', scope: 'Presentazione UI' },
    { url: 'cdnjs.cloudflare.com', type: 'CDN icone/librerie', scope: 'Presentazione UI' },
    { url: 'images.unsplash.com', type: 'Immagini remote', scope: 'Presentazione homepage' }
  ],

  userTriggeredIntegrations: [
    { name: 'Stripe', when: 'Durante il checkout/pagamento' },
    { name: 'Google', when: 'Login/registrazione social' },
    { name: 'Microsoft', when: 'Login/registrazione social' },
    { name: 'Geolocalizzazione', when: 'Dopo click esplicito "Usa la mia posizione"; riattivazione entro 7 giorni solo se il permesso browser è già concesso' }
  ]
};

function setLegalText(id, value) {
  const element = document.getElementById(id);
  if (element && value != null) {
    element.textContent = value;
  }
}

function appendLegalCell(row, text, className) {
  const cell = document.createElement('td');
  cell.className = className;
  cell.textContent = text;
  row.appendChild(cell);
  return cell;
}

function initPrivacyLegalPage(legal) {
  if (!document.getElementById('legal-privacy-version')) {
    return;
  }

  setLegalText('legal-privacy-version', legal.documents?.privacyPolicy?.version);
  setLegalText('legal-effective-date', legal.effectiveDate);
  setLegalText('legal-ragione-sociale', legal.titolare?.ragioneSociale);
  setLegalText('legal-sede', legal.titolare?.sede);
  setLegalText('legal-piva', legal.titolare?.piva);
  setLegalText('legal-email', legal.titolare?.email);
  setLegalText('legal-pec', legal.titolare?.pec);
  setLegalText('legal-referente', legal.privacyOffice?.referente);
  setLegalText('legal-diritti-email', legal.privacyOffice?.email);
  setLegalText('legal-telefono', legal.privacyOffice?.telefono);

  const dpoSection = document.getElementById('dpo-section');
  if (!legal.dpo?.enabled) {
    dpoSection?.classList.add('hidden');
  } else {
    setLegalText('legal-dpo-nome', legal.dpo?.referente);
    setLegalText('legal-dpo-email', legal.dpo?.email);
  }

  const responsabiliList = document.getElementById('legal-responsabili-list');
  if (responsabiliList && Array.isArray(legal.responsabiliEsterni) && responsabiliList.children.length === 0) {
    legal.responsabiliEsterni.forEach((responsabile) => {
      const item = document.createElement('li');
      item.textContent = `${responsabile.nome} — ${responsabile.ruolo}`;
      responsabiliList.appendChild(item);
    });
  }

  const integrationsList = document.getElementById('legal-integrations-list');
  if (integrationsList && Array.isArray(legal.userTriggeredIntegrations) && integrationsList.children.length === 0) {
    legal.userTriggeredIntegrations.forEach((integration) => {
      const item = document.createElement('li');
      item.textContent = `${integration.name} (${integration.when})`;
      integrationsList.appendChild(item);
    });
  }
}

function initCookieLegalPage(legal) {
  if (!document.getElementById('legal-cookie-version')) {
    return;
  }

  setLegalText('legal-cookie-version', legal.documents?.cookiePolicy?.version || '');
  setLegalText('legal-effective-date', legal.effectiveDate || '');

  const localStorageTable = document.getElementById('ls-keys-table');
  if (localStorageTable && Array.isArray(legal.localStorageKeys) && localStorageTable.children.length === 0) {
    legal.localStorageKeys.forEach((entry) => {
      const row = document.createElement('tr');
      row.className = 'border-b border-brand-outline-variant/10';
      appendLegalCell(row, entry.key, 'py-2 px-3 font-mono text-xs');
      appendLegalCell(row, entry.purpose, 'py-2 px-3');

      const categoryCell = document.createElement('td');
      categoryCell.className = 'py-2 px-3';
      const badge = document.createElement('span');
      badge.className = 'badge-brand px-2 py-0.5 rounded-full text-xs';
      badge.textContent = entry.category;
      categoryCell.appendChild(badge);
      row.appendChild(categoryCell);

      appendLegalCell(row, entry.retention, 'py-2 px-3');
      localStorageTable.appendChild(row);
    });
  }

  const thirdPartyTable = document.getElementById('third-party-table');
  if (thirdPartyTable && Array.isArray(legal.thirdPartyResources) && thirdPartyTable.children.length === 0) {
    legal.thirdPartyResources.forEach((resource) => {
      const row = document.createElement('tr');
      row.className = 'border-b border-brand-outline-variant/10';
      appendLegalCell(row, resource.url, 'py-2 px-3 font-mono text-xs');
      appendLegalCell(row, resource.type, 'py-2 px-3');
      appendLegalCell(row, resource.scope, 'py-2 px-3');
      thirdPartyTable.appendChild(row);
    });
  }

  const integrationsList = document.getElementById('integrations-list');
  if (integrationsList && Array.isArray(legal.userTriggeredIntegrations) && integrationsList.children.length === 0) {
    legal.userTriggeredIntegrations.forEach((integration) => {
      const item = document.createElement('li');
      const name = document.createElement('strong');
      name.textContent = integration.name;
      item.appendChild(name);
      item.appendChild(document.createTextNode(`: ${integration.when}`));
      integrationsList.appendChild(item);
    });
  }
}

function initTermsLegalPage(legal) {
  if (!document.getElementById('legal-terms-version')) {
    return;
  }

  setLegalText('legal-terms-version', legal.documents?.termsConditions?.version || '');
  setLegalText('legal-effective-date', legal.effectiveDate || '');
}

document.addEventListener('DOMContentLoaded', () => {
  const legal = window.CineBaseLegal;
  if (!legal) {
    return;
  }

  initPrivacyLegalPage(legal);
  initCookieLegalPage(legal);
  initTermsLegalPage(legal);
});
