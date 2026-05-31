const fs = require('fs');
const path = require('path');
const { test, expect } = require(require.resolve('playwright/test', {
  paths: [path.resolve(__dirname, '..', '..', 'frontend', 'CineBase.Web')]
}));

const BASE_URL = process.env.CINEBASE_COMPOSE_BASE_URL || process.env.CINEBASE_PLAYWRIGHT_BASE_URL || 'http://localhost:5001';
const API_ORIGIN = process.env.CINEBASE_COMPOSE_API_ORIGIN || process.env.CINEBASE_PLAYWRIGHT_API_ORIGIN || 'http://localhost:5000';
const ADMIN_EMAIL = process.env.CINEBASE_ADMIN_EMAIL || 'admin@cinebase.it';
const ADMIN_PASSWORD = process.env.CINEBASE_ADMIN_PASSWORD || 'Admin123!';

test.use({
  baseURL: BASE_URL
});

function unpackItems(payload) {
  if (Array.isArray(payload)) return payload;
  if (Array.isArray(payload?.items)) return payload.items;
  if (Array.isArray(payload?.$values)) return payload.$values;
  return [];
}

async function readJson(response, context) {
  const rawBody = await response.text();
  expect(response.ok(), `${context} failed: ${response.status()} ${rawBody}`).toBeTruthy();
  return rawBody ? JSON.parse(rawBody) : null;
}

async function createPendingOrder(request) {
  const login = await readJson(
    await request.post(`${API_ORIGIN}/api/auth/login`, {
      data: {
        email: ADMIN_EMAIL,
        password: ADMIN_PASSWORD
      }
    }),
    'Admin API login'
  );

  const headers = {
    Authorization: `Bearer ${login.accessToken}`
  };

  const orders = await readJson(
    await request.get(`${API_ORIGIN}/api/checkout/orders`, { headers }),
    'Load existing orders for compose smoke'
  );
  const pendingOrder = unpackItems(orders).find((item) => item?.stato === 'Pending' || item?.state === 'Pending');
  if (pendingOrder?.id) {
    return pendingOrder.id;
  }

  const shows = await readJson(
    await request.get(`${API_ORIGIN}/api/shows?page=1&pageSize=20`, { headers }),
    'Load shows for compose smoke'
  );
  const targetShow = unpackItems(shows).find((item) => item?.state === 'Scheduled');
  expect(targetShow, 'Missing scheduled show in compose smoke').toBeTruthy();

  const seatMap = await readJson(
    await request.get(`${API_ORIGIN}/api/checkout/shows/${targetShow.id}/seat-map`, { headers }),
    'Load seat map for compose smoke'
  );
  const availableSeat = unpackItems(seatMap?.posti).find((item) => item?.stato === 0 || item?.stato === 'Available');
  expect(availableSeat, 'Missing available seat in compose smoke').toBeTruthy();

  const hold = await readJson(
    await request.post(`${API_ORIGIN}/api/checkout/holds`, {
      headers,
      data: {
        showId: targetShow.id,
        salaPostoIds: [availableSeat.salaPostoId]
      }
    }),
    'Create hold for compose smoke'
  );

  const idempotencyKey = `compose-smoke-${Date.now()}`;
  const order = await readJson(
    await request.post(`${API_ORIGIN}/api/checkout/orders`, {
      headers: {
        ...headers,
        'Idempotency-Key': idempotencyKey
      },
      data: {
        holdToken: hold.holdToken,
        idempotencyKey
      }
    }),
    'Create pending order for compose smoke'
  );

  return order.id;
}

test('compose smoke covers public pages, admin login and OAuth-hidden baseline', async ({ page, request }) => {
  const uploadFixture = process.env.CINEBASE_SMOKE_UPLOAD_FILE || path.resolve(__dirname, '..', '..', 'docs', 'project', 'dev_iteration', '2', 'stitch_cinebase', 'landing_page_cinebase', 'screen.png');
  expect(fs.existsSync(uploadFixture), `Missing upload fixture: ${uploadFixture}`).toBeTruthy();

  await page.goto('/', { waitUntil: 'domcontentloaded' });
  await expect(page.locator('#featured-grid [data-featured-index]').first()).toBeVisible();
  await expect(page.locator('#landing-hero-media')).toHaveClass(/animate-cinematic-pan/);
  await expect(page.locator('#landing-hero-backdrop')).toHaveClass(/animate-cinematic-pan/);
  await expect(page.locator('#featured-grid .animate-cinematic-pan')).toHaveCount(1);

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
  await expect(page.locator('#film-cover')).toHaveAttribute('src', /\/media\/posters\/snapshot\//);
  await expect.poll(async () => page.locator('#film-cover').evaluate((img) => img.complete && img.naturalWidth > 0)).toBe(true);
  await expect(page.locator('#film-trailer-button')).toBeVisible();
  await page.click('#film-trailer-button');
  await expect(page.locator('#film-trailer-iframe')).toBeVisible();
  await expect(page.locator('#film-trailer-iframe')).toHaveAttribute('src', /https:\/\/www\.youtube-nocookie\.com\/embed\//);
  await page.click('#film-trailer-close');
  await expect(page.locator('#film-trailer-player')).toHaveClass(/hidden/);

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
  await page.fill('#email', ADMIN_EMAIL);
  await page.fill('#password', ADMIN_PASSWORD);
  await page.click('#submit-btn');
  await page.waitForURL(/\/admin$/);
  await expect(page.locator('#stat-in-cartellone')).not.toContainText('-');
  await expect(page.locator('#upcoming-screenings tr').first()).toBeVisible();

  const pendingOrderId = await createPendingOrder(request);

  await page.goto(`/prenotazione/pagamento/${pendingOrderId}`, { waitUntil: 'domcontentloaded' });
  await expect(page.locator('#main-content')).toBeVisible();
  await expect(page.locator('#stripe-disabled-notice')).toBeVisible();
  await expect(page.locator('#option-card input')).toBeDisabled();
  await expect(page.locator('#option-misto input')).toBeDisabled();
  await expect(page.locator('body')).not.toContainText('System.InvalidOperationException');
  await page.check('#accept-checkout-terms');
  await page.click('#btn-pay');
  await expect(page.locator('#toast-container')).toContainText(/pagamenti con carta e il pagamento misto non sono disponibili nella baseline locale/i);

  await page.goto('/admin/rimborsi/revisioni', { waitUntil: 'domcontentloaded' });
  await expect(page.locator('#filters-bar')).toBeVisible();
  await expect(page.locator('#refund-stripe-disabled-notice')).toBeVisible();
  await expect(page.locator('body')).not.toContainText('System.InvalidOperationException');

  await page.goto('/registrati', { waitUntil: 'domcontentloaded' });
  await expect(page.locator('#social-auth-section')).toBeHidden();
  await expect(page.locator('#btn-google')).toBeHidden();
  await expect(page.locator('#btn-microsoft')).toBeHidden();
});
