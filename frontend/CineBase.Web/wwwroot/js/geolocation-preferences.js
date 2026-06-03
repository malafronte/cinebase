// Preference + last known location cache (avoids getCurrentPosition warning on load).
(function () {
  const KEY = 'cb_geo_sort_enabled_until';
  const LOCATION_KEY = 'cb_geo_last_location';
  const TTL_MS = 7 * 24 * 60 * 60 * 1000;

  function getExpiresAt() {
    const raw = localStorage.getItem(KEY);
    const expiresAt = raw ? Number(raw) : 0;
    if (!Number.isFinite(expiresAt) || expiresAt <= Date.now()) {
      localStorage.removeItem(KEY);
      return 0;
    }
    return expiresAt;
  }

  function isEnabled() {
    return getExpiresAt() > Date.now();
  }

  function enable() {
    const expiresAt = Date.now() + TTL_MS;
    localStorage.setItem(KEY, String(expiresAt));
    return expiresAt;
  }

  function disable() {
    localStorage.removeItem(KEY);
    localStorage.removeItem(LOCATION_KEY);
  }

  function getLastLocation() {
    try {
      const raw = localStorage.getItem(LOCATION_KEY);
      if (!raw) return null;
      const parsed = JSON.parse(raw);
      if (typeof parsed.lat === 'number' && typeof parsed.lng === 'number') {
        return { lat: parsed.lat, lng: parsed.lng };
      }
    } catch {
      // ignore parse errors
    }
    return null;
  }

  function setLastLocation(lat, lng) {
    try {
      localStorage.setItem(LOCATION_KEY, JSON.stringify({ lat, lng }));
    } catch {
      // ignore storage errors
    }
  }

  function clearLastLocation() {
    localStorage.removeItem(LOCATION_KEY);
  }

  async function getPermissionState() {
    if (!navigator.permissions?.query) return null;
    try {
      const permission = await navigator.permissions.query({ name: 'geolocation' });
      return permission?.state || null;
    } catch {
      return null;
    }
  }

  async function shouldAutoRequest() {
    return isEnabled() && await getPermissionState() === 'granted';
  }

  window.CineBaseGeoPreference = {
    KEY,
    TTL_MS,
    enable,
    disable,
    isEnabled,
    getPermissionState,
    shouldAutoRequest,
    getLastLocation,
    setLastLocation,
    clearLastLocation
  };
})();
