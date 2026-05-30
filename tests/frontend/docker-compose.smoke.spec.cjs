const fs = require('fs');
const path = require('path');
const { test, expect } = require(require.resolve('playwright/test', {
  paths: [path.resolve(__dirname, '..', '..', 'frontend', 'CineBase.Web')]
}));

const BASE_URL = process.env.CINEBASE_COMPOSE_BASE_URL || process.env.CINEBASE_PLAYWRIGHT_BASE_URL || 'http://localhost:5001';

test.use({
  baseURL: BASE_URL
});

test('compose smoke covers public pages, admin login and OAuth-hidden baseline', async ({ page }) => {
  const uploadFixture = process.env.CINEBASE_SMOKE_UPLOAD_FILE || path.resolve(__dirname, '..', '..', 'docs', 'project', 'dev_iteration', '2', 'stitch_cinebase', 'landing_page_cinebase', 'screen.png');
  expect(fs.existsSync(uploadFixture), `Missing upload fixture: ${uploadFixture}`).toBeTruthy();

  await page.goto('/', { waitUntil: 'domcontentloaded' });
  await expect(page.locator('#featured-grid [data-featured-index]').first()).toBeVisible();

  await page.goto('/programmazione', { waitUntil: 'domcontentloaded' });
  await page.click('#change-cinema-btn');
  const firstCinemaOption = page.locator('[data-select-cinema]').first();
  await expect(firstCinemaOption).toBeVisible();
  await firstCinemaOption.click();
  await expect(page.locator('#selected-cinema-name')).not.toContainText('Nessun cinema selezionato');
  const firstFilmCard = page.locator('#films-grid [data-film-card-id]').first();
  await expect(firstFilmCard).toBeVisible();
  await firstFilmCard.click();
  await page.waitForURL(/\/film\//);
  await expect(page.locator('#film-cover')).toBeVisible();

  await page.goto('/cinema', { waitUntil: 'domcontentloaded' });
  const firstCinemaCard = page.locator('#cinemas-grid [data-open-cinema-detail]').first();
  await expect(firstCinemaCard).toBeVisible();
  await firstCinemaCard.click();
  await page.waitForURL(/\/cinema\//);
  await expect(page.locator('#cinema-name')).not.toHaveText(/^\s*$/);

  await page.goto('/accedi', { waitUntil: 'domcontentloaded' });
  await expect(page.locator('#social-auth-section')).toBeHidden();
  await expect(page.locator('#btn-google')).toBeHidden();
  await expect(page.locator('#btn-microsoft')).toBeHidden();
  await page.fill('#email', process.env.CINEBASE_ADMIN_EMAIL || 'admin@cinebase.it');
  await page.fill('#password', process.env.CINEBASE_ADMIN_PASSWORD || 'Admin123!');
  await page.click('#submit-btn');
  await page.waitForURL(/\/admin$/);
  await expect(page.locator('#stat-in-cartellone')).not.toContainText('-');
  await expect(page.locator('#upcoming-screenings tr').first()).toBeVisible();

  await page.goto('/registrati', { waitUntil: 'domcontentloaded' });
  await expect(page.locator('#social-auth-section')).toBeHidden();
  await expect(page.locator('#btn-google')).toBeHidden();
  await expect(page.locator('#btn-microsoft')).toBeHidden();
});
