// Home Page JavaScript
let featuredInterval;
let currentFeaturedIndex = 0;
let featuredEntries = [];

document.addEventListener("DOMContentLoaded", async () => {
  const params = new URLSearchParams(window.location.search);
  if (params.get("forbidden") === "true") {
    showToast("Non hai i permessi per accedere all'area admin", "warning");
    params.delete("forbidden");
    const newQuery = params.toString();
    const newUrl = `${window.location.pathname}${newQuery ? `?${newQuery}` : ""}`;
    window.history.replaceState({}, "", newUrl);
  }

  await loadFeaturedFilms();
});

document.addEventListener('auth:changed', () => {
  if (!featuredEntries.length) return;
  updateFeaturedDisplay(currentFeaturedIndex);
});

async function loadFeaturedFilms() {
  const featuredGrid = document.getElementById("featured-grid");
  if (!featuredGrid) return;

  try {
    const todayIso = new Date().toISOString();
    const [filmsCartelloneRes, filmsArrivoRes, showsResponse] = await Promise.all([
      API.getFilms({ page: 1, pageSize: 100, stato: 'InCartellone' }),
      API.getFilms({ page: 1, pageSize: 20, stato: 'InArrivo' }),
      API.getShows({ page: 1, pageSize: 300, dateFrom: todayIso })
    ]);

    const unpack = (res) =>
      Array.isArray(res) ? res
        : Array.isArray(res?.items) ? res.items
        : Array.isArray(res?.$values) ? res.$values
        : [];

    const inCartellone = unpack(filmsCartelloneRes);
    const inArrivo = unpack(filmsArrivoRes);
    const shows = unpack(showsResponse);

    const featured = buildFeaturedSelection(inCartellone, inArrivo, shows);
    initFeaturedFilms(featured);
  } catch (error) {
    handleApiError(error);
    featuredGrid.replaceChildren(createFeaturedMessage('Errore nel caricamento dei film in evidenza'));
  }
}

function buildFeaturedSelection(inCartellone, inArrivo, shows) {
  const next7Days = new Date();
  next7Days.setDate(next7Days.getDate() + 7);

  const upcoming = shows.filter((show) => {
    const date = parseUtcDateTime(show.startAtUtc);
    return Number.isFinite(date) && date >= new Date() && date <= next7Days;
  });

  const countByFilm = new Map();
  upcoming.forEach((show) => {
    const filmId = Number(show.filmId);
    countByFilm.set(filmId, (countByFilm.get(filmId) || 0) + 1);
  });

  const scoredCartellone = inCartellone
    .map((film) => ({
      film,
      score: countByFilm.get(Number(film.id)) || 0,
      releaseDate: parseUtcDateTime(film.dataProduzione) || new Date(0)
    }))
    .sort((a, b) => {
      if (b.score !== a.score) return b.score - a.score;
      return b.releaseDate - a.releaseDate;
    });

  const scoredArrivo = inArrivo
    .map((film) => ({
      film,
      score: 0,
      releaseDate: parseUtcDateTime(film.dataProduzione) || new Date(0)
    }))
    .sort((a, b) => b.releaseDate - a.releaseDate);

  const selection = [];
  selection.push(...scoredCartellone.slice(0, 3));
  selection.push(...scoredArrivo.slice(0, 2));

  if (selection.length < 5) {
    selection.push(...scoredCartellone.slice(3, 3 + (5 - selection.length)));
  }
  if (selection.length < 5) {
    selection.push(...scoredArrivo.slice(2, 2 + (5 - selection.length)));
  }

  return selection.slice(0, 5);
}

function getCoverImage(copertinaPath) {
  if (!copertinaPath) return "/assets/images/defaults/cover-default.jpg";
  return window.CineBaseRuntime?.buildMediaUrl?.(copertinaPath) || copertinaPath;
}

