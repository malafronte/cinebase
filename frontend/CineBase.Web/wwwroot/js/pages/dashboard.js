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
  bindRevenueListeners();

  try {
    const [filmsRaw, registiRaw, cinemasRaw, showsRaw] = await Promise.all([
      API.getFilms(),
      API.getRegisti(),
      API.getCinemas(),
      API.getShows({ includeHidden: true })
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
        return parseUtcDateTime(start).toISOString().slice(0, 10) === todayStr;
      } catch { return false; }
    });
    document.getElementById('stat-screenings').textContent = String(todayShows.length);

    renderUpcomingDashboardShows(shows);

    populateCinemaFilter(cinemas);
  } catch (error) {
    console.error('Error loading dashboard:', error);
  }

  loadRevenueData();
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

function populateCinemaFilter(cinemas) {
  const select = document.getElementById('revenue-cinema-filter');
  if (!select) return;
  (cinemas || []).forEach((cinema) => {
    const option = document.createElement('option');
    option.value = String(cinema.id);
    option.textContent = cinema.nome;
    select.appendChild(option);
  });
}

function getSelectedCinemaId() {
  const select = document.getElementById('revenue-cinema-filter');
  if (!select) return null;
  const val = select.value;
  return val ? Number(val) : null;
}

function formatEuro(amount) {
  if (amount == null) return '--';
  return '\u20AC ' + Number(amount).toLocaleString('it-IT', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function renderDelta(elId, current, previous) {
  const el = document.getElementById(elId);
  if (!el) return;
  el.replaceChildren();
  if (!previous && !current) {
    return;
  }
  if (!previous) {
    const span = document.createElement('span');
    span.className = 'text-brand-emerald';
    span.textContent = '\u2191 +100%';
    el.appendChild(span);
    return;
  }
  const delta = ((current - previous) / previous) * 100;
  const arrow = delta >= 0 ? '\u2191' : '\u2193';
  const cls = delta > 0 ? 'text-green-600' : (delta < 0 ? 'text-red-500' : 'text-brand-on-surface-variant');
  const span = document.createElement('span');
  span.className = cls;
  span.textContent = arrow + ' ' + (delta >= 0 ? '+' : '') + delta.toFixed(0) + '% vs periodo prec.';
  el.appendChild(span);
}

let revenueChart = null;
let currentTrendData = null;

function renderRevenueChart(trendData) {
  const chartWrap = document.getElementById('revenue-trend-chart');
  const emptyEl = document.getElementById('revenue-trend-empty');
  if (!chartWrap || !emptyEl) return;

  if (revenueChart) {
    revenueChart.destroy();
    revenueChart = null;
  }

  if (!trendData || !trendData.length) {
    chartWrap.parentElement.classList.add('hidden');
    emptyEl.classList.remove('hidden');
    currentTrendData = null;
    return;
  }

  chartWrap.parentElement.classList.remove('hidden');
  emptyEl.classList.add('hidden');
  currentTrendData = trendData;

  const labels = trendData.map((p) => p.label);
  const importi = trendData.map((p) => p.importo);
  const cumulativi = trendData.map((p) => p.cumulativo);

  revenueChart = new Chart(chartWrap, {
    type: 'bar',
    data: {
      labels: labels,
      datasets: [
        {
          label: 'Incasso',
          data: importi,
          backgroundColor: 'rgba(59, 130, 246, 0.6)',
          borderColor: 'rgb(37, 99, 235)',
          borderRadius: 4,
          yAxisID: 'y'
        },
        {
          label: 'Cumulativo',
          data: cumulativi,
          type: 'line',
          borderColor: 'rgb(239, 68, 68)',
          backgroundColor: 'rgba(239, 68, 68, 0.1)',
          borderWidth: 2,
          pointRadius: 3,
          pointBackgroundColor: 'rgb(239, 68, 68)',
          fill: false,
          tension: 0.2,
          yAxisID: 'y1'
        }
      ]
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      interaction: {
        intersect: false,
        mode: 'index'
      },
      plugins: {
        legend: {
          labels: {
            usePointStyle: true,
            boxWidth: 8
          }
        },
        zoom: {
          pan: {
            enabled: true,
            mode: 'x',
            modifierKey: 'shift'
          },
          zoom: {
            drag: {
              enabled: true,
              backgroundColor: 'rgba(100, 100, 100, 0.15)',
              borderColor: 'rgba(100, 100, 100, 0.4)',
              borderWidth: 1
            },
            wheel: {
              enabled: true,
              modifierKey: 'ctrl'
            },
            pinch: {
              enabled: true
            },
            mode: 'xy'
          }
        }
      },
      scales: {
        y: {
          beginAtZero: true,
          ticks: {
            callback: function (value) {
              return '\u20AC ' + value.toLocaleString('it-IT');
            }
          }
        },
        y1: {
          position: 'right',
          beginAtZero: true,
          grid: { drawOnChartArea: false },
          ticks: {
            callback: function (value) {
              return '\u20AC ' + value.toLocaleString('it-IT');
            }
          }
        }
      }
    }
  });
}

function resetChartZoom() {
  if (revenueChart) {
    revenueChart.resetZoom();
  }
}

function exportChartPng() {
  if (!revenueChart) return;
  const link = document.createElement('a');
  link.download = 'incassi-cinebase.png';
  link.href = revenueChart.toBase64Image('image/png', 1);
  link.click();
}

function exportChartCsv() {
  if (!currentTrendData || !currentTrendData.length) return;

  const granularity = document.getElementById('revenue-granularity')?.value === 'settimanale' ? 'Settimana' : 'Mese';
  const cinemaEl = document.getElementById('revenue-cinema-filter');
  const cinemaName = cinemaEl?.selectedOptions?.[0]?.textContent || 'Tutti i cinema';
  const now = new Date().toLocaleDateString('it-IT');

  let csv = `# Incassi CineBase - ${cinemaName}\n`;
  csv += `# Esportato il ${now}\n`;
  csv += `# Granularita: ${granularity}\n`;
  csv += `# Colonna "Importo" = incasso del periodo, "Cumulativo" = somma progressiva\n`;
  csv += `\n${granularity};Importo (EUR);Cumulativo (EUR)\n`;

  currentTrendData.forEach(function (point) {
    csv += `${point.label};${point.importo.toFixed(2)};${point.cumulativo.toFixed(2)}\n`;
  });

  const blob = new Blob(['\uFEFF' + csv], { type: 'text/csv;charset=utf-8' });
  const link = document.createElement('a');
  link.download = 'incassi-cinebase.csv';
  link.href = URL.createObjectURL(blob);
  link.click();
  URL.revokeObjectURL(link.href);
}

function renderTopFilms(films) {
  const tbody = document.getElementById('top-films-table-body');
  if (!tbody) return;
  tbody.replaceChildren();

  if (!films || !films.length) {
    const row = document.createElement('tr');
    const cell = document.createElement('td');
    cell.colSpan = 3;
    cell.className = 'px-4 py-4 text-center text-sm text-brand-on-surface-variant';
    cell.textContent = 'Nessun incasso registrato';
    row.appendChild(cell);
    tbody.appendChild(row);
    return;
  }

  films.forEach((film, idx) => {
    const row = document.createElement('tr');
    row.className = 'row-hover';

    const rankCell = document.createElement('td');
    rankCell.className = 'px-4 py-2 text-sm font-bold text-brand-on-surface';
    rankCell.textContent = String(idx + 1) + '\u00B0';

    const titleCell = document.createElement('td');
    titleCell.className = 'px-4 py-2 text-sm text-brand-on-surface';
    titleCell.textContent = film.titolo || '---';

    const amountCell = document.createElement('td');
    amountCell.className = 'px-4 py-2 text-sm text-right font-medium text-brand-on-surface';
    amountCell.textContent = formatEuro(film.incasso);

    row.append(rankCell, titleCell, amountCell);
    tbody.appendChild(row);
  });
}

async function loadRevenueData() {
  const cinemaId = getSelectedCinemaId();
  const granularity = document.getElementById('revenue-granularity')?.value || 'mensile';
  const period = document.getElementById('top-films-period')?.value || 'mese';

  try {
    const [summary, trend, topFilms] = await Promise.all([
      API.getRevenueSummary(cinemaId),
      API.getRevenueTrend(cinemaId, granularity),
      API.getTopFilms(cinemaId, period)
    ]);

    document.getElementById('rev-week-curr').textContent = formatEuro(summary.incassoSettimanaCorrente);
    document.getElementById('rev-week-prev').textContent = formatEuro(summary.incassoSettimanaScorsa);
    renderDelta('rev-week-delta', summary.incassoSettimanaCorrente, summary.incassoSettimanaScorsa);
    document.getElementById('rev-month-curr').textContent = formatEuro(summary.incassoMeseCorrente);
    document.getElementById('rev-month-prev').textContent = formatEuro(summary.incassoMeseScorso);
    renderDelta('rev-month-delta', summary.incassoMeseCorrente, summary.incassoMeseScorso);
    document.getElementById('rev-year').textContent = formatEuro(summary.incassoAnno);

    renderTopFilms(topFilms);
    renderRevenueChart(trend);
  } catch (error) {
    console.error('Error loading revenue data:', error);
  }
}

async function loadRevenueSummaryAndTrend() {
  const cinemaId = getSelectedCinemaId();
  const granularity = document.getElementById('revenue-granularity')?.value || 'mensile';

  try {
    const [summary, trend] = await Promise.all([
      API.getRevenueSummary(cinemaId),
      API.getRevenueTrend(cinemaId, granularity)
    ]);

    document.getElementById('rev-week-curr').textContent = formatEuro(summary.incassoSettimanaCorrente);
    document.getElementById('rev-week-prev').textContent = formatEuro(summary.incassoSettimanaScorsa);
    renderDelta('rev-week-delta', summary.incassoSettimanaCorrente, summary.incassoSettimanaScorsa);
    document.getElementById('rev-month-curr').textContent = formatEuro(summary.incassoMeseCorrente);
    document.getElementById('rev-month-prev').textContent = formatEuro(summary.incassoMeseScorso);
    renderDelta('rev-month-delta', summary.incassoMeseCorrente, summary.incassoMeseScorso);
    document.getElementById('rev-year').textContent = formatEuro(summary.incassoAnno);

    renderRevenueChart(trend);
  } catch (error) {
    console.error('Error loading revenue summary/trend:', error);
  }
}

async function loadTopFilms() {
  const cinemaId = getSelectedCinemaId();
  const period = document.getElementById('top-films-period')?.value || 'mese';

  try {
    const topFilms = await API.getTopFilms(cinemaId, period);
    renderTopFilms(topFilms);
  } catch (error) {
    console.error('Error loading top films:', error);
  }
}

function bindRevenueListeners() {
  document.getElementById('revenue-cinema-filter')?.addEventListener('change', () => {
    loadRevenueData();
  });
  document.getElementById('revenue-granularity')?.addEventListener('change', () => {
    loadRevenueSummaryAndTrend();
  });
  document.getElementById('top-films-period')?.addEventListener('change', () => {
    loadTopFilms();
  });
  document.getElementById('chart-zoom-reset')?.addEventListener('click', () => {
    resetChartZoom();
  });
  document.getElementById('chart-export-png')?.addEventListener('click', () => {
    exportChartPng();
  });
  document.getElementById('chart-export-csv')?.addEventListener('click', () => {
    exportChartCsv();
  });

  const infoBtn = document.getElementById('chart-info-btn');
  const infoTooltip = document.getElementById('chart-info-tooltip');
  if (infoBtn && infoTooltip) {
    infoBtn.addEventListener('click', (e) => {
      e.stopPropagation();
      infoTooltip.classList.toggle('hidden');
    });
    document.addEventListener('click', () => {
      infoTooltip.classList.add('hidden');
    });
  }

  const helpBtn = document.getElementById('chart-help-btn');
  const helpPanel = document.getElementById('chart-help-panel');
  if (helpBtn && helpPanel) {
    helpBtn.addEventListener('click', (e) => {
      e.stopPropagation();
      helpPanel.classList.toggle('hidden');
    });
    document.addEventListener('click', (e) => {
      if (!helpPanel.contains(e.target) && e.target !== helpBtn) {
        helpPanel.classList.add('hidden');
      }
    });
  }
}
