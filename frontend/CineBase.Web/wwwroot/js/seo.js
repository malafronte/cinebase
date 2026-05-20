var SEO = (function () {
  'use strict';

  var SITE_NAME = 'CineBase';
  var DEFAULT_DESCRIPTION = 'CineBase ti aiuta a scoprire programmazione, cinema disponibili e dettagli utili per scegliere il tuo prossimo spettacolo.';

  var PAGE_META = {
    HOME: {
      title: 'CineBase | Programmazione cinema, film in evidenza e rete sale',
      description: 'Scopri film in evidenza, programmazione aggiornata e cinema della rete CineBase: un hub unico per sale, spettacoli e acquisto biglietti.',
      canonicalPath: '/',
      robots: 'index,follow',
      structuredData: {
        '@context': 'https://schema.org',
        '@type': 'WebSite',
        name: 'CineBase',
        url: '/',
        inLanguage: 'it-IT',
        description: 'Scopri film in evidenza, programmazione aggiornata e cinema della rete CineBase: un hub unico per sale, spettacoli e acquisto biglietti.'
      }
    },
    PROGRAMMAZIONE: {
      title: 'Programmazione cinema | Film in sala e orari | CineBase',
      description: 'Consulta la programmazione CineBase con film in sala, titoli in uscita, filtri per categoria e accesso rapido agli spettacoli disponibili.',
      canonicalPath: '/programmazione',
      robots: 'index,follow',
      structuredData: {
        '@context': 'https://schema.org',
        '@type': 'CollectionPage',
        name: 'Programmazione cinema | Film in sala e orari | CineBase',
        url: '/programmazione',
        description: 'Consulta la programmazione CineBase con film in sala, titoli in uscita, filtri per categoria e accesso rapido agli spettacoli disponibili.'
      }
    },
    FILM_DETAIL: {
      title: 'Scheda film | Trama, orari e spettacoli | CineBase',
      description: 'Consulta trama, cast e prossimi spettacoli del film selezionato nella rete cinema CineBase.',
      canonicalPath: '/film',
      robots: 'index,follow',
      structuredData: {
        '@context': 'https://schema.org',
        '@type': 'WebPage',
        name: 'Scheda film | CineBase',
        url: '/film',
        description: 'Consulta trama, cast e prossimi spettacoli del film selezionato nella rete cinema CineBase.'
      }
    },
    CINEMA_LIST: {
      title: 'Cinema CineBase | Sale, servizi e programmazione',
      description: 'Esplora i cinema della rete CineBase, consulta città, sale disponibili e accedi alla programmazione del tuo cinema preferito.',
      canonicalPath: '/cinema',
      robots: 'index,follow',
      structuredData: {
        '@context': 'https://schema.org',
        '@type': 'CollectionPage',
        name: 'Cinema CineBase | Sale, servizi e programmazione',
        url: '/cinema',
        description: 'Esplora i cinema della rete CineBase, consulta città, sale disponibili e accedi alla programmazione del tuo cinema preferito.'
      }
    },
    CINEMA_DETAIL: {
      title: 'Cinema CineBase | Programmazione, sale e servizi',
      description: 'Consulta dettagli, servizi e programmazione del cinema selezionato nella rete CineBase.',
      canonicalPath: '/cinema',
      robots: 'index,follow',
      structuredData: {
        '@context': 'https://schema.org',
        '@type': 'WebPage',
        name: 'Cinema CineBase | Programmazione, sale e servizi',
        url: '/cinema',
        description: 'Consulta dettagli, servizi e programmazione del cinema selezionato nella rete CineBase.'
      }
    },
    PRIVACY: {
      title: 'Informativa privacy | CineBase',
      description: 'Leggi l\'informativa privacy di CineBase su account, acquisti, geolocalizzazione e diritti degli interessati.',
      canonicalPath: '/privacy',
      robots: 'index,follow'
    },
    COOKIE: {
      title: 'Cookie policy | CineBase',
      description: 'Consulta la cookie policy di CineBase con tecnologie utilizzate, preferenze locali e modalità di gestione dei dati nel browser.',
      canonicalPath: '/cookie',
      robots: 'index,follow'
    },
    TERMINI: {
      title: 'Termini e condizioni | CineBase',
      description: 'Consulta i termini e le condizioni di CineBase per utilizzo della piattaforma, acquisto biglietti e gestione del credito.',
      canonicalPath: '/termini-e-condizioni',
      robots: 'index,follow'
    },
    ACCEDI: {
      title: 'Accedi al tuo account CineBase',
      description: 'Accedi a CineBase per gestire account, ordini, biglietti e funzionalità riservate.',
      canonicalPath: '/accedi',
      robots: 'noindex,nofollow'
    },
    REGISTRATI: {
      title: 'Registrati a CineBase',
      description: 'Crea il tuo account CineBase per acquistare biglietti, salvare preferenze e monitorare ordini e spettacoli.',
      canonicalPath: '/registrati',
      robots: 'noindex,nofollow'
    },
    ACCOUNT_VERIFICA_EMAIL: {
      title: 'Verifica email | CineBase',
      description: 'Conferma il tuo indirizzo email per attivare il tuo account CineBase.',
      canonicalPath: '/account/verifica-email',
      robots: 'noindex,nofollow'
    },
    PASSWORD_DIMENTICATA: {
      title: 'Recupera password | CineBase',
      description: 'Richiedi il link per recuperare la password del tuo account CineBase.',
      canonicalPath: '/password/dimenticata',
      robots: 'noindex,nofollow'
    },
    PASSWORD_REIMPOSTA: {
      title: 'Reimposta password | CineBase',
      description: 'Imposta una nuova password per completare il recupero del tuo account CineBase.',
      canonicalPath: '/password/reimposta',
      robots: 'noindex,nofollow'
    },
    SOCIAL_CALLBACK: {
      title: 'Completamento accesso social | CineBase',
      description: 'Finalizzazione dell\'accesso social al tuo account CineBase.',
      canonicalPath: '/accesso/social/callback',
      robots: 'noindex,nofollow'
    },
    ACCOUNT_CANCELLAZIONE: {
      title: 'Conferma cancellazione account | CineBase',
      description: 'Conferma la richiesta di cancellazione del tuo account CineBase.',
      canonicalPath: '/account/cancellazione/conferma',
      robots: 'noindex,nofollow'
    },
    ACCOUNT: {
      title: 'Account personale | CineBase',
      description: 'Gestisci profilo, sicurezza, preferenze, ordini e biglietti del tuo account CineBase.',
      canonicalPath: '/account',
      robots: 'noindex,nofollow'
    },
    PRENOTAZIONE_POSTI: {
      title: 'Selezione posti prenotazione | CineBase',
      description: 'Seleziona i posti per la tua prenotazione su CineBase.',
      canonicalPath: '/prenotazione/posti',
      robots: 'noindex,nofollow'
    },
    PRENOTAZIONE_PAGAMENTO: {
      title: 'Pagamento prenotazione | CineBase',
      description: 'Completa il pagamento della tua prenotazione su CineBase.',
      canonicalPath: '/prenotazione/pagamento',
      robots: 'noindex,nofollow'
    },
    PRENOTAZIONE_ESITO: {
      title: 'Esito prenotazione | CineBase',
      description: 'Consulta l\'esito della tua prenotazione su CineBase.',
      canonicalPath: '/prenotazione/esito',
      robots: 'noindex,nofollow'
    },
    ADMIN: {
      title: 'Dashboard backoffice | CineBase',
      description: 'Area riservata backoffice CineBase per monitoraggio e gestione operativa.',
      canonicalPath: '/admin',
      robots: 'noindex,nofollow'
    },
    ADMIN_FILMS: {
      title: 'Catalogo film backoffice | CineBase',
      description: 'Area riservata per la gestione del catalogo film CineBase.',
      canonicalPath: '/admin/films',
      robots: 'noindex,nofollow'
    },
    ADMIN_REGISTI: {
      title: 'Registi backoffice | CineBase',
      description: 'Area riservata per la gestione dei registi CineBase.',
      canonicalPath: '/admin/registi',
      robots: 'noindex,nofollow'
    },
    ADMIN_CINEMA: {
      title: 'Cinema backoffice | CineBase',
      description: 'Area riservata per la gestione dei cinema CineBase.',
      canonicalPath: '/admin/cinema',
      robots: 'noindex,nofollow'
    },
    ADMIN_SHOWS: {
      title: 'Programmazione backoffice | CineBase',
      description: 'Area riservata per la gestione degli spettacoli CineBase.',
      canonicalPath: '/admin/shows',
      robots: 'noindex,nofollow'
    },
    ADMIN_CATEGORIE: {
      title: 'Categorie backoffice | CineBase',
      description: 'Area riservata per la gestione delle categorie CineBase.',
      canonicalPath: '/admin/categorie',
      robots: 'noindex,nofollow'
    },
    ADMIN_SALE: {
      title: 'Sale cinema backoffice | CineBase',
      description: 'Area riservata per la gestione delle sale cinema CineBase.',
      canonicalPath: '/admin/sale',
      robots: 'noindex,nofollow'
    },
    ADMIN_CREDITO: {
      title: 'Ricariche credito backoffice | CineBase',
      description: 'Area riservata per le operazioni di ricarica credito CineBase.',
      canonicalPath: '/admin/credito/ricariche',
      robots: 'noindex,nofollow'
    },
    ADMIN_BIGLIETTI: {
      title: 'Validazione biglietti | CineBase',
      description: 'Area riservata per la validazione dei biglietti CineBase.',
      canonicalPath: '/admin/biglietti/validazione',
      robots: 'noindex,nofollow'
    },
    ADMIN_UTENTI: {
      title: 'Gestione utenti backoffice | CineBase',
      description: 'Area riservata per la gestione utenti e ruoli CineBase.',
      canonicalPath: '/admin/utenti',
      robots: 'noindex,nofollow'
    },
    ADMIN_RIMBORSI: {
      title: 'Revisione rimborsi backoffice | CineBase',
      description: 'Area riservata per la revisione dei rimborsi e dei casi manuali CineBase.',
      canonicalPath: '/admin/rimborsi/revisioni',
      robots: 'noindex,nofollow'
    }
  };

  var currentMeta = null;

  function normalizeText(value) {
    return String(value || '').replace(/\s+/g, ' ').trim();
  }

  function ensureMeta(attributeName, attributeValue) {
    var selector = 'meta[' + attributeName + '="' + attributeValue + '"]';
    var element = document.head.querySelector(selector);
    if (!element) {
      element = document.createElement('meta');
      element.setAttribute(attributeName, attributeValue);
      document.head.appendChild(element);
    }
    return element;
  }

  function ensureLink(relValue) {
    var element = document.head.querySelector('link[rel="' + relValue + '"]');
    if (!element) {
      element = document.createElement('link');
      element.setAttribute('rel', relValue);
      document.head.appendChild(element);
    }
    return element;
  }

  function ensureStructuredDataScript() {
    var element = document.head.querySelector('#seo-structured-data');
    if (!element) {
      element = document.createElement('script');
      element.id = 'seo-structured-data';
      element.type = 'application/ld+json';
      document.head.appendChild(element);
    }
    return element;
  }

  function removeMeta(attributeName, attributeValue) {
    var element = document.head.querySelector('meta[' + attributeName + '="' + attributeValue + '"]');
    if (element && element.parentNode) {
      element.parentNode.removeChild(element);
    }
  }

  function getHeadMetaContent(name) {
    return document.head.querySelector('meta[name="' + name + '"]')?.getAttribute('content') || '';
  }

  function getConfiguredSiteOrigin() {
    var rawOrigin = getHeadMetaContent('x-cinebase-site-origin');
    if (!rawOrigin && window.CineBaseRuntime?.getSiteOrigin) {
      rawOrigin = window.CineBaseRuntime.getSiteOrigin();
    }

    if (rawOrigin) {
      try {
        return new URL(rawOrigin).origin;
      } catch (error) {
        return rawOrigin;
      }
    }

    return window.location.origin;
  }

  function getForcedRobotsDirective() {
    return normalizeText(getHeadMetaContent('x-cinebase-force-robots'));
  }

  function toAbsoluteUrl(path) {
    if (!path) return '';
    try {
      return new URL(path, getConfiguredSiteOrigin()).toString();
    } catch (error) {
      return path;
    }
  }

  function resolveRouteName(pathname) {
    return window.Routes?.resolveName?.(pathname || window.location.pathname || '/') || null;
  }

  function resolveRouteParams(pathname) {
    return window.Routes?.getParams?.(pathname || window.location.pathname || '/')?.params || {};
  }

  function resolveCanonicalPath(routeName, params) {
    if (!routeName) return window.location.pathname || '/';

    var currentPath = window.location.pathname || '/';

    if (routeName === 'FILM_DETAIL') {
      if (!params.id) return '/film';
      if (/^\/film\/[^/]+$/.test(currentPath)) return currentPath;
      return window.Routes?.getPath?.(window.Routes.NAMES.FILM_DETAIL, { id: params.id }) || '/film/' + encodeURIComponent(params.id);
    }

    if (routeName === 'CINEMA_DETAIL') {
      if (!params.id) return '/cinema';
      if (/^\/cinema\/[^/]+$/.test(currentPath)) return currentPath;
      return window.Routes?.getPath?.(window.Routes.NAMES.CINEMA_DETAIL, { id: params.id }) || '/cinema/' + encodeURIComponent(params.id);
    }

    if (routeName === 'PRENOTAZIONE_POSTI') {
      return params.showId
        ? window.Routes?.getPath?.(window.Routes.NAMES.PRENOTAZIONE_POSTI, { showId: params.showId }) || '/prenotazione/posti/' + encodeURIComponent(params.showId)
        : '/prenotazione/posti';
    }

    if (routeName === 'PRENOTAZIONE_PAGAMENTO') {
      return params.orderId
        ? window.Routes?.getPath?.(window.Routes.NAMES.PRENOTAZIONE_PAGAMENTO, { orderId: params.orderId }) || '/prenotazione/pagamento/' + encodeURIComponent(params.orderId)
        : '/prenotazione/pagamento';
    }

    if (routeName === 'PRENOTAZIONE_ESITO') {
      return params.orderId
        ? window.Routes?.getPath?.(window.Routes.NAMES.PRENOTAZIONE_ESITO, { orderId: params.orderId }) || '/prenotazione/esito/' + encodeURIComponent(params.orderId)
        : '/prenotazione/esito';
    }

    return window.Routes?.getPath?.(routeName, params) || window.location.pathname || '/';
  }

  function resolveBaseMeta(pathname) {
    var routeName = resolveRouteName(pathname);
    if (!routeName) return null;

    var routeParams = resolveRouteParams(pathname);
    var base = PAGE_META[routeName];
    if (!base) return null;

    var meta = Object.assign({}, base);
    meta.routeName = routeName;
    meta.canonicalPath = resolveCanonicalPath(routeName, routeParams);

    if (routeName === 'FILM_DETAIL' && !routeParams.id) {
      meta.robots = 'noindex,nofollow';
    }

    return meta;
  }

  function applyMetaTag(attributeName, attributeValue, content) {
    var element = ensureMeta(attributeName, attributeValue);
    element.setAttribute('content', content);
  }

  function applyMetadata(meta) {
    if (!meta) return;

    var title = normalizeText(meta.title) || SITE_NAME;
    var description = normalizeText(meta.description) || DEFAULT_DESCRIPTION;
    var forcedRobots = getForcedRobotsDirective();
    var robots = forcedRobots || normalizeText(meta.robots) || 'index,follow';
    var canonicalUrl = toAbsoluteUrl(meta.canonicalPath || window.location.pathname || '/');
    var ogType = meta.ogType || 'website';

    document.title = title;
    applyMetaTag('name', 'description', description);
    applyMetaTag('name', 'robots', robots);

    var canonicalLink = ensureLink('canonical');
    canonicalLink.setAttribute('href', canonicalUrl);

    applyMetaTag('property', 'og:type', ogType);
    applyMetaTag('property', 'og:title', normalizeText(meta.ogTitle || title));
    applyMetaTag('property', 'og:description', normalizeText(meta.ogDescription || description));
    applyMetaTag('property', 'og:url', canonicalUrl);
    applyMetaTag('property', 'og:site_name', SITE_NAME);
    applyMetaTag('property', 'og:locale', 'it_IT');
    applyMetaTag('name', 'twitter:card', meta.imagePath ? 'summary_large_image' : 'summary');
    applyMetaTag('name', 'twitter:title', normalizeText(meta.twitterTitle || title));
    applyMetaTag('name', 'twitter:description', normalizeText(meta.twitterDescription || description));

    if (meta.imagePath) {
      var imageUrl = toAbsoluteUrl(meta.imagePath);
      applyMetaTag('property', 'og:image', imageUrl);
      applyMetaTag('name', 'twitter:image', imageUrl);
    } else {
      removeMeta('property', 'og:image');
      removeMeta('name', 'twitter:image');
    }

    if (Object.prototype.hasOwnProperty.call(meta, 'structuredData')) {
      applyStructuredData(meta.structuredData);
    }
  }

  function applyStructuredData(structuredData) {
    var script = ensureStructuredDataScript();
    if (!structuredData) {
      script.textContent = '';
      return;
    }

    script.textContent = JSON.stringify(structuredData);
  }

  function applyCurrentPage() {
    currentMeta = resolveBaseMeta(window.location.pathname) || {
      title: document.title || SITE_NAME,
      description: DEFAULT_DESCRIPTION,
      canonicalPath: window.location.pathname || '/',
      robots: 'index,follow'
    };

    applyMetadata(currentMeta);
    return currentMeta;
  }

  function update(overrides) {
    var baseMeta = resolveBaseMeta(window.location.pathname) || currentMeta || {};
    currentMeta = Object.assign({}, baseMeta, overrides || {});
    applyMetadata(currentMeta);
    return currentMeta;
  }

  function setNoindex() {
    return update({ robots: 'noindex,nofollow' });
  }

  return {
    applyCurrentPage: applyCurrentPage,
    update: update,
    setNoindex: setNoindex,
    updateStructuredData: applyStructuredData,
    toAbsoluteUrl: toAbsoluteUrl,
    getConfiguredSiteOrigin: getConfiguredSiteOrigin
  };
})();

if (typeof window !== 'undefined') {
  window.SEO = SEO;
  SEO.applyCurrentPage();
}
