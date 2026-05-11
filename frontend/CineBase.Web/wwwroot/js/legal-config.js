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
      file: 'privacy.html'
    },
    cookiePolicy: {
      version: '2026-05-10-draft-01',
      title: 'Cookie Policy',
      file: 'cookie.html'
    },
    termsConditions: {
      version: '2026-05-10-draft-01',
      title: 'Termini e Condizioni',
      file: 'termini-condizioni.html'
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
