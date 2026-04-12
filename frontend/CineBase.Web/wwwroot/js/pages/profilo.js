let profiloData = null;
let prenotazioni = [];
let projectionsCache = null;

document.addEventListener('DOMContentLoaded', async () => {
  if (!Auth?.isLoggedIn?.()) {
    window.location.replace('/login.html?redirect=' + encodeURIComponent(window.location.pathname + window.location.search));
    return;
  }

  await Promise.all([
    loadProfilo(),
    loadPrenotazioni()
  ]);

  setupProfiloForm();
  setupPrenotaForm();
  handlePrenotaParam();
  handleHashScroll();
});

async function loadProfilo() {
  try {
    profiloData = await API.getProfilo();
    fillProfiloForm();
  } catch (error) {
    handleApiError(error);
  }
}

function fillProfiloForm() {
  if (!profiloData) return;
  document.getElementById('profilo-email').value = profiloData.email || '';
  document.getElementById('profilo-nome').value = profiloData.nome || '';
  document.getElementById('profilo-cognome').value = profiloData.cognome || '';
  document.getElementById('profilo-telefono').value = profiloData.telefono || '';
}

function setupProfiloForm() {
  const form = document.getElementById('profilo-form');
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    const data = {
      nome: document.getElementById('profilo-nome').value.trim(),
      cognome: document.getElementById('profilo-cognome').value.trim(),
      telefono: document.getElementById('profilo-telefono').value.trim() || null
    };

    try {
      profiloData = await API.updateProfilo(data);
      fillProfiloForm();
      const user = Auth.getUser();
      if (user) {
        user.nome = profiloData.nome;
        user.cognome = profiloData.cognome;
        Auth.saveUser(user);
      }
      showToast('Profilo aggiornato con successo');
      if (typeof window.updateAuthUI === 'function') {
        window.updateAuthUI();
      }
      const savedEl = document.getElementById('profilo-saved');
      if (savedEl) {
        savedEl.classList.remove('hidden');
        setTimeout(() => savedEl.classList.add('hidden'), 2000);
      }
    } catch (error) {
      handleApiError(error);
    }
  });
}

async function loadPrenotazioni() {
  try {
    const data = await API.getPrenotazioni();
    prenotazioni = normalizeCollection(data);
    renderPrenotazioni();
  } catch (error) {
    handleApiError(error);
    const container = document.getElementById('prenotazioni-list');
    if (container) {
      container.innerHTML = `
        <div class="text-center py-8 text-brand-error">
          <i class="fa-solid fa-circle-exclamation text-3xl mb-3"></i>
          <p>Errore nel caricamento delle prenotazioni</p>
        </div>`;
    }
  }
}

function normalizeCollection(data) {
  if (Array.isArray(data)) return data;
  if (Array.isArray(data?.$values)) return data.$values;
  if (Array.isArray(data?.items)) return data.items;
  return [];
}

function renderPrenotazioni() {
  const container = document.getElementById('prenotazioni-list');
  if (!container) return;

  if (!prenotazioni.length) {
    container.innerHTML = `
      <div class="text-center py-8 text-brand-on-surface-variant">
        <i class="fa-solid fa-ticket text-4xl mb-3 opacity-40"></i>
        <p class="font-medium">Nessuna prenotazione</p>
        <p class="text-sm mt-1">Le tue prenotazioni appariranno qui</p>
      </div>`;
    return;
  }

  container.innerHTML = prenotazioni.map(p => {
    const oraDisplay = formatTime(p.oraProiezione);
    return `
    <div class="border border-brand-outline-variant/20 rounded-xl p-4 mb-3 hover:bg-brand-surface-container-high/50 transition-colors">
      <div class="flex justify-between items-start">
        <div class="flex-1 min-w-0">
          <h3 class="font-semibold text-brand-on-surface truncate">${p.titoloFilm || 'Film'}</h3>
          <p class="text-sm text-brand-on-surface-variant mt-1">
            <i class="fa-solid fa-location-dot mr-1"></i>${p.nomeCinema || 'Cinema'}
          </p>
          <p class="text-sm text-brand-on-surface-variant mt-1">
            <i class="fa-regular fa-calendar mr-1"></i>${formatDate(p.dataProiezione)}${oraDisplay ? ' alle ' + oraDisplay : ''}
          </p>
          <div class="flex flex-wrap gap-4 mt-2 text-sm">
            <span class="text-brand-on-surface-variant">
              <i class="fa-solid fa-chair mr-1"></i>${p.numeroPosti} post${p.numeroPosti > 1 ? 'i' : 'o'}
            </span>
            ${p.note ? `<span class="text-brand-on-surface-variant"><i class="fa-solid fa-note-sticky mr-1"></i>${truncateText(p.note, 40)}</span>` : ''}
          </div>
          <p class="text-xs text-brand-on-surface-variant mt-2">
            Prenotato il ${formatDate(p.dataPrenotazione)}
          </p>
        </div>
        <button onclick="window.deletePrenotazione(${p.id})" class="text-brand-error hover:text-red-400 p-2 ml-2 flex-shrink-0" title="Annulla prenotazione">
          <i class="fa-solid fa-trash-can"></i>
        </button>
      </div>
    </div>`;
  }).join('');
}

