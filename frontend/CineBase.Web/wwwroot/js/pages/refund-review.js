let currentPage = 1;
const pageSize = 20;
let totalPages = 1;
let totalCount = 0;
let currentFilters = {};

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

function renderTableError(tbody, text) {
  if (!tbody) return;
  tbody.innerHTML = '<tr><td colspan="8" class="px-4 py-4 text-center text-red-600"></td></tr>';
  const cell = tbody.querySelector('td');
  if (cell) cell.textContent = text;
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

  loadReviews();
});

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
  if (!items.length) {
    tbody.innerHTML = '<tr><td colspan="8" class="px-4 py-4 text-center text-brand-on-surface-variant">Nessun caso trovato</td></tr>';
    return;
  }

  tbody.innerHTML = items.map(item => {
    const reasonBadge = REASON_BADGES[item.reasonCode] || { bg: 'bg-gray-100', text: 'text-gray-600', label: item.reasonCode };
    const statusBadge = STATUS_BADGES[item.status] || { bg: 'bg-gray-100', text: 'text-gray-600', label: item.status };
    const showDate = item.showStartAtUtc ? new Date(item.showStartAtUtc).toLocaleString('it-IT', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' }) : '-';

    return `
      <tr class="hover:bg-brand-surface-container/50 cursor-pointer" data-review-row-id="${escapeHtml(item.reviewId)}">
        <td class="px-3 py-2 text-sm">
          <div class="font-medium">${escapeHtml(item.filmTitolo || '-')}</div>
          <div class="text-xs text-brand-on-surface-variant">${escapeHtml(item.cinemaNome || '-')} &middot; ${showDate}</div>
        </td>
        <td class="px-3 py-2 text-sm">
          <div>${escapeHtml(item.userNome || '-')}</div>
          <div class="text-xs text-brand-on-surface-variant">${escapeHtml(item.userEmail || '-')}</div>
        </td>
        <td class="px-3 py-2 text-sm">
          <div>${escapeHtml(item.codiceOrdine || '-')}</div>
          <div class="text-xs text-brand-on-surface-variant">${item.ticketsIssuedCount} emessi / ${item.ticketsValidatedCount} validati</div>
        </td>
        <td class="px-3 py-2 text-xs text-center">
          <span class="text-green-600">${item.ticketsIssuedCount}</span> / <span class="text-orange-600">${item.ticketsValidatedCount}</span> / <span class="text-red-600">${item.ticketsCancelledCount}</span>
        </td>
        <td class="px-3 py-2 text-sm text-right">
          <div class="font-medium">&euro;${Number(item.totalAmount).toFixed(2)}</div>
          <div class="text-xs text-brand-on-surface-variant">Carta &euro;${Number(item.cardAmount).toFixed(2)} | Credito &euro;${Number(item.creditAmount).toFixed(2)}</div>
        </td>
        <td class="px-3 py-2 text-center">
          <span class="px-2 py-0.5 rounded-full text-xs font-semibold ${reasonBadge.bg} ${reasonBadge.text}">${reasonBadge.label}</span>
        </td>
        <td class="px-3 py-2 text-center">
          <span class="px-2 py-0.5 rounded-full text-xs font-semibold ${statusBadge.bg} ${statusBadge.text}">${statusBadge.label}</span>
        </td>
        <td class="px-3 py-2 text-sm">
          <button type="button" data-review-action="detail" data-review-id="${escapeHtml(item.reviewId)}" class="text-brand-gold hover:text-brand-gold-dark"><i class="fa-solid fa-eye"></i></button>
        </td>
      </tr>`;
  }).join('');
}

