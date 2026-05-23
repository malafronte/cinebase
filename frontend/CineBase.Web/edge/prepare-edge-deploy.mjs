import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { cp, mkdir, readFile, readdir, rm, writeFile } from 'node:fs/promises';

const SITE_NAME = 'CineBase';
const RUNTIME_CACHE_CONTROL = 'public, max-age=0, must-revalidate';
const PREVIEW_ROBOTS_TAG = 'noindex, nofollow';
const PREVIEW_ROBOTS_TXT = 'User-agent: *\nDisallow: /\n';
const PRERENDER_DIRECTORY_NAME = '_prerender';
const SITE_ORIGIN_META_NAME = 'x-cinebase-site-origin';
const FORCE_ROBOTS_META_NAME = 'x-cinebase-force-robots';
const DEFAULT_TIME_ZONE = 'Europe/Rome';
const ENFORCED_CONTENT_SECURITY_POLICY = [
  "default-src 'self'",
  "base-uri 'self'",
  "form-action 'self'",
  "frame-ancestors 'none'",
  "object-src 'none'",
  "script-src 'self'",
  "style-src 'self'",
  "style-src-attr 'none'",
  "font-src 'self' data:",
  "img-src 'self' data: blob: http: https:",
  "connect-src 'self' http: https:",
  "frame-src 'self' https://www.youtube-nocookie.com https://player.vimeo.com",
  "media-src 'self' http: https:",
  "manifest-src 'self'",
  "script-src-attr 'none'"
].join('; ');
const REPORT_ONLY_CONTENT_SECURITY_POLICY = ENFORCED_CONTENT_SECURITY_POLICY;
const PERMISSIONS_POLICY = 'geolocation=(self), camera=(self), microphone=(), payment=()';

const __filename = fileURLToPath(import.meta.url);
const edgeDirectory = path.dirname(__filename);
const frontendDirectory = path.dirname(edgeDirectory);
const webRootDirectory = path.join(frontendDirectory, 'wwwroot');
const runtimeConfigSourcePath = path.join(webRootDirectory, 'js', 'runtime-config.js');
const manifestPath = path.join(edgeDirectory, 'routes-manifest.json');

function printUsage(exitCode = 0) {
  console.log(`Usage:
  node frontend/CineBase.Web/edge/prepare-edge-deploy.mjs --provider <vercel|cloudflare> --topology <direct-backend|edge-rewrite> --environment <production|preview> --backend-origin <https://api.example.com> --frontend-origin <https://www.example.com> --output-dir <path>

Notes:
  - --backend-origin must be the backend origin without /api or /media.
  - --frontend-origin must be the canonical public frontend origin used for canonical URLs, robots.txt and sitemap.xml.
  - The script copies frontend/CineBase.Web/wwwroot into --output-dir.
  - In production it generates robots.txt, sitemap.xml and prerendered /film/{idSlug} and /cinema/{idSlug} pages.
  - In preview it emits robots.txt with Disallow: /, keeps preview noindex and still prerenders detail pages against the production canonical origin.
`);
  process.exit(exitCode);
}

function parseArguments(argv) {
  const options = {};

  for (let index = 0; index < argv.length; index += 1) {
    const token = argv[index];

    if (token === '--help' || token === '-h') {
      printUsage(0);
    }

    if (!token.startsWith('--')) {
      throw new Error(`Unexpected argument: ${token}`);
    }

    const key = token.slice(2);
    const value = argv[index + 1];
    if (!value || value.startsWith('--')) {
      throw new Error(`Missing value for --${key}`);
    }

    options[key] = value;
    index += 1;
  }

  return options;
}

function getRequiredOption(options, key) {
  const value = options[key];
  if (!value || !String(value).trim()) {
    throw new Error(`Missing required option --${key}`);
  }

  return String(value).trim();
}

function normalizeChoice(rawValue, key, acceptedValues) {
  const value = rawValue.trim().toLowerCase();
  if (!acceptedValues.includes(value)) {
    throw new Error(`Invalid value for --${key}: ${rawValue}. Expected one of: ${acceptedValues.join(', ')}`);
  }

  return value;
}

function normalizeOrigin(rawValue, key) {
  let parsed;

  try {
    parsed = new URL(rawValue);
  } catch {
    throw new Error(`Invalid --${key}: ${rawValue}`);
  }

  if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') {
    throw new Error(`Unsupported ${key} protocol: ${parsed.protocol}`);
  }

  return parsed.origin;
}

function buildRuntimeValues(topology, backendOrigin) {
  return {
    apiBaseUrl: topology === 'edge-rewrite' ? '/api' : `${backendOrigin}/api`,
    mediaBaseUrl: topology === 'edge-rewrite' ? '/media' : `${backendOrigin}/media`,
    deploymentMode: topology,
    defaultDirectApiBaseUrl: `${backendOrigin}/api`,
    defaultDirectMediaBaseUrl: `${backendOrigin}/media`
  };
}

function replaceOrThrow(source, pattern, replacement, label) {
  if (!pattern.test(source)) {
    throw new Error(`Unable to rewrite runtime-config.js (${label})`);
  }

  return source.replace(pattern, replacement);
}