async function deletePrenotazione(id) {
  if (!confirm('Sei sicuro di voler annullare questa prenotazione?')) return;
  try {
    await API.deletePrenotazione(id);
    showToast('Prenotazione annullata con successo');
    await loadPrenotazioni();
  } catch (error) {
    handleApiError(error);
  }
}

function setupPrenotaForm() {
  const form = document.getElementById('prenota-form');
  const closeBtn = document.getElementById('prenota-close');
  const cancelBtn = document.getElementById('prenota-cancel');
  const newBtn = document.getElementById('new-prenotazione-btn');
  const selectEl = document.getElementById('prenota-proiezione-select');

  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    const proiezioneId = parseInt(document.getElementById('prenota-proiezione-id').value);
    const posti = parseInt(document.getElementById('prenota-posti').value);
    const note = document.getElementById('prenota-note').value.trim();

    if (!proiezioneId) {
      const selectedId = selectEl?.value;
      if (!selectedId) {
        showToast('Seleziona una proiezione', 'warning');
        return;
      }
    }

    const finalProiezioneId = proiezioneId || parseInt(selectEl?.value);
    if (!finalProiezioneId) {
      showToast('Seleziona una proiezione', 'warning');
      return;
    }

    try {
      await API.createPrenotazione({
        proiezioneId: finalProiezioneId,
        numeroPosti: posti,
        note: note || null
      });
      showToast('Prenotazione creata con successo!');
      hidePrenotaSection();
      await loadPrenotazioni();
      if (window.location.search.includes('prenota=')) {
        window.history.replaceState({}, '', '/profilo.html');
      }
    } catch (error) {
      handleApiError(error);
    }
  });

  closeBtn.addEventListener('click', hidePrenotaSection);
  cancelBtn.addEventListener('click', hidePrenotaSection);
  newBtn.addEventListener('click', () => showPrenotaSectionManual());

  if (selectEl) {
    selectEl.addEventListener('change', () => {
      document.getElementById('prenota-proiezione-id').value = selectEl.value;
    });
  }
}

async function showPrenotaSectionManual() {
  const section = document.getElementById('prenota-section');
  const infoEl = document.getElementById('prenota-proiezione-info');
  const idEl = document.getElementById('prenota-proiezione-id');
  const selectContainer = document.getElementById('prenota-select-container');
  const selectEl = document.getElementById('prenota-proiezione-select');

  section.classList.remove('hidden');
  idEl.value = '';
  infoEl.textContent = 'Seleziona una proiezione dalla lista';
  selectContainer.classList.remove('hidden');

  if (!projectionsCache) {
    selectEl.innerHTML = '<option value="">Caricamento proiezioni...</option>';
    await loadProjectionsForSelect();
  } else {
    populateProjectionsSelect();
  }

  document.getElementById('prenota-posti').value = 1;
  document.getElementById('prenota-note').value = '';
  section.scrollIntoView({ behavior: 'smooth' });
}

function showPrenotaSectionDirect(proiezioneId, infoText) {
  const section = document.getElementById('prenota-section');
  const infoEl = document.getElementById('prenota-proiezione-info');
  const idEl = document.getElementById('prenota-proiezione-id');
  const selectContainer = document.getElementById('prenota-select-container');

  section.classList.remove('hidden');
  idEl.value = proiezioneId;
  infoEl.textContent = infoText;
  selectContainer.classList.add('hidden');

  document.getElementById('prenota-posti').value = 1;
  document.getElementById('prenota-note').value = '';
  section.scrollIntoView({ behavior: 'smooth' });
}

function hidePrenotaSection() {
  const section = document.getElementById('prenota-section');
  section.classList.add('hidden');
  document.getElementById('prenota-proiezione-id').value = '';
  document.getElementById('prenota-posti').value = 1;
  document.getElementById('prenota-note').value = '';
}

