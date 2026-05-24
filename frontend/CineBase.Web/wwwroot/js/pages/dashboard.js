function normalizeDashboardCollection(data) {
  if (Array.isArray(data)) return data;
  if (Array.isArray(data?.$values)) return data.$values;
  if (Array.isArray(data?.items)) return data.items;
  return [];
}

const DASHBOARD_SHOWS_PAGE_SIZE = 5;

let cachedDashboardFilms = [];
let cachedDashboardCinemas = [];
let cachedUpcomingDashboardShows = [];
let currentDashboardShowsPage = 1;

document.addEventListener('DOMContentLoaded', async () => {
  bindDashboardShowsPagination();

  try {
    const [filmsRaw, registiRaw, cinemasRaw, showsRaw] = await Promise.all([
      API.getFilms(),
      API.getRegisti(),
      API.getCinemas(),
      API.getShows()
    ]);

    const films = normalizeDashboardCollection(filmsRaw);
    const registi = normalizeDashboardCollection(registiRaw);
    const cinemas = normalizeDashboardCollection(cinemasRaw);
    const shows = normalizeDashboardCollection(showsRaw);

    cachedDashboardFilms = films;
    cachedDashboardCinemas = cinemas;

    let inCartellone = 0;
    let inArrivo = 0;
    let fuoriCartellone = 0;
    films.forEach((film) => {
      const stato = String(film?.stato || '');
      if (stato === 'InArrivo') inArrivo++;
      else if (stato === 'FuoriCartellone') fuoriCartellone++;
      else inCartellone++;
    });

    document.getElementById('stat-in-cartellone').textContent = String(inCartellone);
    document.getElementById('stat-in-arrivo').textContent = String(inArrivo);
    document.getElementById('stat-fuori-cartellone').textContent = String(fuoriCartellone);
    document.getElementById('stat-directors').textContent = String(registi.length);
    document.getElementById('stat-cinemas').textContent = String(cinemas.length);

    const todayStr = new Date().toISOString().slice(0, 10);
    const todayShows = shows.filter((show) => {
      const start = show?.startAtUtc;
      if (!start) return false;
      try {
        return new Date(start).toISOString().slice(0, 10) === todayStr;
      } catch { return false; }
    });
    document.getElementById('stat-screenings').textContent = String(todayShows.length);

    renderUpcomingDashboardShows(shows);
  } catch (error) {
    console.error('Error loading dashboard:', error);
  }
});

function getDashboardFilmTitle(filmId) {
  const film = cachedDashboardFilms.find((item) => Number(item.id) === Number(filmId));
  return film ? film.titolo : `ID ${filmId}`;
}

function getDashboardCinemaName(cinemaId) {
  const cinema = cachedDashboardCinemas.find((item) => Number(item.id) === Number(cinemaId));
  return cinema ? cinema.nome : `ID ${cinemaId}`;
}

function createDashboardCell(content, className) {
  const cell = document.createElement('td');
  cell.className = className;
  cell.textContent = content == null ? '' : String(content);
  return cell;
}

function createDashboardStatusChip(statusClass, statusText) {
  const chip = document.createElement('span');
  chip.className = `chip-status ${statusClass}`;
  chip.textContent = statusText;
  return chip;
}

function createDashboardEmptyRow(message) {
  const row = document.createElement('tr');
  const cell = document.createElement('td');
  cell.colSpan = 6;
  cell.className = 'px-6 py-4 text-center text-brand-on-surface-variant';
  cell.textContent = message;
  row.appendChild(cell);
  return row;
}

function createDashboardShowRow(show, now) {
  const row = document.createElement('tr');
  row.className = 'row-hover';

  const showDate = show.startAtUtc ? parseUtcDateTime(show.startAtUtc) : null;
  const isCancelled = show.state === 'Cancelled';
  const isPast = showDate && showDate < now;
  const statusClass = isCancelled ? 'chip-past' : (isPast ? 'chip-past' : 'chip-active');
  const statusText = isCancelled ? 'Annullato' : (isPast ? 'Passato' : 'In programma');
  const formattedDate = showDate ? formatDate(show.startAtUtc) : '-';
  const formattedTime = showDate ? formatTime(show.startAtUtc) : '-';
  const filmTitle = show.filmTitolo || getDashboardFilmTitle(show.filmId);
  const cinemaName = show.cinemaNome || getDashboardCinemaName(show.cinemaId);

  row.append(
    createDashboardCell(show.id, 'px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant'),
    createDashboardCell(filmTitle, 'px-6 py-4 whitespace-nowrap text-sm font-medium text-brand-on-surface'),
    createDashboardCell(cinemaName, 'px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface'),
    createDashboardCell(formattedDate, 'px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant'),
    createDashboardCell(formattedTime, 'px-6 py-4 whitespace-nowrap text-sm text-brand-on-surface-variant')
  );

  const statusCell = document.createElement('td');
  statusCell.className = 'px-6 py-4 whitespace-nowrap';
  statusCell.appendChild(createDashboardStatusChip(statusClass, statusText));
  row.appendChild(statusCell);

  return row;
}

