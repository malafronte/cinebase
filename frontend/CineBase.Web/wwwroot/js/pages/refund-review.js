let currentPage = 1;
const pageSize = 20;
let totalPages = 1;
let totalCount = 0;
let currentFilters = {};
let stripeCheckoutEnabled = true;
let activeDetailCardAmount = 0;

const REASON_BADGES = {
  ValidatedTickets: { bg: 'bg-red-100 dark:bg-red-900/40', text: 'text-red-700 dark:text-red-300', label: 'Ticket validati' },
  StartedShow: { bg: 'bg-orange-100 dark:bg-orange-900/40', text: 'text-orange-700 dark:text-orange-300', label: 'Show iniziato' },
  LateStripeWebhook: { bg: 'bg-purple-100 dark:bg-purple-900/40', text: 'text-purple-700 dark:text-purple-300', label: 'Webhook tardivo' },
  RefundFailed: { bg: 'bg-red-100 dark:bg-red-900/40', text: 'text-red-700 dark:text-red-300', label: 'Refund fallito' },
  MissingPaymentData: { bg: 'bg-yellow-100 dark:bg-yellow-900/40', text: 'text-yellow-700 dark:text-yellow-300', label: 'Dati mancanti' }
};

const STATUS_BADGES = {
  Pending: { bg: 'bg-yellow-100 dark:bg-yellow-900/40', text: 'text-yellow-700 dark:text-yellow-300', label: 'In attesa' },
  InReview: { bg: 'bg-blue-100 dark:bg-blue-900/40', text: 'text-blue-700 dark:text-blue-300', label: 'In revisione' },
  Resolved: { bg: 'bg-green-100 dark:bg-green-900/40', text: 'text-green-700 dark:text-green-300', label: 'Risolto' }
};

function renderTextMessage(container, text, className) {
  if (!container) return;
  container.replaceChildren();
  const element = document.createElement('p');
  element.className = className;
  element.textContent = text;
  container.appendChild(element);
}

function createTextCell(className, text) {
  const cell = document.createElement('td');
  cell.className = className;
  cell.textContent = String(text ?? '');
  return cell;
}

function createRowMessage(colSpan, text, className) {
  const row = document.createElement('tr');
  const cell = createTextCell(className, text);
  cell.colSpan = colSpan;
  row.appendChild(cell);
  return row;
}

function createIcon(className) {
  const icon = document.createElement('i');
  icon.className = className;
  return icon;
}

function createBadge(config, fallbackClassName) {
  const badge = document.createElement('span');
  const className = fallbackClassName || 'px-2 py-0.5 rounded-full text-xs font-semibold';
  badge.className = `${className} ${config.bg} ${config.text}`.trim();
  badge.textContent = config.label;
  return badge;
}

function createDetailField(label, value, valueNode) {
  const wrapper = document.createElement('div');
  const labelElement = document.createElement('span');
  labelElement.className = 'font-semibold';
  labelElement.textContent = `${label}: `;
  wrapper.appendChild(labelElement);

  if (valueNode) {
    wrapper.appendChild(valueNode);
  } else {
    wrapper.appendChild(document.createTextNode(String(value ?? '')));
  }

  return wrapper;
}

function renderTableError(tbody, text) {
  if (!tbody) return;
  tbody.replaceChildren(createRowMessage(8, text, 'px-4 py-4 text-center text-red-600'));
}

document.addEventListener('DOMContentLoaded', () => {
  document.getElementById('filter-search').addEventListener('keydown', (e) => { if (e.key === 'Enter') loadReviews(); });
  document.getElementById('filter-reviews-btn')?.addEventListener('click', () => loadReviews());
  document.getElementById('review-detail-backdrop')?.addEventListener('click', closeDetailModal);
  document.getElementById('close-review-detail-btn')?.addEventListener('click', closeDetailModal);

  document.getElementById('reviews-table-body')?.addEventListener('click', (event) => {
    const control = event.target.closest('[data-review-action]');
    if (control) {
      event.stopPropagation();
      const reviewId = Number(control.getAttribute('data-review-id'));
      if (Number.isFinite(reviewId)) openDetail(reviewId);
      return;
    }

    const row = event.target.closest('[data-review-row-id]');
    if (!row) return;
    const reviewId = Number(row.getAttribute('data-review-row-id'));
    if (Number.isFinite(reviewId)) openDetail(reviewId);
  });

  document.getElementById('reviews-pagination')?.addEventListener('click', (event) => {
    const button = event.target.closest('[data-review-page]');
    if (!button) return;
    const page = Number(button.getAttribute('data-review-page'));
    if (Number.isFinite(page)) loadReviews(page);
  });

  document.getElementById('review-detail-content')?.addEventListener('click', (event) => {
    const button = event.target.closest('[data-review-decision]');
    if (!button) return;
    const reviewId = Number(button.getAttribute('data-review-id'));
    const decision = button.getAttribute('data-review-decision');
    if (Number.isFinite(reviewId) && decision) {
      resolveReview(reviewId, decision);
    }
  });

  initializePage();
});

