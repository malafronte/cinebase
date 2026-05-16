window.CineBaseRuntimeConfig = window.CineBaseRuntimeConfig || {
  apiBaseUrl: '/api',
  mediaBaseUrl: '/media',
  deploymentMode: 'same-origin-proxy'
};

(function (window) {
  'use strict';

  var raw = window.CineBaseRuntimeConfig || {};

  function hasText(value) {
    return typeof value === 'string' && value.trim().length > 0;
  }

  function isAbsoluteUrl(value) {
    return /^https?:\/\//i.test(value);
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

  var runtime = {
    apiBaseUrl: normalizeBaseUrl(raw.apiBaseUrl, '/api'),
    mediaBaseUrl: normalizeBaseUrl(raw.mediaBaseUrl, '/media'),
    deploymentMode: hasText(raw.deploymentMode) ? raw.deploymentMode.trim() : 'same-origin-proxy',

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
