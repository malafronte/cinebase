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

  await loadFilms();
});

async function loadFilms() {
  const filmsGrid = document.getElementById("films-grid");
  if (!filmsGrid) return;

  try {
    const filmsResponse = await API.getFilms();
    const films = Array.isArray(filmsResponse)
      ? filmsResponse
      : Array.isArray(filmsResponse?.items)
        ? filmsResponse.items
        : Array.isArray(filmsResponse?.$values)
          ? filmsResponse.$values
          : [];
    renderFilms(films);
  } catch (error) {
    handleApiError(error);
    filmsGrid.innerHTML =
      '<p class="text-brand-on-surface">Errore nel caricamento dei film</p>';
  }
}

function renderFilms(films) {
  const filmsGrid = document.getElementById("films-grid");
  if (!filmsGrid || !films.length) {
    filmsGrid.innerHTML =
      '<p class="text-brand-on-surface col-span-full text-center">Nessun film in programmazione</p>';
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

  filmsGrid.innerHTML = films
    .map(
      (film) => `
  <div class="card-elevated overflow-hidden group transition-all hover:ring-2 hover:ring-brand-gold/50">
  <div class="aspect-[2/3] bg-slate-700 relative overflow-hidden">
  <img src="${getCoverImage(film.copertinaPath)}"
                alt="${film.titolo}"
                class="w-full h-full object-cover group-hover:scale-105 transition-transform duration-300">
        <div class="absolute inset-0 bg-gradient-to-t from-brand-on-surface/30 via-transparent to-transparent"></div>
        <div class="absolute bottom-3 left-3 right-3">
          <span class="bg-brand-gold text-xs font-bold px-2 py-1 rounded">${film.genere || "Film"}</span>
        </div>
      </div>
      <div class="p-4">
        <h3 class="text-brand-on-surface font-semibold text-lg mb-1 truncate">${film.titolo}</h3>
        <p class="text-brand-on-surface-variant text-sm mb-3">${getDirectorName(film)}</p>
        <div class="flex items-center justify-between">
          <span class="text-brand-on-surface-variant text-sm"><i class="fa-regular fa-clock mr-1"></i>${film.durata || "-"} min</span>
          <button class="btn-gold">
            Prenota
          </button>
        </div>
      </div>
    </div>
  `,
    )
    .join("");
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