function getDirectorName(film) {
  const flatName = [film?.registaNome, film?.registaCognome]
    .filter(Boolean)
    .join(" ")
    .trim();
  if (flatName) return flatName;

  const nestedName = [film?.regista?.nome, film?.regista?.cognome]
    .filter(Boolean)
    .join(" ")
    .trim();
  return nestedName || "Regista sconosciuto";
}

function sanitizeUrl(url, fallback) {
  try {
    const parsed = new URL(url, window.location.origin);
    if (parsed.protocol === 'http:' || parsed.protocol === 'https:') {
      return parsed.toString();
    }
  } catch {
    // Ignore malformed URLs and keep fallback.
  }

  return fallback;
}

function createIcon(className) {
  const icon = document.createElement('i');
  icon.className = className;
  return icon;
}

function createFeaturedMessage(text) {
  const message = document.createElement('p');
  message.className = 'text-brand-on-surface col-span-full text-center';
  message.textContent = text;
  return message;
}

function createMetaItem(iconClass, text) {
  const item = document.createElement('span');
  item.append(createIcon(iconClass), document.createTextNode(text));
  return item;
}

function createCategoryBadges(categories, fallbackText) {
  const fragment = document.createDocumentFragment();

  if (categories.length) {
    categories.forEach((category) => {
      const badge = document.createElement('span');
      badge.className = 'bg-white/90 text-gray-900 text-xs font-medium px-2 py-0.5 rounded';
      badge.textContent = category?.nome || '';
      fragment.appendChild(badge);
    });

    return fragment;
  }

  const fallbackBadge = document.createElement('span');
  fallbackBadge.className = 'bg-brand-gold text-xs font-bold px-2 py-1 rounded';
  fallbackBadge.textContent = fallbackText;
  fragment.appendChild(fallbackBadge);
  return fragment;
}

function bindFeaturedCardEvents(container) {
  container.querySelectorAll('[data-featured-index]').forEach((card) => {
    const activateCard = () => {
      const index = Number(card.getAttribute('data-featured-index'));
      if (Number.isInteger(index)) {
        window.setActiveFeatured(index);
      }
    };

    card.addEventListener('click', activateCard);
    card.addEventListener('keydown', (event) => {
      if (event.key !== 'Enter' && event.key !== ' ') return;
      event.preventDefault();
      activateCard();
    });
  });
}

function initFeaturedFilms(entries) {
  featuredEntries = entries;
  if (!featuredEntries.length) {
    const featuredGrid = document.getElementById("featured-grid");
    featuredGrid.replaceChildren(createFeaturedMessage('Nessun film disponibile'));
    return;
  }

  updateFeaturedDisplay(0);

  if (featuredInterval) clearInterval(featuredInterval);
  if (featuredEntries.length > 1) {
    featuredInterval = setInterval(() => {
      currentFeaturedIndex = (currentFeaturedIndex + 1) % featuredEntries.length;
      updateFeaturedDisplay(currentFeaturedIndex);
    }, 6000); // Cambia ogni 6 secondi
  }
}

window.setActiveFeatured = function (index) {
  if (featuredInterval) clearInterval(featuredInterval);
  currentFeaturedIndex = index;
  updateFeaturedDisplay(currentFeaturedIndex);

  // Riavvia l'intervallo
  if (featuredEntries.length > 1) {
    featuredInterval = setInterval(() => {
      currentFeaturedIndex = (currentFeaturedIndex + 1) % featuredEntries.length;
      updateFeaturedDisplay(currentFeaturedIndex);
    }, 6000);
  }
};

window.addEventListener("resize", () => {
  if (!featuredEntries.length) return;
  updateFeaturedDisplay(currentFeaturedIndex);
});

function updateFeaturedDisplay(activeIndex) {
  const featuredGrid = document.getElementById("featured-grid");
  if (!featuredGrid) return;

  const heroEntry = featuredEntries[activeIndex];
  const sideEntries = featuredEntries.filter((_, idx) => idx !== activeIndex);

  const sideContainer = document.createElement('div');
  sideContainer.className = 'grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4 w-full';

  sideEntries.forEach((entry) => {
    const originalIndex = featuredEntries.indexOf(entry);
    sideContainer.appendChild(renderCompactCard(entry.film, entry.score, originalIndex));
  });

  featuredGrid.replaceChildren(renderHeroCard(heroEntry.film, heroEntry.score), sideContainer);

  bindFeaturedCardEvents(featuredGrid);
}