function renderRuntimeConfig(source, runtimeValues) {
  let output = source;

  output = replaceOrThrow(output, /^  apiBaseUrl: '.*',$/m, `  apiBaseUrl: '${runtimeValues.apiBaseUrl}',`, 'apiBaseUrl');
  output = replaceOrThrow(output, /^  mediaBaseUrl: '.*',$/m, `  mediaBaseUrl: '${runtimeValues.mediaBaseUrl}',`, 'mediaBaseUrl');
  output = replaceOrThrow(output, /^  deploymentMode: '.*'$/m, `  deploymentMode: '${runtimeValues.deploymentMode}'`, 'deploymentMode');
  output = replaceOrThrow(output, /^  var DEFAULT_DIRECT_API_BASE_URL = '.*';$/m, `  var DEFAULT_DIRECT_API_BASE_URL = '${runtimeValues.defaultDirectApiBaseUrl}';`, 'DEFAULT_DIRECT_API_BASE_URL');
  output = replaceOrThrow(output, /^  var DEFAULT_DIRECT_MEDIA_BASE_URL = '.*';$/m, `  var DEFAULT_DIRECT_MEDIA_BASE_URL = '${runtimeValues.defaultDirectMediaBaseUrl}';`, 'DEFAULT_DIRECT_MEDIA_BASE_URL');

  return output;
}

function escapeRegExp(value) {
  return String(value).replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}

function escapeHtml(value) {
  return String(value ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function normalizeText(value) {
  return String(value ?? '').replace(/\s+/g, ' ').trim();
}

function truncateText(value, maxLength) {
  const normalized = normalizeText(value);
  if (!normalized || normalized.length <= maxLength) {
    return normalized;
  }

  return `${normalized.slice(0, Math.max(0, maxLength - 3)).trimEnd()}...`;
}

function slugify(value) {
  const normalized = String(value ?? '')
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '');

  return normalized || 'dettaglio';
}

function normalizeCollection(data) {
  if (Array.isArray(data)) {
    return data;
  }

  if (Array.isArray(data?.items)) {
    return data.items;
  }

  if (Array.isArray(data?.$values)) {
    return data.$values;
  }

  return [];
}

function toAbsoluteUrl(value, origin) {
  if (!value) {
    return '';
  }

  try {
    return new URL(value, origin).toString();
  } catch {
    return value;
  }
}

function buildCanonicalUrl(frontendOrigin, canonicalPath) {
  return toAbsoluteUrl(canonicalPath, frontendOrigin);
}

function buildMediaUrl(backendOrigin, mediaPath) {
  return toAbsoluteUrl(mediaPath, backendOrigin);
}

function formatDateOnly(dateValue) {
  if (!dateValue) {
    return '';
  }

  const parsed = new Date(`${dateValue}T00:00:00Z`);
  if (Number.isNaN(parsed.getTime())) {
    return String(dateValue);
  }

  return new Intl.DateTimeFormat('it-IT', {
    day: '2-digit',
    month: 'long',
    year: 'numeric',
    timeZone: 'UTC'
  }).format(parsed);
}

function formatDateTime(dateValue) {
  if (!dateValue) {
    return '';
  }

  var str = String(dateValue).trim();
  var parsed = /^\d{4}-\d{2}-\d{2}(T\d{2}:\d{2}(:\d{2})?)?$/.test(str)
    ? new Date(str + 'Z')
    : new Date(str);

  if (Number.isNaN(parsed.getTime())) {
    return String(dateValue);
  }

  return new Intl.DateTimeFormat('it-IT', {
    day: '2-digit',
    month: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    timeZone: DEFAULT_TIME_ZONE
  }).format(parsed);
}

function getCurrentSiteDate() {
  const parts = new Intl.DateTimeFormat('en-CA', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    timeZone: DEFAULT_TIME_ZONE
  }).formatToParts(new Date());

  const lookup = Object.fromEntries(parts.filter((part) => part.type !== 'literal').map((part) => [part.type, part.value]));
  return `${lookup.year}-${lookup.month}-${lookup.day}`;
}

function upsertTitle(source, title) {
  const replacement = `  <title>${escapeHtml(title)}</title>`;
  if (/<title>[\s\S]*?<\/title>/i.test(source)) {
    return source.replace(/<title>[\s\S]*?<\/title>/i, replacement);
  }

  return source.replace(/<\/head>/i, `${replacement}\n</head>`);
}

function upsertMeta(source, attributeName, attributeValue, content) {
  const replacement = `  <meta ${attributeName}="${attributeValue}" content="${escapeHtml(content)}">`;
  const pattern = new RegExp(`<meta[^>]*${attributeName}="${escapeRegExp(attributeValue)}"[^>]*>`, 'i');
  if (pattern.test(source)) {
    return source.replace(pattern, replacement);
  }

  return source.replace(/<\/head>/i, `${replacement}\n</head>`);
}

function removeMeta(source, attributeName, attributeValue) {
  const pattern = new RegExp(`\r?\n?[ \t]*<meta[^>]*${attributeName}="${escapeRegExp(attributeValue)}"[^>]*>`, 'ig');
  return source.replace(pattern, '');
}

