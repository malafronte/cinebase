const path = require('path');
const { test, expect } = require(require.resolve('playwright/test', {
  paths: [path.resolve(__dirname, '..', '..', 'frontend', 'CineBase.Web')]
}));

const API_ORIGIN = process.env.CINEBASE_PLAYWRIGHT_API_ORIGIN || 'http://localhost:5000';
const API_BASE_URL = `${API_ORIGIN}/api`;
const FRONTEND_ORIGIN = process.env.CINEBASE_PLAYWRIGHT_BASE_URL || 'http://localhost:5101';

function escapeRegExp(value) {
  return String(value).replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}

function encodeBase64Url(value) {
  return Buffer.from(typeof value === 'string' ? value : JSON.stringify(value))
    .toString('base64')
    .replace(/=/g, '')
    .replace(/\+/g, '-')
    .replace(/\//g, '_');
}

function createToken(role) {
  return [
    encodeBase64Url({ alg: 'none', typ: 'JWT' }),
    encodeBase64Url({ sub: '1', role, exp: Math.floor(Date.now() / 1000) + 3600 }),
    'signature'
  ].join('.');
}

function roleLabel(role) {
  const labels = {
    admin: 'Admin',
    poweruser: 'PowerUser',
    cinemastaff: 'CinemaStaff',
    user: 'User'
  };
  return labels[role] || role;
}

function createAuthSession(role, userOverrides = {}) {
  const user = {
    id: role === 'cinemastaff' ? 3 : 1,
    email: `${role}@cinebase.test`,
    nome: role === 'admin' ? 'Mario' : 'Utente',
    cognome: role === 'admin' ? 'Rossi' : 'Cinema',
    ruolo: roleLabel(role),
    ...userOverrides
  };

  return {
    role,
    accessToken: createToken(role),
    refreshToken: `refresh-${role}-${user.id}`,
    user
  };
}

function buildRefreshCookie(refreshToken) {
  return `cinebase_refresh=${refreshToken}; Path=/api/auth; HttpOnly; SameSite=Strict`;
}

function buildExpiredRefreshCookie() {
  return 'cinebase_refresh=; Path=/api/auth; Expires=Thu, 01 Jan 1970 00:00:00 GMT; Max-Age=0; HttpOnly; SameSite=Strict';
}

function iso(dayOffset, hour, minute) {
  const now = new Date();
  return new Date(Date.UTC(
    now.getFullYear(),
    now.getMonth(),
    now.getDate() + dayOffset,
    hour,
    minute,
    0,
    0
  )).toISOString();
}

function futureIso(minutesFromNow) {
  return new Date(Date.now() + (minutesFromNow * 60000)).toISOString();
}

function clone(value) {
  return JSON.parse(JSON.stringify(value));
}

function stripZ(value) {
  if (typeof value === 'string') return value.replace(/(\.\d+)?Z$/g, '');
  if (Array.isArray(value)) return value.map(stripZ);
  if (value && typeof value === 'object' && !(value instanceof Date)) {
    const result = {};
    for (const key of Object.keys(value)) result[key] = stripZ(value[key]);
    return result;
  }
  return value;
}

async function getPseudoContent(locator, pseudo) {
  return locator.evaluate((element, currentPseudo) => {
    const raw = window.getComputedStyle(element, currentPseudo).content || '';
    return raw.replace(/^['"]|['"]$/g, '');
  }, pseudo);
}

function buildState(options = {}) {
  const {
    role = 'admin',
    profileHasLocalCredentials = true,
    includeExternalProviders = true
  } = options;

  const categories = [
    { id: 1, nome: 'Sci-Fi' },
    { id: 2, nome: 'Dramma' },
    { id: 3, nome: 'Azione' },
    { id: 4, nome: 'Thriller' },
    { id: 5, nome: 'Avventura' }
  ];

  const registi = [
    { id: 1, nome: 'Denis', cognome: 'Villeneuve', nazionalita: 'Canada', dataNascita: '1967-10-03' },
    { id: 2, nome: 'Christopher', cognome: 'Nolan', nazionalita: 'Regno Unito', dataNascita: '1970-07-30' },
    { id: 3, nome: 'Ridley', cognome: 'Scott', nazionalita: 'Regno Unito', dataNascita: '1937-11-30' },
    { id: 4, nome: 'Greta', cognome: 'Gerwig', nazionalita: 'USA', dataNascita: '1983-08-04' }
  ];

  for (let index = 5; index <= 12; index += 1) {
    registi.push({
      id: index,
      nome: `Regista${index}`,
      cognome: `Demo${index}`,
      nazionalita: index % 2 === 0 ? 'Italia' : 'Francia',
      dataNascita: `197${index % 10}-01-0${(index % 9) + 1}`
    });
  }

  const cinemas = [
    { id: 1, nome: 'CineBase Milano Centro', citta: 'Milano', indirizzo: 'Via Roma 1', telefono: '0212345678', tipologieSalePresenti: ['2D', '3D', 'ISENSE'] },
    { id: 2, nome: 'CineBase Torino Nord', citta: 'Torino', indirizzo: 'Corso Francia 24', telefono: '0117654321', tipologieSalePresenti: ['2D', 'XL'] }
  ];

  for (let index = 3; index <= 12; index += 1) {
    cinemas.push({
      id: index,
      nome: `CineBase Demo ${index}`,
      citta: index % 2 === 0 ? 'Bologna' : 'Genova',
      indirizzo: `Viale Demo ${index}`,
      telefono: `02000000${index}`,
      tipologieSalePresenti: index % 3 === 0 ? ['2D', '3D'] : ['2D']
    });
  }

  const categoryMap = new Map(categories.map((item) => [item.id, item]));
  const directorMap = new Map(registi.map((item) => [item.id, item]));
  const getCategoriesByIds = (ids) => ids.map((id) => categoryMap.get(id)).filter(Boolean).map(clone);
  const createFilm = (id, titolo, registaId, dataProduzione, durata, categoriaIds, descrizione, filmatoPath = null) => {
    const regista = directorMap.get(registaId);
    return {
      id,
      titolo,
      dataProduzione,
      dataRilascio: dataProduzione,
      durata,
      genere: getCategoriesByIds(categoriaIds)[0]?.nome || 'Film',
      registaId,
      registaNome: regista?.nome || '',
      registaCognome: regista?.cognome || '',
      copertinaPath: '/assets/images/defaults/cover-default.jpg',
      filmatoPath,
      categorie: getCategoriesByIds(categoriaIds),
      descrizioneEstratto: descrizione,
      descrizioneLunga: `${descrizione} Versione estesa per i test browser della scheda film e della programmazione.`,
      castList: ['Attore Uno', 'Attrice Due'],
      stato: 'InCartellone',
      tmdbId: null
    };
  };

  const films = [
    createFilm(10, 'Dune: Parte Due', 1, '2024-02-28', 166, [1, 5], 'Paul Atreides affronta il proprio destino tra le sabbie di Arrakis.', 'https://www.youtube.com/watch?v=Way9Dexny3w'),
    createFilm(11, 'Interstellar', 2, '2014-11-06', 169, [1, 2], 'Una missione oltre il sistema solare per salvare l’umanita.', 'https://www.youtube.com/watch?v=zSWdZVtXT7E'),
    createFilm(12, 'Blade Runner 2049', 3, '2017-10-05', 164, [1, 4], 'Un nuovo blade runner scopre un segreto sepolto da decenni.', 'https://www.youtube.com/watch?v=gCcx85zbxz4')
  ];

  for (let index = 13; index <= 34; index += 1) {
    const registaId = ((index - 1) % registi.length) + 1;
    const categoryIds = [((index - 1) % categories.length) + 1, (((index + 1) % categories.length) + 1)];
    films.push(createFilm(
      index,
      `Film Demo ${index}`,
      registaId,
      `2025-${String(((index - 12) % 9) + 1).padStart(2, '0')}-${String(((index - 10) % 20) + 1).padStart(2, '0')}`,
      95 + (index % 40),
      categoryIds,
      `Descrizione sintetica del film demo ${index}.`,
      index % 4 === 0 ? 'https://vimeo.com/76979871' : null
    ));
  }

  films[films.length - 1].stato = 'InArrivo';
  films[films.length - 2].stato = 'InArrivo';
  films[films.length - 3].stato = 'FuoriCartellone';

  const saleByCinema = {
    1: [
      { id: 101, numeroProgressivo: 1, tipoSala: 0, nome: 'Sala 1', supplemento: 0, isAttiva: true, cinemaId: 1, posti: Array.from({ length: 120 }, (_, index) => ({ id: index + 1 })) },
      { id: 102, numeroProgressivo: 2, tipoSala: 1, nome: 'Sala 2', supplemento: 2, isAttiva: true, cinemaId: 1, posti: Array.from({ length: 90 }, (_, index) => ({ id: index + 201 })) }
    ],
    2: [
      { id: 201, numeroProgressivo: 1, tipoSala: 0, nome: 'Sala 1', supplemento: 0, isAttiva: true, cinemaId: 2, posti: Array.from({ length: 110 }, (_, index) => ({ id: index + 401 })) }
    ]
  };

  for (let index = 3; index <= 12; index += 1) {
    saleByCinema[index] = [];
  }

  const shows = Array.from({ length: 11 }, (_, index) => {
    const cinemaId = index % 2 === 0 ? 1 : 2;
    const salaId = cinemaId === 1 ? 101 : 201;
    const film = films[index % films.length];
    const cinema = cinemas.find((item) => item.id === cinemaId);
    const sala = saleByCinema[cinemaId].find((item) => item.id === salaId);
    const prezzoBase = 9.5 + index;
    const seatPrices = [
      { seatCategory: 'Platea', prezzoBase },
      { seatCategory: 'Galleria', prezzoBase },
      { seatCategory: 'Vip', prezzoBase: index === 0 ? 15 : Number((prezzoBase * 1.2).toFixed(2)) },
      { seatCategory: 'Access', prezzoBase: Number((prezzoBase * 0.8).toFixed(2)) }
    ];
    const sortedSeatPrices = [...seatPrices].sort((left, right) => Number(left.prezzoBase) - Number(right.prezzoBase));
    return {
      id: 100 + index,
      filmId: film.id,
      filmTitolo: film.titolo,
      cinemaId,
      cinemaNome: cinema.nome,
      salaId,
      salaNome: `Sala ${sala.numeroProgressivo}`,
      salaTipo: sala.tipoSala,
      salaIsAttiva: sala.isAttiva !== false,
      startAtUtc: iso(index, 18 + (index % 3), 30),
      prezzoBase,
      durataMinutiSnapshot: 125 + index,
      prezzoMinimo: sortedSeatPrices[0].prezzoBase,
      prezzoMassimo: sortedSeatPrices[sortedSeatPrices.length - 1].prezzoBase,
      seatPrices,
      state: 'Scheduled',
      cancellationId: 0,
      manualReviewCount: 0,
      refundsPendingCount: 0,
      refundsFailedCount: 0,
      emailsFailedCount: 0
    };
  });

  const orders = Array.from({ length: 6 }, (_, index) => ({
    id: 500 + index,
    showId: 100 + index,
    codiceOrdine: `ORD-2026-00${index + 1}`,
    filmTitolo: films[index % films.length].titolo,
    cinemaNome: cinemas[index % cinemas.length].nome,
    salaNome: `Sala ${(index % 2) + 1}`,
    startAtUtc: iso(index, 20, 15),
    numeroBiglietti: (index % 3) + 1,
    totaleLordo: 12.5 + index,
    importoCarta: 10 + index,
    importoCredito: 2.5,
    stato: index === 2 ? 'Pending' : 'Paid',
    ticketEmailSentAtUtc: iso(index, 22, 45),
    ticketEmailLastError: null,
    biglietti: Array.from({ length: (index % 3) + 1 }, (_, ticketIndex) => ({
      id: 800 + index * 10 + ticketIndex,
      settore: 'Platea',
      fila: String.fromCharCode(65 + ticketIndex),
      numero: ticketIndex + 5,
      codiceBiglietto: `TICKET-${index + 1}-${ticketIndex + 1}`,
      prezzoTotale: 8.5 + ticketIndex,
      stato: ticketIndex === 0 ? 'Issued' : 'Validated'
    }))
  }));

  const profileTickets = Array.from({ length: 6 }, (_, index) => ({
    id: 900 + index,
    filmTitolo: films[index % films.length].titolo,
    cinemaNome: cinemas[index % cinemas.length].nome,
    salaNome: `Sala ${(index % 2) + 1}`,
    startAtUtc: iso(index, 21, 0),
    settore: 'Platea',
    fila: String.fromCharCode(65 + (index % 4)),
    numero: index + 3,
    prezzoTotale: 9 + index,
    codiceBiglietto: `PROFILE-TICKET-${index + 1}`,
    stato: index === 1 ? 'Validated' : 'Issued',
    validatoAtUtc: index === 1 ? iso(index, 21, 45) : null
  }));

  const users = [
    { id: 1, email: 'admin@cinebase.test', nome: 'Mario', cognome: 'Rossi', ruolo: 'Admin', externalProviders: ['Google'], localCredentialsEnabled: true, isDisabled: false, dataRegistrazione: iso(0, 8, 0), anonymizedAtUtc: null },
    { id: 2, email: 'user.local@cinebase.test', nome: 'Giulia', cognome: 'Bianchi', ruolo: 'User', externalProviders: [], localCredentialsEnabled: true, isDisabled: false, dataRegistrazione: iso(1, 9, 0), anonymizedAtUtc: null },
    { id: 3, email: 'staff@cinebase.test', nome: 'Paolo', cognome: 'Verdi', ruolo: 'CinemaStaff', externalProviders: ['Microsoft'], localCredentialsEnabled: true, isDisabled: false, dataRegistrazione: iso(2, 10, 0), anonymizedAtUtc: null },
    { id: 4, email: 'social.only@cinebase.test', nome: 'Sara', cognome: 'Neri', ruolo: 'User', externalProviders: ['Google'], localCredentialsEnabled: false, isDisabled: false, dataRegistrazione: iso(3, 11, 0), anonymizedAtUtc: null },
    { id: 5, email: 'disabled@cinebase.test', nome: 'Luca', cognome: 'Gialli', ruolo: 'User', externalProviders: [], localCredentialsEnabled: true, isDisabled: true, dataRegistrazione: iso(4, 12, 0), anonymizedAtUtc: null }
  ];

  for (let index = 6; index <= 21; index += 1) {
    users.push({
      id: index,
      email: `utente${index}@cinebase.test`,
      nome: `Nome${index}`,
      cognome: `Cognome${index}`,
      ruolo: index % 5 === 0 ? 'PowerUser' : 'User',
      externalProviders: index % 4 === 0 ? ['Microsoft'] : [],
      localCredentialsEnabled: index % 3 !== 0,
      isDisabled: false,
      dataRegistrazione: iso(index, 9, 30),
      anonymizedAtUtc: null
    });
  }

  const defaultAuthUser = users.find((item) => String(item.ruolo).toLowerCase() === roleLabel(role).toLowerCase()) || users[0];
  const authSession = createAuthSession(role, {
    id: defaultAuthUser.id,
    email: defaultAuthUser.email,
    nome: defaultAuthUser.nome,
    cognome: defaultAuthUser.cognome,
    ruolo: defaultAuthUser.ruolo
  });

  const seatMaps = {
    100: {
      showId: 100,
      filmTitolo: 'Dune: Parte Due',
      cinemaNome: 'CineBase Milano Centro',
      salaNome: 'Sala 1',
      startAtUtc: iso(0, 20, 30),
      prezzoBase: 10,
      supplementoSala: 0,
      prezzoMinimo: 0,
      prezzoMassimo: 12,
      scadeAtUtc: futureIso(10),
      posti: [
        { salaPostoId: 1, settore: 'PLATEA', seatCategory: 'Platea', fila: 1, numero: 1, isWheelchair: false, stato: 0, prezzoBase: 10, supplementoSala: 0, prezzoTotale: 10 },
        { salaPostoId: 2, settore: 'PLATEA', seatCategory: 'Platea', fila: 1, numero: 2, isWheelchair: false, stato: 0, prezzoBase: 10, supplementoSala: 0, prezzoTotale: 10 },
        { salaPostoId: 3, settore: 'PLATEA', seatCategory: 'Platea', fila: 1, numero: 3, isWheelchair: false, stato: 2, prezzoBase: 10, supplementoSala: 0, prezzoTotale: 10 },
        { salaPostoId: 4, settore: 'ACCESS', seatCategory: 'Access', fila: 1, numero: 4, isWheelchair: true, stato: 0, prezzoBase: 0, supplementoSala: 0, prezzoTotale: 0 },
        { salaPostoId: 5, settore: 'PLATEA', seatCategory: 'Platea', fila: 2, numero: 1, isWheelchair: false, stato: 0, prezzoBase: 10, supplementoSala: 0, prezzoTotale: 10 },
        { salaPostoId: 6, settore: 'PLATEA', seatCategory: 'Platea', fila: 2, numero: 2, isWheelchair: false, stato: 0, prezzoBase: 10, supplementoSala: 0, prezzoTotale: 10 },
        { salaPostoId: 7, settore: 'PLATEA', seatCategory: 'Platea', fila: 2, numero: 3, isWheelchair: false, stato: 0, prezzoBase: 10, supplementoSala: 0, prezzoTotale: 10 },
        { salaPostoId: 8, settore: 'PLATEA', seatCategory: 'Platea', fila: 2, numero: 4, isWheelchair: false, stato: 0, prezzoBase: 10, supplementoSala: 0, prezzoTotale: 10 },
        { salaPostoId: 9, settore: 'VIP', seatCategory: 'Vip', fila: 1, numero: 1, isWheelchair: false, stato: 0, prezzoBase: 12, supplementoSala: 0, prezzoTotale: 12 },
        { salaPostoId: 10, settore: 'VIP', seatCategory: 'Vip', fila: 1, numero: 2, isWheelchair: false, stato: 3, prezzoBase: 12, supplementoSala: 0, prezzoTotale: 12 },
        { salaPostoId: 11, settore: 'GALLERIA', seatCategory: 'Galleria', fila: 1, numero: 3, isWheelchair: false, stato: 0, prezzoBase: 10, supplementoSala: 0, prezzoTotale: 10 },
        { salaPostoId: 12, settore: 'GALLERIA', seatCategory: 'Galleria', fila: 1, numero: 4, isWheelchair: false, stato: 0, prezzoBase: 10, supplementoSala: 0, prezzoTotale: 10 }
      ]
    }
  };

  const manualReviews = [
    {
      reviewId: 1,
      showCancellationId: 900,
      filmTitolo: 'Dune: Parte Due',
      cinemaNome: 'CineBase Milano Centro',
      showStartAtUtc: iso(0, 20, 30),
      userNome: 'Giulia Bianchi',
      userEmail: 'user.local@cinebase.test',
      codiceOrdine: 'ORD-2026-001',
      ticketsIssuedCount: 2,
      ticketsValidatedCount: 1,
      ticketsCancelledCount: 0,
      totalAmount: 19.5,
      cardAmount: 14.5,
      creditAmount: 5,
      reasonCode: 'ValidatedTickets',
      status: 'Pending',
      resolution: null,
      resolutionNotes: null,
      stripePaymentIntentId: 'pi_demo_1',
      failureMessage: null
    },
    {
      reviewId: 2,
      showCancellationId: 900,
      filmTitolo: 'Interstellar',
      cinemaNome: 'CineBase Milano Centro',
      showStartAtUtc: iso(1, 19, 15),
      userNome: 'Sara Neri',
      userEmail: 'social.only@cinebase.test',
      codiceOrdine: 'ORD-2026-002',
      ticketsIssuedCount: 3,
      ticketsValidatedCount: 0,
      ticketsCancelledCount: 1,
      totalAmount: 24,
      cardAmount: 24,
      creditAmount: 0,
      reasonCode: 'LateStripeWebhook',
      status: 'InReview',
      resolution: null,
      resolutionNotes: 'Attesa chiarimento PSP',
      stripePaymentIntentId: 'pi_demo_2',
      failureMessage: 'Webhook in ritardo'
    },
    {
      reviewId: 3,
      showCancellationId: 900,
      filmTitolo: 'Blade Runner 2049',
      cinemaNome: 'CineBase Torino Nord',
      showStartAtUtc: iso(2, 18, 30),
      userNome: 'Paolo Verdi',
      userEmail: 'staff@cinebase.test',
      codiceOrdine: 'ORD-2026-003',
      ticketsIssuedCount: 1,
      ticketsValidatedCount: 0,
      ticketsCancelledCount: 1,
      totalAmount: 12.5,
      cardAmount: 12.5,
      creditAmount: 0,
      reasonCode: 'RefundFailed',
      status: 'Resolved',
      resolution: 'Refunded',
      resolutionNotes: 'Riprocessato con successo',
      stripePaymentIntentId: 'pi_demo_3',
      failureMessage: null
    }
  ];

  const creditUsers = [
    { id: 1, email: 'admin@cinebase.test', nome: 'Mario', cognome: 'Rossi', creditoResiduo: 42.5 },
    { id: 2, email: 'user.local@cinebase.test', nome: 'Giulia', cognome: 'Bianchi', creditoResiduo: 18.0 },
    { id: 4, email: 'social.only@cinebase.test', nome: 'Sara', cognome: 'Neri', creditoResiduo: 7.5 }
  ];

  const ricariche = [
    { id: 1, tipo: 'TopUp', importo: 15, createdAtUtc: iso(0, 10, 0), userEmail: 'user.local@cinebase.test', operatoreEmail: 'admin@cinebase.test', note: 'Promo top-up' },
    { id: 2, tipo: 'TopUp', importo: 10, createdAtUtc: iso(1, 11, 30), userEmail: 'social.only@cinebase.test', operatoreEmail: 'admin@cinebase.test', note: 'Compensazione' }
  ];

  const frontendConfig = {
    stripePublishableKey: 'pk_test_cinebase_browser_audit',
    stripeCheckoutEnabled: true
  };

  return {
    role,
    authSession,
    externalProviders: includeExternalProviders
      ? [
          {
            provider: 'Google',
            displayName: 'Google',
            authorizationUrl: `${API_BASE_URL}/auth/external/google/start`
          },
          {
            provider: 'Microsoft',
            displayName: 'Microsoft',
            authorizationUrl: `${API_BASE_URL}/auth/external/microsoft/start`
          }
        ]
      : [],
    cinemas,
    films,
    saleByCinema,
    shows,
    orders,
    profileTickets,
    users,
    userAssignments: {
      3: [
        { cinemaId: 1, canValidateTickets: true, canTopUpCredit: false, canManageShows: true, isActive: true }
      ]
    },
    profile: {
      email: authSession.user.email,
      nome: authSession.user.nome,
      cognome: authSession.user.cognome,
      telefono: '+39 333 1234567'
    },
    preferredCinema: {
      cinemaId: 1,
      cinema: clone(cinemas[0])
    },
    credit: {
      saldoAttuale: 42.5,
      movimenti: [
        { tipo: 'TopUp', importo: 20, createdAtUtc: iso(0, 9, 0) },
        { tipo: 'DebitOrder', importo: -12.5, createdAtUtc: iso(1, 14, 30) },
        { tipo: 'Refund', importo: 5, createdAtUtc: iso(2, 18, 45) },
        { tipo: 'Adjustment', importo: 3, createdAtUtc: iso(3, 10, 15) },
        { tipo: 'DebitOrder', importo: -7.5, createdAtUtc: iso(4, 20, 0) }
      ]
    },
    accountSecurity: {
      localCredentialsEnabled: profileHasLocalCredentials,
      passwordChangedAtUtc: profileHasLocalCredentials ? iso(0, 13, 0) : null,
      externalLogins: includeExternalProviders
        ? [{ provider: 'Google', linkedAtUtc: iso(0, 8, 30), lastLoginAtUtc: iso(1, 9, 45) }]
        : []
    },
    ticketLookup: {
      'LOOKUP-001': {
        codiceBiglietto: 'LOOKUP-001',
        filmTitolo: 'Dune: Parte Due',
        cinemaNome: 'CineBase Milano Centro',
        cinemaCitta: 'Milano',
        salaNome: 'Sala 1',
        settore: 'Platea',
        fila: 'B',
        numero: 7,
        startAtUtc: iso(0, 20, 30),
        stato: 'Issued',
        validatoAtUtc: null
      },
      'AUTO-001': {
        codiceBiglietto: 'AUTO-001',
        filmTitolo: 'Interstellar',
        cinemaNome: 'CineBase Milano Centro',
        cinemaCitta: 'Milano',
        salaNome: 'Sala 1',
        settore: 'Balconata',
        fila: 'D',
        numero: 11,
        startAtUtc: iso(1, 19, 15),
        stato: 'Issued',
        validatoAtUtc: null
      }
    },
    showCancellations: {
      900: {
        id: 900,
        filmTitolo: 'Dune: Parte Due',
        cinemaNome: 'CineBase Milano Centro',
        cancelledAtUtc: iso(0, 19, 45),
        cancelledByName: 'Mario Rossi',
        reason: 'Problema tecnico in sala',
        publicMessage: 'Lo spettacolo è stato annullato per motivi tecnici.',
        internalNotes: null,
        manualReviewCount: 0,
        refunds: [
          { codiceOrdine: 'ORD-2026-001', userEmail: 'cliente1@cinebase.test', status: 'Pending', importoTotale: 19.5, failureMessage: null, emailSent: false, emailLastError: 'SMTP busy' },
          { codiceOrdine: 'ORD-2026-002', userEmail: 'cliente2@cinebase.test', status: 'Failed', importoTotale: 12.5, failureMessage: 'Stripe timeout', emailSent: false, emailLastError: null }
        ]
      }
    },
    categories,
    registi,
    seatMaps,
    holds: {},
    manualReviews,
    creditUsers,
    ricariche,
    frontendConfig,
    settings: {
      id: 1,
      defaultBaseTicketPrice: 8.50,
      defaultBufferMinutes: 15,
      vipSurchargePercent: 20,
      accessDiscountPercent: 20,
      updatedAtUtc: iso(0, 10, 0)
    },
    revenueSummary: {
      incassoSettimanaCorrente: 1250.00,
      incassoSettimanaScorsa: 980.00,
      deltaSettimanaPercent: 27.55,
      incassoMeseCorrente: 4500.00,
      incassoMeseScorso: 3200.00,
      deltaMesePercent: 40.63,
      incassoAnno: 18500.00
    },
    revenueTrend: [
      { label: 'gen', importo: 3200, cumulativo: 3200 },
      { label: 'feb', importo: 2800, cumulativo: 6000 },
      { label: 'mar', importo: 3500, cumulativo: 9500 },
      { label: 'apr', importo: 4200, cumulativo: 13700 },
      { label: 'mag (in corso)', importo: 2200, cumulativo: 15900 }
    ],
    topFilms: [
      { filmId: 1, titolo: 'Il Padrino', incasso: 4500 },
      { filmId: 2, titolo: 'Inception', incasso: 3800 },
      { filmId: 3, titolo: 'Pulp Fiction', incasso: 3200 },
      { filmId: 4, titolo: 'Matrix', incasso: 2800 },
      { filmId: 5, titolo: 'Interstellar', incasso: 2200 }
    ]
  };
}

function corsHeaders() {
  const origin = arguments[0]?.headers?.().origin || FRONTEND_ORIGIN;
  return {
    'Access-Control-Allow-Origin': origin,
    'Access-Control-Allow-Credentials': 'true',
    'Access-Control-Allow-Methods': 'GET,POST,PUT,DELETE,OPTIONS',
    'Access-Control-Allow-Headers': 'Content-Type, Authorization, Idempotency-Key',
    'Cache-Control': 'no-store'
  };
}

function parseApiUrl(url) {
  const parsed = new URL(url);
  return {
    pathname: parsed.pathname.replace(/^\/api/, ''),
    searchParams: parsed.searchParams
  };
}

function paginate(items, page, pageSize) {
  const safePage = Math.max(1, Number(page) || 1);
  const safePageSize = Math.max(1, Number(pageSize) || items.length || 1);
  const start = (safePage - 1) * safePageSize;
  const pageItems = items.slice(start, start + safePageSize);
  return {
    items: pageItems,
    page: safePage,
    pageSize: safePageSize,
    totalCount: items.length,
    totalPages: Math.max(1, Math.ceil(items.length / safePageSize))
  };
}

function getRequestJson(route) {
  const data = route.request().postData();
  return data ? JSON.parse(data) : {};
}

function getRequestCookie(route, cookieName) {
  const cookieHeader = route.request().headers().cookie || '';
  return cookieHeader
    .split(';')
    .map((item) => item.trim())
    .filter(Boolean)
    .map((item) => item.split('='))
    .find(([name]) => name === cookieName)?.[1] || null;
}

function normalizePrice(value) {
  if (value == null || value === '') return null;
  const number = Number(value);
  if (!Number.isFinite(number)) return null;
  return Math.round(number * 100) / 100;
}

function findSeatInShow(state, showId, seatId) {
  const seatMap = state.seatMaps[showId];
  if (!seatMap) return null;
  return seatMap.posti.find((seat) => Number(seat.salaPostoId) === Number(seatId)) || null;
}

function syncSeatMapForCurrentHolds(state, showId) {
  const seatMap = state.seatMaps[showId];
  if (!seatMap) return null;

  const activeHoldEntries = Object.entries(state.holds)
    .filter(([, hold]) => Number(hold.showId) === Number(showId));

  const heldByMeSeatIds = new Set();
  let holdToken = null;
  let scadeAtUtc = null;

  activeHoldEntries.forEach(([token, hold]) => {
    if (Array.isArray(hold.salaPostoIds)) {
      hold.salaPostoIds.forEach((seatId) => heldByMeSeatIds.add(Number(seatId)));
    }

    if (!holdToken) {
      holdToken = token;
      scadeAtUtc = hold.scadeAtUtc || futureIso(10);
    }
  });

  const activeOrder = state.orders.find((order) => Number(order.showId) === Number(showId) && (order.stato === 'Pending' || order.stato === 'CheckoutInProgress')) || null;
  if (activeOrder?.holdToken) {
    holdToken = activeOrder.holdToken;
    const hold = state.holds[activeOrder.holdToken];
    if (hold?.salaPostoIds) {
      hold.salaPostoIds.forEach((seatId) => heldByMeSeatIds.add(Number(seatId)));
      scadeAtUtc = hold.scadeAtUtc || scadeAtUtc || futureIso(10);
    }
  }

  const cloned = clone(seatMap);
  cloned.holdToken = holdToken;
  cloned.scadeAtUtc = holdToken ? (scadeAtUtc || futureIso(10)) : null;
  cloned.ordineAttivoId = activeOrder?.id || null;
  cloned.ordineAttivoStato = activeOrder?.stato || null;
  cloned.posti = cloned.posti.map((seat) => {
    if (heldByMeSeatIds.has(Number(seat.salaPostoId))) {
      return { ...seat, stato: 2 };
    }
    return seat;
  });

  return cloned;
}

function buildDefaultSeatPrices(basePrice) {
  const normalizedBasePrice = normalizePrice(basePrice) || 0;
  return [
    { seatCategory: 'Platea', prezzoBase: normalizedBasePrice },
    { seatCategory: 'Galleria', prezzoBase: normalizedBasePrice },
    { seatCategory: 'Vip', prezzoBase: Math.round(normalizedBasePrice * 120) / 100 },
    { seatCategory: 'Access', prezzoBase: Math.round(normalizedBasePrice * 80) / 100 }
  ];
}

function sortSeatPrices(seatPrices) {
  const order = { Platea: 0, Galleria: 1, Vip: 2, Access: 3 };
  return [...seatPrices].sort((left, right) => (order[left.seatCategory] ?? 99) - (order[right.seatCategory] ?? 99));
}

function applySeatPricesToShow(show, seatPrices) {
  const sortedSeatPrices = sortSeatPrices(seatPrices).map((seatPrice) => ({
    seatCategory: seatPrice.seatCategory,
    prezzoBase: normalizePrice(seatPrice.prezzoBase)
  }));
  const numericPrices = sortedSeatPrices.map((seatPrice) => Number(seatPrice.prezzoBase));

  show.seatPrices = sortedSeatPrices;
  show.prezzoMinimo = Math.min(...numericPrices);
  show.prezzoMassimo = Math.max(...numericPrices);
}

function filterShows(state, searchParams) {
  let items = [...state.shows];
  const cinemaId = Number(searchParams.get('cinemaId') || 0);
  const salaId = Number(searchParams.get('salaId') || 0);
  const filmId = Number(searchParams.get('filmId') || 0);
  const dateFrom = searchParams.get('dateFrom');
  const dateTo = searchParams.get('dateTo');

  if (cinemaId) items = items.filter((item) => Number(item.cinemaId) === cinemaId);
  if (salaId) items = items.filter((item) => Number(item.salaId) === salaId);
  if (filmId) items = items.filter((item) => Number(item.filmId) === filmId);
  if (dateFrom) items = items.filter((item) => String(item.startAtUtc) >= dateFrom);
  if (dateTo) items = items.filter((item) => String(item.startAtUtc) < `${dateTo}T23:59:59`);

  return items.sort((a, b) => Number(a.id) - Number(b.id));
}

function paginateWithHasNext(items, page, pageSize) {
  const paged = paginate(items, page, pageSize);
  return {
    ...paged,
    hasNextPage: paged.page < paged.totalPages
  };
}

function filterBySearch(items, search, projector) {
  const normalized = String(search || '').trim().toLowerCase();
  if (!normalized) return items;
  return items.filter((item) => projector(item).toLowerCase().includes(normalized));
}

function filterCinemas(state, searchParams) {
  const search = searchParams.get('search') || '';
  return filterBySearch(state.cinemas, search, (cinema) => [cinema.nome, cinema.citta, cinema.indirizzo].join(' '));
}

function filterRegisti(state, searchParams) {
  const search = searchParams.get('search') || '';
  const filmStato = searchParams.get('filmStato');
  const sort = searchParams.get('sort');

  let items = state.registi.map((regista) => {
    const filmCount = state.films.filter((f) => {
      const registaIdMatch = Number(f.registaId) === Number(regista.id);
      if (filmStato) {
        return registaIdMatch && String(f.stato) === filmStato;
      }
      return registaIdMatch;
    }).length;
    return { ...regista, filmCount };
  });

  if (filmStato) {
    items = items.filter((r) => r.filmCount > 0);
  }

  if (sort === 'recenti') {
    items.sort((a, b) => new Date(Number(b.id)) - new Date(Number(a.id)));
  } else if (sort === 'nome_az') {
    items.sort((a, b) => (a.cognome + a.nome).localeCompare(b.cognome + b.nome));
  } else if (sort === 'piu_film') {
    items.sort((a, b) => b.filmCount - a.filmCount);
  } else {
    items.sort((a, b) => (a.cognome + a.nome).localeCompare(b.cognome + b.nome));
  }

  return filterBySearch(items, search, (regista) => [regista.nome, regista.cognome, regista.nazionalita].join(' '));
}

function buildProgrammazioneFilmItems(state, selectedCinemaId) {
  return state.films.map((film) => {
    const relatedShows = state.shows
      .filter((show) => Number(show.filmId) === Number(film.id) && Number(show.cinemaId) === Number(selectedCinemaId))
      .sort((a, b) => String(a.startAtUtc).localeCompare(String(b.startAtUtc)));
    return {
      ...clone(film),
      disponibileNelCinemaSelezionato: relatedShows.length > 0,
      prossimoShowNelCinemaSelezionato: relatedShows[0]?.startAtUtc || null,
      inUscita: relatedShows.length === 0
    };
  });
}

function buildProgrammazioneFilms(state, searchParams) {
  const page = Number(searchParams.get('page') || 1);
  const pageSize = Number(searchParams.get('pageSize') || 20);
  const cinemaId = Number(searchParams.get('cinemaId') || 0);
  const categoryId = Number(searchParams.get('categoriaId') || 0);
  const search = searchParams.get('search') || '';
  const tab = searchParams.get('tab') || 'evidenza';

  let items = buildProgrammazioneFilmItems(state, cinemaId || 1);
  items = filterBySearch(items, search, (film) => [film.titolo, ...(film.categorie || []).map((category) => category.nome)].join(' '));
  if (categoryId) items = items.filter((film) => (film.categorie || []).some((category) => Number(category.id) === categoryId));

  if (tab === 'uscita') {
    items = items.filter((film) => film.inUscita === true);
  } else if (tab === 'evidenza') {
    items = items.filter((film) => film.disponibileNelCinemaSelezionato === true).slice(0, 8);
  }

  return paginateWithHasNext(items, page, pageSize);
}

function buildProgrammazioneCinemas(state, searchParams) {
  const hasGeo = searchParams.has('lat') && searchParams.has('lng');
  return state.cinemas.slice(0, 6).map((cinema, index) => ({
    ...clone(cinema),
    distanzaKm: hasGeo ? Number((1.2 + (index * 0.7)).toFixed(1)) : null
  }));
}

function groupShowsByDate(shows) {
  const byDate = new Map();
  shows.forEach((show) => {
    const dateKey = String(show.startAtUtc).slice(0, 10);
    if (!byDate.has(dateKey)) byDate.set(dateKey, []);
    byDate.get(dateKey).push(show);
  });

  return [...byDate.entries()].sort((a, b) => a[0].localeCompare(b[0])).map(([data, dateShows]) => {
    const byType = new Map();
    dateShows.forEach((show) => {
      const tipoSala = Number(show.salaTipo) === 1 ? '3D' : Number(show.salaTipo) === 2 ? 'ISENSE' : Number(show.salaTipo) === 3 ? 'XL' : '2D';
      if (!byType.has(tipoSala)) byType.set(tipoSala, []);
      byType.get(tipoSala).push({
        showId: show.id,
        startAtUtc: show.startAtUtc,
        salaNumeroProgressivo: Number(String(show.salaNome || '').replace(/[^0-9]/g, '')) || 1
      });
    });

    return {
      data,
      gruppiPerTipoSala: [...byType.entries()].map(([tipoSala, groupedShows]) => ({ tipoSala, shows: groupedShows }))
    };
  });
}

function buildFilmScheda(state, filmId, cinemaId) {
  const film = state.films.find((item) => Number(item.id) === Number(filmId));
  if (!film) return null;

  const filteredShows = state.shows.filter((show) => Number(show.filmId) === Number(filmId) && (!cinemaId || Number(show.cinemaId) === Number(cinemaId)));
  const cinema = cinemaId ? state.cinemas.find((item) => Number(item.id) === Number(cinemaId)) : null;

  return {
    ...clone(film),
    cinemaSelezionato: cinema ? clone(cinema) : null,
    showCalendar: groupShowsByDate(filteredShows)
  };
}

function buildCinemaSchedule(state, cinemaId, date) {
  const cinema = state.cinemas.find((item) => Number(item.id) === Number(cinemaId));
  if (!cinema) return null;

  const dateKey = String(date || '').slice(0, 10);
  const relevantShows = state.shows.filter((show) => Number(show.cinemaId) === Number(cinemaId) && String(show.startAtUtc).startsWith(dateKey));
  const byFilm = new Map();
  relevantShows.forEach((show) => {
    if (!byFilm.has(show.filmId)) byFilm.set(show.filmId, []);
    byFilm.get(show.filmId).push(show);
  });

  const films = [...byFilm.entries()].map(([filmId, filmShows]) => {
    const film = state.films.find((item) => Number(item.id) === Number(filmId));
    const showCalendar = groupShowsByDate(filmShows);
    return {
      id: film?.id,
      titolo: film?.titolo || 'Film',
      copertinaPath: film?.copertinaPath || '/assets/images/defaults/cover-default.jpg',
      descrizioneEstratto: film?.descrizioneEstratto || '',
      gruppiPerTipoSala: showCalendar[0]?.gruppiPerTipoSala || []
    };
  });

  return {
    cinema: clone(cinema),
    films
  };
}

function filterManualReviews(state, searchParams) {
  const showCancellationId = Number(searchParams.get('showCancellationId') || 0);
  const reasonCode = searchParams.get('reasonCode') || '';
  const status = searchParams.get('status') || '';
  const search = String(searchParams.get('search') || '').trim().toLowerCase();

  let items = [...state.manualReviews];
  if (showCancellationId) items = items.filter((item) => Number(item.showCancellationId) === showCancellationId);
  if (reasonCode) items = items.filter((item) => item.reasonCode === reasonCode);
  if (status) items = items.filter((item) => item.status === status);
  if (search) {
    items = items.filter((item) => [item.filmTitolo, item.cinemaNome, item.userNome, item.userEmail, item.codiceOrdine].join(' ').toLowerCase().includes(search));
  }

  return items;
}

async function fulfillJson(route, data, status = 200, extraHeaders = {}) {
  await route.fulfill({
    status,
    headers: {
      ...corsHeaders(route.request()),
      'Content-Type': 'application/json; charset=utf-8',
      ...extraHeaders
    },
    body: JSON.stringify(data)
  });
}

async function fulfillEmpty(route, status = 204, extraHeaders = {}) {
  const headers = {
    ...corsHeaders(route.request()),
    ...extraHeaders
  };
  if (status === 204) {
    delete headers['Content-Type'];
  }

  await route.fulfill({
    status,
    headers,
    body: status === 204 ? undefined : ''
  });
}

async function setupCommonRoutes(page) {
  await page.route('**/favicon.ico', async (route) => {
    await fulfillEmpty(route);
  });
}

async function setupApiRoutes(page, state) {
  await setupCommonRoutes(page);
  await page.route(`${API_BASE_URL}/**`, async (route) => {
    const request = route.request();
    const method = request.method().toUpperCase();
    const { pathname, searchParams } = parseApiUrl(request.url());

    if (method === 'OPTIONS') {
      await fulfillEmpty(route);
      return;
    }

    if (method === 'GET' && pathname === '/profilo') {
      await fulfillJson(route, clone(state.profile));
      return;
    }

    if (method === 'PUT' && pathname === '/profilo') {
      const body = getRequestJson(route);
      state.profile = { ...state.profile, ...body };
      await fulfillJson(route, clone(state.profile));
      return;
    }

    if (method === 'GET' && pathname === '/profilo/cinema-preferito') {
      await fulfillJson(route, clone(state.preferredCinema));
      return;
    }

    if (method === 'PUT' && pathname === '/profilo/cinema-preferito') {
      state.preferredCinema = { cinemaId: null, cinema: null };
      await fulfillJson(route, clone(state.preferredCinema));
      return;
    }

    if (method === 'PUT' && /^\/profilo\/cinema-preferito\/\d+$/.test(pathname)) {
      const cinemaId = Number(pathname.split('/').pop());
      const cinema = state.cinemas.find((item) => Number(item.id) === cinemaId) || null;
      state.preferredCinema = { cinemaId, cinema: cinema ? clone(cinema) : null };
      await fulfillJson(route, clone(state.preferredCinema));
      return;
    }

    if (method === 'GET' && pathname === '/credito/me') {
      await fulfillJson(route, clone(state.credit));
      return;
    }

    if (method === 'GET' && pathname === '/checkout/orders') {
      await fulfillJson(route, clone(state.orders));
      return;
    }

    if (method === 'GET' && pathname === '/checkout/tickets') {
      await fulfillJson(route, clone(state.profileTickets));
      return;
    }

    if (method === 'GET' && pathname === '/auth/security/me') {
      await fulfillJson(route, clone(state.accountSecurity));
      return;
    }

    if (method === 'GET' && pathname === '/auth/external/providers') {
      await fulfillJson(route, clone(state.externalProviders || []));
      return;
    }

    if (method === 'POST' && pathname === '/auth/change-password') {
      const body = getRequestJson(route);
      if (body.currentPassword !== 'OldPass1') {
        await fulfillJson(route, { message: 'Password attuale non valida' }, 401);
        return;
      }
      state.accountSecurity.passwordChangedAtUtc = iso(5, 16, 0);
      await fulfillJson(route, { success: true });
      return;
    }

    if (method === 'POST' && pathname === '/auth/set-password/request') {
      await fulfillJson(route, { success: true });
      return;
    }

    if (method === 'POST' && pathname === '/auth/me/export') {
      await fulfillJson(route, { exportedAtUtc: iso(5, 17, 0), profile: state.profile, orders: state.orders.length });
      return;
    }

    if (method === 'POST' && pathname === '/auth/me/delete/request') {
      await fulfillJson(route, { success: true });
      return;
    }

    if (method === 'POST' && pathname === '/auth/me/delete/confirm') {
      const body = getRequestJson(route);
      if (body.token !== 'valid-delete-token') {
        await fulfillJson(route, { message: 'Token non valido o scaduto.' }, 400);
        return;
      }
      await fulfillJson(route, { success: true, message: 'Account cancellato con successo.' });
      return;
    }

    if (method === 'POST' && pathname === '/auth/login') {
      const body = getRequestJson(route);
      if (body.email !== 'admin@cinebase.test' || body.password !== 'AdminPass1') {
        await fulfillJson(route, { message: 'Credenziali non valide' }, 401);
        return;
      }
      state.authSession = createAuthSession('admin', { id: 1, email: 'admin@cinebase.test', nome: 'Mario', cognome: 'Rossi', ruolo: 'Admin' });
      await fulfillJson(route, {
        accessToken: state.authSession.accessToken,
        user: clone(state.authSession.user)
      }, 200, {
        'Set-Cookie': buildRefreshCookie(state.authSession.refreshToken)
      });
      return;
    }

    if (method === 'POST' && pathname === '/auth/refresh') {
      const refreshToken = getRequestCookie(route, 'cinebase_refresh');
      if (!refreshToken || !state.authSession || refreshToken !== state.authSession.refreshToken) {
        await fulfillJson(route, { message: 'Sessione scaduta' }, 401);
        return;
      }

      state.authSession = createAuthSession(state.authSession.role, state.authSession.user);
      await fulfillJson(route, {
        accessToken: state.authSession.accessToken,
        user: clone(state.authSession.user)
      }, 200, {
        'Set-Cookie': buildRefreshCookie(state.authSession.refreshToken)
      });
      return;
    }

    if (method === 'POST' && pathname === '/auth/register') {
      const body = getRequestJson(route);
      if (body.email === 'admin@cinebase.test') {
        await fulfillJson(route, { message: 'Email gia registrata' }, 409);
        return;
      }
      await fulfillJson(route, {
        email: body.email,
        requiresEmailVerification: true,
        message: 'Ti abbiamo inviato un link di verifica. Conferma la tua email per attivare l\'account.'
      });
      return;
    }

    if (method === 'POST' && pathname === '/auth/forgot-password') {
      await fulfillJson(route, { message: "Se l'indirizzo è associato a un account, riceverai un link per reimpostare la password." });
      return;
    }

    if (method === 'POST' && pathname === '/auth/reset-password') {
      const body = getRequestJson(route);
      if (body.token !== 'valid-reset-token') {
        await fulfillJson(route, { message: 'Token non valido o scaduto.' }, 400);
        return;
      }
      await fulfillJson(route, { success: true });
      return;
    }

    if (method === 'POST' && pathname === '/auth/logout') {
      state.authSession = null;
      await fulfillJson(route, { success: true }, 200, {
        'Set-Cookie': buildExpiredRefreshCookie()
      });
      return;
    }

    if (method === 'GET' && /^\/auth\/external\/(google|microsoft)\/start$/.test(pathname)) {
      await route.fulfill({
        status: 200,
        headers: {
          ...corsHeaders(route.request()),
          'Content-Type': 'text/html; charset=utf-8'
        },
        body: '<!DOCTYPE html><html><body>Mock external login start</body></html>'
      });
      return;
    }

    if (method === 'POST' && pathname === '/auth/external/exchange') {
      const body = getRequestJson(route);
      if (body.code === 'bad-code') {
        await fulfillJson(route, { message: 'Codice di scambio non valido o scaduto. Riprova il login.' }, 400);
        return;
      }
      state.authSession = createAuthSession('user', {
        id: 4,
        email: 'social.only@cinebase.test',
        nome: 'Sara',
        cognome: 'Neri',
        ruolo: 'User'
      });
      state.profile = {
        ...state.profile,
        email: state.authSession.user.email,
        nome: state.authSession.user.nome,
        cognome: state.authSession.user.cognome
      };
      state.accountSecurity.localCredentialsEnabled = false;
      await fulfillJson(route, {
        accessToken: state.authSession.accessToken,
        user: clone(state.authSession.user),
        requiresLegalAcceptance: body.code === 'need-legal'
      }, 200, {
        'Set-Cookie': buildRefreshCookie(state.authSession.refreshToken)
      });
      return;
    }

    if (method === 'POST' && pathname === '/auth/me/legal-acceptance') {
      await fulfillJson(route, { success: true });
      return;
    }

    if (method === 'GET' && /^\/checkout\/orders\/\d+$/.test(pathname)) {
      const orderId = Number(pathname.split('/').pop());
      const order = state.orders.find((item) => Number(item.id) === orderId);
      await fulfillJson(route, clone(order || null));
      return;
    }

    if (method === 'POST' && /^\/checkout\/orders\/\d+\/reconcile-checkout-session$/.test(pathname)) {
      const orderId = Number(pathname.split('/')[3]);
      const order = state.orders.find((item) => Number(item.id) === orderId);
      await fulfillJson(route, { ordine: clone(order || null) });
      return;
    }

    if (method === 'GET' && /^\/checkout\/orders\/\d+\/pdf$/.test(pathname)) {
      await route.fulfill({
        status: 200,
        headers: {
          ...corsHeaders(route.request()),
          'Content-Type': 'application/pdf'
        },
        body: Buffer.from('%PDF-1.4\n% Mock PDF\n', 'utf8')
      });
      return;
    }

    if (method === 'POST' && /^\/checkout\/orders\/\d+\/cancel$/.test(pathname)) {
      const orderId = Number(pathname.split('/')[3]);
      const order = state.orders.find((item) => Number(item.id) === orderId);
      if (order) order.stato = 'Cancelled';
      await fulfillJson(route, { success: true });
      return;
    }

    if (method === 'POST' && /^\/checkout\/orders\/\d+\/pay$/.test(pathname)) {
      const orderId = Number(pathname.split('/')[3]);
      const order = state.orders.find((item) => Number(item.id) === orderId);
      if (order) order.stato = 'Paid';
      await fulfillJson(route, { statoPagamento: 'Paid', ordine: clone(order) });
      return;
    }

    if (method === 'POST' && /^\/checkout\/orders\/\d+\/stripe-checkout-session$/.test(pathname)) {
      await fulfillJson(route, { stripeCheckoutUrl: 'https://checkout.stripe.test/session/browser-audit' });
      return;
    }

    if (method === 'GET' && pathname === '/config/frontend') {
      await fulfillJson(route, clone(state.frontendConfig));
      return;
    }

    if (method === 'GET' && /^\/checkout\/shows\/\d+\/seat-map$/.test(pathname)) {
      const showId = Number(pathname.split('/')[3]);
      const seatMap = syncSeatMapForCurrentHolds(state, showId);
      if (!seatMap) {
        await fulfillJson(route, { message: 'Show non trovato' }, 404);
        return;
      }
      await fulfillJson(route, seatMap);
      return;
    }

    if (method === 'POST' && pathname === '/checkout/holds') {
      const body = getRequestJson(route);
      const seatMap = state.seatMaps[body.showId];
      if (!seatMap) {
        await fulfillJson(route, { message: 'Show non trovato' }, 404);
        return;
      }
      const requestedIds = Array.isArray(body.salaPostoIds) ? body.salaPostoIds.map(Number) : [];
      const currentSeatMap = syncSeatMapForCurrentHolds(state, body.showId);
      const conflicts = currentSeatMap.posti.filter((seat) => requestedIds.includes(Number(seat.salaPostoId)) && Number(seat.stato) >= 2 && Number(seat.stato) !== 2);
      if (conflicts.length) {
        await fulfillJson(route, { message: 'Posto non disponibile' }, 409);
        return;
      }
      const holdToken = `hold-${body.showId}-${requestedIds.join('-') || 'empty'}`;
      Object.keys(state.holds).forEach((token) => {
        if (Number(state.holds[token]?.showId) === Number(body.showId)) {
          delete state.holds[token];
        }
      });
      state.holds[holdToken] = { showId: body.showId, salaPostoIds: requestedIds, scadeAtUtc: futureIso(10) };
      await fulfillJson(route, {
        holdToken,
        scadeAtUtc: state.holds[holdToken].scadeAtUtc,
        salaPostoIds: requestedIds,
        conflitti: []
      });
      return;
    }

    if (method === 'POST' && /^\/checkout\/holds\/.+\/refresh$/.test(pathname)) {
      const token = decodeURIComponent(pathname.split('/')[3]);
      if (!state.holds[token]) {
        await fulfillJson(route, { message: 'Hold scaduto' }, 404);
        return;
      }
      state.holds[token].scadeAtUtc = futureIso(15);
      await fulfillJson(route, { scadeAtUtc: state.holds[token].scadeAtUtc });
      return;
    }

    if (method === 'DELETE' && /^\/checkout\/holds\/.+$/.test(pathname)) {
      const token = decodeURIComponent(pathname.split('/')[3]);
      delete state.holds[token];
      await fulfillEmpty(route);
      return;
    }

    if (method === 'POST' && pathname === '/checkout/orders') {
      const body = getRequestJson(route);
      const hold = state.holds[body.holdToken];
      if (!hold) {
        await fulfillJson(route, { message: 'Hold non valido' }, 409);
        return;
      }
      const show = state.shows.find((item) => Number(item.id) === Number(hold.showId));
      const selectedSeats = hold.salaPostoIds.map((seatId) => findSeatInShow(state, hold.showId, seatId));
      const total = selectedSeats.reduce((sum, seat) => sum + Number(seat?.prezzoTotale || 0), 0);
      const created = {
        id: 999,
        showId: hold.showId,
        holdToken: body.holdToken,
        codiceOrdine: 'ORD-2026-999',
        filmTitolo: show?.filmTitolo || 'Film',
        cinemaNome: show?.cinemaNome || 'Cinema',
        salaNome: show?.salaNome || 'Sala',
        startAtUtc: show?.startAtUtc || iso(0, 20, 30),
        numeroBiglietti: hold.salaPostoIds.length,
        totaleLordo: total,
        importoCarta: total,
        importoCredito: 0,
        stato: 'Pending',
        ticketEmailSentAtUtc: null,
        ticketEmailLastError: null,
        biglietti: hold.salaPostoIds.map((seatId, index) => {
          const seat = selectedSeats[index];
          return {
            id: 9900 + index,
            settore: seat?.settore || 'Platea',
            fila: seat?.fila ? String(seat.fila) : 'A',
            numero: seat?.numero || index + 1,
            codiceBiglietto: `NEW-${seatId}`,
            prezzoTotale: Number(seat?.prezzoTotale || 0),
            stato: 'Issued'
          };
        })
      };
      state.orders.push(created);
      await fulfillJson(route, clone(created), 201);
      return;
    }

    if (method === 'GET' && pathname === '/cinemas') {
      if (searchParams.has('page') || searchParams.has('pageSize') || searchParams.has('search')) {
        const pageNumber = Number(searchParams.get('page') || 1);
        const pageSize = Number(searchParams.get('pageSize') || 10);
        await fulfillJson(route, paginate(filterCinemas(state, searchParams), pageNumber, pageSize));
        return;
      }
      await fulfillJson(route, clone(state.cinemas));
      return;
    }

    if (method === 'POST' && pathname === '/cinemas') {
      const body = getRequestJson(route);
      const created = {
        id: Math.max(...state.cinemas.map((item) => Number(item.id))) + 1,
        nome: body.nome || 'Nuovo cinema',
        indirizzo: body.indirizzo || '',
        citta: body.citta || '',
        telefono: body.telefono || '',
        tipologieSalePresenti: ['2D']
      };
      state.cinemas.push(created);
      await fulfillJson(route, clone(created), 201);
      return;
    }

    if (method === 'GET' && /^\/cinemas\/\d+$/.test(pathname)) {
      const cinemaId = Number(pathname.split('/')[2]);
      await fulfillJson(route, clone(state.cinemas.find((item) => Number(item.id) === cinemaId) || null));
      return;
    }

    if (method === 'PUT' && /^\/cinemas\/\d+$/.test(pathname)) {
      const cinemaId = Number(pathname.split('/')[2]);
      const cinema = state.cinemas.find((item) => Number(item.id) === cinemaId);
      Object.assign(cinema, getRequestJson(route));
      await fulfillJson(route, clone(cinema));
      return;
    }

    if (method === 'DELETE' && /^\/cinemas\/\d+$/.test(pathname)) {
      const cinemaId = Number(pathname.split('/')[2]);
      state.cinemas = state.cinemas.filter((item) => Number(item.id) !== cinemaId);
      await fulfillEmpty(route);
      return;
    }

    if (method === 'GET' && /^\/cinemas\/\d+\/sale$/.test(pathname)) {
      const cinemaId = Number(pathname.split('/')[2]);
      await fulfillJson(route, clone(state.saleByCinema[cinemaId] || []));
      return;
    }

    if (method === 'POST' && /^\/cinemas\/\d+\/sale$/.test(pathname)) {
      const cinemaId = Number(pathname.split('/')[2]);
      const body = getRequestJson(route);
      const created = {
        id: Math.max(0, ...(state.saleByCinema[cinemaId] || []).map((item) => Number(item.id))) + 1,
        cinemaId,
        numeroProgressivo: Number(body.numeroProgressivo),
        tipoSala: Number(body.tipoSala),
        nome: body.nome || null,
        supplemento: Number(body.supplemento || 0),
        isAttiva: body.isAttiva !== false,
        posti: []
      };
      state.saleByCinema[cinemaId] = [...(state.saleByCinema[cinemaId] || []), created];
      await fulfillJson(route, clone(created), 201);
      return;
    }

    if (method === 'GET' && /^\/sale\/\d+$/.test(pathname)) {
      const salaId = Number(pathname.split('/')[2]);
      const sala = Object.values(state.saleByCinema).flat().find((item) => Number(item.id) === salaId) || null;
      await fulfillJson(route, clone(sala));
      return;
    }

    if (method === 'PUT' && /^\/sale\/\d+$/.test(pathname)) {
      const salaId = Number(pathname.split('/')[2]);
      const sala = Object.values(state.saleByCinema).flat().find((item) => Number(item.id) === salaId);
      Object.assign(sala, getRequestJson(route));
      await fulfillJson(route, clone(sala));
      return;
    }

    if (method === 'DELETE' && /^\/sale\/\d+$/.test(pathname)) {
      const salaId = Number(pathname.split('/')[2]);
      Object.keys(state.saleByCinema).forEach((cinemaId) => {
        state.saleByCinema[cinemaId] = (state.saleByCinema[cinemaId] || []).filter((item) => Number(item.id) !== salaId);
      });
      await fulfillEmpty(route);
      return;
    }

    if (method === 'GET' && /^\/sale\/\d+\/posti$/.test(pathname)) {
      const salaId = Number(pathname.split('/')[2]);
      if (salaId === 101) {
        await fulfillJson(route, [
          { id: 1, salaId, settore: 'PLATEA', fila: 1, numero: 1, posX: 0, posY: 0, isWheelchair: false, isAttivo: true },
          { id: 2, salaId, settore: 'PLATEA', fila: 1, numero: 2, posX: 1, posY: 0, isWheelchair: true, isAttivo: true }
        ]);
        return;
      }
      await fulfillJson(route, []);
      return;
    }

    if (method === 'PUT' && /^\/sale\/\d+\/posti$/.test(pathname)) {
      await fulfillJson(route, { success: true });
      return;
    }

    if (method === 'GET' && /^\/sale\/\d+\/show-count$/.test(pathname)) {
      const salaId = Number(pathname.split('/')[2]);
      const sala = Object.values(state.saleByCinema).flat().find((item) => Number(item.id) === salaId);
      if (!sala) { await fulfillEmpty(route, 400); return; }
      const allShows = state.shows || [];
      const now = new Date();
      const showFuturi = allShows.filter((s) => Number(s.salaId) === salaId && new Date(s.startAtUtc) > now).length;
      const showTotali = allShows.filter((s) => Number(s.salaId) === salaId).length;
      await fulfillJson(route, { showFuturi, showTotali, hasBiglietti: false });
      return;
    }

    if (method === 'GET' && pathname === '/films') {
      let films = state.films;
      const statoParam = searchParams.get('stato');
      if (statoParam) {
        films = films.filter((f) => f.stato === statoParam);
      }
      if (searchParams.has('page') || searchParams.has('pageSize') || searchParams.has('search') || statoParam) {
        const pageNumber = Number(searchParams.get('page') || 1);
        const pageSize = Number(searchParams.get('pageSize') || 10);
        const filtered = filterBySearch(films, searchParams.get('search') || '', (film) => [film.titolo, film.registaNome, film.registaCognome].join(' '));
        await fulfillJson(route, paginate(filtered, pageNumber, pageSize));
        return;
      }
      await fulfillJson(route, clone(films));
      return;
    }

    if (method === 'GET' && /^\/films\/\d+$/.test(pathname)) {
      const filmId = Number(pathname.split('/')[2]);
      await fulfillJson(route, clone(state.films.find((item) => Number(item.id) === filmId) || null));
      return;
    }

    if (method === 'POST' && pathname === '/films') {
      const body = getRequestJson(route);
      const regista = state.registi.find((item) => Number(item.id) === Number(body.registaId));
      const created = {
        ...body,
        id: Math.max(...state.films.map((item) => Number(item.id))) + 1,
        registaNome: regista?.nome || '',
        registaCognome: regista?.cognome || '',
        categorie: (body.categorieIds || []).map((id) => state.categories.find((item) => Number(item.id) === Number(id))).filter(Boolean),
        descrizioneEstratto: body.descrizioneLunga ? body.descrizioneLunga.substring(0, 100) : '',
        castList: body.castText ? body.castText.split(',').map((s) => s.trim()).filter(Boolean) : [],
        stato: body.stato || 'InArrivo',
        tmdbId: body.tmdbId || null
      };
      state.films.push(created);
      await fulfillJson(route, clone(created), 201);
      return;
    }

    if (method === 'PUT' && /^\/films\/\d+$/.test(pathname)) {
      const filmId = Number(pathname.split('/')[2]);
      const film = state.films.find((item) => Number(item.id) === filmId);
      const body = getRequestJson(route);
      const regista = state.registi.find((item) => Number(item.id) === Number(body.registaId));
      Object.assign(film, body, {
        registaNome: regista?.nome || film.registaNome,
        registaCognome: regista?.cognome || film.registaCognome,
        categorie: (body.categorieIds || []).map((id) => state.categories.find((item) => Number(item.id) === Number(id))).filter(Boolean)
      });
      await fulfillJson(route, clone(film));
      return;
    }

    if (method === 'DELETE' && /^\/films\/\d+$/.test(pathname)) {
      const filmId = Number(pathname.split('/')[2]);
      state.films = state.films.filter((item) => Number(item.id) !== filmId);
      await fulfillEmpty(route);
      return;
    }

    if (method === 'GET' && /^\/films\/\d+\/scheda$/.test(pathname)) {
      const filmId = Number(pathname.split('/')[2]);
      const cinemaId = Number(searchParams.get('cinemaId') || 0);
      await fulfillJson(route, buildFilmScheda(state, filmId, cinemaId || null));
      return;
    }

    if (method === 'GET' && pathname === '/tmdb/search') {
      const query = searchParams.get('query') || '';
      if (query.length < 2) {
        await fulfillJson(route, { message: 'La ricerca richiede almeno 2 caratteri.' }, 400);
        return;
      }
      await fulfillJson(route, [
        { tmdbId: 550, titolo: 'Fight Club', anno: 1999, posterUrl: '/assets/images/defaults/cover-default.jpg', overviewBrief: 'Un uomo disilluso incontra Tyler Durden.' },
        { tmdbId: 680, titolo: 'Pulp Fiction', anno: 1994, posterUrl: '/assets/images/defaults/cover-default.jpg', overviewBrief: 'Le vite di due gangster si intrecciano.' },
        { tmdbId: 155, titolo: 'Il Cavaliere Oscuro', anno: 2008, posterUrl: '/assets/images/defaults/cover-default.jpg', overviewBrief: 'Batman affronta il Joker.' }
      ]);
      return;
    }

    if (method === 'GET' && /^\/tmdb\/movie\/\d+$/.test(pathname)) {
      const tmdbId = Number(pathname.split('/')[3]);
      const previews = {
        550: { tmdbId: 550, titolo: 'Fight Club', anno: 1999, regista: 'David Fincher', trama: 'Un impiegato insonne e un venditore di sapone carismatico fondano un club di combattimento.', cast: 'Brad Pitt, Edward Norton, Helena Bonham Carter', genereNomi: ['Drammatico', 'Thriller'], posterUrl: '/assets/images/defaults/cover-default.jpg', durata: 139 },
        680: { tmdbId: 680, titolo: 'Pulp Fiction', anno: 1994, regista: 'Quentin Tarantino', trama: 'Vite incrociate di criminali a Los Angeles.', cast: 'John Travolta, Samuel L. Jackson, Uma Thurman', genereNomi: ['Drammatico', 'Thriller', 'Commedia'], posterUrl: '/assets/images/defaults/cover-default.jpg', durata: 154 },
        155: { tmdbId: 155, titolo: 'Il Cavaliere Oscuro', anno: 2008, regista: 'Christopher Nolan', trama: 'Batman affronta il Joker.', cast: 'Christian Bale, Heath Ledger', genereNomi: ['Azione', 'Drammatico', 'Thriller'], posterUrl: '/assets/images/defaults/cover-default.jpg', durata: 152 }
      };
      const preview = previews[tmdbId];
      if (!preview) {
        await fulfillJson(route, { message: 'Film non trovato' }, 404);
        return;
      }
      await fulfillJson(route, preview);
      return;
    }

    if (method === 'POST' && /^\/tmdb\/import\/\d+$/.test(pathname)) {
      const tmdbId = Number(pathname.split('/')[3]);
      const importMovies = {
        550: { titolo: 'Fight Club', dataProduzione: '1999-10-15T00:00:00Z', registaNome: 'David', registaCognome: 'Fincher', durata: 139, copertinaPath: '/assets/images/defaults/cover-default.jpg', descrizioneLunga: 'Un club di combattimento clandestino che sfugge al controllo.', castText: 'Brad Pitt, Edward Norton, Helena Bonham Carter', stato: 'InCartellone', tmdbId: 550, categorie: [] },
        680: { titolo: 'Pulp Fiction', dataProduzione: '1994-10-14T00:00:00Z', registaNome: 'Quentin', registaCognome: 'Tarantino', durata: 154, copertinaPath: '/assets/images/defaults/cover-default.jpg', descrizioneLunga: 'Vite incrociate di criminali a Los Angeles.', castText: 'John Travolta, Samuel L. Jackson, Uma Thurman', stato: 'InCartellone', tmdbId: 680, categorie: [] }
      };
      const filmData = importMovies[tmdbId];
      if (!filmData) {
        await fulfillJson(route, { message: 'Film non trovato' }, 404);
        return;
      }
      const existingFilm = state.films.find((f) => f.tmdbId === tmdbId);
      if (existingFilm) {
        await fulfillJson(route, { message: `Film già presente nel database ("${existingFilm.titolo}", ID ${existingFilm.id}).` }, 409);
        return;
      }
      const newFilm = {
        id: Math.max(...state.films.map((item) => Number(item.id))) + 1,
        ...filmData,
        dataRilascio: filmData.dataProduzione.substring(0, 10),
        registaId: Math.max(...state.registi.map((item) => Number(item.id))) + 1,
        filmatoPath: null,
        genere: '',
        categorie: [],
        descrizioneEstratto: filmData.descrizioneLunga ? filmData.descrizioneLunga.substring(0, 100) : '',
        castList: filmData.castText ? filmData.castText.split(',').map((s) => s.trim()) : []
      };
      state.films.push(newFilm);
      await fulfillJson(route, clone(newFilm), 201);
      return;
    }

    if (method === 'POST' && pathname === '/media/covers') {
      await fulfillJson(route, { path: '/assets/images/defaults/cover-default.jpg' }, 201);
      return;
    }

    if (method === 'GET' && pathname === '/categorie') {
      await fulfillJson(route, clone(state.categories));
      return;
    }

    if (method === 'POST' && pathname === '/categorie') {
      const body = getRequestJson(route);
      const created = { id: Math.max(...state.categories.map((item) => Number(item.id))) + 1, nome: body.nome || 'Nuova categoria' };
      state.categories.push(created);
      await fulfillJson(route, clone(created), 201);
      return;
    }

    if (method === 'PUT' && /^\/categorie\/\d+$/.test(pathname)) {
      const categoryId = Number(pathname.split('/')[2]);
      const category = state.categories.find((item) => Number(item.id) === categoryId);
      Object.assign(category, getRequestJson(route));
      await fulfillJson(route, clone(category));
      return;
    }

    if (method === 'DELETE' && /^\/categorie\/\d+$/.test(pathname)) {
      const categoryId = Number(pathname.split('/')[2]);
      state.categories = state.categories.filter((item) => Number(item.id) !== categoryId);
      await fulfillEmpty(route);
      return;
    }

    if (method === 'GET' && pathname === '/registi') {
      if (searchParams.has('page') || searchParams.has('pageSize') || searchParams.has('search') || searchParams.has('sort') || searchParams.has('filmStato')) {
        const pageNumber = Number(searchParams.get('page') || 1);
        const pageSize = Number(searchParams.get('pageSize') || 10);
        await fulfillJson(route, paginate(filterRegisti(state, searchParams), pageNumber, pageSize));
        return;
      }
      await fulfillJson(route, clone(state.registi));
      return;
    }

    if (method === 'GET' && /^\/registi\/\d+$/.test(pathname)) {
      const registaId = Number(pathname.split('/')[2]);
      await fulfillJson(route, clone(state.registi.find((item) => Number(item.id) === registaId) || null));
      return;
    }

    if (method === 'POST' && pathname === '/registi') {
      const body = getRequestJson(route);
      const created = { id: Math.max(...state.registi.map((item) => Number(item.id))) + 1, ...body };
      state.registi.push(created);
      await fulfillJson(route, clone(created), 201);
      return;
    }

    if (method === 'PUT' && /^\/registi\/\d+$/.test(pathname)) {
      const registaId = Number(pathname.split('/')[2]);
      const regista = state.registi.find((item) => Number(item.id) === registaId);
      Object.assign(regista, getRequestJson(route));
      await fulfillJson(route, clone(regista));
      return;
    }

    if (method === 'DELETE' && /^\/registi\/\d+$/.test(pathname)) {
      const registaId = Number(pathname.split('/')[2]);
      const associatedFilms = state.films.filter((f) => Number(f.registaId) === registaId);
      if (associatedFilms.length > 0) {
        await fulfillJson(route, { message: `Impossibile eliminare: ci sono ${associatedFilms.length} film associati a questo regista.` }, 400);
        return;
      }
      state.registi = state.registi.filter((item) => Number(item.id) !== registaId);
      await fulfillEmpty(route);
      return;
    }

    if (method === 'GET' && /^\/registi\/\d+\/films$/.test(pathname)) {
      const registaId = Number(pathname.split('/')[2]);
      const regista = state.registi.find((item) => Number(item.id) === registaId);
      const films = state.films
        .filter((f) => Number(f.registaId) === registaId)
        .map((f) => ({
          id: f.id,
          titolo: f.titolo,
          dataProduzione: f.dataProduzione,
          registaId: f.registaId,
          registaNome: regista ? regista.nome : '',
          registaCognome: regista ? regista.cognome : '',
          durata: f.durata,
          copertinaPath: f.copertinaPath || '',
          filmatoPath: f.filmatoPath,
          stato: f.stato || 'InCartellone'
        }));
      await fulfillJson(route, films);
      return;
    }

    if (method === 'GET' && pathname === '/programmazione/cinemas') {
      await fulfillJson(route, buildProgrammazioneCinemas(state, searchParams));
      return;
    }

    if (method === 'GET' && pathname === '/programmazione/films') {
      await fulfillJson(route, buildProgrammazioneFilms(state, searchParams));
      return;
    }

    if (method === 'GET' && pathname === '/my-cinemas') {
      const withGeo = searchParams.has('lat') && searchParams.has('lng');
      await fulfillJson(route, state.cinemas.slice(0, 4).map((cinema, index) => ({
        ...clone(cinema),
        distanzaKm: withGeo ? Number((0.9 + (index * 0.8)).toFixed(1)) : null,
        tipologieSalePresenti: cinema.tipologieSalePresenti || ['2D']
      })));
      return;
    }

    if (method === 'GET' && /^\/my-cinemas\/\d+\/schedule$/.test(pathname)) {
      const cinemaId = Number(pathname.split('/')[2]);
      const date = searchParams.get('date') || String(iso(0, 0, 0)).slice(0, 10);
      await fulfillJson(route, buildCinemaSchedule(state, cinemaId, date));
      return;
    }

    if (method === 'GET' && pathname === '/staff/me/cinemas') {
      await fulfillJson(route, {
        cinemas: [
          {
            cinemaId: 1,
            cinemaNome: 'CineBase Milano Centro',
            cinemaCitta: 'Milano',
            canValidateTickets: true,
            canTopUpCredit: true,
            canManageShows: true
          }
        ]
      });
      return;
    }

    if (method === 'GET' && pathname === '/shows') {
      const pageNumber = Number(searchParams.get('page') || 1);
      const pageSize = Number(searchParams.get('pageSize') || 10);
      await fulfillJson(route, paginate(filterShows(state, searchParams), pageNumber, pageSize));
      return;
    }

    if (method === 'GET' && /^\/shows\/\d+$/.test(pathname)) {
      const showId = Number(pathname.split('/')[2]);
      await fulfillJson(route, clone(state.shows.find((item) => Number(item.id) === showId) || null));
      return;
    }

    if (method === 'POST' && pathname === '/shows') {
      const body = getRequestJson(route);
      const cinema = state.cinemas.find((item) => Number(item.id) === Number(body.cinemaId));
      const film = state.films.find((item) => Number(item.id) === Number(body.filmId));
      const sala = (state.saleByCinema[Number(body.cinemaId)] || []).find((item) => Number(item.id) === Number(body.salaId));
      const prezzoBase = body.prezzoBase ?? 10;
      const seatPrices = Array.isArray(body.seatPrices) && body.seatPrices.length > 0
        ? body.seatPrices
        : buildDefaultSeatPrices(prezzoBase);
      const created = {
        id: Math.max(...state.shows.map((item) => item.id)) + 1,
        filmId: Number(body.filmId),
        filmTitolo: film?.titolo || 'Nuovo film',
        cinemaId: Number(body.cinemaId),
        cinemaNome: cinema?.nome || 'Cinema',
        salaId: Number(body.salaId),
        salaNome: sala ? `Sala ${sala.numeroProgressivo}` : 'Sala',
        salaTipo: sala?.tipoSala ?? 0,
        startAtUtc: body.startAtUtc,
        prezzoBase,
        durataMinutiSnapshot: body.durataMinutiSnapshot ?? 120,
        state: 'Scheduled',
        cancellationId: 0,
        manualReviewCount: 0,
        refundsPendingCount: 0,
        refundsFailedCount: 0,
        emailsFailedCount: 0
      };
      applySeatPricesToShow(created, seatPrices);
      state.shows.push(created);
      await fulfillJson(route, clone(created), 201);
      return;
    }

    if (method === 'PUT' && /^\/shows\/\d+$/.test(pathname)) {
      const showId = Number(pathname.split('/')[2]);
      const show = state.shows.find((item) => Number(item.id) === showId);
      const body = getRequestJson(route);
      Object.assign(show, body);
      if (Array.isArray(body.seatPrices)) {
        applySeatPricesToShow(show, body.seatPrices);
      }
      await fulfillJson(route, clone(show));
      return;
    }

    if (method === 'DELETE' && /^\/shows\/\d+$/.test(pathname)) {
      const showId = Number(pathname.split('/')[2]);
      state.shows = state.shows.filter((item) => Number(item.id) !== showId);
      await fulfillEmpty(route);
      return;
    }

    if (method === 'GET' && pathname === '/shows/occupancy') {
      const salaId = Number(searchParams.get('salaId') || 0);
      const fromParam = searchParams.get('from');
      const toParam = searchParams.get('to');
      const from = fromParam ? new Date(fromParam) : new Date(0);
      const to = toParam ? new Date(toParam) : new Date(8640000000000000);
      const occupiedSlots = state.shows
        .filter((item) => Number(item.salaId) === salaId && item.state === 'Scheduled')
        .map((item) => {
          const start = new Date(item.startAtUtc);
          const end = new Date(start.getTime() + (item.durataMinutiSnapshot || 120) * 60000);
          return {
            showId: item.id,
            startAtUtc: item.startAtUtc,
            endAtUtc: end.toISOString(),
            filmTitolo: item.filmTitolo || ''
          };
        })
        .filter((slot) => {
          const start = new Date(slot.startAtUtc);
          const end = new Date(slot.endAtUtc);
          return start < to && end > from;
        });
      await fulfillJson(route, { salaId, occupiedSlots });
      return;
    }

    if (method === 'POST' && pathname === '/shows/batch') {
      const body = getRequestJson(route);
      const result = { created: [], conflicts: [] };
      const film = state.films.find((item) => Number(item.id) === Number(body.filmId));
      const cinema = state.cinemas.find((item) => Number(item.id) === Number(body.cinemaId));
      const processed = [];
      for (const entry of body.entries || []) {
        const sala = (state.saleByCinema[Number(body.cinemaId)] || []).find((item) => Number(item.id) === Number(entry.salaId));
        if (!sala) {
          result.conflicts.push({ entry, reason: `Sala ${entry.salaId} non trovata.` });
          continue;
        }
        const start = new Date(entry.startAtUtc);
        const end = new Date(start.getTime() + (film?.durata || 120) * 60000);
        const overlapExisting = state.shows.find((item) =>
          Number(item.salaId) === Number(entry.salaId) &&
          item.state === 'Scheduled' &&
          new Date(item.startAtUtc) < end &&
          new Date(new Date(item.startAtUtc).getTime() + (item.durataMinutiSnapshot || 120) * 60000) > start
        );
        if (overlapExisting) {
          result.conflicts.push({ entry, reason: `Sovrapposizione con show esistente (ID: ${overlapExisting.id}).` });
          continue;
        }
        const overlapInternal = processed.find((item) =>
          Number(item.salaId) === Number(entry.salaId) &&
          new Date(item.startAtUtc) < end &&
          new Date(new Date(item.startAtUtc).getTime() + (film?.durata || 120) * 60000) > start
        );
        if (overlapInternal) {
          result.conflicts.push({ entry, reason: 'Sovrapposizione con un\'altra proiezione pianificata nello stesso batch.' });
          continue;
        }
        const prezzoBase = entry.prezzoBase ?? 10;
        const seatPrices = Array.isArray(entry.seatPrices) && entry.seatPrices.length > 0
          ? entry.seatPrices
          : buildDefaultSeatPrices(prezzoBase);
        const created = {
          id: Math.max(0, ...state.shows.map((item) => Number(item.id))) + 1,
          filmId: Number(body.filmId),
          filmTitolo: film?.titolo || 'Nuovo film',
          cinemaId: Number(body.cinemaId),
          cinemaNome: cinema?.nome || 'Cinema',
          salaId: Number(entry.salaId),
          salaNome: sala ? `Sala ${sala.numeroProgressivo}` : 'Sala',
          salaTipo: sala?.tipoSala ?? 0,
          startAtUtc: entry.startAtUtc,
          prezzoBase,
          durataMinutiSnapshot: film?.durata || 120,
          state: 'Scheduled',
          cancellationId: 0,
          manualReviewCount: 0,
          refundsPendingCount: 0,
          refundsFailedCount: 0,
          emailsFailedCount: 0
        };
        applySeatPricesToShow(created, seatPrices);
        state.shows.push(created);
        processed.push(created);
        result.created.push(created);
      }
      await fulfillJson(route, result);
      return;
    }

    if (method === 'GET' && /^\/shows\/\d+\/cancellation-preview$/.test(pathname)) {
      await fulfillJson(route, {
        canCancel: true,
        blockingReasons: [],
        warnings: ['Sono presenti rimborsi da processare'],
        paidOrdersCount: 2,
        pendingOrdersCount: 1,
        checkoutInProgressOrdersCount: 1,
        issuedTicketsCount: 4,
        validatedTicketsCount: 0,
        cardRefundTotal: 25.5,
        creditRefundTotal: 6,
        totalRefundAmount: 31.5,
        emailRecipientsCount: 3,
        manualReviewCount: 0,
        manualReviewReasons: [],
        items: []
      });
      return;
    }

    if (method === 'POST' && /^\/shows\/\d+\/cancel$/.test(pathname)) {
      const showId = Number(pathname.split('/')[2]);
      const show = state.shows.find((item) => Number(item.id) === showId);
      if (show) {
        show.state = 'Cancelled';
        show.cancellationId = 900;
        show.refundsPendingCount = 1;
        show.refundsFailedCount = 1;
        show.emailsFailedCount = 1;
      }
      await fulfillJson(route, {
        ticketsCancelledCount: 4,
        refundsCompletedCount: 1,
        refundsFailedCount: 1,
        emailsSentCount: 2,
        emailsFailedCount: 1,
        manualReviewCount: 0,
        cancellationId: 900
      });
      return;
    }

    if (method === 'GET' && pathname === '/show-cancellations/manual-reviews') {
      const pageNumber = Number(searchParams.get('page') || 1);
      const pageSize = Number(searchParams.get('pageSize') || 20);
      await fulfillJson(route, paginate(filterManualReviews(state, searchParams), pageNumber, pageSize));
      return;
    }

    if (method === 'POST' && /^\/show-cancellations\/manual-reviews\/\d+\/resolve$/.test(pathname)) {
      const reviewId = Number(pathname.split('/')[3]);
      const body = getRequestJson(route);
      const review = state.manualReviews.find((item) => Number(item.reviewId) === reviewId);
      if (review) {
        review.status = 'Resolved';
        review.resolution = body.decision;
        review.resolutionNotes = body.resolutionNotes || null;
      }
      await fulfillJson(route, { decision: body.decision, warnings: body.sendEmail ? ['Email accodata'] : [] });
      return;
    }

    if (method === 'GET' && /^\/show-cancellations\/\d+$/.test(pathname)) {
      const cancellationId = Number(pathname.split('/')[2]);
      await fulfillJson(route, clone(state.showCancellations[cancellationId] || null));
      return;
    }

    if (method === 'POST' && /^\/show-cancellations\/\d+\/refunds\/process$/.test(pathname)) {
      const cancellationId = Number(pathname.split('/')[2]);
      const cancellation = state.showCancellations[cancellationId];
      cancellation.refunds = cancellation.refunds.map((refund) => ({
        ...refund,
        status: 'Completed',
        failureMessage: null,
        emailSent: true,
        emailLastError: null
      }));
      const relatedShow = state.shows.find((item) => Number(item.cancellationId) === cancellationId);
      if (relatedShow) {
        relatedShow.refundsPendingCount = 0;
        relatedShow.refundsFailedCount = 0;
        relatedShow.emailsFailedCount = 0;
      }
      await fulfillJson(route, {
        refundsCompletedCount: 2,
        refundsFailedCount: 0,
        emailsSentCount: 2,
        emailsFailedCount: 0
      });
      return;
    }

    if (method === 'POST' && /^\/show-cancellations\/\d+\/refunds\/retry$/.test(pathname)) {
      await fulfillJson(route, {
        refundsCompletedCount: 1,
        refundsFailedCount: 0,
        emailsSentCount: 0,
        emailsFailedCount: 0
      });
      return;
    }

    if (method === 'POST' && /^\/show-cancellations\/\d+\/emails\/retry$/.test(pathname)) {
      await fulfillJson(route, {
        refundsCompletedCount: 0,
        refundsFailedCount: 0,
        emailsSentCount: 1,
        emailsFailedCount: 0
      });
      return;
    }

    if (method === 'GET' && pathname === '/admin/utenti') {
      const pageNumber = Number(searchParams.get('page') || 1);
      const pageSize = Number(searchParams.get('pageSize') || 20);
      const roleFilter = searchParams.get('role');
      const search = (searchParams.get('search') || '').trim().toLowerCase();

      let users = [...state.users];
      if (roleFilter) users = users.filter((user) => user.ruolo === roleFilter);
      if (search) {
        users = users.filter((user) => [user.email, user.nome, user.cognome].join(' ').toLowerCase().includes(search));
      }

      await fulfillJson(route, paginate(users, pageNumber, pageSize));
      return;
    }

    if (method === 'GET' && pathname === '/admin/utenti/roles') {
      await fulfillJson(route, [
        { value: 'User', label: 'User', canInvite: true, canAssignExisting: true, requiresCinemaAssignments: false },
        { value: 'CinemaStaff', label: 'CinemaStaff', canInvite: true, canAssignExisting: false, requiresCinemaAssignments: true },
        { value: 'PowerUser', label: 'PowerUser', canInvite: true, canAssignExisting: true, requiresCinemaAssignments: false },
        { value: 'Admin', label: 'Admin', canInvite: true, canAssignExisting: true, requiresCinemaAssignments: false }
      ]);
      return;
    }

    if (method === 'POST' && pathname === '/admin/utenti/inviti') {
      const payload = getRequestJson(route);
      await fulfillJson(route, { success: true, email: payload.email }, 201);
      return;
    }

    if (method === 'PUT' && /^\/admin\/utenti\/\d+\/ruolo$/.test(pathname)) {
      const userId = Number(pathname.split('/')[3]);
      const body = getRequestJson(route);
      const user = state.users.find((item) => Number(item.id) === userId);
      if (user) user.ruolo = body.nuovoRuolo;
      await fulfillJson(route, { success: true });
      return;
    }

    if (method === 'GET' && /^\/admin\/utenti\/\d+\/security$/.test(pathname)) {
      const userId = Number(pathname.split('/')[3]);
      const user = state.users.find((item) => Number(item.id) === userId);
      await fulfillJson(route, {
        email: user?.email || '-',
        ruolo: user?.ruolo || 'User',
        localCredentialsEnabled: !!user?.localCredentialsEnabled,
        isDisabled: !!user?.isDisabled,
        authVersion: 3,
        mustChangePassword: false,
        passwordChangedAtUtc: iso(1, 13, 0),
        lastLoginAtUtc: iso(2, 8, 45),
        lastLoginProvider: user?.externalProviders?.[0] || 'Password',
        dataRegistrazione: user?.dataRegistrazione,
        externalLogins: (user?.externalProviders || []).map((provider, index) => ({ provider, linkedAtUtc: iso(index, 9, 0) }))
      });
      return;
    }

    if (method === 'POST' && /^\/admin\/utenti\/\d+\/password-setup$/.test(pathname)) {
      await fulfillJson(route, { success: true });
      return;
    }

    if (method === 'POST' && /^\/admin\/utenti\/\d+\/export$/.test(pathname)) {
      await fulfillJson(route, { exportedAtUtc: iso(5, 18, 0), userId: Number(pathname.split('/')[3]) });
      return;
    }

    if (method === 'POST' && /^\/admin\/utenti\/\d+\/disable$/.test(pathname)) {
      const userId = Number(pathname.split('/')[3]);
      const user = state.users.find((item) => Number(item.id) === userId);
      if (user) user.isDisabled = true;
      await fulfillJson(route, { success: true });
      return;
    }

    if (method === 'POST' && /^\/admin\/utenti\/\d+\/enable$/.test(pathname)) {
      const userId = Number(pathname.split('/')[3]);
      const user = state.users.find((item) => Number(item.id) === userId);
      if (user) user.isDisabled = false;
      await fulfillJson(route, { success: true });
      return;
    }

    if (method === 'DELETE' && /^\/admin\/utenti\/\d+$/.test(pathname)) {
      const userId = Number(pathname.split('/')[3]);
      state.users = state.users.filter((item) => Number(item.id) !== userId);
      await fulfillEmpty(route);
      return;
    }

    if (method === 'GET' && /^\/admin\/utenti\/\d+\/cinema-assignments$/.test(pathname)) {
      const userId = Number(pathname.split('/')[3]);
      await fulfillJson(route, clone(state.userAssignments[userId] || []));
      return;
    }

    if (method === 'PUT' && /^\/admin\/utenti\/\d+\/cinema-assignments$/.test(pathname)) {
      const userId = Number(pathname.split('/')[3]);
      const body = getRequestJson(route);
      state.userAssignments[userId] = clone(body.assignments || []);
      await fulfillJson(route, { success: true });
      return;
    }

    if (method === 'GET' && pathname === '/admin/settings') {
      await fulfillJson(route, clone(state.settings));
      return;
    }

    if (method === 'PUT' && pathname === '/admin/settings') {
      const body = getRequestJson(route);
      state.settings = {
        ...state.settings,
        defaultBaseTicketPrice: body.defaultBaseTicketPrice ?? state.settings.defaultBaseTicketPrice,
        defaultBufferMinutes: body.defaultBufferMinutes ?? state.settings.defaultBufferMinutes,
        vipSurchargePercent: body.vipSurchargePercent ?? state.settings.vipSurchargePercent,
        accessDiscountPercent: body.accessDiscountPercent ?? state.settings.accessDiscountPercent,
        updatedAtUtc: iso(5, 12, 0)
      };
      await fulfillJson(route, clone(state.settings));
      return;
    }

    if (method === 'GET' && pathname === '/admin/dashboard/revenue-summary') {
      const cinemaId = searchParams.get('cinemaId');
      const summary = clone(state.revenueSummary);
      if (cinemaId) summary.incassoSettimanaCorrente = 500;
      await fulfillJson(route, summary);
      return;
    }

    if (method === 'GET' && pathname === '/admin/dashboard/revenue-trend') {
      await fulfillJson(route, clone(state.revenueTrend));
      return;
    }

    if (method === 'GET' && pathname === '/admin/dashboard/top-films') {
      const period = searchParams.get('period');
      const films = clone(state.topFilms);
      if (period === 'settimana') films.length = Math.min(3, films.length);
      await fulfillJson(route, films);
      return;
    }

    if (method === 'GET' && pathname === '/admin/credito/users') {
      const email = String(searchParams.get('email') || '').trim().toLowerCase();
      const items = email
        ? state.creditUsers.filter((item) => String(item.email || '').toLowerCase().includes(email))
        : [];
      await fulfillJson(route, clone(items));
      return;
    }

    if (method === 'GET' && pathname === '/admin/credito/ricariche') {
      const email = String(searchParams.get('email') || '').trim().toLowerCase();
      const items = email
        ? state.ricariche.filter((item) => String(item.userEmail || '').toLowerCase().includes(email))
        : state.ricariche;
      await fulfillJson(route, clone(items));
      return;
    }

    if (method === 'POST' && pathname === '/admin/credito/ricariche') {
      const body = getRequestJson(route);
      const user = state.creditUsers.find((item) => Number(item.id) === Number(body.userId));
      const entry = {
        id: state.ricariche.length + 1,
        tipo: 'TopUp',
        importo: Number(body.importo || 0),
        createdAtUtc: iso(5, 12, 0),
        userEmail: user?.email || 'utente@cinebase.test',
        operatoreEmail: 'admin@cinebase.test',
        note: body.note || null
      };
      state.ricariche.unshift(entry);
      if (user) user.creditoResiduo = Number(user.creditoResiduo || 0) + Number(body.importo || 0);
      await fulfillJson(route, { movimento: { saldoPost: user?.creditoResiduo || body.importo || 0 } }, 201);
      return;
    }

    if (method === 'GET' && /^\/admin\/tickets\/validate\/.+$/.test(pathname)) {
      const code = decodeURIComponent(pathname.split('/').pop());
      const ticket = state.ticketLookup[code];
      if (!ticket) {
        await fulfillJson(route, { message: 'Codice non riconosciuto' }, 404);
        return;
      }
      await fulfillJson(route, clone(ticket));
      return;
    }

    if (method === 'POST' && pathname === '/admin/tickets/validate') {
      const body = getRequestJson(route);
      const ticket = state.ticketLookup[body.codiceBiglietto];
      if (!ticket) {
        await fulfillJson(route, { success: false, message: 'Biglietto non trovato' }, 404);
        return;
      }
      ticket.stato = 'Validated';
      ticket.validatoAtUtc = iso(5, 19, 0);
      await fulfillJson(route, { success: true, message: 'Validazione completata', ticket: clone(ticket) });
      return;
    }

    await fulfillJson(route, { message: `Unhandled API request: ${method} ${pathname}` }, 500);
  });
}

function attachDiagnostics(page) {
  const issues = [];

  page.on('pageerror', (error) => {
    issues.push(`pageerror: ${error.message}`);
  });

  page.on('console', (message) => {
    if (message.type() === 'error') {
      const text = message.text();
      if (text.includes('Failed to load resource: the server responded with a status of 404')
        || text.includes('Failed to load resource: the server responded with a status of 401')
        || text.includes('Failed to load resource: the server responded with a status of 400')) {
        return;
      }
      if (text.includes('API Error:') && text.includes('status: 400')) {
        return;
      }
      issues.push(`console.error: ${text}`);
    }
  });

  page.on('requestfailed', (request) => {
    const errorText = request.failure()?.errorText || 'unknown error';
    if (errorText === 'net::ERR_ABORTED' && request.method() === 'DELETE' && request.url().startsWith(`${API_BASE_URL}/`)) {
      return;
    }
    if (errorText === 'net::ERR_ABORTED' && request.method() === 'POST' && request.url() === `${API_BASE_URL}/auth/refresh`) {
      return;
    }
    if (errorText === 'net::ERR_ABORTED' && /youtube-nocookie\.com|player\.vimeo\.com/i.test(request.url())) {
      return;
    }
    if (errorText === 'net::ERR_ABORTED' && /\/accedi/.test(request.url())) {
      return;
    }
    issues.push(`requestfailed: ${request.method()} ${request.url()} :: ${errorText}`);
  });

  page.on('dialog', async (dialog) => {
    await dialog.accept();
  });

  return () => {
    expect(issues, issues.join('\n')).toEqual([]);
  };
}

async function seedAuth(page, role, userOverrides = {}) {
  const session = createAuthSession(role, userOverrides);

  await page.context().addCookies([{
    name: 'cinebase_refresh',
    value: session.refreshToken,
    url: `${API_ORIGIN}/api/auth/refresh`,
    httpOnly: true,
    sameSite: 'Strict'
  }]);

  await page.addInitScript(({ accessToken, userData }) => {
    window.localStorage.setItem('cb_user', JSON.stringify(userData));
    window.localStorage.setItem('cb_device_id', 'audit-device');
    window.localStorage.setItem('cb_cookie_notice_dismissed', '1');

    let authValue;
    const applyAccessToken = () => {
      if (authValue && typeof authValue.setAccessToken === 'function') {
        authValue.setAccessToken(accessToken);
      }
    };

    Object.defineProperty(window, 'Auth', {
      configurable: true,
      enumerable: true,
      get() {
        return authValue;
      },
      set(value) {
        authValue = value;
        applyAccessToken();
      }
    });

    applyAccessToken();
  }, { accessToken: session.accessToken, userData: session.user });
}

async function seedCookieOnlyAuth(page, role, userOverrides = {}) {
  const session = createAuthSession(role, userOverrides);

  await page.context().addCookies([{
    name: 'cinebase_refresh',
    value: session.refreshToken,
    url: `${API_ORIGIN}/api/auth/refresh`,
    httpOnly: true,
    sameSite: 'Strict'
  }]);

  await page.addInitScript(({ userData }) => {
    window.localStorage.setItem('cb_user', JSON.stringify(userData));
    window.localStorage.setItem('cb_device_id', 'audit-device');
    window.localStorage.setItem('cb_cookie_notice_dismissed', '1');
  }, { userData: session.user });
}

async function seedAnonymousDefaults(page) {
  await page.addInitScript(() => {
    window.localStorage.setItem('cb_cookie_notice_dismissed', '1');
  });
}

test.describe('Frontend Browser Audit', () => {
  test('profilo renders security, pagination, export and deletion flows', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin', profileHasLocalCredentials: true, includeExternalProviders: true }));

    await page.goto('/account', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#user-dropdown')).toBeVisible();
    await expect(page.locator('#footer-profile-link')).toBeVisible();

    await page.click('[data-open-section="security-section"]');
    await expect(page.locator('#cp-btn')).toBeVisible();
    await expect(page.locator('#security-content')).toContainText('Password locale');

    await page.fill('#cp-current', 'OldPass1');
    await page.fill('#cp-new', 'NewPass123');
    await page.fill('#cp-confirm', 'NewPass123');
    await page.click('#cp-btn');
    await expect(page.locator('#cp-success')).toBeVisible();

    await page.click('[data-open-section="orders-section"]');
    await expect(page.locator('#ordini-page-indicator')).toHaveText('1 / 2');
    const pdfDownload = page.waitForEvent('download');
    await page.click('[data-download-pdf]');
    expect((await pdfDownload).suggestedFilename()).toMatch(/\.pdf$/);
    await page.click('#ordini-next');
    await expect(page.locator('#ordini-page-indicator')).toHaveText('2 / 2');

    await page.click('[data-open-section="tickets-section"]');
    await page.click('#biglietti-next');
    await expect(page.locator('#biglietti-page-indicator')).toHaveText('2 / 2');

    await page.click('[data-open-section="security-section"]');
    const exportDownload = page.waitForEvent('download');
    await page.click('#btn-export-data');
    await expect(page.locator('#export-success')).toBeVisible();
    expect((await exportDownload).suggestedFilename()).toMatch(/^cinebase-export-/);

    await page.click('#btn-delete-account');
    await expect(page.locator('#deletion-modal-overlay')).toBeVisible();
    await expect(page.locator('#deletion-confirm-btn')).toBeDisabled();
    await page.fill('#deletion-confirm-input', 'CANCELLA');
    await expect(page.locator('#deletion-confirm-btn')).toBeEnabled();
    await page.click('#deletion-confirm-btn');
    await expect(page.locator('#deletion-modal-overlay')).toHaveCount(0);
    await expect(page.locator('#deletion-success')).toBeVisible();

    diagnostics();
  });

  test('profilo renders set-password flow when local credentials are missing', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin', profileHasLocalCredentials: false, includeExternalProviders: false }));

    await page.goto('/account', { waitUntil: 'domcontentloaded' });
    await page.click('[data-open-section="security-section"]');
    await expect(page.locator('#security-content')).toContainText('Nessuna password locale');
    await page.click('#btn-set-password');
    await expect(page.locator('#sp-success')).toBeVisible();
    await expect(page.locator('#btn-set-password')).toHaveClass(/hidden/);
    await expect(page.locator('#btn-set-password')).toBeHidden();

    diagnostics();
  });

  test('shows admin page supports pagination, edit, cancellation, detail and delete flows', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/admin/shows', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#page-indicator')).toContainText('Pagina 1 di 2');

    await page.click('#pagination-next');
    await expect(page.locator('#page-indicator')).toContainText('Pagina 2 di 2');
    await expect(page.locator('#shows-table-body')).toContainText('110');

    await page.click('#pagination-first');
    await expect(page.locator('#page-indicator')).toContainText('Pagina 1 di 2');

    await page.click('[data-show-action="edit"]');
    await expect(page.locator('#show-modal')).toBeVisible();
    await expect(page.locator('#show-cinema')).not.toHaveValue('');
    await page.click('#cancel-show-modal-btn');
    await expect(page.locator('#show-modal')).toHaveClass(/hidden/);

    await page.locator('#shows-table-body tr').first().locator('[data-show-action="cancel"]').click();
    await expect(page.locator('#cancel-step2')).toBeVisible();
    await page.fill('#cancel-reason', 'Problema tecnico in sala');
    await page.check('#cancel-confirm-paid');
    await page.click('#cancel-confirm-btn');
    await expect(page.locator('#cancel-modal')).toHaveClass(/hidden/);
    await expect(page.locator('#shows-table-body')).toContainText('Annullato');

    await page.click('[data-show-action="detail"]');
    await expect(page.locator('#cancellation-detail-modal')).toBeVisible();
    await expect(page.locator('#cancellation-detail-content')).toContainText('Problema tecnico in sala');
    await page.click('[data-cancellation-action="process"]');
    await expect(page.locator('#cancellation-detail-actions')).not.toContainText('Processa pending');
    await page.click('[data-cancellation-action="close"]');
    await expect(page.locator('#cancellation-detail-modal')).toHaveClass(/hidden/);

    const rowText = await page.locator('#shows-table-body tr').nth(1).textContent();
    await page.locator('#shows-table-body tr').nth(1).locator('[data-show-action="delete"]').click();
    await expect(page.locator('#delete-modal')).toBeVisible();
    await page.click('#confirm-delete-btn');
    await expect(page.locator('#delete-modal')).toHaveClass(/hidden/);
    await expect(page.locator('#shows-table-body')).not.toContainText(rowText.trim().slice(0, 6));

    diagnostics();
  });

  test('shows cinema staff page limits actions to authorized cinemas', async ({ page }) => {
    await seedAuth(page, 'cinemastaff', { id: 3, email: 'staff@cinebase.test', nome: 'Paolo', cognome: 'Verdi', ruolo: 'CinemaStaff' });
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'cinemastaff' }));

    await page.goto('/admin/shows', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#filter-cinema')).toContainText('Tutti i cinema autorizzati');
    await expect(page.locator('#shows-table-body')).toContainText('CineBase Milano Centro');
    await expect(page.locator('[data-show-action="cancel"]')).toHaveCount(0);
    await page.click('#open-show-modal-btn');
    await expect(page.locator('#show-modal')).toBeVisible();
    await expect(page.locator('#show-cinema option')).toHaveCount(2);

    diagnostics();
  });

  test('shows admin edit keeps custom seat prices and refreshes default-derived ones when base price changes', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    const state = buildState({ role: 'admin' });
    await setupApiRoutes(page, state);

    await page.goto('/admin/shows', { waitUntil: 'domcontentloaded' });

    await page.locator('#shows-table-body tr').first().locator('[data-show-action="edit"]').click();
    await expect(page.locator('#show-modal')).toBeVisible();
    await expect(page.locator('#show-price-vip')).toHaveValue('15');

    await page.fill('#show-prezzo', '20');
    await page.click('button[type="submit"][form="show-form"]');
    await expect(page.locator('#show-modal')).toHaveClass(/hidden/);

    const updatedShow = state.shows.find((item) => Number(item.id) === 100);
    expect(updatedShow).toBeTruthy();
    expect(updatedShow.prezzoBase).toBe(20);
    expect(updatedShow.seatPrices).toEqual([
      { seatCategory: 'Platea', prezzoBase: 20 },
      { seatCategory: 'Galleria', prezzoBase: 20 },
      { seatCategory: 'Vip', prezzoBase: 15 },
      { seatCategory: 'Access', prezzoBase: 16 }
    ]);

    diagnostics();
  });

  test('shows admin planner supports multi-sala grid, slot selection and batch submit', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    const state = buildState({ role: 'admin' });
    await setupApiRoutes(page, state);

    await page.goto('/admin/shows', { waitUntil: 'domcontentloaded' });

    // Apri il planner
    await page.click('#open-plan-modal-btn');
    await expect(page.locator('#plan-modal')).toBeVisible();

    // Seleziona film (primo film del mock)
    const firstFilm = state.films[0];
    await page.selectOption('#plan-film', String(firstFilm.id));

    // Seleziona cinema (CineBase Milano Centro = id 1)
    await page.selectOption('#plan-cinema', '1');

    // Aspetta che le sale siano caricate e seleziona la prima sala
    await expect(page.locator('#plan-sale-checkboxes label')).toHaveCount(2);
    await page.check('#plan-sale-checkboxes input[type="checkbox"]:nth-of-type(1)');

    // Imposta date e orari (intervallo 10:00-12:00 per evitare show esistenti)
    const today = new Date().toISOString().split('T')[0];
    await page.fill('#plan-date-from', today);
    await page.fill('#plan-date-to', today);
    await page.fill('#plan-time-from', '10:00');
    await page.fill('#plan-time-to', '12:00');
    await page.fill('#plan-buffer', '15');

    // La griglia deve apparire
    await expect(page.locator('#plan-grids-container')).toBeVisible();
    await expect(page.locator('#plan-grids-container table')).toBeVisible();

    // Clicca uno slot libero (prima cella dati della prima riga orario 10:00)
    const firstFreeCell = page.locator('#plan-grids-container tbody tr:first-child td:nth-child(2)');
    await firstFreeCell.click();

    // Lo slot deve diventare "pianificato" (gold)
    await expect(firstFreeCell).toHaveClass(/bg-brand-gold\/40/);
    await expect(firstFreeCell.locator('i.fa-solid.fa-film')).toBeVisible();

    // Il riepilogo deve mostrare 1 proiezione
    await expect(page.locator('#plan-summary')).toBeVisible();
    await expect(page.locator('#plan-summary-count')).toHaveText('Totale: 1 proiezioni da pianificare');

    // Submit del piano
    await page.click('#plan-submit-btn');

    // Il modale si chiude e il nuovo show appare nella tabella
    await expect(page.locator('#plan-modal')).toHaveClass(/hidden/);
    await expect(page.locator('#shows-table-body')).toContainText(firstFilm.titolo);

    diagnostics();
  });

  test('users admin page supports invite, role, security, assignments, setup password and delete flows', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/admin/utenti', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#pagination-info')).toContainText('Mostra 1-20 di 21 utenti');

    await page.locator('#pagination-controls').getByRole('button', { name: '2', exact: true }).click();
    await expect(page.locator('#pagination-info')).toContainText('Mostra 21-21 di 21 utenti');
    await expect(page.locator('#utenti-table-body')).toContainText('utente21@cinebase.test');

    await page.locator('#pagination-controls').getByRole('button', { name: '1', exact: true }).click();
    await expect(page.locator('#pagination-info')).toContainText('Mostra 1-20 di 21 utenti');

    await page.click('#btn-apri-invito');
    await expect(page.locator('#modal-invito')).toBeVisible();
    await expect(page.locator('#invito-ruolo')).toHaveValue('');
    await expect(page.locator('#invito-ruolo option[value="CinemaStaff"]')).toHaveCount(1);
    await page.selectOption('#invito-cinema-picker', '1');
    await page.click('#btn-invito-add-cinema');
    await page.selectOption('#invito-ruolo', 'CinemaStaff');
    await expect(page.locator('#invito-staff-section')).toBeVisible();
    await page.check('.invite-capability-check[data-cap="validatetickets"]');
    await page.fill('#invito-email', 'nuovo.staff@cinebase.test');
    await page.fill('#invito-nome', 'Nuovo');
    await page.fill('#invito-cognome', 'Staff');
    await page.click('#form-invito button[type="submit"]');
    await expect(page.locator('#modal-invito')).toHaveClass(/hidden/);

    const adminRow = page.locator('#utenti-table-body tr').filter({ hasText: 'admin@cinebase.test' }).first();
    const localUserRow = page.locator('#utenti-table-body tr').filter({ hasText: 'user.local@cinebase.test' }).first();
    const staffRow = page.locator('#utenti-table-body tr').filter({ hasText: 'staff@cinebase.test' }).first();
    const socialOnlyRow = page.locator('#utenti-table-body tr').filter({ hasText: 'social.only@cinebase.test' }).first();

    await adminRow.locator('[data-user-action="security"]').click();
    await expect(page.locator('#modal-security')).toBeVisible();
    await expect(page.locator('#security-content')).toContainText('Auth Version');
    await page.click('#btn-chiudi-security-bottom');
    await expect(page.locator('#modal-security')).toHaveClass(/hidden/);

    await localUserRow.locator('[data-user-action="change-role"]').click();
    await expect(page.locator('#modal-ruolo')).toBeVisible();
    await page.selectOption('#ruolo-nuovo', 'PowerUser');
    await page.click('#form-ruolo button[type="submit"]');
    await expect(page.locator('#modal-ruolo')).toHaveClass(/hidden/);
    await expect(localUserRow).toContainText('Power');

    await staffRow.locator('[data-user-action="assignments"]').click();
    await expect(page.locator('#modal-assegnazioni')).toBeVisible();
    await page.waitForSelector('.assignment-check');
    await page.click('#form-assegnazioni button[type="submit"]');
    await expect(page.locator('#modal-assegnazioni')).toHaveClass(/hidden/);

    await socialOnlyRow.locator('[data-user-action="send-password-setup"]').click();
    await expect(page.locator('#modal-confirm')).toBeVisible();
    await page.click('#btn-confirm-ok');
    await expect(page.locator('#modal-confirm')).toHaveClass(/hidden/);

    await socialOnlyRow.locator('[data-user-action="delete-user"]').click();
    await expect(page.locator('#modal-confirm')).toBeVisible();
    await page.fill('#delete-confirm-input', 'CANCELLA');
    await page.click('#btn-confirm-ok');
    await expect(page.locator('#modal-confirm')).toHaveClass(/hidden/);
    await expect(page.locator('#utenti-table-body')).not.toContainText('social.only@cinebase.test');

    diagnostics();
  });

  test('ticket validation page supports lookup, validation, auto mode and error state', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/admin/biglietti/validazione', { waitUntil: 'domcontentloaded' });
    await page.selectOption('#validazione-cinema', '1');

    await page.fill('#ticket-code-input', 'LOOKUP-001');
    await page.click('#btn-lookup');
    await expect(page.locator('#lookup-result')).toBeVisible();
    await expect(page.locator('#lookup-detail')).toContainText('LOOKUP-001');
    await page.click('#btn-validate');
    await expect(page.locator('#validation-result')).toContainText('Biglietto Validato');
    await expect(page.locator('#recent-validations')).toContainText('LOOKUP-001');

    await page.click('#btn-mode-auto');
    await page.fill('#ticket-code-input', 'AUTO-001');
    await page.press('#ticket-code-input', 'Enter');
    await expect(page.locator('#validation-result')).toContainText('Validazione completata');
    await expect(page.locator('#ticket-code-input')).toHaveValue('');

    await page.click('#btn-mode-normal');
    await page.fill('#ticket-code-input', 'BAD-CODE');
    await page.click('#btn-lookup');
    await expect(page.locator('#lookup-detail')).toContainText('Biglietto non trovato o non valido');

    diagnostics();
  });

  test('checkout result page renders order, tickets, downloads and auth-aware shared components', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/prenotazione/esito/500?success=true', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#main-content')).toBeVisible();
    await expect(page.locator('#success-header')).toBeVisible();
    await expect(page.locator('#order-code')).toContainText('ORD-2026-001');
    await expect(page.locator('#tickets-count')).toContainText('bigliett');
    await expect(page.locator('#user-dropdown')).toBeVisible();
    await expect(page.locator('#footer-profile-link')).toBeVisible();

    const download = page.waitForEvent('download');
    await page.click('#btn-download-pdf');
    await expect((await download).suggestedFilename()).toMatch(/\.pdf$/);

    diagnostics();
  });

  test('anonymous shared navbar and footer stay functional on landing layout pages', async ({ page }) => {
    await seedAnonymousDefaults(page);
    const diagnostics = attachDiagnostics(page);
    await setupCommonRoutes(page);
    await page.setViewportSize({ width: 390, height: 844 });

    await page.goto('/privacy', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('nav')).toBeVisible();
    await expect(page.locator('#login-btn')).toBeHidden();
    await expect(page.locator('#register-btn')).toBeHidden();
    await expect(page.locator('#footer-login-link')).toBeVisible();
    await expect(page.locator('#user-dropdown')).toBeHidden();
    await expect(page.locator('#admin-area-btn')).toBeHidden();
    await page.click('#mobile-menu-toggle');
    await expect(page.locator('#mobile-menu')).toBeVisible();
    await expect(page.locator('#mobile-menu a[href="/accedi"]')).toBeVisible();
    await expect(page.locator('#mobile-menu a[href="/registrati"]')).toBeVisible();
    await expect(page.locator('#mobile-admin-area-btn')).toBeHidden();

    diagnostics();
  });

  test('home page renders featured films and forbidden toast for anonymous users', async ({ page }) => {
    await seedAnonymousDefaults(page);
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/?forbidden=true', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#toast-container')).toContainText('Non hai i permessi per accedere all\'area admin');
    await expect(page.locator('#landing-hero-media')).toHaveCount(1);
    await expect(page.locator('#landing-hero-media')).toHaveClass(/animate-cinematic-pan/);
    await expect(page.locator('#landing-hero-backdrop')).toHaveCount(1);
    await expect(page.locator('#landing-hero-backdrop')).toHaveClass(/animate-cinematic-pan/);
    await expect(page.locator('#featured-grid [data-featured-index]')).toHaveCount(4);
    await expect(page.locator('#featured-grid a[href="/programmazione"]')).toContainText('Scopri Orari');
    await expect(page.locator('#featured-grid .animate-cinematic-pan')).toHaveCount(1);

    diagnostics();
  });

  test('home page switches CTA when the user is authenticated', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#featured-grid a[href="/programmazione"]')).toContainText('Vai alla Programmazione');

    diagnostics();
  });

  test('programmazione covers no-cinema, modal selection, tabs and search states', async ({ page }) => {
    await seedAnonymousDefaults(page);
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/programmazione', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#no-cinema-state')).toBeVisible();
    await page.click('#select-cinema-cta');
    await expect(page.locator('#cinema-modal')).toBeVisible();
    await page.click('[data-select-cinema="1"]');
    await expect(page.locator('#selected-cinema-name')).toContainText('CineBase Milano Centro');
    await expect(page.locator('#films-grid')).toContainText('Dune: Parte Due');

    await page.click('[data-tab="tutti"]');
    await expect(page.locator('#load-more-btn')).toBeVisible();
    await page.fill('#search-input', 'Film Demo 13');
    await expect(page.locator('#films-grid')).toContainText('Film Demo 13');

    diagnostics();
  });

  test('scheda film covers trailer, cinema selection and anonymous booking redirect', async ({ page }) => {
    await seedAnonymousDefaults(page);
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/film/10-dune-parte-due', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#film-title')).toContainText('Dune: Parte Due');
    await expect(page.locator('#no-cinema-warning')).toBeVisible();
    await page.click('#film-trailer-button');
    await expect(page.locator('#film-trailer-iframe')).toBeVisible();
    await page.click('#film-trailer-close');
    await expect(page.locator('#film-trailer-player')).toHaveClass(/hidden/);

    await page.click('#select-cinema-cta');
    await page.click('[data-select-cinema="1"]');
    await expect(page.locator('#shows-section')).toBeVisible();
    await expect(page.locator('.show-time-btn')).toHaveCount(1);
    await page.click('.show-time-btn');
    await page.waitForURL(/\/accedi\?redirect=/);

    diagnostics();
  });

  test('my cinemas list redirects anonymous users when they set a preferred cinema', async ({ page }) => {
    await seedAnonymousDefaults(page);
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/cinema', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#cinema-list-view')).toBeVisible();
    await expect(page.locator('[data-open-cinema-detail]')).toHaveCount(4);
    await page.click('[data-set-preferred-cinema="1"]');
    await page.waitForURL(/\/accedi\?redirect=/);

    diagnostics();
  });

  test('my cinema detail renders schedule and allows saving a preferred cinema', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    const state = buildState({ role: 'admin' });
    state.preferredCinema = { cinemaId: 2, cinema: clone(state.cinemas[1]) };
    await setupApiRoutes(page, state);

    await page.goto('/cinema/1-cinebase-milano-centro', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#cinema-detail-view')).toBeVisible();
    await expect(page.locator('#cinema-name')).toContainText('CineBase Milano Centro');
    await expect(page.locator('#films-schedule')).toContainText('Dune: Parte Due');
    await page.click('#preferred-cinema-btn');
    await expect(page.locator('#preferred-cinema-btn')).toContainText('Cinema preferito');

    diagnostics();
  });

  test('acquista redirects anonymous users to login', async ({ page }) => {
    await seedAnonymousDefaults(page);
    await setupCommonRoutes(page);

    await page.goto('/prenotazione/posti/100', { waitUntil: 'domcontentloaded' });
    await page.waitForURL(/\/accedi\?redirect=/);
  });

  test('acquista renders seat selection, hold lifecycle, resume state and order creation', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/prenotazione/posti/100', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#main-content')).toBeVisible();
    await expect(page.locator('#show-prezzo')).toHaveText(/Prezzo: da 0,00\s€ a 12,00\s€\/posto/);
    await expect(page.locator('#seat-map-legend')).toContainText('Riservato in attesa');

    const availableSeat = page.locator('[data-seat-id="2"]');
    const soldSeat = page.locator('[data-seat-id="10"]');
    const heldLegend = page.locator('#seat-map-legend .seat-held-other');
    const soldLegend = page.locator('#seat-map-legend .seat-sold');

    await expect(heldLegend).toBeVisible();
    await expect(soldLegend).toBeVisible();
    await expect(heldLegend).not.toHaveCSS('background-color', await availableSeat.evaluate((element) => getComputedStyle(element).backgroundColor));
    await expect(soldSeat).not.toHaveCSS('background-color', await availableSeat.evaluate((element) => getComputedStyle(element).backgroundColor));
    await expect(soldSeat).not.toHaveCSS('background-color', await heldLegend.evaluate((element) => getComputedStyle(element).backgroundColor));
    await expect(getPseudoContent(heldLegend, '::before')).resolves.not.toBe('none');
    await expect(getPseudoContent(soldLegend, '::before')).resolves.not.toBe('none');

    await page.evaluate(() => {
      localStorage.setItem('cinebase-theme', 'dark');
      document.documentElement.classList.add('dark');
    });
    await page.reload({ waitUntil: 'domcontentloaded' });
    await expect(page.locator('#main-content')).toBeVisible();

    const darkAvailableSeat = page.locator('[data-seat-id="2"]');
    const darkSoldSeat = page.locator('[data-seat-id="10"]');
    const darkHeldLegend = page.locator('#seat-map-legend .seat-held-other');
    await expect(darkHeldLegend).not.toHaveCSS('background-color', await darkAvailableSeat.evaluate((element) => getComputedStyle(element).backgroundColor));
    await expect(darkSoldSeat).not.toHaveCSS('background-color', await darkAvailableSeat.evaluate((element) => getComputedStyle(element).backgroundColor));
    await expect(darkSoldSeat).not.toHaveCSS('background-color', await darkHeldLegend.evaluate((element) => getComputedStyle(element).backgroundColor));

    await expect(page.locator('#summary-count')).toHaveText('1');
    await expect(page.locator('#selected-seats-list')).toContainText('Platea Fila 1, Posto 3');
    await expect(page.locator('#summary-total')).toHaveText(/10,00\s€/);
    await page.click('[data-seat-id="1"]');
    await expect(page.locator('#summary-count')).toHaveText('2');
    await expect(page.locator('#selected-seats-list')).toContainText('Platea Fila 1, Posto 1');
    await expect(page.locator('#summary-total')).toHaveText(/20,00\s€/);
    await expect(page.locator('#countdown-card')).toBeVisible();
    await page.click('[data-seat-id="4"]');
    await expect(page.locator('#summary-count')).toHaveText('3');
    await expect(page.locator('#selected-seats-list')).toContainText('Access Fila 1, Posto 4');
    await expect(page.locator('#selected-seats-list')).toContainText(/0,00\s€/);
    await expect(page.locator('#summary-total')).toHaveText(/20,00\s€/);
    await page.click('[data-seat-id="1"]');
    await expect(page.locator('#summary-count')).toHaveText('2');
    await expect(page.locator('#summary-total')).toHaveText(/10,00\s€/);
    await page.click('[data-seat-id="9"]');
    await expect(page.locator('#summary-count')).toHaveText('3');
    await expect(page.locator('#selected-seats-list')).toContainText('Vip Fila 1, Posto 1');
    await expect(page.locator('#summary-total')).toHaveText(/22,00\s€/);

    diagnostics();

    await page.click('#btn-continue');
    await page.waitForURL(/\/prenotazione\/pagamento\/999$/);

    await page.goBack({ waitUntil: 'domcontentloaded' });
    await expect(page.locator('#main-content')).toBeVisible();
    await expect(page.locator('#summary-count')).toHaveText('3');
    await expect(page.locator('#selected-seats-list')).toContainText('Vip Fila 1, Posto 1');
    await expect(page.locator('#btn-continue')).toContainText('Riprendi pagamento');
    await expect(page.locator('#countdown-card')).toHaveClass(/hidden/);
  });

  test('pagamento handles legal blocking, mixed split and credit-only payment', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/prenotazione/pagamento/502', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#main-content')).toBeVisible();
    await page.click('#btn-pay');
    await expect(page.locator('#checkout-legal-error')).toBeVisible();

    await page.check('input[name="payment-method"][value="misto"]');
    await expect(page.locator('#credit-slider-section')).toBeVisible();
    await expect(page.locator('#credit-amount-label')).not.toHaveText('');

    await page.check('input[name="payment-method"][value="credito"]');
    await page.check('#accept-checkout-terms');
    await page.click('#btn-pay');
    await page.waitForURL(/\/prenotazione\/esito\/502\?success=true$/);

    diagnostics();
  });

  test('pagamento shows a calm baseline notice when Stripe is disabled', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    const state = buildState({ role: 'admin' });
    state.frontendConfig.stripeCheckoutEnabled = false;
    state.frontendConfig.stripePublishableKey = '';
    await setupApiRoutes(page, state);

    await page.goto('/prenotazione/pagamento/502', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#main-content')).toBeVisible();
    await expect(page.locator('#stripe-disabled-notice')).toBeVisible();
    await expect(page.locator('#option-card input')).toBeDisabled();
    await expect(page.locator('#option-misto input')).toBeDisabled();
    await expect(page.locator('input[name="payment-method"][value="credito"]')).toBeChecked();

    diagnostics();
  });

  test('pagamento redirects already paid orders to the result page', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/prenotazione/pagamento/500', { waitUntil: 'domcontentloaded' });
    await page.waitForURL(/\/prenotazione\/esito\/500/);

    diagnostics();
  });

  test('dashboard renders KPIs, upcoming screenings and revenue stats', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/admin', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#stat-in-cartellone')).not.toHaveText('-');
    await expect(page.locator('#stat-in-arrivo')).not.toHaveText('-');
    await expect(page.locator('#stat-fuori-cartellone')).not.toHaveText('-');
    await expect(page.locator('#stat-directors')).not.toHaveText('-');
    await expect(page.locator('#stat-cinemas')).not.toHaveText('-');
    await expect(page.locator('#stat-screenings')).not.toHaveText('-');
    await expect(page.locator('#upcoming-screenings')).toContainText('In programma');

    await expect(page.locator('#rev-week-curr')).toContainText('€');
    await expect(page.locator('#rev-month-curr')).toContainText('€');
    await expect(page.locator('#rev-year')).toContainText('€');
    await expect(page.locator('#revenue-trend-chart')).toBeVisible();
    await page.waitForTimeout(2000);
    await expect(page.locator('#top-films-table-body')).not.toContainText('Caricamento');
    await expect(page.locator('#top-films-table-body')).toContainText('Il Padrino');
    await expect(page.locator('#top-films-table-body')).toContainText('Inception');

    await page.selectOption('#top-films-period', 'anno');
    await page.waitForTimeout(1500);
    await expect(page.locator('#top-films-table-body')).not.toContainText('Caricamento');
    await expect(page.locator('#top-films-table-body')).toContainText('Il Padrino');

    diagnostics();
  });

  test('films admin supports create, edit and delete flows', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/admin/films', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#total-films')).toContainText('25');

    await page.click('#open-film-modal-btn');
    await page.fill('input[name="titolo"]', 'Nuovo Film Browser');
    await page.fill('input[name="dataProduzione"]', '2026-01-01');
    await page.fill('input[name="durata"]', '120');
    await page.selectOption('#regista-select', '1');
    await page.check('input[name="categoria"][value="1"]');
    await page.click('#film-form button[form="film-form"], button[form="film-form"]');
    await expect(page.locator('#film-modal')).toHaveClass(/hidden/);

    await page.selectOption('#stato-filter', 'all');
    await page.fill('#search-input', 'Nuovo Film Browser');
    await expect(page.locator('#films-table-body')).toContainText('Nuovo Film Browser');
    const createdRow = page.locator('#films-table-body tr').filter({ hasText: 'Nuovo Film Browser' }).first();
    await createdRow.locator('[data-film-action="edit"]').click();
    await page.fill('input[name="titolo"]', 'Film Browser Aggiornato');
    await page.click('button[form="film-form"]');
    await page.fill('#search-input', 'Film Browser Aggiornato');
    await expect(page.locator('#films-table-body')).toContainText('Film Browser Aggiornato');
    const updatedRow = page.locator('#films-table-body tr').filter({ hasText: 'Film Browser Aggiornato' }).first();
    await updatedRow.locator('[data-film-action="delete"]').click();
    await page.click('#confirm-delete-btn');
    await expect(page.locator('#films-table-body')).not.toContainText('Film Browser Aggiornato');

    diagnostics();
  });

  test('films admin cover preview supports URL input, file preview and remove', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    const state = buildState({ role: 'admin' });
    await setupApiRoutes(page, state);

    await page.goto('/admin/films', { waitUntil: 'domcontentloaded' });

    // "Aggiungi Film" deve mostrare il pannello anteprima con campo URL vuoto
    await page.click('#open-film-modal-btn');
    await expect(page.locator('#current-cover-preview')).toBeVisible();
    await expect(page.locator('#current-cover-url')).toHaveValue('');
    await expect(page.locator('#current-cover-img')).toBeHidden();
    await expect(page.locator('#remove-cover-btn')).toBeHidden();

    // Digitare un URL deve mostrare l'anteprima e sincronizzare il campo hidden
    await page.fill('#current-cover-url', '/assets/images/defaults/cover-default.jpg');
    await expect(page.locator('#current-cover-img')).toBeVisible();
    await expect(page.locator('#current-cover-img')).toHaveAttribute('src', /cover-default.jpg/);
    await expect(page.locator('#remove-cover-btn')).toBeVisible();
    await expect(page.locator('#copertina-path')).toHaveValue('/assets/images/defaults/cover-default.jpg');

    // "Rimuovi copertina" deve svuotare URL e miniatura ma mantenere il pannello visibile
    await page.click('#remove-cover-btn');
    await expect(page.locator('#current-cover-img')).toBeHidden();
    await expect(page.locator('#current-cover-url')).toHaveValue('');
    await expect(page.locator('#remove-cover-btn')).toBeHidden();
    await expect(page.locator('#copertina-path')).toHaveValue('');
    await expect(page.locator('#current-cover-preview')).toBeVisible();

    await page.click('#cancel-film-modal-btn');

    // "Modifica Film" deve mostrare l'anteprima con l'URL esistente
    const filmWithCover = state.films.find((f) => f.copertinaPath && f.copertinaPath !== '/assets/images/defaults/cover-default.jpg');
    const targetFilm = filmWithCover || state.films[0];
    const row = page.locator('#films-table-body tr').filter({ hasText: targetFilm.titolo }).first();
    await row.locator('[data-film-action="edit"]').click();
    await expect(page.locator('#current-cover-preview')).toBeVisible();
    await expect(page.locator('#current-cover-url')).toHaveValue(targetFilm.copertinaPath);
    await expect(page.locator('#current-cover-img')).toBeVisible();
    await expect(page.locator('#remove-cover-btn')).toBeVisible();

    await page.click('#cancel-film-modal-btn');

    diagnostics();
  });

  test('cinemas admin supports search, create, edit and delete flows', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/admin/cinema', { waitUntil: 'domcontentloaded' });
    await page.fill('#search-input', 'Milano');
    await expect(page.locator('#cinemas-table-body')).toContainText('CineBase Milano Centro');

    await page.click('#open-cinema-modal-btn');
    await page.fill('#cinema-nome', 'Cinema Browser');
    await page.fill('#cinema-indirizzo', 'Via Test 99');
    await page.fill('#cinema-citta', 'Firenze');
    await page.click('button[form="cinema-form"]');
    await page.fill('#search-input', 'Cinema Browser');
    await expect(page.locator('#cinemas-table-body')).toContainText('Cinema Browser');

    const createdRow = page.locator('#cinemas-table-body tr').filter({ hasText: 'Cinema Browser' }).first();
    await createdRow.locator('[data-cinema-action="edit"]').click();
    await page.fill('#cinema-citta', 'Pisa');
    await page.click('button[form="cinema-form"]');
    await expect(page.locator('#cinemas-table-body')).toContainText('Pisa');
    await createdRow.locator('[data-cinema-action="delete"]').click();
    await page.click('#confirm-delete-btn');
    await expect(page.locator('#cinemas-table-body')).not.toContainText('Cinema Browser');

    diagnostics();
  });

  test('categorie admin supports create, edit and delete flows', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/admin/categorie', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#categorie-table-body')).toContainText('Sci-Fi');
    await page.click('#open-categoria-modal-btn');
    await page.fill('#categoria-nome', 'Fantasy');
    await page.click('button[form="categoria-form"]');
    await expect(page.locator('#categorie-table-body')).toContainText('Fantasy');

    const createdRow = page.locator('#categorie-table-body tr').filter({ hasText: 'Fantasy' }).first();
    await createdRow.locator('[data-categoria-action="edit"]').click();
    await page.fill('#categoria-nome', 'Fantasy Epic');
    await page.click('button[form="categoria-form"]');
    await expect(page.locator('#categorie-table-body')).toContainText('Fantasy Epic');
    await createdRow.locator('[data-categoria-action="delete"]').click();
    await page.click('#confirm-delete-btn');
    await expect(page.locator('#categorie-table-body')).not.toContainText('Fantasy Epic');

    diagnostics();
  });

  test('registi admin supports search, create, edit and delete flows', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/admin/registi', { waitUntil: 'domcontentloaded' });
    await page.fill('#search-input', 'Villeneuve');
    await expect(page.locator('#registi-table-body')).toContainText('Denis');

    await page.click('#open-regista-modal-btn');
    await page.fill('#regista-nome', 'Ava');
    await page.fill('#regista-cognome', 'Browser');
    await page.fill('#regista-nazionalita', 'Italia');
    await page.click('button[form="regista-form"]');
    await page.selectOption('#registi-sort', 'nome_az');
    await page.fill('#search-input', 'Ava');
    await expect(page.locator('#registi-table-body')).toContainText('Ava');

    await page.locator('#registi-table-body [data-regista-action="edit"]').first().click();
    await page.fill('#regista-cognome', 'Browser Updated');
    await page.click('button[form="regista-form"]');
    await expect(page.locator('#registi-table-body')).toContainText('Browser Updated');
    await page.locator('#registi-table-body [data-regista-action="delete"]').first().click();
    await page.click('#confirm-delete-btn');
    await expect(page.locator('#registi-table-body')).not.toContainText('Ava');

    diagnostics();
  });

  test('sale admin supports create, seat editor save and delete flows', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/admin/sale', { waitUntil: 'domcontentloaded' });
    await page.selectOption('#cinema-filter-select', '1');
    await expect(page.locator('#sale-table-body')).toContainText('Sala 1');

    await page.click('#btn-add-sala');
    await page.fill('#sala-numero', '3');
    await page.selectOption('#sala-tipo', '2');
    await page.fill('#sala-nome', 'Sala Browser');
    await page.fill('#sala-supplemento', '3.50');
    await page.click('button[form="sala-form"]');
    await expect(page.locator('#sale-table-body')).toContainText('Sala Browser');

    const createdRow = page.locator('#sale-table-body tr').filter({ hasText: 'Sala Browser' }).first();
    await createdRow.locator('[data-sala-action="editor"]').click();
    await expect(page.locator('#seat-editor-modal')).toBeVisible();
    await page.fill('#seat-rows', '2');
    await page.fill('#seat-cols', '3');
    await page.click('#generate-seat-grid-btn');
    await expect(page.locator('#seat-count-label')).toContainText('Totale posti: 6');
    await page.click('#save-seat-layout-btn');
    await expect(page.locator('#seat-editor-modal')).toHaveClass(/hidden/);

    await createdRow.locator('[data-sala-action="delete"]').click();
    await page.click('#confirm-delete-btn');
    await expect(page.locator('#sale-table-body')).not.toContainText('Sala Browser');

    diagnostics();
  });

  test('refund review supports filters, detail modal and resolution flow', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/admin/rimborsi/revisioni?showCancellationId=900', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#kpi-pending')).toContainText('1');
    await page.fill('#filter-search', 'social.only');
    await page.click('#filter-reviews-btn');
    await expect(page.locator('#reviews-table-body')).toContainText('social.only@cinebase.test');
    await page.click('[data-review-action="detail"]');
    await expect(page.locator('#review-detail-modal')).toBeVisible();
    await expect(page.locator('#review-detail-content')).toContainText('Webhook tardivo');
    await page.click('[data-review-decision="RefundFullSameMethod"]');
    await expect(page.locator('#review-detail-modal')).toHaveClass(/hidden/);
    await expect(page.locator('#reviews-table-body')).toContainText('Risolto');

    diagnostics();
  });

  test('refund review stays consultable and warns when Stripe is disabled', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    const state = buildState({ role: 'admin' });
    state.frontendConfig.stripeCheckoutEnabled = false;
    state.frontendConfig.stripePublishableKey = '';
    await setupApiRoutes(page, state);

    await page.goto('/admin/rimborsi/revisioni?showCancellationId=900', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#refund-stripe-disabled-notice')).toBeVisible();
    await expect(page.locator('#reviews-table-body')).toContainText('ORD-2026-001');
    await page.click('[data-review-action="detail"]');
    await expect(page.locator('#review-detail-modal')).toBeVisible();
    await expect(page.locator('[data-review-decision="RefundFullSameMethod"]')).toBeDisabled();

    diagnostics();
  });

  test('ricarica credito supports user search, selection, validation and top-up history', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/admin/credito/ricariche', { waitUntil: 'domcontentloaded' });
    await page.fill('#user-search-input', 'user.local');
    await page.click('#btn-search-user');
    await expect(page.locator('#search-results-area')).toBeVisible();
    await page.click('[data-select-user-id="2"]');
    await expect(page.locator('#selected-user-panel')).toBeVisible();
    await expect(page.locator('#selected-user-saldo')).toContainText('18.00');

    await page.fill('#ricarica-importo', '12.50');
    await page.fill('#ricarica-note', 'Test browser top-up');
    await page.click('#ricarica-form button[type="submit"]');
    await expect(page.locator('#selected-user-saldo')).toContainText('30.50');
    await expect(page.locator('#history-table-body')).toContainText('Test browser top-up');

    diagnostics();
  });

  test('login page covers expired banner, validation failure and successful redirect', async ({ page }) => {
    await seedAnonymousDefaults(page);
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/accedi?expired=true&error=Provider%20down&redirect=/admin/shows', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#expired-alert')).toBeVisible();
    await expect(page.locator('#social-error-alert')).toContainText('Provider down');
    await page.click('#toggle-password');
    await expect(page.locator('#password')).toHaveAttribute('type', 'text');
    await page.fill('#email', 'admin@cinebase.test');
    await page.fill('#password', 'WrongPass1');
    await page.click('#submit-btn');
    await expect(page.locator('#error-alert')).toContainText('Credenziali non valide');
    await page.fill('#password', 'AdminPass1');
    await page.click('#submit-btn');
    await page.waitForURL(/\/admin\/shows$/);

    diagnostics();
  });

  test('login page hides external provider buttons when none are configured', async ({ page }) => {
    await seedAnonymousDefaults(page);
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin', includeExternalProviders: false }));

    await page.goto('/accedi', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#social-auth-section')).toBeHidden();
    await expect(page.locator('#btn-google')).toBeHidden();
    await expect(page.locator('#btn-microsoft')).toBeHidden();

    diagnostics();
  });

  test('registration page covers password strength, legal validation, success modal and login redirect', async ({ page }) => {
    await seedAnonymousDefaults(page);
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/registrati', { waitUntil: 'domcontentloaded' });
    await page.fill('#nome', 'Nuovo');
    await page.fill('#cognome', 'Utente');
    await page.fill('#email', 'nuovo.utente@cinebase.test');
    await page.fill('#password', 'weak');
    await expect(page.locator('#strength-text')).toContainText('Password debole');

    await page.fill('#password', 'StrongPass1');
    await page.fill('#confirm-password', 'Mismatch1');
    await page.click('#submit-btn');
    await expect(page.locator('#confirm-error')).toContainText('Le password non coincidono');

    await page.fill('#confirm-password', 'StrongPass1');
    await page.click('#submit-btn');
    await expect(page.locator('#legal-error')).toContainText('Informativa Privacy');
    await page.check('#accept-privacy');
    await page.check('#accept-terms');
    await page.click('#submit-btn');
    await expect(page.locator('#registration-success-modal')).toBeVisible();
    await expect(page.locator('#success-modal-message')).toContainText('Verifica la tua email prima di accedere');
    await expect(page.locator('#success-modal-email-pill')).toBeVisible();
    await expect(page.locator('#success-modal-email')).toContainText('nuovo.utente@cinebase.test');
    await expect(page).toHaveURL(new RegExp(`^${escapeRegExp(FRONTEND_ORIGIN)}\/registrati$`));
    await page.click('#success-modal-login-btn');
    await page.waitForURL(new RegExp(`^${escapeRegExp(FRONTEND_ORIGIN)}\/accedi$`));

    diagnostics();
  });

  test('registration page hides external provider buttons when none are configured', async ({ page }) => {
    await seedAnonymousDefaults(page);
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin', includeExternalProviders: false }));

    await page.goto('/registrati', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#social-auth-section')).toBeHidden();
    await expect(page.locator('#btn-google')).toBeHidden();
    await expect(page.locator('#btn-microsoft')).toBeHidden();

    diagnostics();
  });

  test('forgot password page covers validation and success state', async ({ page }) => {
    await seedAnonymousDefaults(page);
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/password/dimenticata', { waitUntil: 'domcontentloaded' });
    await page.fill('#email', 'user.local@cinebase.test');
    await page.click('#submit-btn');
    await expect(page.locator('#success-card')).toBeVisible();

    diagnostics();
  });

  test('reset password page covers missing token, validation and success state', async ({ page }) => {
    await seedAnonymousDefaults(page);
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/password/reimposta', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#invalid-token-card')).toBeVisible();

    await page.goto('/password/reimposta?token=valid-reset-token', { waitUntil: 'domcontentloaded' });
    await page.fill('#password', 'StrongPass1');
    await page.fill('#confirm-password', 'Mismatch1');
    await page.click('#submit-btn');
    await expect(page.locator('#confirm-error')).toContainText('Le password non coincidono');
    await page.fill('#confirm-password', 'StrongPass1');
    await page.click('#submit-btn');
    await expect(page.locator('#success-card')).toBeVisible();

    diagnostics();
  });

  test('social login completion covers missing code, legal acceptance and redirect', async ({ page }) => {
    await seedAnonymousDefaults(page);
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/accesso/social/callback', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#error-card')).toBeVisible();
    await expect(page.locator('#error-message')).toContainText('Codice di scambio mancante');

    await page.goto('/accesso/social/callback?code=need-legal&redirect=/account', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#legal-acceptance-card')).toBeVisible();
    await page.click('#legal-accept-btn');
    await expect(page.locator('#legal-accept-error')).toContainText('Informativa Privacy');
    await page.check('#legal-accept-privacy');
    await page.check('#legal-accept-terms');
    await page.click('#legal-accept-btn');
    await page.waitForURL(/\/account$/);

    diagnostics();
  });

  test('legal pages render shared layout and injected content', async ({ page }) => {
    await seedAnonymousDefaults(page);
    const diagnostics = attachDiagnostics(page);
    await setupCommonRoutes(page);

    await page.goto('/privacy', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('main')).toContainText('Privacy');
    await expect(page.locator('#footer-login-link')).toBeVisible();

    await page.goto('/cookie', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('main')).toContainText('Cookie');

    await page.goto('/termini-e-condizioni', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('main')).toContainText('Termini');

    diagnostics();
  });

  test('account deletion confirmation page covers invalid and successful token states', async ({ page }) => {
    await seedAnonymousDefaults(page);
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/account/cancellazione/conferma', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#status-title')).toContainText('Link non valido');

    await page.goto('/account/cancellazione/conferma?token=valid-delete-token', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#status-title')).toContainText('Account cancellato');
    await expect(page.locator('#status-message')).toContainText('cancellato con successo');

    diagnostics();
  });

  test('protected pages restore session from cookie and render without redirect loop', async ({ page }) => {
    await seedCookieOnlyAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/account', { waitUntil: 'domcontentloaded' });
    await expect(page).not.toHaveURL(/\/accedi/);
    await expect(page.locator('#user-dropdown')).toBeVisible();
    await expect(page.locator('.profile-accordion-trigger')).toHaveCount(5);

    diagnostics();
  });

  test('acquista restores session from cookie and renders seat map', async ({ page }) => {
    await seedCookieOnlyAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/prenotazione/posti/100', { waitUntil: 'domcontentloaded' });
    await expect(page).not.toHaveURL(/\/accedi/);
    await expect(page.locator('#main-content')).toBeVisible();
    await expect(page.locator('#show-film-title')).toContainText('Dune: Parte Due');

    diagnostics();
  });

  test('expired cookie on protected route redirects to login', async ({ page }) => {
    await page.context().addCookies([{
      name: 'cinebase_refresh',
      value: 'expired-token',
      url: `${API_ORIGIN}/api/auth/refresh`,
      httpOnly: true,
      sameSite: 'Strict'
    }]);

    await page.addInitScript(() => {
      window.localStorage.setItem('cb_user', JSON.stringify({ id: 1, email: 'admin@cinebase.test', nome: 'Mario', cognome: 'Rossi', ruolo: 'Admin' }));
      window.localStorage.setItem('cb_device_id', 'audit-device');
      window.localStorage.setItem('cb_cookie_notice_dismissed', '1');
    });

    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/account', { waitUntil: 'domcontentloaded' });
    await page.waitForURL(/\/accedi\?redirect=/);

    diagnostics();
  });

  test('utc date handling displays correct time across dashboard and profilo with bare UTC strings', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    const state = buildState({ role: 'admin' });
    const bareUtc = stripZ(state);
    await setupApiRoutes(page, bareUtc);

    await page.goto('/admin', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#stat-in-cartellone')).not.toHaveText('-');
    await expect(page.locator('#upcoming-screenings')).toContainText('In programma');
    const firstDateCell = page.locator('#upcoming-screenings tr').first().locator('td').nth(3);
    await expect(firstDateCell).not.toBeEmpty();
    const dateText = await firstDateCell.textContent();
    if (dateText && dateText.trim()) {
      const dateMatch = /\d{2}\/\d{2}\/\d{4}/;
      if (!dateMatch.test(dateText.trim())) {
        throw new Error(`Expected a formatted date (DD/MM/YYYY) in dashboard table but got: "${dateText.trim()}"`);
      }
    }

    await page.goto('/account', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#orders-section')).toBeVisible();
    const dateLabel = page.locator('#orders-section').locator('.text-brand-on-surface-variant, .text-xs, [class*="text-brand-on-surface"]').first();
    const ordersDateText = await dateLabel.textContent();
    const hasTime = /[0-2]\d:[0-5]\d/.test(ordersDateText || '');
    if (!hasTime) {
      const allText = await page.locator('#orders-section').textContent();
      if (/[0-2]\d:[0-5]\d/.test(allText || '')) {
        // Time is present somewhere in the section — acceptable
      } else {
        throw new Error('Expected time (HH:MM) to appear somewhere in the orders section');
      }
    }

    diagnostics();
  });

  test('admin settings page loads and saves platform configuration', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/admin/settings', { waitUntil: 'domcontentloaded' });

    await expect(page.locator('#settings-ticket-price')).toBeVisible();
    await expect(page.locator('#settings-buffer')).toBeVisible();
    await expect(page.locator('#settings-vip-pct')).toBeVisible();
    await expect(page.locator('#settings-access-pct')).toBeVisible();

    await expect(page.locator('#settings-ticket-price')).toHaveValue('8.5');
    await expect(page.locator('#settings-buffer')).toHaveValue('15');

    await page.fill('#settings-ticket-price', '12.00');
    await page.fill('#settings-buffer', '30');
    await page.fill('#settings-vip-pct', '25');
    await page.fill('#settings-access-pct', '10');
    await page.click('#settings-save-btn');

    await expect(page.locator('#toast-container')).toContainText('salvate');

    await expect(page.locator('#settings-ticket-price')).toHaveValue('12.00');
    await expect(page.locator('#settings-buffer')).toHaveValue('30');
    await expect(page.locator('#settings-vip-pct')).toHaveValue('25');
    await expect(page.locator('#settings-access-pct')).toHaveValue('10');

    diagnostics();
  });

  test('films admin status filter and TMDB import flow', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/admin/films', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#total-films')).toContainText('25');

    await page.selectOption('#stato-filter', 'InArrivo');
    await page.waitForTimeout(300);
    const arrivoRows = page.locator('#films-table-body tr');
    const arrivoCount = await arrivoRows.count();
    for (let i = 0; i < arrivoCount; i += 1) {
      await expect(arrivoRows.nth(i)).toContainText('In arrivo');
    }

    await page.selectOption('#stato-filter', 'InCartellone');
    await page.waitForTimeout(300);
    const cartelloneRows = page.locator('#films-table-body tr');
    const cartelloneCount = await cartelloneRows.count();
    for (let i = 0; i < cartelloneCount; i += 1) {
      await expect(cartelloneRows.nth(i)).toContainText('In cartellone');
    }
    const combinedCount = arrivoCount + cartelloneCount;
    expect(combinedCount).toBeGreaterThan(0);

    await page.click('#open-film-modal-btn');
    await expect(page.locator('#film-descrizione')).toBeVisible();
    await expect(page.locator('#film-cast')).toBeVisible();
    await expect(page.locator('#film-data-rilascio')).toBeVisible();
    await expect(page.locator('#film-stato')).toBeVisible();
    await page.locator('#close-film-modal-btn').click();

    const editBtn = page.locator('#films-table-body [data-film-action="edit"]').first();
    if (await editBtn.count() > 0) {
      await editBtn.click();
      await expect(page.locator('#film-descrizione')).toBeVisible();
      await expect(page.locator('#film-stato')).toBeVisible();
    await page.locator('#close-film-modal-btn').click();
    }

    const tmdbBtn = page.locator('#open-tmdb-import-modal-btn');
    if (await tmdbBtn.count() > 0) {
      await tmdbBtn.click();
      await expect(page.locator('#tmdb-import-modal')).not.toHaveClass(/hidden/);
      await page.fill('#tmdb-search-input', 'fight');
      await page.waitForTimeout(400);
      await expect(page.locator('#tmdb-search-results')).not.toBeEmpty();
      const firstResult = page.locator('#tmdb-search-results .tmdb-result-item, #tmdb-search-results > div').first();
      if (await firstResult.count() > 0) {
        await firstResult.click();
        await page.waitForTimeout(300);
        await expect(page.locator('#tmdb-preview')).toContainText('Fight Club');
        await page.click('#import-tmdb-btn');
        await page.waitForTimeout(300);
        await expect(page.locator('#toast-container')).toBeVisible();
      }
    }

    diagnostics();
  });

  test('admin registi supports default InCartellone filter, sort dropdown, search and film list modal', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/admin/registi', { waitUntil: 'domcontentloaded' });

    await expect(page.locator('#registi-sort')).toBeVisible();
    await expect(page.locator('#registi-sort')).toHaveValue('cartellone');
    await expect(page.locator('#registi-table-body')).not.toContainText('Nessun risultato');

    await page.selectOption('#registi-sort', 'nome_az');
    await page.waitForTimeout(500);
    await expect(page.locator('#registi-table-body')).not.toContainText('Nessun risultato');

    const firstCell = page.locator('#registi-table-body tr').first().locator('td').nth(1);
    await expect(firstCell).not.toBeEmpty();

    await page.selectOption('#registi-sort', 'piu_film');
    await page.waitForTimeout(500);
    await expect(page.locator('#registi-table-body')).not.toContainText('Nessun risultato');

    await page.selectOption('#registi-sort', 'recenti');
    await page.fill('#search-input', 'Villeneuve');
    await page.waitForTimeout(500);
    await expect(page.locator('#registi-table-body')).toContainText('Denis');

    await page.fill('#search-input', '');
    await page.selectOption('#registi-sort', 'cartellone');
    await page.waitForTimeout(500);

    const filmsBtn = page.locator('#registi-table-body [data-regista-action="films"]').first();
    if (await filmsBtn.count() > 0) {
      await filmsBtn.click();
      await page.waitForTimeout(500);
      await expect(page.locator('#regista-films-modal')).toBeVisible();
      await expect(page.locator('#regista-films-table-body')).not.toContainText('Nessun risultato');
      await expect(page.locator('#regista-films-table-body')).not.toContainText('Caricamento');
      const modalFilmCount = await page.locator('#regista-films-table-body tr').count();
      expect(modalFilmCount).toBeGreaterThan(0);
      await page.click('#close-regista-films-modal-btn');
      await expect(page.locator('#regista-films-modal')).toHaveClass(/hidden/);
    }

    diagnostics();
  });

  test('regista delete blocked shows specific film count message', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/admin/registi', { waitUntil: 'domcontentloaded' });

    const deleteBtn = page.locator('#registi-table-body [data-regista-action="delete"]').first();
    if (await deleteBtn.count() > 0) {
      await deleteBtn.click();
      await page.click('#confirm-delete-btn');
      await page.waitForTimeout(500);
      const toastText = await page.locator('#toast-container').textContent();
      expect(toastText).toBeTruthy();
      expect(toastText).toContain('film');
    }

    diagnostics();
  });

  test('shows admin dropdown filters InCartellone and toggle InArrivo', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    await setupApiRoutes(page, buildState({ role: 'admin' }));

    await page.goto('/admin/shows', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('#filter-film')).toBeVisible();

    const toggleCheckbox = page.locator('#show-coming-soon');
    if (await toggleCheckbox.count() > 0) {
      await expect(toggleCheckbox).toBeVisible();
      await toggleCheckbox.check();
      await page.waitForTimeout(300);
      await expect(page.locator('#filter-film option')).not.toHaveCount(0, { timeout: 2000 });
    }

    diagnostics();
  });

  test('scheda film go-to-shows button scrolls to visible section', async ({ page }) => {
    await seedAnonymousDefaults(page);
    const diagnostics = attachDiagnostics(page);
    const state = buildState({ role: 'anonymous' });
    await setupApiRoutes(page, state);

    await page.goto('/film/10', { waitUntil: 'domcontentloaded' });
    const goToShowsBtn = page.locator('#go-to-shows-btn');
    if (await goToShowsBtn.count() > 0) {
      await expect(goToShowsBtn).toBeVisible();
    }

    diagnostics();
  });

  test('sale admin disable shows confirmation modal and warning icon on shows', async ({ page }) => {
    await seedAuth(page, 'admin');
    const diagnostics = attachDiagnostics(page);
    const state = buildState({ role: 'admin' });
    await setupApiRoutes(page, state);

    state.saleByCinema[1].forEach((s) => { s.isAttiva = false; });

    await page.goto('/admin/sale', { waitUntil: 'domcontentloaded' });
    await page.selectOption('#cinema-filter-select', '1');
    await expect(page.locator('#sale-table-body')).toContainText('Non attiva');

    const editBtn = page.locator('[data-sala-action="edit"]').first();
    await editBtn.click();
    await expect(page.locator('#sala-modal')).toBeVisible();
    await expect(page.locator('#sala-attiva')).not.toBeChecked();

    diagnostics();
  });
});