async function initializePage() {
  await loadFrontendConfig();
  loadReviews();
}

async function loadFrontendConfig() {
  try {
    const config = await API.getFrontendConfig();
    stripeCheckoutEnabled = config?.stripeCheckoutEnabled === true;
  } catch {
    stripeCheckoutEnabled = true;
  }

  const notice = document.getElementById('refund-stripe-disabled-notice');
  if (!notice) return;
  if (stripeCheckoutEnabled) {
    notice.classList.add('hidden');
  } else {
    notice.classList.remove('hidden');
  }
}

async function loadReviews(page) {
  if (page) currentPage = page;
  const params = {
    page: currentPage,
    pageSize: pageSize,
    reasonCode: document.getElementById('filter-reason').value || undefined,
    status: document.getElementById('filter-status').value || undefined
  };
  const showCancellationId = new URLSearchParams(window.location.search).get('showCancellationId');
  if (showCancellationId) params.showCancellationId = showCancellationId;
  const search = document.getElementById('filter-search').value.trim();
  if (search) params.search = search;

  currentFilters = params;

  try {
    const result = await API.getManualReviews(params);
    totalCount = result.totalCount || 0;
    totalPages = result.totalPages || 1;
    renderReviews(result.items || []);
    renderPagination();
    updateKPIs(result.items || []);
  } catch (error) {
    renderTableError(document.getElementById('reviews-table-body'), `Errore: ${error.message || 'Caricamento fallito'}`);
  }
}

