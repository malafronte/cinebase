import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { cp, mkdir, readFile, rm, writeFile } from 'node:fs/promises';

const __filename = fileURLToPath(import.meta.url);
const rootDirectory = path.dirname(__filename);
const nodeModulesDirectory = path.join(rootDirectory, 'node_modules');
const webRootDirectory = path.join(rootDirectory, 'wwwroot');
const vendorDirectory = path.join(webRootDirectory, 'vendor');

async function resetDirectory(directoryPath) {
  await rm(directoryPath, { recursive: true, force: true });
  await mkdir(directoryPath, { recursive: true });
}

async function copyInter() {
  const sourceDirectory = path.join(nodeModulesDirectory, '@fontsource-variable', 'inter');
  const targetDirectory = path.join(vendorDirectory, 'inter');
  await resetDirectory(targetDirectory);

  let stylesheet = await readFile(path.join(sourceDirectory, 'index.css'), 'utf8');
  stylesheet = stylesheet.replace(/Inter Variable/g, 'Inter').replace(/InterVariable/g, 'Inter');

  await writeFile(path.join(targetDirectory, 'inter.css'), stylesheet);
  await cp(path.join(sourceDirectory, 'files'), path.join(targetDirectory, 'files'), { recursive: true });
}

async function copyFontAwesome() {
  const sourceDirectory = path.join(nodeModulesDirectory, '@fortawesome', 'fontawesome-free');
  const targetDirectory = path.join(vendorDirectory, 'fontawesome');
  await resetDirectory(targetDirectory);

  await cp(path.join(sourceDirectory, 'css'), path.join(targetDirectory, 'css'), { recursive: true });
  await cp(path.join(sourceDirectory, 'webfonts'), path.join(targetDirectory, 'webfonts'), { recursive: true });
}

async function copyChartJs() {
  const targetDirectory = path.join(vendorDirectory, 'chartjs');
  await mkdir(targetDirectory, { recursive: true });
  await cp(path.join(nodeModulesDirectory, 'chart.js', 'dist', 'chart.umd.js'), path.join(targetDirectory, 'chart.umd.js'));
  await cp(path.join(nodeModulesDirectory, 'chartjs-plugin-zoom', 'dist', 'chartjs-plugin-zoom.min.js'), path.join(targetDirectory, 'chartjs-plugin-zoom.min.js'));
  await cp(path.join(nodeModulesDirectory, 'hammerjs', 'hammer.min.js'), path.join(targetDirectory, 'hammer.min.js'));
}

await mkdir(vendorDirectory, { recursive: true });
await Promise.all([copyInter(), copyFontAwesome(), copyChartJs()]);
