function normalizeDashboardCollection(data) {
  if (Array.isArray(data)) return data;
  if (Array.isArray(data?.$values)) return data.$values;
  if (Array.isArray(data?.items)) return data.items;
  return [];
}

let cachedDashboardFilms = [];
let cachedDashboardCinemas = [];

document.addEventListener('DOMContentLoaded', async () => {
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

    document.getElementById('stat-movies').textContent = String(films.length);
    document.getElementById('stat-directors').textContent = String(registi.length);
    document.getElementById('stat-cinemas').textContent = String(cinemas.length);
    document.getElementById('stat-screenings').textContent = String(shows.length);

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

  const showDate = show.startAtUtc ? new Date(show.startAtUtc) : null;
  const isPast = showDate && showDate < now;
  const statusClass = isPast ? 'chip-past' : 'chip-active';
  const statusText = isPast ? 'Passato' : 'In programma';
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

function renderUpcomingDashboardShows(shows) {
  const tableBody = document.getElementById('upcoming-screenings');
  if (!tableBody) return;

  tableBody.replaceChildren();

  if (!shows.length) {
    tableBody.appendChild(createDashboardEmptyRow('Nessuno show in programma'));
    return;
  }

  const now = new Date();
  const rows = shows.slice(0, 5).map((show) => createDashboardShowRow(show, now));
  tableBody.append(...rows);
}