function renderReviews(items) {
  const tbody = document.getElementById('reviews-table-body');
  if (!tbody) return;

  if (!items.length) {
    tbody.replaceChildren(createRowMessage(8, 'Nessun caso trovato', 'px-4 py-4 text-center text-brand-on-surface-variant'));
    return;
  }

  const fragment = document.createDocumentFragment();

  items.forEach((item) => {
    const reasonBadge = REASON_BADGES[item.reasonCode] || { bg: 'bg-gray-100', text: 'text-gray-600', label: item.reasonCode };
    const statusBadge = STATUS_BADGES[item.status] || { bg: 'bg-gray-100', text: 'text-gray-600', label: item.status };
    const showDate = item.showStartAtUtc ? parseUtcDateTime(item.showStartAtUtc).toLocaleString('it-IT', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' }) : '-';

    const row = document.createElement('tr');
    row.className = 'hover:bg-brand-surface-container/50 cursor-pointer';
    row.dataset.reviewRowId = String(item.reviewId ?? '');

    const showCell = createTextCell('px-3 py-2 text-sm', '');
    const title = document.createElement('div');
    title.className = 'font-medium';
    title.textContent = item.filmTitolo || '-';
    const showMeta = document.createElement('div');
    showMeta.className = 'text-xs text-brand-on-surface-variant';
    showMeta.textContent = `${item.cinemaNome || '-'} · ${showDate}`;
    showCell.append(title, showMeta);

    const userCell = createTextCell('px-3 py-2 text-sm', '');
    const userName = document.createElement('div');
    userName.textContent = item.userNome || '-';
    const userEmail = document.createElement('div');
    userEmail.className = 'text-xs text-brand-on-surface-variant';
    userEmail.textContent = item.userEmail || '-';
    userCell.append(userName, userEmail);

    const orderCell = createTextCell('px-3 py-2 text-sm', '');
    const orderCode = document.createElement('div');
    orderCode.textContent = item.codiceOrdine || '-';
    const orderMeta = document.createElement('div');
    orderMeta.className = 'text-xs text-brand-on-surface-variant';
    orderMeta.textContent = `${item.ticketsIssuedCount} emessi / ${item.ticketsValidatedCount} validati`;
    orderCell.append(orderCode, orderMeta);

    const countsCell = createTextCell('px-3 py-2 text-xs text-center', '');
    countsCell.append(
      Object.assign(document.createElement('span'), { className: 'text-green-600', textContent: String(item.ticketsIssuedCount) }),
      document.createTextNode(' / '),
      Object.assign(document.createElement('span'), { className: 'text-orange-600', textContent: String(item.ticketsValidatedCount) }),
      document.createTextNode(' / '),
      Object.assign(document.createElement('span'), { className: 'text-red-600', textContent: String(item.ticketsCancelledCount) })
    );

    const amountCell = createTextCell('px-3 py-2 text-sm text-right', '');
    const totalAmount = document.createElement('div');
    totalAmount.className = 'font-medium';
    totalAmount.textContent = `€${Number(item.totalAmount).toFixed(2)}`;
    const amountSplit = document.createElement('div');
    amountSplit.className = 'text-xs text-brand-on-surface-variant';
    amountSplit.textContent = `Carta €${Number(item.cardAmount).toFixed(2)} | Credito €${Number(item.creditAmount).toFixed(2)}`;
    amountCell.append(totalAmount, amountSplit);

    const reasonCell = createTextCell('px-3 py-2 text-center', '');
    reasonCell.appendChild(createBadge(reasonBadge));

    const statusCell = createTextCell('px-3 py-2 text-center', '');
    statusCell.appendChild(createBadge(statusBadge));

    const actionCell = createTextCell('px-3 py-2 text-sm', '');
    const actionButton = document.createElement('button');
    actionButton.type = 'button';
    actionButton.dataset.reviewAction = 'detail';
    actionButton.dataset.reviewId = String(item.reviewId ?? '');
    actionButton.className = 'text-brand-gold hover:text-brand-gold-dark';
    actionButton.appendChild(createIcon('fa-solid fa-eye'));
    actionCell.appendChild(actionButton);

    row.append(showCell, userCell, orderCell, countsCell, amountCell, reasonCell, statusCell, actionCell);
    fragment.appendChild(row);
  });

  tbody.replaceChildren(fragment);
}

function renderPagination() {
  const el = document.getElementById('reviews-pagination');
  if (!el) return;
  if (!totalCount) {
    el.replaceChildren();
    return;
  }

  const countLabel = document.createElement('span');
  countLabel.className = 'text-brand-on-surface-variant';
  countLabel.textContent = `${totalCount} casi`;

  const controls = document.createElement('div');
  controls.className = 'flex gap-2';

  [
    { page: 1, label: 'Prima', disabled: currentPage <= 1 },
    { page: currentPage - 1, label: 'Prec', disabled: currentPage <= 1 },
    { page: null, label: `${currentPage} / ${totalPages}`, disabled: true, isLabel: true },
    { page: currentPage + 1, label: 'Succ', disabled: currentPage >= totalPages },
    { page: totalPages, label: 'Ultima', disabled: currentPage >= totalPages }
  ].forEach((item) => {
    if (item.isLabel) {
      const label = document.createElement('span');
      label.className = 'px-2 py-1 text-sm';
      label.textContent = item.label;
      controls.appendChild(label);
      return;
    }

    const button = document.createElement('button');
    button.type = 'button';
    button.dataset.reviewPage = String(item.page);
    button.disabled = item.disabled;
    button.className = 'px-2 py-1 border rounded text-sm disabled:opacity-30';
    button.textContent = item.label;
    controls.appendChild(button);
  });

  el.replaceChildren(countLabel, controls);
}

function updateKPIs(items) {
  document.getElementById('kpi-pending').textContent = items.filter(i => i.status === 'Pending').length;
  document.getElementById('kpi-inreview').textContent = items.filter(i => i.status === 'InReview').length;
  document.getElementById('kpi-refunded').textContent = items.filter(i => i.resolution === 'Refunded' || i.resolution === 'RefundFullSameMethod').length;
  document.getElementById('kpi-notrefunded').textContent = items.filter(i => i.resolution === 'NotRefunded' || i.resolution === 'NoRefund').length;
  document.getElementById('kpi-latewebhook').textContent = items.filter(i => i.reasonCode === 'LateStripeWebhook').length;
  document.getElementById('kpi-failed').textContent = items.filter(i => i.reasonCode === 'RefundFailed').length;
}

function getResolutionLabel(resolution) {
  if (resolution === 'Refunded' || resolution === 'RefundFullSameMethod') return 'Rimborsato';
  if (resolution === 'NotRefunded' || resolution === 'NoRefund') return 'Non rimborsato';
  if (resolution === 'Deferred' || resolution === 'Defer') return 'Rinviato';
  return '-';
}

async function openDetail(reviewId) {
  const modal = document.getElementById('review-detail-modal');
  const content = document.getElementById('review-detail-content');

  modal.classList.remove('hidden');
  renderTextMessage(content, 'Caricamento...', 'text-brand-on-surface-variant');

  try {
    const reviews = await API.getManualReviews({ ...currentFilters, page: 1, pageSize: 1000 });
    const item = (reviews.items || []).find(r => r.reviewId === reviewId);
    if (!item) { renderTextMessage(content, 'Caso non trovato.', 'text-red-600'); return; }
    activeDetailCardAmount = Number(item.cardAmount || 0);

    const reasonBadge = REASON_BADGES[item.reasonCode] || { bg: 'bg-gray-100', text: 'text-gray-600', label: item.reasonCode };
    const statusBadge = STATUS_BADGES[item.status] || { bg: 'bg-gray-100', text: 'text-gray-600', label: item.status };
    const resolutionLabel = getResolutionLabel(item.resolution);

    const root = document.createElement('div');
    root.className = 'space-y-4';

    const header = document.createElement('div');
    const title = document.createElement('h3');
    title.className = 'text-lg font-bold';
    title.textContent = item.filmTitolo || 'Show';
    const subtitle = document.createElement('p');
    subtitle.className = 'text-sm text-brand-on-surface-variant';
    subtitle.textContent = `${item.cinemaNome || ''} · ${parseUtcDateTime(item.showStartAtUtc).toLocaleString('it-IT')}`;
    header.append(title, subtitle);

    const detailsGrid = document.createElement('div');
    detailsGrid.className = 'grid grid-cols-2 gap-3 text-sm';

    const stripeCode = document.createElement('code');
    stripeCode.className = 'text-xs';
    stripeCode.textContent = item.stripePaymentIntentId || '-';

    detailsGrid.append(
      createDetailField('Ordine', item.codiceOrdine || ''),
      createDetailField('Utente', `${item.userNome || ''} (${item.userEmail || ''})`),
      createDetailField('Ticket emessi', item.ticketsIssuedCount),
      createDetailField('Ticket validati', item.ticketsValidatedCount),
      createDetailField('Rimborso carta', `€${Number(item.cardAmount).toFixed(2)}`),
      createDetailField('Rimborso credito', `€${Number(item.creditAmount).toFixed(2)}`),
      createDetailField('Totale', `€${Number(item.totalAmount).toFixed(2)}`),
      createDetailField('Stripe PI', null, stripeCode)
    );

    const badgeRow = document.createElement('div');
    badgeRow.className = 'flex gap-2';
    badgeRow.append(
      createBadge(reasonBadge),
      createBadge(statusBadge)
    );
    if (item.resolution) {
      badgeRow.appendChild(createBadge({ bg: 'bg-gray-100', text: 'text-gray-600', label: resolutionLabel }));
    }

    root.append(header, detailsGrid, badgeRow);

    if (item.resolutionNotes) {
      const notes = document.createElement('div');
      notes.className = 'p-2 bg-brand-surface-container rounded text-sm';
      notes.textContent = `Note: ${item.resolutionNotes}`;
      root.appendChild(notes);
    }

    if (item.failureMessage) {
      const failure = document.createElement('div');
      failure.className = 'p-2 bg-red-50 dark:bg-red-900/30 rounded text-sm text-red-700 dark:text-red-300';
      failure.textContent = `Errore: ${item.failureMessage}`;
      root.appendChild(failure);
    }

    if (item.status !== 'Resolved') {
      const decisionSection = document.createElement('div');
      decisionSection.className = 'border-t pt-3 space-y-3';

      const decisionTitle = document.createElement('p');
      decisionTitle.className = 'text-sm font-semibold';
      decisionTitle.textContent = 'Decisione operatore';

      const buttonRow = document.createElement('div');
      buttonRow.className = 'flex gap-3';

      [
        { decision: 'RefundFullSameMethod', label: 'Rimborsa', className: 'px-3 py-1.5 bg-green-600 text-white rounded text-sm hover:bg-green-700' },
        { decision: 'NoRefund', label: 'Non rimborsare', className: 'px-3 py-1.5 bg-red-600 text-white rounded text-sm hover:bg-red-700' },
        { decision: 'Defer', label: 'Rinvia', className: 'px-3 py-1.5 bg-gray-400 text-white rounded text-sm hover:bg-gray-500' }
      ].forEach((decisionConfig) => {
        const button = document.createElement('button');
        button.type = 'button';
        button.dataset.reviewDecision = decisionConfig.decision;
        button.dataset.reviewId = String(reviewId);
        button.className = decisionConfig.className;
        button.textContent = decisionConfig.label;
        if (!stripeCheckoutEnabled && decisionConfig.decision === 'RefundFullSameMethod' && Number(item.cardAmount || 0) > 0) {
          button.disabled = true;
          button.classList.add('opacity-50', 'cursor-not-allowed');
          button.title = 'Stripe non configurato nella baseline locale';
        }
        buttonRow.appendChild(button);
      });

      const textAreaWrapper = document.createElement('div');
      const textArea = document.createElement('textarea');
      textArea.id = 'review-notes';
      textArea.rows = 2;
      textArea.className = 'w-full rounded border border-brand-outline-variant bg-brand-surface-container-low px-3 py-2 text-sm';
      textArea.placeholder = "Motivazione operatore (obbligatoria per 'Non rimborsare')";
      textAreaWrapper.appendChild(textArea);

      const emailLabel = document.createElement('label');
      emailLabel.className = 'flex items-start gap-2 text-xs text-brand-on-surface-variant';
      const checkbox = document.createElement('input');
      checkbox.id = 'review-send-email';
      checkbox.type = 'checkbox';
      checkbox.className = 'rounded border-brand-outline-variant text-brand-gold focus:ring-brand-gold mt-0.5';
      const labelText = document.createElement('span');
      labelText.textContent = "Invia email transazionale all'utente dopo questa decisione. Il messaggio userà lo stesso stato rimborso mostrato qui.";
      emailLabel.append(checkbox, labelText);

      decisionSection.append(decisionTitle, buttonRow, textAreaWrapper, emailLabel);
      root.appendChild(decisionSection);
    }

    content.replaceChildren(root);
  } catch (error) {
    renderTextMessage(content, `Errore: ${error.message || 'Caricamento fallito'}`, 'text-red-600');
  }
}

async function resolveReview(reviewId, decision) {
  if (!stripeCheckoutEnabled && decision === 'RefundFullSameMethod' && activeDetailCardAmount > 0) {
    alert('Stripe non è configurato nella baseline locale. La pagina resta consultabile, ma il rimborso sullo stesso metodo richiede la configurazione delle chiavi Stripe.');
    return;
  }

  const notes = document.getElementById('review-notes')?.value?.trim() || '';
  const sendEmail = document.getElementById('review-send-email')?.checked === true;

  if (decision === 'NoRefund' && !notes) {
    alert('La motivazione è obbligatoria quando si sceglie "Non rimborsare".');
    return;
  }

  if (!confirm(`Confermi la decisione "${decision}" per questa revisione?\n${notes ? 'Note: ' + notes : ''}`)) return;

  try {
    const result = await API.resolveManualReview(reviewId, { decision, resolutionNotes: notes || null, sendEmail });
    alert(`Decisione applicata: ${result.decision}. ${result.warnings?.join(', ') || ''}`);
    closeDetailModal();
    loadReviews();
  } catch (error) {
    alert('Errore: ' + (error.message || 'Operazione fallita'));
  }
}

function closeDetailModal() {
  document.getElementById('review-detail-modal').classList.add('hidden');
  activeDetailCardAmount = 0;
}