function renderHeroCard(film, score) {
  const badge = film.stato === 'InArrivo' ? 'In Arrivo' : (score > 0 ? 'Top della Settimana' : 'In Evidenza');
  const subBadge = score > 0 ? `${score} spettacoli` : '';
  const programmazionePath = window.Routes?.getPath?.(window.Routes.NAMES.PROGRAMMAZIONE) || "/programmazione";
  const categorie = film.categorie || [];
  const title = film?.titolo || 'Film';
  const director = getDirectorName(film);
  const imageUrl = sanitizeUrl(getCoverImage(film.copertinaPath), '/assets/images/defaults/cover-default.jpg');
  const duration = Number.isFinite(Number(film?.durata)) ? `${Number(film.durata)} min` : '';
  
  const isLoggedIn = typeof Auth !== 'undefined' && Auth?.isLoggedIn?.() || false;

  const card = document.createElement('div');
  card.className = 'card-elevated overflow-hidden group transition-all relative w-full max-w-full rounded-xl animate-fade-in featured-hero-card';

  const background = document.createElement('div');
  background.className = 'absolute inset-0 bg-slate-950';

  // Blurred fill — eliminates black letterbox bars on wide screens
  const bgFill = document.createElement('img');
  bgFill.src = imageUrl;
  bgFill.alt = '';
  bgFill.setAttribute('aria-hidden', 'true');
  bgFill.className = 'absolute inset-0 w-full h-full object-cover object-center blur-sm opacity-70 animate-cinematic-pan pointer-events-none';

  const image = document.createElement('img');
  image.src = imageUrl;
  image.alt = title;
  image.className = 'relative w-full h-full object-contain object-top group-hover:scale-105 transition-transform duration-700 ease-out';

  const topGradient = document.createElement('div');
  topGradient.className = 'absolute inset-0 bg-gradient-to-t from-gray-950 via-gray-950/30 to-transparent lg:via-transparent lg:bg-gradient-to-r lg:from-gray-950 lg:to-transparent opacity-50';
  const bottomGradient = document.createElement('div');
  bottomGradient.className = 'absolute inset-0 bg-gradient-to-t from-gray-950/50 via-gray-950/20 to-transparent opacity-40';
  background.append(bgFill, image, topGradient, bottomGradient);

  const badgesRow = document.createElement('div');
  badgesRow.className = 'absolute top-4 left-4 right-4 flex items-center justify-between z-10';

  const badgeElement = document.createElement('span');
  badgeElement.className = 'bg-brand-gold text-sm font-bold px-3 py-1 rounded shadow-md text-brand-dark';
  badgeElement.textContent = badge;
  badgesRow.appendChild(badgeElement);

  if (subBadge) {
    const subBadgeElement = document.createElement('span');
    subBadgeElement.className = 'bg-black/60 backdrop-blur-md text-white text-xs px-2 py-1 rounded border border-white/10';
    subBadgeElement.textContent = subBadge;
    badgesRow.appendChild(subBadgeElement);
  }

  const content = document.createElement('div');
  content.className = 'absolute bottom-0 left-0 right-0 p-6 lg:p-10 z-10 flex flex-col justify-end h-full';

  const categoryContainer = document.createElement('div');
  categoryContainer.className = 'flex flex-wrap gap-2 mb-3';
  categoryContainer.appendChild(createCategoryBadges(categorie, film.genere || 'Film'));

  const titleElement = document.createElement('h3');
  titleElement.className = 'text-white font-bold text-3xl lg:text-5xl mb-3 drop-shadow-xl leading-tight line-clamp-2';
  titleElement.textContent = title;

  const meta = document.createElement('p');
  meta.className = 'text-gray-100 text-xl mb-6 flex items-center gap-4 font-medium drop-shadow-lg';
  meta.appendChild(createMetaItem('fa-solid fa-video mr-2 text-brand-gold', director));
  if (duration) {
    meta.appendChild(createMetaItem('fa-regular fa-clock mr-1', duration));
  }

  const ctaContainer = document.createElement('div');
  ctaContainer.className = 'flex';
  const ctaLink = document.createElement('a');
  ctaLink.href = programmazionePath;
  ctaLink.className = isLoggedIn
    ? 'btn-gold shadow-lg transform transition-transform hover:scale-105'
    : 'btn-outline-brand-light transform transition-transform hover:scale-105 backdrop-blur-sm';
  ctaLink.textContent = isLoggedIn ? 'Vai alla Programmazione' : 'Scopri Orari';
  ctaContainer.appendChild(ctaLink);

  content.append(categoryContainer, titleElement, meta, ctaContainer);
  card.append(background, badgesRow, content);
  return card;
}

