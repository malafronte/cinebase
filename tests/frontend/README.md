# Frontend Browser Audit

Files:
- `browser-audit.spec.cjs`: Playwright browser suite.
- `browser-audit.matrix.cjs`: explicit `page -> states -> tests` matrix with target coverage per page.
- `validate-browser-audit-matrix.cjs`: validates matrix thresholds, test references, and changed-page coverage.

Commands:
- `npm run test:browser:matrix` in `frontend/CineBase.Web`: validate the matrix.
- `npm run test:browser` in `frontend/CineBase.Web`: run the browser suite.
- `npm run test:browser:full` in `frontend/CineBase.Web`: validate matrix and then run the suite.
- `docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file .env.docker.example up -d --build`: avvia lo stack dedicato ai test browser containerizzati.
- `docker compose -f docker-compose.yml -f docker-compose.e2e.yml --env-file .env.docker.example --profile e2e run --rm --build playwright`: esegue lo smoke browser dentro il runner Playwright versionato.

Containerized E2E notes:
- `docker-compose.e2e.yml` riallinea `runtime-config.js` a URL interni Docker (`filmapi` / `cinebase-web`) così il browser in container non dipende da `localhost` host.
- Questo override e` pensato per automazione riproducibile e smoke/E2E; per debug manuale nel browser host resta preferibile il `docker-compose.yml` standard.

Coverage policy:
- `critical`: target coverage must be at least `90%`.
- `high`: target coverage must be at least `80%`.
- `standard`: target coverage must be at least `70%`.

Maintenance rule:
1. When a page under `frontend/CineBase.Web/wwwroot/*.html` or `frontend/CineBase.Web/wwwroot/js/pages/*.js` changes, ensure it is listed in `browser-audit.matrix.cjs`.
2. Add or update states for the page.
3. Link each covered state to one or more Playwright test titles.
4. Keep `npm run test:browser:matrix` green.
