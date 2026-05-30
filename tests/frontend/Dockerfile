# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/playwright:v1.60.0-noble

ENV PLAYWRIGHT_SKIP_BROWSER_DOWNLOAD=1 \
    CI=true

WORKDIR /workspace

COPY ["frontend/CineBase.Web/package.json", "frontend/CineBase.Web/package-lock.json", "frontend/CineBase.Web/"]

RUN cd frontend/CineBase.Web \
    && npm ci

COPY tests/frontend/ tests/frontend/
RUN mkdir -p tests/frontend/fixtures
COPY docs/project/dev_iteration/2/stitch_cinebase/landing_page_cinebase/screen.png tests/frontend/fixtures/screen.png

RUN mkdir -p /workspace/artifacts /workspace/frontend/CineBase.Web/test-results \
    && chown -R pwuser:pwuser /workspace

USER pwuser

WORKDIR /workspace/tests/frontend

ENTRYPOINT ["/workspace/frontend/CineBase.Web/node_modules/.bin/playwright"]
CMD ["test", "-c", "playwright.config.cjs", "docker-compose.smoke.spec.cjs"]