function upsertLink(source, relValue, href) {
  const replacement = `  <link rel="${relValue}" href="${escapeHtml(href)}">`;
  const pattern = new RegExp(`<link[^>]*rel="${escapeRegExp(relValue)}"[^>]*>`, 'i');
  if (pattern.test(source)) {
    return source.replace(pattern, replacement);
  }

  return source.replace(/<\/head>/i, `${replacement}\n</head>`);
}

function getMetaContent(source, attributeName, attributeValue) {
  const match = source.match(new RegExp(`<meta[^>]*${attributeName}="${escapeRegExp(attributeValue)}"[^>]*content="([^"]*)"[^>]*>`, 'i'));
  return match ? match[1] : '';
}

function getLinkHref(source, relValue) {
  const match = source.match(new RegExp(`<link[^>]*rel="${escapeRegExp(relValue)}"[^>]*href="([^"]*)"[^>]*>`, 'i'));
  return match ? match[1] : '';
}

function readStructuredData(source) {
  const match = source.match(/<script id="seo-structured-data" type="application\/ld\+json">\s*([\s\S]*?)\s*<\/script>/i);
  if (!match) {
    return null;
  }

  try {
    return JSON.parse(match[1]);
  } catch {
    return null;
  }
}

function upsertStructuredData(source, data) {
  const replacement = `  <script id="seo-structured-data" type="application/ld+json">\n    ${JSON.stringify(data)}\n  </script>`;
  if (/<script id="seo-structured-data" type="application\/ld\+json">[\s\S]*?<\/script>/i.test(source)) {
    return source.replace(/<script id="seo-structured-data" type="application\/ld\+json">[\s\S]*?<\/script>/i, replacement);
  }

  return source.replace(/<\/head>/i, `${replacement}\n</head>`);
}

function rewriteStructuredDataUrls(value, frontendOrigin, currentKey = '') {
  if (Array.isArray(value)) {
    return value.map((item) => rewriteStructuredDataUrls(item, frontendOrigin, currentKey));
  }

  if (value && typeof value === 'object') {
    const result = {};
    for (const [key, child] of Object.entries(value)) {
      result[key] = rewriteStructuredDataUrls(child, frontendOrigin, key);
    }
    return result;
  }

  if (typeof value === 'string' && ['url', '@id', 'image', 'contentUrl'].includes(currentKey)) {
    return toAbsoluteUrl(value, frontendOrigin);
  }

  return value;
}

function ensureHeadDeployDirectives(source, frontendOrigin, forceRobots) {
  let output = source;
  output = upsertMeta(output, 'name', SITE_ORIGIN_META_NAME, frontendOrigin);

  if (forceRobots) {
    output = upsertMeta(output, 'name', FORCE_ROBOTS_META_NAME, forceRobots);
    output = upsertMeta(output, 'name', 'robots', forceRobots);
  } else {
    output = removeMeta(output, 'name', FORCE_ROBOTS_META_NAME);
  }

  const canonicalHref = getLinkHref(output, 'canonical');
  if (canonicalHref) {
    output = upsertLink(output, 'canonical', toAbsoluteUrl(canonicalHref, frontendOrigin));
  }

  const ogUrl = getMetaContent(output, 'property', 'og:url');
  if (ogUrl) {
    output = upsertMeta(output, 'property', 'og:url', toAbsoluteUrl(ogUrl, frontendOrigin));
  }

  const ogImage = getMetaContent(output, 'property', 'og:image');
  if (ogImage) {
    output = upsertMeta(output, 'property', 'og:image', toAbsoluteUrl(ogImage, frontendOrigin));
  }

  const twitterImage = getMetaContent(output, 'name', 'twitter:image');
  if (twitterImage) {
    output = upsertMeta(output, 'name', 'twitter:image', toAbsoluteUrl(twitterImage, frontendOrigin));
  }

  const structuredData = readStructuredData(output);
  if (structuredData) {
    output = upsertStructuredData(output, rewriteStructuredDataUrls(structuredData, frontendOrigin));
  }

  return output;
}

function applySeoMetadata(source, metadata, frontendOrigin, forceRobots) {
  const canonicalUrl = buildCanonicalUrl(frontendOrigin, metadata.canonicalPath);
  const imageUrl = metadata.imageUrl || '';
  const robots = forceRobots || metadata.robots || 'index,follow';

  let output = ensureHeadDeployDirectives(source, frontendOrigin, forceRobots);
  output = upsertTitle(output, metadata.title);
  output = upsertMeta(output, 'name', 'description', metadata.description);
  output = upsertMeta(output, 'name', 'robots', robots);
  output = upsertLink(output, 'canonical', canonicalUrl);
  output = upsertMeta(output, 'property', 'og:type', metadata.ogType || 'website');
  output = upsertMeta(output, 'property', 'og:title', metadata.ogTitle || metadata.title);
  output = upsertMeta(output, 'property', 'og:description', metadata.ogDescription || metadata.description);
  output = upsertMeta(output, 'property', 'og:url', canonicalUrl);
  output = upsertMeta(output, 'property', 'og:site_name', SITE_NAME);
  output = upsertMeta(output, 'property', 'og:locale', 'it_IT');
  output = upsertMeta(output, 'name', 'twitter:card', imageUrl ? 'summary_large_image' : 'summary');
  output = upsertMeta(output, 'name', 'twitter:title', metadata.twitterTitle || metadata.title);
  output = upsertMeta(output, 'name', 'twitter:description', metadata.twitterDescription || metadata.description);

  if (imageUrl) {
    output = upsertMeta(output, 'property', 'og:image', imageUrl);
    output = upsertMeta(output, 'name', 'twitter:image', imageUrl);
  } else {
    output = removeMeta(output, 'property', 'og:image');
    output = removeMeta(output, 'name', 'twitter:image');
  }

  if (metadata.structuredData) {
    output = upsertStructuredData(output, metadata.structuredData);
  }

  return output;
}

