const fs = require('fs');
const path = require('path');
const { execSync } = require('child_process');

const { pageStateMatrix } = require('./browser-audit.matrix.cjs');

const repoRoot = path.resolve(__dirname, '..', '..');
const specPath = path.join(__dirname, 'browser-audit.spec.cjs');

function parseSpecTitles() {
  const source = fs.readFileSync(specPath, 'utf8');
  const regex = /test\(\s*'((?:\\'|[^'])+)'/g;
  const titles = new Set();
  let match = regex.exec(source);
  while (match) {
    titles.add(match[1].replace(/\\'/g, "'"));
    match = regex.exec(source);
  }
  return titles;
}

function getChangedPageFiles() {
  const output = execSync(
    'git diff --numstat --diff-filter=AM --ignore-cr-at-eol HEAD -- frontend/CineBase.Web/wwwroot frontend/CineBase.Web/wwwroot/js/pages',
    { cwd: repoRoot, encoding: 'utf8' }
  );

  return output
    .split(/\r?\n/)
    .map((line) => line.trim())
    .filter(Boolean)
    .map((line) => line.split(/\t+/).slice(2).join('\t').trim())
    .filter(Boolean)
    .filter((filePath) => /^frontend\/CineBase\.Web\/wwwroot\/[^/]+\.html$/i.test(filePath)
      || /^frontend\/CineBase\.Web\/wwwroot\/js\/pages\/[^/]+\.js$/i.test(filePath));
}

function formatPercent(value) {
  return `${Math.round(value * 100)}%`;
}

function getImportanceFloor(importance) {
  if (importance === 'critical') return 0.9;
  if (importance === 'high') return 0.8;
  return 0.7;
}

function unique(values) {
  return [...new Set(values)];
}

function main() {
  const specTitles = parseSpecTitles();
  const changedFiles = getChangedPageFiles();
  const matrixFiles = unique(pageStateMatrix.flatMap((entry) => entry.pageFiles || []));
  const missingChangedFiles = changedFiles.filter((filePath) => !matrixFiles.includes(filePath));
  const missingTitles = [];
  const thresholdFailures = [];
  const summary = [];

  for (const entry of pageStateMatrix) {
    const floor = getImportanceFloor(entry.importance);
    if (entry.targetCoverage < floor) {
      thresholdFailures.push(`${entry.route}: targetCoverage ${entry.targetCoverage} is below ${entry.importance} floor ${floor}`);
    }

    const states = Array.isArray(entry.states) ? entry.states : [];
    const coveredStates = states.filter((state) => Array.isArray(state.coveredBy) && state.coveredBy.length > 0);
    const uncoveredStates = states.filter((state) => !Array.isArray(state.coveredBy) || state.coveredBy.length === 0);
    const actualCoverage = states.length === 0 ? 0 : coveredStates.length / states.length;

    for (const state of states) {
      for (const title of state.coveredBy || []) {
        if (!specTitles.has(title)) {
          missingTitles.push(`${entry.route} -> ${state.id}: missing test title "${title}"`);
        }
      }
    }

    if (actualCoverage < entry.targetCoverage) {
      thresholdFailures.push(`${entry.route}: actual ${formatPercent(actualCoverage)} below target ${formatPercent(entry.targetCoverage)}; uncovered states: ${uncoveredStates.map((state) => state.id).join(', ') || 'n/a'}`);
    }

    summary.push({
      route: entry.route,
      importance: entry.importance,
      states: states.length,
      covered: coveredStates.length,
      target: formatPercent(entry.targetCoverage),
      actual: formatPercent(actualCoverage)
    });
  }

  console.log('Frontend browser audit matrix summary');
  console.table(summary);
  console.log(`Changed page files represented in matrix: ${changedFiles.length - missingChangedFiles.length}/${changedFiles.length}`);

  const failures = [];
  if (missingChangedFiles.length) {
    failures.push(`Changed page files missing from matrix:\n- ${missingChangedFiles.join('\n- ')}`);
  }
  if (missingTitles.length) {
    failures.push(`Matrix references missing test titles:\n- ${missingTitles.join('\n- ')}`);
  }
  if (thresholdFailures.length) {
    failures.push(`Coverage threshold failures:\n- ${thresholdFailures.join('\n- ')}`);
  }

  if (failures.length) {
    console.error('\nBrowser audit matrix validation failed\n');
    console.error(failures.join('\n\n'));
    process.exit(1);
  }

  console.log('Browser audit matrix validation passed.');
}

main();
