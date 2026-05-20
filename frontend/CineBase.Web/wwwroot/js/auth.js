const AUTH_API_BASE_URL = window.CineBaseRuntime?.getApiBaseUrl?.() || window.CineBaseRuntimeConfig?.apiBaseUrl || '';

function buildAuthApiUrl(endpoint) {
  if (window.CineBaseRuntime?.buildApiUrl) {
    return window.CineBaseRuntime.buildApiUrl(endpoint);
  }

  const normalizedBaseUrl = typeof AUTH_API_BASE_URL === 'string' ? AUTH_API_BASE_URL.trim().replace(/\/$/, '') : '';
  if (normalizedBaseUrl) {
    const normalizedEndpoint = endpoint.startsWith('/') ? endpoint : `/${endpoint}`;
    return `${normalizedBaseUrl}${normalizedEndpoint}`;
  }

  throw new Error('CineBaseRuntimeConfig.apiBaseUrl non disponibile');
}

const Auth = {
  STORAGE_KEYS: {
    ACCESS_TOKEN: 'cb_access_token',
    REFRESH_TOKEN: 'cb_refresh_token',
    USER: 'cb_user',
    DEVICE_ID: 'cb_device_id'
  },

  sanitizeRedirectPath(redirect) {
    if (!redirect || typeof redirect !== 'string') return null;
    const trimmed = redirect.trim();
    if (typeof Routes !== 'undefined' && Routes?.isValidInternalPath) {
      if (!Routes.isValidInternalPath(trimmed)) return null;
      return trimmed;
    }
    if (trimmed.indexOf('/') === 0 && trimmed.indexOf('//') !== 0) {
      try {
        if (/\.html$/i.test(new URL(trimmed, 'https://cinebase.local').pathname)) {
          return null;
        }
      } catch {
        return null;
      }
      return trimmed;
    }
    return null;
  },

  getAccessToken() {
    return localStorage.getItem(this.STORAGE_KEYS.ACCESS_TOKEN);
  },

  getRefreshToken() {
    return localStorage.getItem(this.STORAGE_KEYS.REFRESH_TOKEN);
  },

  getOrCreateDeviceId() {
    let deviceId = localStorage.getItem(this.STORAGE_KEYS.DEVICE_ID);
    if (deviceId) return deviceId;

    const hasLegacyRefreshToken = !!this.getRefreshToken();
    if (hasLegacyRefreshToken) {
      deviceId = 'web-default';
      localStorage.setItem(this.STORAGE_KEYS.DEVICE_ID, deviceId);
      return deviceId;
    }

    if (window.crypto?.randomUUID) {
      deviceId = window.crypto.randomUUID();
    } else {
      deviceId = `dev-${Date.now()}-${Math.random().toString(36).slice(2, 11)}`;
    }

    localStorage.setItem(this.STORAGE_KEYS.DEVICE_ID, deviceId);
    return deviceId;
  },

  saveTokens(accessToken, refreshToken) {
    localStorage.setItem(this.STORAGE_KEYS.ACCESS_TOKEN, accessToken);
    localStorage.setItem(this.STORAGE_KEYS.REFRESH_TOKEN, refreshToken);
  },

  saveUser(user) {
    localStorage.setItem(this.STORAGE_KEYS.USER, JSON.stringify(user));
  },

  clearAuth() {
    localStorage.removeItem(this.STORAGE_KEYS.ACCESS_TOKEN);
    localStorage.removeItem(this.STORAGE_KEYS.REFRESH_TOKEN);
    localStorage.removeItem(this.STORAGE_KEYS.USER);
  },

  getUser() {
    const userStr = localStorage.getItem(this.STORAGE_KEYS.USER);
    if (!userStr) return null;
    try {
      return JSON.parse(userStr);
    } catch {
      return null;
    }
  },

  isLoggedIn() {
    const token = this.getAccessToken();
    if (!token) return false;
    try {
      const payload = this.parseJwt(token);
      if (!payload) return false;
      const now = Math.ceil(Date.now() / 1000);
      return payload.exp > now;
    } catch {
      return false;
    }
  },

  getUserRole() {
    const user = this.getUser();
    if (user?.ruolo != null) return user.ruolo;

    const token = this.getAccessToken();
    const payload = token ? this.parseJwt(token) : null;
    return payload?.role || null;
  },

  normalizeRole(role) {
    if (role == null) return '';
    const value = String(role).trim().toLowerCase();
    if (value === '2' || value === 'admin') return 'admin';
    if (value === '1' || value === 'poweruser') return 'poweruser';
    if (value === '3' || value === 'cinemastaff') return 'cinemastaff';
    if (value === '0' || value === 'user') return 'user';
    return value;
  },

  getDefaultLandingPath() {
    const role = this.normalizeRole(this.getUserRole());
    if (typeof Routes !== 'undefined' && Routes) {
      return role === 'cinemastaff' || role === 'poweruser' || role === 'admin'
        ? Routes.getPath(Routes.NAMES.ADMIN)
        : Routes.getPath(Routes.NAMES.HOME);
    }
    return role === 'cinemastaff' || role === 'poweruser' || role === 'admin'
      ? '/admin'
      : '/';
  },

  parseJwt(token) {
    try {
      const base64Url = token.split('.')[1];
      if (!base64Url) return null;
      const base64 = base64Url.replace(/-/g, '+').replace(/_/g, '/');
      const jsonPayload = decodeURIComponent(
        atob(base64)
          .split('')
          .map(c => '%' + ('00' + c.charCodeAt(0).toString(16)).slice(-2))
          .join('')
      );
      return JSON.parse(jsonPayload);
    } catch {
      return null;
    }
  },

  async login(email, password) {
    try {
      const response = await fetch(buildAuthApiUrl('/auth/login'), {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email, password, deviceId: this.getOrCreateDeviceId() })
      });

        if (!response.ok) {
          let message = 'Credenziali non valide';
        if (response.status === 401 || response.status === 403) {
          const err = await response.json().catch(() => null);
          message = err?.message || message;
          const code = err?.code;
          throw { status: response.status, message, code };
        }
        throw { status: response.status, message };
      }

      const data = await response.json();
      this.saveTokens(data.accessToken, data.refreshToken);
      this.saveUser(data.user);
      return data;
    } catch (err) {
      if (err.status) throw err;
      throw { status: 500, message: 'Impossibile connettersi al server. Riprova piu tardi.' };
    }
  },

  async register(registerData) {
    try {
      const response = await fetch(buildAuthApiUrl('/auth/register'), {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ ...registerData, deviceId: this.getOrCreateDeviceId() })
      });

      if (!response.ok) {
        let message = 'Errore durante la registrazione';
        let errors;
        if (response.status === 409 || response.status === 400) {
          const err = await response.json().catch(() => null);
          message = err?.message || message;
          errors = err?.errors;
        }
        throw { status: response.status, message, errors };
      }

      return response.json();
    } catch (err) {
      if (err.status) throw err;
      throw { status: 500, message: 'Impossibile connettersi al server. Riprova piu tardi.' };
    }
  },

  async confirmEmailVerification(token) {
    const response = await fetch(buildAuthApiUrl('/auth/email-verification/confirm'), {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ token })
    });
    if (!response.ok) {
      const err = await response.json().catch(() => null);
      throw { status: response.status, message: err?.message || 'Token non valido o scaduto.' };
    }
    return response.json();
  },

  async resendEmailVerification(email) {
    const response = await fetch(buildAuthApiUrl('/auth/email-verification/resend'), {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email })
    });
    if (!response.ok) {
      const err = await response.json().catch(() => null);
      throw { status: response.status, message: err?.message || 'Errore durante l\'invio del link di verifica.' };
    }
    return response.json();
  },

  async refreshAccessToken() {
    try {
      const refreshToken = this.getRefreshToken();
      if (!refreshToken) {
        throw { status: 401, message: 'Nessun refresh token disponibile' };
      }

      const response = await fetch(buildAuthApiUrl('/auth/refresh'), {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken, deviceId: this.getOrCreateDeviceId() })
      });

      if (!response.ok) {
        this.clearAuth();
        throw { status: response.status, message: 'Sessione scaduta' };
      }

      const data = await response.json();
      this.saveTokens(data.accessToken, data.refreshToken);
      if (data.user) {
        this.saveUser(data.user);
      }
      return data;
    } catch (err) {
      if (err.status) throw err;
      throw { status: 500, message: 'Impossibile connettersi al server.' };
    }
  },

  async logout() {
    try {
      await fetch(buildAuthApiUrl('/auth/logout'), {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          refreshToken: this.getRefreshToken(),
          deviceId: this.getOrCreateDeviceId()
        })
      });
    } catch {
      // ignore network errors during logout
    } finally {
      this.clearAuth();
    }
  },

  redirectToLogin(redirectUrl) {
    const loginPath = (typeof Routes !== 'undefined' && Routes)
      ? Routes.getPath(Routes.NAMES.ACCEDI)
      : '/accedi';
    const url = new URL(loginPath, window.location.origin);
    if (redirectUrl) {
      url.searchParams.set('redirect', redirectUrl);
    }
    window.location.href = url.toString();
  },

  redirectAfterLogin() {
    const params = new URLSearchParams(window.location.search);
    const redirect = params.get('redirect');
    const safePath = this.sanitizeRedirectPath(redirect);
    if (safePath) {
      window.location.href = safePath;
    } else {
      window.location.href = this.getDefaultLandingPath();
    }
  },

  startExternalLogin(provider, redirect) {
    const safeRedirect = this.sanitizeRedirectPath(redirect) || '/';
    const queryRedirect = encodeURIComponent(safeRedirect);
    window.location.href = `${buildAuthApiUrl(`/auth/external/${provider}/start`)}?redirect=${queryRedirect}`;
  },

  async forgotPassword(email) {
    try {
      const response = await fetch(buildAuthApiUrl('/auth/forgot-password'), {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email })
      });
      const data = await response.json().catch(() => ({ message: "Se l'indirizzo è associato a un account, riceverai un link per reimpostare la password." }));
      return data;
    } catch {
      return { message: "Se l'indirizzo è associato a un account, riceverai un link per reimpostare la password." };
    }
  },

  async resetPassword(token, newPassword) {
    const response = await fetch(buildAuthApiUrl('/auth/reset-password'), {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ token, newPassword })
    });
    if (!response.ok) {
      const err = await response.json().catch(() => null);
      throw { status: response.status, message: err?.message || 'Token non valido o scaduto.' };
    }
    return response.json();
  },

  async changePassword(currentPassword, newPassword) {
    const token = this.getAccessToken();
    if (!token) throw { status: 401, message: 'Non autenticato' };

    const response = await fetch(buildAuthApiUrl('/auth/change-password'), {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${token}`
      },
      body: JSON.stringify({ currentPassword, newPassword })
    });
    if (!response.ok) {
      const err = await response.json().catch(() => null);
      if (response.status === 401) {
        throw { status: 401, message: 'Password attuale non valida' };
      }
      throw { status: response.status, message: err?.message || 'Errore durante il cambio password.' };
    }
    return response.json();
  },

  async requestSetPassword() {
    const token = this.getAccessToken();
    if (!token) throw { status: 401, message: 'Non autenticato' };

    const response = await fetch(buildAuthApiUrl('/auth/set-password/request'), {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${token}`
      }
    });
    if (!response.ok) {
      const err = await response.json().catch(() => null);
      throw { status: response.status, message: err?.message || 'Errore nella richiesta.' };
    }
    return response.json();
  },

  async getAccountSecurity() {
    try {
      const data = await apiFetch('/auth/security/me');
      return data;
    } catch {
      return null;
    }
  }
};

window.Auth = Auth;

if (typeof document !== 'undefined') {
  document.dispatchEvent(new Event('auth:ready'));
}