function replaceSeoPreface(source, prefaceHtml) {
  if (!source.includes('<!-- SEO_PREFACE -->')) {
    throw new Error('Unable to inject SEO preface into template');
  }

  return source.replace('<!-- SEO_PREFACE -->', prefaceHtml);
}

async function fetchJson(url, label) {
  let response;

  try {
    response = await fetch(url, {
      headers: {
        Accept: 'application/json'
      }
    });
  } catch (error) {
    throw new Error(`Unable to fetch ${label}: ${error.message}`);
  }

  if (!response.ok) {
    throw new Error(`Unable to fetch ${label}: ${response.status} ${response.statusText}`);
  }

  const contentType = response.headers.get('content-type') || '';
  if (!contentType.includes('application/json')) {
    throw new Error(`Unexpected content-type for ${label}: ${contentType || 'missing content-type'}`);
  }

  return response.json();
}

async function getPublicFilmCards(backendOrigin) {
  const items = [];
  let page = 1;

  while (true) {
    const url = new URL('/api/programmazione/films', backendOrigin);
    url.searchParams.set('tab', 'tutti');
    url.searchParams.set('page', String(page));
    url.searchParams.set('pageSize', '100');

    const response = await fetchJson(url, `public film page ${page}`);
    items.push(...normalizeCollection(response));

    if (!response?.hasNextPage || page >= Number(response?.totalPages || page)) {
      break;
    }

    page += 1;
  }

  const uniqueById = new Map();
  for (const item of items) {
    if (item?.id != null && !uniqueById.has(Number(item.id))) {
      uniqueById.set(Number(item.id), item);
    }
  }

  return [...uniqueById.values()];
}

async function getFilmDetail(backendOrigin, filmId) {
  return fetchJson(new URL(`/api/films/${encodeURIComponent(filmId)}/scheda`, backendOrigin), `film detail ${filmId}`);
}

async function getCinemaCards(backendOrigin) {
  const response = await fetchJson(new URL('/api/my-cinemas', backendOrigin), 'cinema list');
  return normalizeCollection(response);
}

async function getCinemaSchedule(backendOrigin, cinemaId, date) {
  const url = new URL(`/api/my-cinemas/${encodeURIComponent(cinemaId)}/schedule`, backendOrigin);
  url.searchParams.set('date', date);
  return fetchJson(url, `cinema schedule ${cinemaId}`);
}

function buildFilmCanonicalPath(film) {
  return `/film/${encodeURIComponent(film.id)}-${slugify(film.titolo)}`;
}

function buildCinemaCanonicalPath(cinema) {
  return `/cinema/${encodeURIComponent(cinema.id)}-${slugify(cinema.nome)}`;
}

function buildFilmDescription(film) {
  const categoryLabel = (film.categorie || []).map((category) => category?.nome).filter(Boolean).slice(0, 3).join(', ');
  const directorLabel = [film.registaNome, film.registaCognome].filter(Boolean).join(' ').trim();
  const summaryParts = [];

  if (categoryLabel) summaryParts.push(categoryLabel);
  if (film.durata) summaryParts.push(`${film.durata} min`);
  if (directorLabel) summaryParts.push(`regia di ${directorLabel}`);

  if (film.descrizioneLunga) {
    return truncateText(film.descrizioneLunga, 155);
  }

  if (summaryParts.length) {
    return `Scopri ${film.titolo} su CineBase: ${summaryParts.join(' · ')}.`;
  }

  return `Consulta trama, cast e spettacoli di ${film.titolo} su CineBase.`;
}

function buildCinemaDescription(cinema, scheduleData) {
  const detailParts = [cinema.citta, cinema.indirizzo].filter(Boolean);
  const filmsCount = Array.isArray(scheduleData?.films) ? scheduleData.films.length : 0;

  if (filmsCount > 0) {
    return `Scopri ${filmsCount} film in programmazione al ${cinema.nome}${detailParts.length ? ` a ${detailParts.join(', ')}` : ''} con la rete CineBase.`;
  }

  if (detailParts.length) {
    return `Scopri orari, sale e programmazione di ${cinema.nome} a ${detailParts.join(', ')} con la rete CineBase.`;
  }

  return `Consulta programmazione, sale e servizi del cinema ${cinema.nome} su CineBase.`;
}