async function handlePrenotaParam() {
  const params = new URLSearchParams(window.location.search);
  const prenotaId = params.get('prenota');
  if (!prenotaId) return;

  const infoEl = document.getElementById('prenota-proiezione-info');
  showPrenotaSectionDirect(parseInt(prenotaId), 'Caricamento dettagli proiezione...');

  try {
    const proiezione = await API.getProiezione(prenotaId);
    if (!proiezione) {
      infoEl.textContent = 'Proiezione non trovata';
      return;
    }

    const [filmData, cinemaData] = await Promise.all([
      API.getFilm(proiezione.filmId),
      API.getCinema(proiezione.cinemaId)
    ]);

    const filmTitle = filmData?.titolo || 'Film';
    const cinemaName = cinemaData?.nome || 'Cinema';
    const cinemaCity = cinemaData?.citta || '';
    const dataStr = formatDate(proiezione.data);
    const oraStr = proiezione.ora || '';

    const info = `${filmTitle} - ${cinemaName}${cinemaCity ? ', ' + cinemaCity : ''} - ${dataStr}${oraStr ? ' alle ' + oraStr : ''}`;
    infoEl.textContent = info;
  } catch (error) {
    infoEl.textContent = 'Errore nel caricamento dei dettagli della proiezione';
    console.error('Error loading projection details:', error);
  }
}

async function loadProjectionsForSelect() {
  try {
    const [proiezioniData, filmsData, cinemasData] = await Promise.all([
      API.getProiezioni(),
      loadAllFilms(),
      API.getCinemas()
    ]);

    const proiezioni = normalizeCollection(proiezioniData);
    const films = Array.isArray(filmsData) ? filmsData : normalizeCollection(filmsData?.items ?? filmsData);
    const cinemas = normalizeCollection(cinemasData);

    projectionsCache = { proiezioni, films, cinemas };
    populateProjectionsSelect();
  } catch (error) {
    console.error('Error loading projections:', error);
    const selectEl = document.getElementById('prenota-proiezione-select');
    if (selectEl) selectEl.innerHTML = '<option value="">Errore caricamento</option>';
  }
}

function populateProjectionsSelect() {
  const selectEl = document.getElementById('prenota-proiezione-select');
  if (!selectEl || !projectionsCache) return;

  const { proiezioni, films, cinemas } = projectionsCache;
  const today = new Date();
  today.setHours(0, 0, 0, 0);

  const futureProiez = proiezioni
    .filter(p => {
      try {
        const d = new Date(p.data);
        d.setHours(0, 0, 0, 0);
        return d >= today;
      } catch { return false; }
    })
    .sort((a, b) => {
      const da = new Date(a.data);
      const db = new Date(b.data);
      return da - db;
    });

  if (!futureProiez.length) {
    selectEl.innerHTML = '<option value="">Nessuna proiezione disponibile</option>';
    return;
  }

  selectEl.innerHTML = '<option value="">Seleziona una proiezione...</option>' +
    futureProiez.map(p => {
      const film = films.find(f => Number(f.id) === Number(p.filmId));
      const cinema = cinemas.find(c => Number(c.id) === Number(p.cinemaId));
      const label = `${film?.titolo || 'Film'} - ${cinema?.nome || 'Cinema'} - ${formatDate(p.data)}${p.ora ? ' alle ' + p.ora : ''}`;
      return `<option value="${p.id}">${label}</option>`;
    }).join('');
}

async function loadAllFilms() {
  try {
    const firstPageResponse = await API.getFilms({ page: 1, pageSize: 100 });
    const firstPage = normalizePaged(firstPageResponse);
    const items = [...firstPage.items];
    for (let page = 2; page <= firstPage.totalPages; page++) {
      const pageResponse = await API.getFilms({ page, pageSize: 100 });
      const pageData = normalizePaged(pageResponse);
      items.push(...pageData.items);
    }
    return items;
  } catch (error) {
    console.error('Error loading films:', error);
    return [];
  }
}

function normalizePaged(data) {
  if (Array.isArray(data) || Array.isArray(data?.$values)) {
    const items = normalizeCollection(data);
    return { items, totalPages: 1 };
  }
  const items = normalizeCollection(data?.items ?? data?.Items ?? []);
  const totalPages = Number(data?.totalPages ?? data?.TotalPages ?? 1);
  return {
    items,
    totalPages: Number.isFinite(totalPages) && totalPages > 0 ? totalPages : 1
  };
}

function handleHashScroll() {
  if (window.location.hash === '#prenotazioni') {
    setTimeout(() => {
      const el = document.getElementById('prenotazioni');
      if (el) el.scrollIntoView({ behavior: 'smooth' });
    }, 300);
  }
}

window.deletePrenotazione = deletePrenotazione;
