// Configurazione base
const API_BASE_URL = 'http://localhost:5000';

// Helper function per fetch con error handling
async function apiFetch(endpoint, options = {}) {
  const defaultOptions = {
    headers: {
      'Content-Type': 'application/json'
    }
  };

  let response;

  try {
    response = await fetch(`${API_BASE_URL}${endpoint}`, {
      ...defaultOptions,
      ...options
    });
  } catch {
    throw {
      status: 0,
      message: 'Impossibile raggiungere il backend. Verifica che sia avviato su http://localhost:5000.'
    };
  }

  if (!response.ok) {
    const contentType = response.headers.get('content-type') || '';
    let message = 'Errore di rete';
    let errors;

    if (contentType.includes('application/json')) {
      const errorJson = await response.json().catch(() => null);
      if (errorJson) {
        message = errorJson.message || errorJson.title || message;
        errors = errorJson.errors;
      }
    } else {
      const errorText = await response.text().catch(() => '');
      if (errorText) {
        message = errorText;
      }
    }

    throw { status: response.status, message, errors };
  }

  if (response.status === 204) return null;

  const contentType = response.headers.get('content-type') || '';
  if (!contentType.includes('application/json')) {
    const bodyText = await response.text().catch(() => '');
    throw {
      status: 502,
      message: `Risposta non valida dal backend (${contentType || 'content-type assente'})`,
      details: bodyText.slice(0, 200)
    };
  }

  return response.json();
}

// API Object
const API = {
  // Registi
  getRegisti: () => apiFetch('/registi'),
  getRegista: (id) => apiFetch(`/registi/${id}`),
  createRegista: (data) => apiFetch('/registi', { 
    method: 'POST', 
    body: JSON.stringify(data) 
  }),
  updateRegista: (id, data) => apiFetch(`/registi/${id}`, { 
    method: 'PUT', 
    body: JSON.stringify(data) 
  }),
  deleteRegista: (id) => apiFetch(`/registi/${id}`, { method: 'DELETE' }),
  getFilmsByRegista: (id) => apiFetch(`/registi/${id}/films`),
  
  // Film
  getFilms: (params = {}) => {
    const query = new URLSearchParams();

    if (params.page != null) query.set('page', String(params.page));
    if (params.pageSize != null) query.set('pageSize', String(params.pageSize));
    if (params.search) query.set('search', String(params.search));

    const queryString = query.toString();
    return apiFetch(`/films${queryString ? `?${queryString}` : ''}`);
  },
  getFilm: (id) => apiFetch(`/films/${id}`),
  createFilm: (data) => apiFetch('/films', { 
    method: 'POST', 
    body: JSON.stringify(data) 
  }),
  updateFilm: (id, data) => apiFetch(`/films/${id}`, { 
    method: 'PUT', 
    body: JSON.stringify(data) 
  }),
deleteFilm: (id) => apiFetch(`/films/${id}`, { method: 'DELETE' }),

    uploadCover: async (file) => {
        const formData = new FormData();
        formData.append('file', file);
        
        const response = await fetch(`${API_BASE_URL}/media/covers`, {
            method: 'POST',
            body: formData
        });

        if (!response.ok) {
            const errorText = await response.text().catch(() => '');
            throw {
                status: response.status,
                message: errorText || 'Errore durante upload copertina'
            };
        }

        return response.json();
    },

    // Cinema
  getCinemas: () => apiFetch('/cinemas'),
  getCinema: (id) => apiFetch(`/cinemas/${id}`),
  createCinema: (data) => apiFetch('/cinemas', { 
    method: 'POST', 
    body: JSON.stringify(data) 
  }),
  updateCinema: (id, data) => apiFetch(`/cinemas/${id}`, { 
    method: 'PUT', 
    body: JSON.stringify(data) 
  }),
  deleteCinema: (id) => apiFetch(`/cinemas/${id}`, { method: 'DELETE' }),
  
  // Proiezioni
  getProiezioni: () => apiFetch('/proiezioni'),
  getProiezione: (id) => apiFetch(`/proiezioni/${id}`),
  createProiezione: (data) => apiFetch('/proiezioni', { 
    method: 'POST', 
    body: JSON.stringify(data) 
  }),
  updateProiezione: (id, data) => apiFetch(`/proiezioni/${id}`, { 
    method: 'PUT', 
    body: JSON.stringify(data) 
  }),
  deleteProiezione: (id) => apiFetch(`/proiezioni/${id}`, { method: 'DELETE' })
};