function bindDashboardShowsPagination() {
  document.getElementById('dashboard-screenings-prev')?.addEventListener('click', () => {
    changeDashboardShowsPage(currentDashboardShowsPage - 1);
  });

  document.getElementById('dashboard-screenings-next')?.addEventListener('click', () => {
    changeDashboardShowsPage(currentDashboardShowsPage + 1);
  });
}

function isUpcomingDashboardShow(show, now) {
  if (!show?.startAtUtc || show.state === 'Cancelled') return false;

  const startAt = parseUtcDateTime(show.startAtUtc);
  return !Number.isNaN(startAt) && startAt >= now;
}

function renderDashboardShowsPagination(totalShows, renderedShowsCount) {
  const paginationInfo = document.getElementById('dashboard-screenings-info');
  const prevButton = document.getElementById('dashboard-screenings-prev');
  const nextButton = document.getElementById('dashboard-screenings-next');

  if (!paginationInfo || !prevButton || !nextButton) return;

  if (totalShows === 0 || renderedShowsCount === 0) {
    paginationInfo.textContent = 'Nessuno show futuro da mostrare';
    prevButton.disabled = true;
    nextButton.disabled = true;
    return;
  }

  const totalPages = Math.max(1, Math.ceil(totalShows / DASHBOARD_SHOWS_PAGE_SIZE));
  const startItem = ((currentDashboardShowsPage - 1) * DASHBOARD_SHOWS_PAGE_SIZE) + 1;
  const endItem = Math.min(startItem + renderedShowsCount - 1, totalShows);

  paginationInfo.textContent = `Mostrando ${startItem}-${endItem} di ${totalShows} show in programma`;
  prevButton.disabled = currentDashboardShowsPage <= 1;
  nextButton.disabled = currentDashboardShowsPage >= totalPages;
}

function renderCurrentDashboardShowsPage() {
  const tableBody = document.getElementById('upcoming-screenings');
  if (!tableBody) return;

  tableBody.replaceChildren();

  if (!cachedUpcomingDashboardShows.length) {
    tableBody.appendChild(createDashboardEmptyRow('Nessuno show in programma'));
    renderDashboardShowsPagination(0, 0);
    return;
  }

  const totalPages = Math.max(1, Math.ceil(cachedUpcomingDashboardShows.length / DASHBOARD_SHOWS_PAGE_SIZE));
  if (currentDashboardShowsPage > totalPages) {
    currentDashboardShowsPage = totalPages;
  }

  const startIndex = (currentDashboardShowsPage - 1) * DASHBOARD_SHOWS_PAGE_SIZE;
  const pageShows = cachedUpcomingDashboardShows.slice(startIndex, startIndex + DASHBOARD_SHOWS_PAGE_SIZE);
  const now = new Date();
  const rows = pageShows.map((show) => createDashboardShowRow(show, now));

  tableBody.append(...rows);
  renderDashboardShowsPagination(cachedUpcomingDashboardShows.length, pageShows.length);
}

function changeDashboardShowsPage(page) {
  const totalPages = Math.max(1, Math.ceil(cachedUpcomingDashboardShows.length / DASHBOARD_SHOWS_PAGE_SIZE));
  if (page < 1 || page > totalPages || page === currentDashboardShowsPage) return;

  currentDashboardShowsPage = page;
  renderCurrentDashboardShowsPage();
}

function renderUpcomingDashboardShows(shows) {
  const now = new Date();
  cachedUpcomingDashboardShows = shows
    .filter((show) => isUpcomingDashboardShow(show, now))
    .sort((firstShow, secondShow) => (parseUtcDateTime(firstShow.startAtUtc) || 0) - (parseUtcDateTime(secondShow.startAtUtc) || 0));
  currentDashboardShowsPage = 1;

  renderCurrentDashboardShowsPage();
}
