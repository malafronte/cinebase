// Home Page JavaScript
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

async function loadFeaturedFilms() {
  const featuredGrid = document.getElementById("featured-grid");
  if (!featuredGrid) return;

  try {
    const [filmsResponse, proiezioniResponse] = await Promise.all([
      API.getFilms({ page: 1, pageSize: 100 }),
      API.getProiezioni()
    ]);

    const films = Array.isArray(filmsResponse)
      ? filmsResponse
      : Array.isArray(filmsResponse?.items)
        ? filmsResponse.items
        : Array.isArray(filmsResponse?.$values)
          ? filmsResponse.$values
          : [];

    const proiezioni = Array.isArray(proiezioniResponse)
      ? proiezioniResponse
      : Array.isArray(proiezioniResponse?.items)
        ? proiezioniResponse.items
        : Array.isArray(proiezioniResponse?.$values)
          ? proiezioniResponse.$values
          : [];

    const featured = buildFeaturedSelection(films, proiezioni);
    renderFeaturedFilms(featured);
  } catch (error) {
    handleApiError(error);
    featuredGrid.innerHTML =
      '<p class="text-brand-on-surface col-span-full text-center">Errore nel caricamento dei film in evidenza</p>';
  }
}

function buildFeaturedSelection(films, proiezioni) {
  const next7Days = new Date();
  next7Days.setDate(next7Days.getDate() + 7);

  const upcoming = proiezioni.filter((p) => {
    const date = new Date(p.data || p.ora);
    return Number.isFinite(date.getTime()) && date >= new Date() && date <= next7Days;
  });

  const countByFilm = new Map();
  upcoming.forEach((p) => {
    const filmId = Number(p.filmId);
    countByFilm.set(filmId, (countByFilm.get(filmId) || 0) + 1);
  });

  const filmsWithScore = films
    .map((film) => ({
      film,
      score: countByFilm.get(Number(film.id)) || 0,
      releaseDate: new Date(film.dataProduzione || 0)
    }))
    .filter((entry) => entry.score > 0)
    .sort((a, b) => {
      if (b.score !== a.score) return b.score - a.score;
      return b.releaseDate - a.releaseDate;
    });

  if (!filmsWithScore.length) {
    return films
      .map((film) => ({ film, score: 0, releaseDate: new Date(film.dataProduzione || 0) }))
      .sort((a, b) => b.releaseDate - a.releaseDate)
      .slice(0, 5);
  }

  return filmsWithScore.slice(0, 5);
}

function renderFeaturedFilms(entries) {
  const featuredGrid = document.getElementById("featured-grid");
  if (!featuredGrid || !entries.length) {
    featuredGrid.innerHTML =
      '<p class="text-brand-on-surface col-span-full text-center">Nessun film in evidenza disponibile</p>';
    return;
  }

  function getCoverImage(copertinaPath) {
    if (!copertinaPath) return "/assets/images/defaults/cover-default.jpg";

    // Se è un path locale (contiene . o inizia con /)
    if (copertinaPath.startsWith("/media/")) {
      return `http://localhost:5000${copertinaPath}`;
    }

    // Se è solo un nome file (senza path), assumiamo sia in /media/
    if (!copertinaPath.includes("/") && !copertinaPath.startsWith("http")) {
      return `http://localhost:5000/media/${copertinaPath}`;
    }

    // Se è un URL completo
    if (copertinaPath.startsWith("http")) {
      return copertinaPath;
    }

    return "/assets/images/defaults/cover-default.jpg";
  }

  const [hero, ...others] = entries;

  const renderCard = (film, options = {}) => {
    const { large = false, badge = "In Evidenza", subBadge = "" } = options;
        const categorie = film.categorie || [];
        const categorieBadges = categorie.length
          ? categorie.map(c => `<span class="bg-brand-surface/80 backdrop-blur-sm text-brand-on-surface text-xs px-2 py-0.5 rounded">${c.nome}</span>`).join('')
          : `<span class="bg-brand-gold text-xs font-bold px-2 py-1 rounded">${film.genere || "Film"}</span>`;
    const badgeHtml = categorie.length
      ? categorieBadges
      : `<span class="bg-brand-gold text-xs font-bold px-2 py-1 rounded">${film.genere || "Film"}</span>`;
        const isLoggedIn = typeof Auth !== 'undefined' && Auth?.isLoggedIn?.() || false;
    const cta = isLoggedIn
      ? `<a href="/programmazione.html" class="btn-gold">Vai alla Programmazione</a>`
      : `<a href="/programmazione.html" class="btn-outline-brand">Scopri Orari</a>`;
    return `
  <div class="card-elevated overflow-hidden group transition-all hover:ring-2 hover:ring-brand-gold/50 ${large ? "lg:col-span-2" : ""}">
  <div class="aspect-[2/3] bg-slate-700 relative overflow-hidden">
  <img src="${getCoverImage(film.copertinaPath)}"
                alt="${film.titolo}"
                class="w-full h-full object-cover group-hover:scale-105 transition-transform duration-300">
        <div class="absolute inset-0 bg-gradient-to-t from-black/60 via-transparent to-transparent"></div>
        <div class="absolute top-3 left-3 right-3 flex items-center justify-between">
          <span class="bg-brand-gold text-xs font-bold px-2 py-1 rounded">${badge}</span>
          ${subBadge ? `<span class="bg-black/60 text-white text-xs px-2 py-1 rounded">${subBadge}</span>` : ""}
        </div>
        <div class="absolute bottom-3 left-3 right-3 flex flex-wrap gap-1">
          ${badgeHtml}
        </div>
      </div>
      <div class="p-4">
        <h3 class="text-brand-on-surface font-semibold ${large ? "text-2xl" : "text-lg"} mb-1 truncate">${film.titolo}</h3>
        <p class="text-brand-on-surface-variant text-sm mb-3">${getDirectorName(film)}</p>
        <div class="flex items-center justify-between">
          <span class="text-brand-on-surface-variant text-sm"><i class="fa-regular fa-clock mr-1"></i>${film.durata || "-"} min</span>
          ${cta}
        </div>
      </div>
    </div>
  `;
  };

  const sideCards = others
    .map((entry) => renderCard(entry.film, { badge: "Nuovo Arrivo", subBadge: entry.score > 0 ? `${entry.score} proiezioni` : "" }))
    .join("");

  featuredGrid.innerHTML = `
    ${renderCard(hero.film, { large: true, badge: "Top della Settimana", subBadge: hero.score > 0 ? `${hero.score} proiezioni` : "" })}
    <div class="lg:col-span-1 grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-1 gap-6">
      ${sideCards}
    </div>
  `;
}

window.handlePrenotaFilm = function(filmId) {
  window.location.href = `/programmazione.html`;
};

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
