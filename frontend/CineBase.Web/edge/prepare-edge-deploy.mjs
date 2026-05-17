import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { cp, mkdir, readFile, rm, writeFile } from 'node:fs/promises';

const RUNTIME_CACHE_CONTROL = 'public, max-age=0, must-revalidate';
const PREVIEW_ROBOTS_TAG = 'noindex, nofollow';
const PREVIEW_ROBOTS_TXT = 'User-agent: *\nDisallow: /\n';

const __filename = fileURLToPath(import.meta.url);
const edgeDirectory = path.dirname(__filename);
const frontendDirectory = path.dirname(edgeDirectory);
const webRootDirectory = path.join(frontendDirectory, 'wwwroot');
const runtimeConfigSourcePath = path.join(webRootDirectory, 'js', 'runtime-config.js');
const manifestPath = path.join(edgeDirectory, 'routes-manifest.json');

function printUsage(exitCode = 0) {
  console.log(`Usage:
  node frontend/CineBase.Web/edge/prepare-edge-deploy.mjs --provider <vercel|cloudflare> --topology <direct-backend|edge-rewrite> --environment <production|preview> --backend-origin <https://api.example.com> --output-dir <path>

Notes:
  - --backend-origin must be the backend origin without /api or /media.
  - The script copies frontend/CineBase.Web/wwwroot into --output-dir.
  - In preview it also emits robots.txt with Disallow: / and X-Robots-Tag headers.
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

function normalizeOrigin(rawValue) {
  let parsed;

  try {
    parsed = new URL(rawValue);
  } catch {
    throw new Error(`Invalid --backend-origin: ${rawValue}`);
  }

  if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') {
    throw new Error(`Unsupported backend origin protocol: ${parsed.protocol}`);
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

function buildVercelConfig(manifest, topology, environment, backendOrigin) {
  const headers = [
    {
      source: '/js/runtime-config.js',
      headers: [
        {
          key: 'Cache-Control',
          value: RUNTIME_CACHE_CONTROL
        }
      ]
    }
  ];

  if (environment === 'preview') {
    headers.unshift({
      source: '/(.*)',
      headers: [
        {
          key: 'X-Robots-Tag',
          value: PREVIEW_ROBOTS_TAG
        }
      ]
    });
  }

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

function buildCloudflareRedirects(manifest, topology, environment, backendOrigin) {
  const lines = [
    `# Generated by prepare-edge-deploy.mjs`,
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

  lines.push('');
  for (const rewrite of buildCanonicalRewrites(manifest)) {
    lines.push(`${rewrite.source} ${rewrite.destination} 200`);
  }

  return `${lines.join('\n')}\n`;
}

function buildCloudflareHeaders(environment) {
  const lines = [
    '/js/runtime-config.js',
    `  Cache-Control: ${RUNTIME_CACHE_CONTROL}`
  ];

  if (environment === 'preview') {
    lines.push('');
    lines.push('/*');
    lines.push(`  X-Robots-Tag: ${PREVIEW_ROBOTS_TAG}`);
  }

  return `${lines.join('\n')}\n`;
}

async function main() {
  const options = parseArguments(process.argv.slice(2));
  const provider = normalizeChoice(getRequiredOption(options, 'provider'), 'provider', ['vercel', 'cloudflare']);
  const topology = normalizeChoice(getRequiredOption(options, 'topology'), 'topology', ['direct-backend', 'edge-rewrite']);
  const environment = normalizeChoice(getRequiredOption(options, 'environment'), 'environment', ['production', 'preview']);
  const backendOrigin = normalizeOrigin(getRequiredOption(options, 'backend-origin'));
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

  if (provider === 'vercel') {
    await writeFile(
      path.join(outputDirectory, 'vercel.json'),
      `${JSON.stringify(buildVercelConfig(manifest, topology, environment, backendOrigin), null, 2)}\n`,
      'utf8'
    );
  } else {
    await writeFile(
      path.join(outputDirectory, '_redirects'),
      buildCloudflareRedirects(manifest, topology, environment, backendOrigin),
      'utf8'
    );
    await writeFile(
      path.join(outputDirectory, '_headers'),
      buildCloudflareHeaders(environment),
      'utf8'
    );
  }

  if (environment === 'preview') {
    await writeFile(path.join(outputDirectory, 'robots.txt'), PREVIEW_ROBOTS_TXT, 'utf8');
  }

  console.log(`Prepared ${provider} ${topology} ${environment} deploy in ${outputDirectory}`);
}

main().catch((error) => {
  console.error(error.message);
  process.exit(1);
});