function buildFilmStructuredData(film, canonicalPath, frontendOrigin, backendOrigin, description) {
  const directorName = [film.registaNome, film.registaCognome].filter(Boolean).join(' ').trim();
  const genres = (film.categorie || []).map((category) => category?.nome).filter(Boolean);
  const imageUrl = film.copertinaPath ? buildMediaUrl(backendOrigin, film.copertinaPath) : undefined;

  return {
    '@context': 'https://schema.org',
    '@type': 'Movie',
    name: film.titolo,
    description,
    url: buildCanonicalUrl(frontendOrigin, canonicalPath),
    image: imageUrl,
    duration: film.durata ? `PT${film.durata}M` : undefined,
    datePublished: film.dataRilascio || undefined,
    director: directorName ? {
      '@type': 'Person',
      name: directorName
    } : undefined,
    genre: genres.length ? genres : undefined
  };
}

function buildCinemaStructuredData(cinema, canonicalPath, frontendOrigin, description) {
  return {
    '@context': 'https://schema.org',
    '@type': 'MovieTheater',
    name: cinema.nome,
    description,
    url: buildCanonicalUrl(frontendOrigin, canonicalPath),
    address: {
      '@type': 'PostalAddress',
      streetAddress: cinema.indirizzo || undefined,
      addressLocality: cinema.citta || undefined,
      addressCountry: 'IT'
    }
  };
}

function countShowsByDay(day) {
  return (day?.gruppiPerTipoSala || []).reduce((total, group) => total + (group?.shows?.length || 0), 0);
}

function buildFilmPrefaceHtml(film, description) {
  const directorName = [film.registaNome, film.registaCognome].filter(Boolean).join(' ').trim();
  const categoryChips = (film.categorie || [])
    .map((category) => category?.nome)
    .filter(Boolean)
    .map((name) => `<span class="inline-block rounded-full bg-brand-surface-container px-2 py-0.5 text-xs text-brand-on-surface">${escapeHtml(name)}</span>`)
    .join('');
  const showDays = Array.isArray(film.showCalendar) ? film.showCalendar : [];
  const showSummary = showDays.length
    ? `Spettacoli disponibili su ${showDays.length} giornate, dalla ${formatDateOnly(showDays[0]?.data)} alla ${formatDateOnly(showDays[showDays.length - 1]?.data)}.`
    : 'Programmazione in aggiornamento: la pagina resta idratata dal runtime per mostrare gli show più recenti.';
  const firstDayShows = showDays.slice(0, 3)
    .map((day) => `${formatDateOnly(day?.data)} (${countShowsByDay(day)} show)`)
    .filter(Boolean)
    .join(' · ');

  return `
    <section id="seo-film-preface" class="card-elevated mb-6 p-6">
      <p class="mb-2 text-xs uppercase tracking-[0.24em] text-brand-on-surface-variant">Scheda film prerenderizzata</p>
      <h1 class="mb-3 text-2xl font-bold text-brand-on-surface md:text-3xl">${escapeHtml(film.titolo)}</h1>
      <p class="max-w-3xl text-sm leading-relaxed text-brand-on-surface-variant md:text-base">${escapeHtml(description)}</p>
      <div class="mt-4 flex flex-wrap gap-3 text-sm text-brand-on-surface-variant">
        ${film.durata ? `<span><i class="fa-regular fa-clock mr-1"></i>${escapeHtml(film.durata)} min</span>` : ''}
        ${film.dataRilascio ? `<span><i class="fa-regular fa-calendar mr-1"></i>Uscita: ${escapeHtml(formatDateOnly(film.dataRilascio))}</span>` : ''}
        ${directorName ? `<span><i class="fa-solid fa-video mr-1"></i>${escapeHtml(directorName)}</span>` : ''}
      </div>
      ${categoryChips ? `<div class="mt-4 flex flex-wrap gap-2">${categoryChips}</div>` : ''}
      <p class="mt-4 text-sm leading-relaxed text-brand-on-surface-variant">${escapeHtml(showSummary)}</p>
      ${firstDayShows ? `<p class="mt-2 text-xs text-brand-on-surface-variant">Prime date disponibili: ${escapeHtml(firstDayShows)}</p>` : ''}
    </section>`;
}

function buildCinemaPrefaceHtml(cinema, scheduleData, description, cinemaCard) {
  const tipologie = (cinemaCard?.tipologieSalePresenti || [])
    .filter(Boolean)
    .map((name) => `<span class="inline-block rounded-full bg-brand-surface-container px-2 py-0.5 text-xs text-brand-on-surface">${escapeHtml(name)}</span>`)
    .join('');
  const films = Array.isArray(scheduleData?.films) ? scheduleData.films : [];
  const highlights = films.slice(0, 5).map((film) => film?.titolo).filter(Boolean).join(' · ');

  return `
    <section id="seo-cinema-preface" class="card-elevated mb-6 p-6">
      <p class="mb-2 text-xs uppercase tracking-[0.24em] text-brand-on-surface-variant">Dettaglio cinema prerenderizzato</p>
      <h1 class="mb-3 text-2xl font-bold text-brand-on-surface md:text-3xl">${escapeHtml(cinema.nome)}</h1>
      <p class="text-sm text-brand-on-surface-variant"><i class="fa-solid fa-location-dot mr-1"></i>${escapeHtml([cinema.citta, cinema.indirizzo].filter(Boolean).join(' - '))}</p>
      <p class="mt-4 max-w-3xl text-sm leading-relaxed text-brand-on-surface-variant md:text-base">${escapeHtml(description)}</p>
      ${tipologie ? `<div class="mt-4 flex flex-wrap gap-2">${tipologie}</div>` : ''}
      ${highlights ? `<p class="mt-4 text-sm leading-relaxed text-brand-on-surface-variant">Film in evidenza per la giornata: ${escapeHtml(highlights)}</p>` : ''}
    </section>`;
}