function renderPagination() {
  const el = document.getElementById('reviews-pagination');
  if (!totalCount) { el.innerHTML = ''; return; }
  el.innerHTML = `
    <span class="text-brand-on-surface-variant">${totalCount} casi</span>
    <div class="flex gap-2">
      <button type="button" data-review-page="1" ${currentPage <= 1 ? 'disabled' : ''} class="px-2 py-1 border rounded text-sm disabled:opacity-30">Prima</button>
      <button type="button" data-review-page="${currentPage - 1}" ${currentPage <= 1 ? 'disabled' : ''} class="px-2 py-1 border rounded text-sm disabled:opacity-30">Prec</button>
      <span class="px-2 py-1 text-sm">${currentPage} / ${totalPages}</span>
      <button type="button" data-review-page="${currentPage + 1}" ${currentPage >= totalPages ? 'disabled' : ''} class="px-2 py-1 border rounded text-sm disabled:opacity-30">Succ</button>
      <button type="button" data-review-page="${totalPages}" ${currentPage >= totalPages ? 'disabled' : ''} class="px-2 py-1 border rounded text-sm disabled:opacity-30">Ultima</button>
    </div>`;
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
  content.innerHTML = '<p class="text-brand-on-surface-variant">Caricamento...</p>';

  try {
    const reviews = await API.getManualReviews({ ...currentFilters, page: 1, pageSize: 1000 });
    const item = (reviews.items || []).find(r => r.reviewId === reviewId);
    if (!item) { renderTextMessage(content, 'Caso non trovato.', 'text-red-600'); return; }

    const reasonBadge = REASON_BADGES[item.reasonCode] || { bg: 'bg-gray-100', text: 'text-gray-600', label: item.reasonCode };
    const statusBadge = STATUS_BADGES[item.status] || { bg: 'bg-gray-100', text: 'text-gray-600', label: item.status };
    const resolutionLabel = getResolutionLabel(item.resolution);

    content.innerHTML = `
      <div class="space-y-4">
        <div>
          <h3 class="text-lg font-bold">${escapeHtml(item.filmTitolo || 'Show')}</h3>
          <p class="text-sm text-brand-on-surface-variant">${escapeHtml(item.cinemaNome || '')} &middot; ${new Date(item.showStartAtUtc).toLocaleString('it-IT')}</p>
        </div>
        <div class="grid grid-cols-2 gap-3 text-sm">
          <div><span class="font-semibold">Ordine:</span> ${escapeHtml(item.codiceOrdine)}</div>
          <div><span class="font-semibold">Utente:</span> ${escapeHtml(item.userNome || '')} (${escapeHtml(item.userEmail || '')})</div>
          <div><span class="font-semibold">Ticket emessi:</span> ${item.ticketsIssuedCount}</div>
          <div><span class="font-semibold">Ticket validati:</span> ${item.ticketsValidatedCount}</div>
          <div><span class="font-semibold">Rimborso carta:</span> &euro;${Number(item.cardAmount).toFixed(2)}</div>
          <div><span class="font-semibold">Rimborso credito:</span> &euro;${Number(item.creditAmount).toFixed(2)}</div>
          <div><span class="font-semibold">Totale:</span> &euro;${Number(item.totalAmount).toFixed(2)}</div>
          <div><span class="font-semibold">Stripe PI:</span> <code class="text-xs">${escapeHtml(item.stripePaymentIntentId || '-')}</code></div>
        </div>
        <div class="flex gap-2">
          <span class="px-2 py-0.5 rounded-full text-xs font-semibold ${reasonBadge.bg} ${reasonBadge.text}">${reasonBadge.label}</span>
          <span class="px-2 py-0.5 rounded-full text-xs font-semibold ${statusBadge.bg} ${statusBadge.text}">${statusBadge.label}</span>
          ${item.resolution ? `<span class="px-2 py-0.5 rounded-full text-xs font-semibold bg-gray-100 text-gray-600">${resolutionLabel}</span>` : ''}
        </div>
        ${item.resolutionNotes ? `<div class="p-2 bg-brand-surface-container rounded text-sm">Note: ${escapeHtml(item.resolutionNotes)}</div>` : ''}
        ${item.failureMessage ? `<div class="p-2 bg-red-50 dark:bg-red-900/30 rounded text-sm text-red-700 dark:text-red-300">Errore: ${escapeHtml(item.failureMessage)}</div>` : ''}

        ${item.status !== 'Resolved' ? `
        <div class="border-t pt-3 space-y-3">
          <p class="text-sm font-semibold">Decisione operatore</p>
          <div class="flex gap-3">
            <button type="button" data-review-decision="RefundFullSameMethod" data-review-id="${escapeHtml(reviewId)}" class="px-3 py-1.5 bg-green-600 text-white rounded text-sm hover:bg-green-700">Rimborsa</button>
            <button type="button" data-review-decision="NoRefund" data-review-id="${escapeHtml(reviewId)}" class="px-3 py-1.5 bg-red-600 text-white rounded text-sm hover:bg-red-700">Non rimborsare</button>
            <button type="button" data-review-decision="Defer" data-review-id="${escapeHtml(reviewId)}" class="px-3 py-1.5 bg-gray-400 text-white rounded text-sm hover:bg-gray-500">Rinvia</button>
          </div>
          <div><textarea id="review-notes" rows="2" class="w-full rounded border border-brand-outline-variant bg-brand-surface-container-low px-3 py-2 text-sm" placeholder="Motivazione operatore (obbligatoria per 'Non rimborsare')"></textarea></div>
          <label class="flex items-start gap-2 text-xs text-brand-on-surface-variant">
            <input id="review-send-email" type="checkbox" class="rounded border-brand-outline-variant text-brand-gold focus:ring-brand-gold mt-0.5">
            <span>Invia email transazionale all'utente dopo questa decisione. Il messaggio userà lo stesso stato rimborso mostrato qui.</span>
          </label>
        </div>` : ''}
      </div>`;
  } catch (error) {
    renderTextMessage(content, `Errore: ${error.message || 'Caricamento fallito'}`, 'text-red-600');
  }
}

async function resolveReview(reviewId, decision) {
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
}

function escapeHtml(text) {
  if (!text) return '';
  return String(text).replace(/&/g, '&amp;').replace(/'/g, '&#39;').replace(/"/g, '&quot;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
}