function renderCompactCard(film, score, originalIndex) {
  const badge = film.stato === 'InArrivo' ? 'In Arrivo' : 'In Evidenza';
  const title = film?.titolo || 'Film';
  const director = getDirectorName(film);
  const imageUrl = sanitizeUrl(getCoverImage(film.copertinaPath), '/assets/images/defaults/cover-default.jpg');

  const card = document.createElement('div');
  card.className = 'card-elevated flex overflow-hidden group transition-all hover:ring-2 hover:ring-brand-gold/70 cursor-pointer animate-fade-in bg-brand-surface featured-side-card';
  card.dataset.featuredIndex = String(originalIndex);
  card.setAttribute('role', 'button');
  card.setAttribute('tabindex', '0');

  const imageWrapper = document.createElement('div');
  imageWrapper.className = 'w-[28%] lg:w-[32%] bg-slate-800 relative overflow-hidden flex-shrink-0';

  const image = document.createElement('img');
  image.src = imageUrl;
  image.alt = title;
  image.className = 'w-full h-full object-cover object-center group-hover:scale-110 transition-transform duration-500';
  imageWrapper.appendChild(image);

  const content = document.createElement('div');
  content.className = 'p-3 lg:p-4 flex flex-col justify-center flex-1 overflow-hidden lg:justify-between';

  const topRow = document.createElement('div');
  topRow.className = 'flex justify-between items-start mb-1 lg:mb-2';

  const badgeElement = document.createElement('span');
  badgeElement.className = 'text-[10px] lg:text-[11px] uppercase tracking-wider text-brand-gold font-bold truncate pr-1';
  badgeElement.textContent = badge;
  topRow.appendChild(badgeElement);

  if (score > 0) {
    const scoreElement = document.createElement('span');
    scoreElement.className = 'text-[10px] lg:text-[11px] text-brand-on-surface-variant font-medium flex-shrink-0';
    scoreElement.append(createIcon('fa-solid fa-calendar-day mr-1'), document.createTextNode(String(score)));
    topRow.appendChild(scoreElement);
  }

  const titleElement = document.createElement('h3');
  titleElement.className = 'text-brand-on-surface font-bold text-sm sm:text-base lg:text-[1.1rem] mb-1 line-clamp-2 group-hover:text-brand-gold transition-colors leading-tight';
  titleElement.textContent = title;

  const directorElement = document.createElement('p');
  directorElement.className = 'text-brand-on-surface-variant text-xs lg:text-[13px] font-medium truncate mt-auto';
  directorElement.append(createIcon('fa-solid fa-video text-[10px] mr-1 opacity-70'), document.createTextNode(` ${director}`));

  content.append(topRow, titleElement, directorElement);
  card.append(imageWrapper, content);
  return card;
}

window.handlePrenotaFilm = function(filmId) {
  window.location.href = window.Routes?.getPath?.(window.Routes.NAMES.PROGRAMMAZIONE) || '/programmazione';
};
