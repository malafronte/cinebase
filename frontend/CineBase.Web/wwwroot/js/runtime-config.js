window.CineBaseRuntimeConfig = window.CineBaseRuntimeConfig || {
  apiBaseUrl: 'http://localhost:5000/api',
  mediaBaseUrl: 'http://localhost:5000/media',
  showDisclaimer: 'false',
  deploymentMode: 'direct-backend'
};

(function (window) {
  'use strict';

  var DEFAULT_DIRECT_API_BASE_URL = 'http://localhost:5000/api';
  var DEFAULT_DIRECT_MEDIA_BASE_URL = 'http://localhost:5000/media';
  var raw = window.CineBaseRuntimeConfig || {};

  function hasText(value) {
    return typeof value === 'string' && value.trim().length > 0;
  }

  function isAbsoluteUrl(value) {
    return /^https?:\/\//i.test(value);
  }

  function isRelativeBaseUrl(value) {
    return hasText(value) && !isAbsoluteUrl(value);
  }

  function normalizeDeploymentMode(value) {
    var normalized = hasText(value) ? value.trim() : 'direct-backend';
    return normalized === 'edge-rewrite' ? 'edge-rewrite' : 'direct-backend';
  }

  function getDefaultApiBaseUrl(deploymentMode) {
    return deploymentMode === 'edge-rewrite' ? '/api' : DEFAULT_DIRECT_API_BASE_URL;
  }

  function getDefaultMediaBaseUrl(deploymentMode) {
    return deploymentMode === 'edge-rewrite' ? '/media' : DEFAULT_DIRECT_MEDIA_BASE_URL;
  }

  function normalizeBaseUrl(value, fallback) {
    var resolved = hasText(value) ? value.trim() : fallback;
    if (isAbsoluteUrl(resolved)) {
      return resolved.endsWith('/') ? resolved.slice(0, -1) : resolved;
    }

    if (!resolved.startsWith('/')) {
      resolved = '/' + resolved;
    }

    if (resolved.length > 1 && resolved.endsWith('/')) {
      resolved = resolved.slice(0, -1);
    }

    return resolved;
  }

  function joinBaseAndPath(baseUrl, path) {
    if (!hasText(path)) {
      return baseUrl;
    }

    var normalizedPath = String(path).trim();
    if (isAbsoluteUrl(normalizedPath)) {
      return normalizedPath;
    }

    if (!normalizedPath.startsWith('/')) {
      normalizedPath = '/' + normalizedPath;
    }

    return baseUrl + normalizedPath;
  }

  function buildMediaUrl(mediaBaseUrl, assetPath) {
    if (!hasText(assetPath)) {
      return assetPath;
    }

    var normalizedPath = assetPath.trim();
    if (isAbsoluteUrl(normalizedPath)) {
      return normalizedPath;
    }

    if (normalizedPath.startsWith('/media/')) {
      return joinBaseAndPath(mediaBaseUrl, normalizedPath.slice('/media'.length));
    }

    if (normalizedPath.startsWith('media/')) {
      return joinBaseAndPath(mediaBaseUrl, normalizedPath.slice('media'.length));
    }

    if (normalizedPath.startsWith('/')) {
      return normalizedPath;
    }

    if (!normalizedPath.includes('/')) {
      return joinBaseAndPath(mediaBaseUrl, normalizedPath);
    }

    return normalizedPath;
  }

  var deploymentMode = normalizeDeploymentMode(raw.deploymentMode);
  var apiBaseUrl = normalizeBaseUrl(raw.apiBaseUrl, getDefaultApiBaseUrl(deploymentMode));
  var mediaBaseUrl = normalizeBaseUrl(raw.mediaBaseUrl, getDefaultMediaBaseUrl(deploymentMode));

  if (
    deploymentMode !== 'edge-rewrite'
    && (isRelativeBaseUrl(apiBaseUrl) || isRelativeBaseUrl(mediaBaseUrl))
    && window.console?.warn
  ) {
    window.console.warn('[CineBaseRuntime] deploymentMode "direct-backend" richiede apiBaseUrl e mediaBaseUrl assolute. Usa "edge-rewrite" solo per topologie same-origin dichiarate.');
  }

  var runtime = {
    apiBaseUrl: apiBaseUrl,
    mediaBaseUrl: mediaBaseUrl,
    deploymentMode: deploymentMode,

    getApiBaseUrl: function () {
      return this.apiBaseUrl;
    },

    getMediaBaseUrl: function () {
      return this.mediaBaseUrl;
    },

    buildApiUrl: function (path) {
      return joinBaseAndPath(this.apiBaseUrl, path);
    },

    buildMediaUrl: function (assetPath) {
      return buildMediaUrl(this.mediaBaseUrl, assetPath);
    }
  };

  Object.keys(raw).forEach(function (key) {
    if (!(key in runtime)) {
      runtime[key] = raw[key];
    }
  });

  window.CineBaseRuntimeConfig = runtime;
  window.CineBaseRuntime = runtime;
})(window);