function buildProductionRobotsTxt(frontendOrigin) {
  return [
    'User-agent: *',
    'Allow: /',
    'Disallow: /api/',
    `Disallow: /${PRERENDER_DIRECTORY_NAME}/`,
    `Sitemap: ${frontendOrigin}/sitemap.xml`,
    ''
  ].join('\n');
}

function encodeXml(value) {
  return String(value ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&apos;');
}

function buildSitemapXml(frontendOrigin, manifest, prerenderRoutes) {
  const staticPaths = (manifest.pages || [])
    .filter((page) => page.indexable && typeof page.canonicalPath === 'string' && !page.canonicalPath.includes('/:'))
    .map((page) => page.canonicalPath);

  const orderedPaths = [...new Set([...staticPaths, ...prerenderRoutes.map((route) => route.canonicalPath)])];
  const entries = orderedPaths
    .map((canonicalPath) => `  <url>\n    <loc>${encodeXml(buildCanonicalUrl(frontendOrigin, canonicalPath))}</loc>\n  </url>`)
    .join('\n');

  return `<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n${entries}\n</urlset>\n`;
}

async function generatePrerenderedDetails(outputDirectory, frontendOrigin, backendOrigin, environment) {
  const forceRobots = environment === 'preview' ? PREVIEW_ROBOTS_TAG : '';
  const filmTemplate = await readFile(path.join(outputDirectory, 'scheda-film.html'), 'utf8');
  const cinemaTemplate = await readFile(path.join(outputDirectory, 'my-cinemas.html'), 'utf8');
  const filmCards = await getPublicFilmCards(backendOrigin);
  const cinemaCards = await getCinemaCards(backendOrigin);
  const cinemaLookup = new Map(cinemaCards.filter((cinema) => cinema?.id != null).map((cinema) => [Number(cinema.id), cinema]));
  const today = getCurrentSiteDate();
  const routes = [];

  for (const filmCard of filmCards) {
    const detail = await getFilmDetail(backendOrigin, filmCard.id);
    const canonicalPath = buildFilmCanonicalPath(detail);
    const slugSegment = canonicalPath.slice('/film/'.length);
    const destinationPath = `/${PRERENDER_DIRECTORY_NAME}/film/${slugSegment}.html`;
    const destinationFile = path.join(outputDirectory, PRERENDER_DIRECTORY_NAME, 'film', `${slugSegment}.html`);
    const description = buildFilmDescription(detail);
    const metadata = {
      title: `${detail.titolo} | Trama, orari e spettacoli | CineBase`,
      description,
      robots: 'index,follow',
      canonicalPath,
      ogType: 'video.movie',
      imageUrl: detail.copertinaPath ? buildMediaUrl(backendOrigin, detail.copertinaPath) : '',
      structuredData: buildFilmStructuredData(detail, canonicalPath, frontendOrigin, backendOrigin, description)
    };

    let html = applySeoMetadata(filmTemplate, metadata, frontendOrigin, forceRobots);
    html = replaceSeoPreface(html, buildFilmPrefaceHtml(detail, description));

    await mkdir(path.dirname(destinationFile), { recursive: true });
    await writeFile(destinationFile, html, 'utf8');

    routes.push({
      canonicalPath,
      destinationPath,
      kind: 'film',
      id: Number(detail.id),
      title: detail.titolo
    });
  }

  for (const cinemaCard of cinemaCards) {
    const scheduleData = await getCinemaSchedule(backendOrigin, cinemaCard.id, today);
    const cinema = scheduleData?.cinema;
    if (!cinema?.id) {
      throw new Error(`Cinema schedule ${cinemaCard.id} did not include a valid cinema payload`);
    }

    const canonicalPath = buildCinemaCanonicalPath(cinema);
    const slugSegment = canonicalPath.slice('/cinema/'.length);
    const destinationPath = `/${PRERENDER_DIRECTORY_NAME}/cinema/${slugSegment}.html`;
    const destinationFile = path.join(outputDirectory, PRERENDER_DIRECTORY_NAME, 'cinema', `${slugSegment}.html`);
    const description = buildCinemaDescription(cinema, scheduleData);
    const metadata = {
      title: `${cinema.nome} | Programmazione e sale | CineBase`,
      description,
      robots: 'index,follow',
      canonicalPath,
      ogType: 'website',
      structuredData: buildCinemaStructuredData(cinema, canonicalPath, frontendOrigin, description)
    };

    let html = applySeoMetadata(cinemaTemplate, metadata, frontendOrigin, forceRobots);
    html = replaceSeoPreface(html, buildCinemaPrefaceHtml(cinema, scheduleData, description, cinemaLookup.get(Number(cinema.id))));

    await mkdir(path.dirname(destinationFile), { recursive: true });
    await writeFile(destinationFile, html, 'utf8');

    routes.push({
      canonicalPath,
      destinationPath,
      kind: 'cinema',
      id: Number(cinema.id),
      title: cinema.nome
    });
  }

  return routes;
}

function getRoutePatternsForPage(canonicalPath) {
  if (!canonicalPath.includes('/:')) {
    return [canonicalPath];
  }

  const basePath = canonicalPath.split('/:')[0];
  if (canonicalPath.endsWith('?')) {
    return [basePath, `${basePath}/*`];
  }

  return [`${basePath}/*`];
}

function buildCanonicalRewrites(manifest) {
  const rewrites = [];
  const seen = new Set();

  for (const page of manifest.pages || []) {
    if (!page.canonicalPath || !page.targetFile) {
      continue;
    }

    for (const source of getRoutePatternsForPage(page.canonicalPath)) {
      const key = `${source}=>/${page.targetFile}`;
      if (seen.has(key)) {
        continue;
      }

      rewrites.push({ source, destination: `/${page.targetFile}` });
      seen.add(key);
    }
  }

  return rewrites;
}

function toVercelSource(source) {
  return source.endsWith('/*') ? `${source.slice(0, -2)}/:path*` : source;
}

function buildSecurityHeaders(includePreviewRobots = false) {
  const headers = [
    {
      key: 'Content-Security-Policy',
      value: ENFORCED_CONTENT_SECURITY_POLICY
    },
    {
      key: 'Content-Security-Policy-Report-Only',
      value: REPORT_ONLY_CONTENT_SECURITY_POLICY
    },
    {
      key: 'X-Frame-Options',
      value: 'DENY'
    },
    {
      key: 'X-Content-Type-Options',
      value: 'nosniff'
    },
    {
      key: 'Referrer-Policy',
      value: 'strict-origin-when-cross-origin'
    },
    {
      key: 'Permissions-Policy',
      value: PERMISSIONS_POLICY
    }
  ];

  if (includePreviewRobots) {
    headers.push({
      key: 'X-Robots-Tag',
      value: PREVIEW_ROBOTS_TAG
    });
  }

  return headers;
}

function appendCloudflareHeaderBlock(lines, source, headers) {
  lines.push(source);
  for (const header of headers) {
    lines.push(`  ${header.key}: ${header.value}`);
  }
}

function buildVercelConfig(manifest, topology, environment, backendOrigin, prerenderRoutes) {
  const headers = [
    {
      source: '/(.*)',
      headers: buildSecurityHeaders(environment === 'preview')
    },
    {
      source: '/js/runtime-config.js',
      headers: [
        {
          key: 'Cache-Control',
          value: RUNTIME_CACHE_CONTROL
        }
      ]
    },
    {
      source: `/${PRERENDER_DIRECTORY_NAME}/(.*)`,
      headers: [
        {
          key: 'X-Robots-Tag',
          value: PREVIEW_ROBOTS_TAG
        }
      ]
    }
  ];

  const redirects = (manifest.legacyRedirects || []).map((entry) => ({
    source: entry.from,
    destination: entry.to,
    permanent: true
  }));

  const rewrites = [];
  if (topology === 'edge-rewrite') {
    for (const route of manifest.proxyRoutes || []) {
      const prefix = route.path.replace('/:path*', '');
      rewrites.push({
        source: route.path,
        destination: `${backendOrigin}${prefix}/:path*`
      });
    }
  }

  for (const route of prerenderRoutes) {
    rewrites.push({
      source: route.canonicalPath,
      destination: route.destinationPath
    });
  }

  for (const rewrite of buildCanonicalRewrites(manifest)) {
    rewrites.push({
      source: toVercelSource(rewrite.source),
      destination: rewrite.destination
    });
  }

  return {
    $schema: 'https://openapi.vercel.sh/vercel.json',
    headers,
    redirects,
    rewrites
  };
}

function buildCloudflareRedirects(manifest, topology, environment, backendOrigin, prerenderRoutes) {
  const lines = [
    '# Generated by prepare-edge-deploy.mjs',
    `# provider=cloudflare topology=${topology} environment=${environment}`
  ];

  if (topology === 'edge-rewrite') {
    lines.push('');
    for (const route of manifest.proxyRoutes || []) {
      const prefix = route.path.replace('/:path*', '');
      lines.push(`${route.path.replace('/:path*', '/*')} ${backendOrigin}${prefix}/:splat 200`);
    }
  }

  if ((manifest.legacyRedirects || []).length > 0) {
    lines.push('');
    for (const redirect of manifest.legacyRedirects) {
      lines.push(`${redirect.from} ${redirect.to} 301`);
    }
  }

  if (prerenderRoutes.length > 0) {
    lines.push('');
    for (const route of prerenderRoutes) {
      lines.push(`${route.canonicalPath} ${route.destinationPath} 200`);
    }
  }

  lines.push('');
  for (const rewrite of buildCanonicalRewrites(manifest)) {
    lines.push(`${rewrite.source} ${rewrite.destination} 200`);
  }

  return `${lines.join('\n')}\n`;
}

function buildCloudflareHeaders(environment) {
  const lines = [];
  appendCloudflareHeaderBlock(lines, '/*', buildSecurityHeaders(environment === 'preview'));
  lines.push('');
  appendCloudflareHeaderBlock(lines, '/js/runtime-config.js', [
    {
      key: 'Cache-Control',
      value: RUNTIME_CACHE_CONTROL
    }
  ]);
  lines.push('');
  appendCloudflareHeaderBlock(lines, `/${PRERENDER_DIRECTORY_NAME}/*`, [
    {
      key: 'X-Robots-Tag',
      value: PREVIEW_ROBOTS_TAG
    }
  ]);

  return `${lines.join('\n')}\n`;
}

async function adjustCommittedPageTemplates(outputDirectory, manifest, frontendOrigin, environment) {
  const forceRobots = environment === 'preview' ? PREVIEW_ROBOTS_TAG : '';
  const targetFiles = [...new Set((manifest.pages || []).map((page) => page.targetFile).filter(Boolean))];

  for (const targetFile of targetFiles) {
    const absolutePath = path.join(outputDirectory, targetFile);
    const source = await readFile(absolutePath, 'utf8');
    const adjusted = ensureHeadDeployDirectives(source, frontendOrigin, forceRobots);
    await writeFile(absolutePath, adjusted, 'utf8');
  }
}

async function writeSeoArtifacts(outputDirectory, frontendOrigin, manifest, prerenderRoutes, environment) {
  await writeFile(
    path.join(outputDirectory, 'robots.txt'),
    environment === 'preview' ? PREVIEW_ROBOTS_TXT : buildProductionRobotsTxt(frontendOrigin),
    'utf8'
  );

  if (environment === 'production') {
    await writeFile(path.join(outputDirectory, 'sitemap.xml'), buildSitemapXml(frontendOrigin, manifest, prerenderRoutes), 'utf8');
  }
}

async function main() {
  const options = parseArguments(process.argv.slice(2));
  const provider = normalizeChoice(getRequiredOption(options, 'provider'), 'provider', ['vercel', 'cloudflare']);
  const topology = normalizeChoice(getRequiredOption(options, 'topology'), 'topology', ['direct-backend', 'edge-rewrite']);
  const environment = normalizeChoice(getRequiredOption(options, 'environment'), 'environment', ['production', 'preview']);
  const backendOrigin = normalizeOrigin(getRequiredOption(options, 'backend-origin'), 'backend-origin');
  const frontendOrigin = normalizeOrigin(getRequiredOption(options, 'frontend-origin'), 'frontend-origin');
  const outputDirectory = path.resolve(getRequiredOption(options, 'output-dir'));

  const runtimeConfigSource = await readFile(runtimeConfigSourcePath, 'utf8');
  const manifest = JSON.parse(await readFile(manifestPath, 'utf8'));
  const runtimeValues = buildRuntimeValues(topology, backendOrigin);

  await rm(outputDirectory, { recursive: true, force: true });
  await mkdir(outputDirectory, { recursive: true });
  await cp(webRootDirectory, outputDirectory, { recursive: true });

  await writeFile(
    path.join(outputDirectory, 'js', 'runtime-config.js'),
    renderRuntimeConfig(runtimeConfigSource, runtimeValues),
    'utf8'
  );

  await adjustCommittedPageTemplates(outputDirectory, manifest, frontendOrigin, environment);

  const prerenderRoutes = await generatePrerenderedDetails(outputDirectory, frontendOrigin, backendOrigin, environment);
  await writeSeoArtifacts(outputDirectory, frontendOrigin, manifest, prerenderRoutes, environment);

  if (provider === 'vercel') {
    await writeFile(
      path.join(outputDirectory, 'vercel.json'),
      `${JSON.stringify(buildVercelConfig(manifest, topology, environment, backendOrigin, prerenderRoutes), null, 2)}\n`,
      'utf8'
    );
  } else {
    await writeFile(
      path.join(outputDirectory, '_redirects'),
      buildCloudflareRedirects(manifest, topology, environment, backendOrigin, prerenderRoutes),
      'utf8'
    );
    await writeFile(
      path.join(outputDirectory, '_headers'),
      buildCloudflareHeaders(environment),
      'utf8'
    );
  }

  await writeFile(
    path.join(outputDirectory, `${PRERENDER_DIRECTORY_NAME}-manifest.json`),
    `${JSON.stringify({ routes: prerenderRoutes }, null, 2)}\n`,
    'utf8'
  );

  console.log(`Prepared ${provider} ${topology} ${environment} deploy in ${outputDirectory} (prerendered ${prerenderRoutes.filter((route) => route.kind === 'film').length} film pages and ${prerenderRoutes.filter((route) => route.kind === 'cinema').length} cinema pages)`);
}

main().catch((error) => {
  console.error(error.message);
  process.exit(1);
});
