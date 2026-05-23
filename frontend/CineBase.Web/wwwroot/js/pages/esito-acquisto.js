let orderId = null;
let ordine = null;
let pollingInterval = null;
let returnFlags = { success: false, cancelled: false };

function setButtonIconText(button, iconClass, text) {
  if (!button) return;
  button.replaceChildren();
  const icon = document.createElement('i');
  icon.className = iconClass;
  button.append(icon, document.createTextNode(text));
}

function createIcon(className) {
  const icon = document.createElement('i');
  icon.className = className;
  return icon;
}

function createDetailRow(label, content, valueClassName = 'font-medium text-brand-on-surface') {
  const row = document.createElement('div');
  row.className = 'flex justify-between text-sm';

  const labelElement = document.createElement('span');
  labelElement.className = 'text-brand-on-surface-variant';
  labelElement.textContent = label;

  const valueElement = document.createElement('span');
  valueElement.className = valueClassName;

  if (content instanceof Node) {
    valueElement.appendChild(content);
  } else {
    valueElement.textContent = String(content ?? '');
  }

  row.append(labelElement, valueElement);
  return row;
}

function createStatoBadge(stato) {
  const badgeMap = {
    Paid: {
      className: 'inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-semibold bg-emerald-500/15 text-emerald-500',
      iconClass: 'fa-solid fa-check text-[10px]',
      label: 'Pagato'
    },
    Pending: {
      className: 'inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-semibold bg-amber-500/15 text-amber-500',
      iconClass: 'fa-solid fa-clock text-[10px]',
      label: 'In attesa'
    },
    CheckoutInProgress: {
      className: 'inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-semibold bg-blue-500/15 text-blue-500',
      iconClass: 'fa-solid fa-spinner fa-spin text-[10px]',
      label: 'Checkout in corso'
    },
    Failed: {
      className: 'inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-semibold bg-red-500/15 text-red-500',
      iconClass: 'fa-solid fa-xmark text-[10px]',
      label: 'Fallito'
    },
    Cancelled: {
      className: 'inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-semibold bg-brand-on-surface-variant/15 text-brand-on-surface-variant',
      iconClass: 'fa-solid fa-ban text-[10px]',
      label: 'Annullato'
    },
    Expired: {
      className: 'inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-semibold bg-brand-on-surface-variant/15 text-brand-on-surface-variant',
      iconClass: 'fa-solid fa-hourglass-end text-[10px]',
      label: 'Scaduto'
    }
  };

  const config = badgeMap[stato];
  if (!config) {
    return document.createTextNode(String(stato ?? ''));
  }

  const badge = document.createElement('span');
  badge.className = config.className;
  badge.append(createIcon(config.iconClass), document.createTextNode(config.label));
  return badge;
}

document.addEventListener('DOMContentLoaded', async () => {
  await (Auth?.whenReady?.() || Promise.resolve());
  if (!Auth?.isLoggedIn?.()) {
    const redirectUrl = window.location.pathname + window.location.search;
    if (Auth?.redirectToLogin) {
      Auth.redirectToLogin(redirectUrl);
    } else {
      const loginPath = window.Routes?.getPath?.(window.Routes.NAMES.ACCEDI) || '/accedi';
      window.location.replace(`${loginPath}?redirect=${encodeURIComponent(redirectUrl)}`);
    }
    return;
  }

  const params = new URLSearchParams(window.location.search);
  const routeParams = window.Routes?.getParams?.(window.location.pathname)?.params || {};
  orderId = parseInt(routeParams.orderId, 10);
  returnFlags = {
    success: params.get('success') === 'true',
    cancelled: params.get('cancelled') === 'true'
  };

  if (!orderId) {
    showError('Parametro orderId mancante');
    return;
  }

  if (returnFlags.success) {
    await reconcileAfterStripeReturn();
  }

  if (returnFlags.cancelled) {
    await cancelAfterStripeReturn();
  }

  await loadOrdine();
});

async function reconcileAfterStripeReturn() {
  try {
    await API.reconcileCheckoutSession(orderId);
  } catch {
    // Il webhook potrebbe non essere ancora arrivato; il polling sotto gestira la convergenza.
  }
}

async function cancelAfterStripeReturn() {
  try {
    await API.cancelOrdine(orderId);
  } catch (error) {
    if (error?.status === 404 || error?.status === 409) {
      return;
    }

    throw error;
  }
}

async function loadOrdine() {
  try {
    ordine = await API.getOrdine(orderId);
    if (!ordine) {
      showError('Ordine non trovato');
      return;
    }
    renderEsito();
  } catch (error) {
    showError(error.message || 'Errore caricamento ordine');
  }
}

function renderEsito() {
  document.getElementById('loading-state').classList.add('hidden');
  document.getElementById('main-content').classList.remove('hidden');

  if (pollingInterval) {
    clearInterval(pollingInterval);
    pollingInterval = null;
  }

  renderHeader();
  renderOrderDetails();
  renderTickets();
  renderEmailStatus();
  setupActions();
}

function renderHeader() {
  const stato = ordine.stato;
  const successHeader = document.getElementById('success-header');
  const pendingHeader = document.getElementById('pending-header');
  const failedHeader = document.getElementById('failed-header');

  successHeader.classList.add('hidden');
  pendingHeader.classList.add('hidden');
  failedHeader.classList.add('hidden');

  if (stato === 'Paid') {
    successHeader.classList.remove('hidden');
  } else if (stato === 'Pending' || stato === 'CheckoutInProgress') {
    pendingHeader.classList.remove('hidden');

    if (stato === 'CheckoutInProgress') {
      const h1 = pendingHeader.querySelector('h1');
      const p = pendingHeader.querySelector('p');
      if (h1) h1.textContent = 'Verifica pagamento in corso...';
      if (p) p.textContent = 'Stiamo verificando il pagamento con Stripe';
    } else {
      const h1 = pendingHeader.querySelector('h1');
      const p = pendingHeader.querySelector('p');
      if (h1) h1.textContent = 'Pagamento in elaborazione';
      if (p) p.textContent = 'Attendi la conferma del pagamento';
    }

    pollingInterval = setInterval(async () => {
      try {
        let updatedOrdine;

        if (returnFlags.success) {
          const checkoutStatus = await API.reconcileCheckoutSession(orderId);
          updatedOrdine = checkoutStatus?.ordine || await API.getOrdine(orderId);
        } else if (ordine.stato === 'CheckoutInProgress') {
          const checkoutStatus = await API.getCheckoutStatus(orderId);
          updatedOrdine = checkoutStatus?.ordine || await API.getOrdine(orderId);
        } else {
          updatedOrdine = await API.getOrdine(orderId);
        }

        if (updatedOrdine && updatedOrdine.stato !== ordine.stato) {
          ordine = updatedOrdine;
          renderEsito();
        } else if (updatedOrdine && updatedOrdine.stato === 'Paid' && ordine.stato === 'Paid') {
          ordine = updatedOrdine;
          renderEsito();
        }
      } catch {
      }
    }, 3000);
  } else if (stato === 'Cancelled') {
    failedHeader.classList.remove('hidden');
    const h1 = failedHeader.querySelector('h1');
    const p = failedHeader.querySelector('p');
    if (h1) h1.textContent = 'Pagamento annullato';
    if (p) p.textContent = 'Il pagamento e stato annullato e i posti riservati sono stati rilasciati. Puoi riprovare quando vuoi.';
  } else if (stato === 'Expired') {
    failedHeader.classList.remove('hidden');
    const h1 = failedHeader.querySelector('h1');
    const p = failedHeader.querySelector('p');
    if (h1) h1.textContent = 'Ordine scaduto';
    if (p) p.textContent = 'Il tempo per completare il pagamento e scaduto e i posti riservati sono stati rilasciati.';
  } else {
    failedHeader.classList.remove('hidden');
  }
}

function renderOrderDetails() {
  document.getElementById('order-code').textContent = ordine.codiceOrdine;

  const startDate = parseUtcDateTime(ordine.startAtUtc);
  const dateOptions = { weekday: 'short', day: 'numeric', month: 'long', year: 'numeric', hour: '2-digit', minute: '2-digit' };
  const dateStr = startDate.toLocaleDateString('it-IT', dateOptions);

  const container = document.getElementById('order-details');
  if (!container) return;

  container.replaceChildren(
    createDetailRow('Film', ordine.filmTitolo),
    createDetailRow('Cinema', ordine.cinemaNome),
    createDetailRow('Sala', ordine.salaNome),
    createDetailRow('Data e ora', dateStr),
    createDetailRow('Numero biglietti', ordine.numeroBiglietti),
    createDetailRow('Stato', createStatoBadge(ordine.stato), 'font-medium')
  );

  document.getElementById('detail-importo-carta').textContent = formatCurrency(ordine.importoCarta || 0);
  document.getElementById('detail-importo-credito').textContent = formatCurrency(ordine.importoCredito || 0);
  document.getElementById('detail-totale').textContent = formatCurrency(ordine.totaleLordo);
}

function renderTickets() {
  const container = document.getElementById('tickets-list');
  const tickets = ordine.biglietti || [];

  document.getElementById('tickets-count').textContent = `${tickets.length} bigliett${tickets.length === 1 ? 'o' : 'i'}`;

  if (!tickets.length) {
    const emptyMessage = document.createElement('p');
    emptyMessage.className = 'text-sm text-brand-on-surface-variant text-center py-4';
    emptyMessage.textContent = 'Nessun biglietto emesso';
    container.replaceChildren(emptyMessage);
    return;
  }

  const fragment = document.createDocumentFragment();

  tickets.forEach((ticket) => {
    const card = document.createElement('div');
    card.className = 'flex items-center justify-between p-3 rounded-xl border border-brand-outline-variant/20 bg-brand-surface-container-low';

    const left = document.createElement('div');
    left.className = 'flex items-center gap-3';

    const iconWrapper = document.createElement('div');
    iconWrapper.className = 'flex-shrink-0 w-10 h-10 rounded-lg bg-brand-gold/15 flex items-center justify-center';
    iconWrapper.appendChild(createIcon('fa-solid fa-ticket text-brand-gold'));

    const details = document.createElement('div');
    const position = document.createElement('p');
    position.className = 'font-semibold text-brand-on-surface text-sm';
    position.textContent = `${ticket.settore || ''} - Fila ${ticket.fila ?? ''}, Posto ${ticket.numero ?? ''}`;
    const code = document.createElement('p');
    code.className = 'text-xs text-brand-on-surface-variant font-mono';
    code.textContent = ticket.codiceBiglietto || '';
    details.append(position, code);

    left.append(iconWrapper, details);

    const right = document.createElement('div');
    right.className = 'text-right';

    const price = document.createElement('p');
    price.className = 'font-semibold text-brand-gold text-sm';
    price.textContent = formatCurrency(ticket.prezzoTotale);

    const status = document.createElement('p');
    status.className = `text-xs ${ticket.stato === 'Issued' ? 'text-emerald-500' : ticket.stato === 'Validated' ? 'text-blue-500' : 'text-brand-on-surface-variant'}`;
    status.textContent = getStatoBiglietto(ticket.stato);

    right.append(price, status);
    card.append(left, right);
    fragment.appendChild(card);
  });

  container.replaceChildren(fragment);
}

function renderEmailStatus() {
  const card = document.getElementById('email-status-card');
  const icon = document.getElementById('email-status-icon');
  const text = document.getElementById('email-status-text');
  const detail = document.getElementById('email-status-detail');

  if (ordine.stato !== 'Paid') {
    card.classList.add('hidden');
    return;
  }

  card.classList.remove('hidden');

  if (ordine.ticketEmailSentAtUtc) {
    const sentDate = parseUtcDateTime(ordine.ticketEmailSentAtUtc);
    icon.className = 'fa-solid fa-circle-check text-emerald-500 text-lg';
    text.textContent = 'Email di conferma inviata';
    detail.textContent = `Inviata il ${sentDate.toLocaleDateString('it-IT', { day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' })}`;
  } else if (ordine.ticketEmailLastError) {
    icon.className = 'fa-solid fa-triangle-exclamation text-amber-500 text-lg';
    text.textContent = 'Invio email non riuscito';
    detail.textContent = 'Puoi scaricare il PDF dei biglietti qui sotto';
  } else {
    icon.className = 'fa-solid fa-paper-plane text-blue-500 text-lg';
    text.textContent = 'Email in fase di invio';
    detail.textContent = 'Riceverai i biglietti via email a breve';
  }
}

function setupActions() {
  const btnPdf = document.getElementById('btn-download-pdf');
  btnPdf.addEventListener('click', async () => {
    btnPdf.disabled = true;
    setButtonIconText(btnPdf, 'fa-solid fa-spinner fa-spin mr-2', 'Download in corso...');

    try {
      const blob = await API.getOrdinePdf(orderId);
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `biglietti-${ordine.codiceOrdine}.pdf`;
      document.body.appendChild(a);
      a.click();
      document.body.removeChild(a);
      URL.revokeObjectURL(url);
    } catch (error) {
      showToast('Errore nel download del PDF', 'danger');
    } finally {
      btnPdf.disabled = false;
      setButtonIconText(btnPdf, 'fa-solid fa-file-pdf mr-2', 'Scarica PDF');
    }
  });
}

function getStatoBiglietto(stato) {
  switch (stato) {
    case 'Issued': return 'Emesso';
    case 'Validated': return 'Validato';
    case 'Cancelled': return 'Annullato';
    default: return stato;
  }
}

function formatCurrency(amount) {
  return new Intl.NumberFormat('it-IT', { style: 'currency', currency: 'EUR' }).format(amount);
}

function showError(message) {
  document.getElementById('loading-state').classList.add('hidden');
  document.getElementById('error-state').classList.remove('hidden');
  document.getElementById('main-content').classList.add('hidden');
  const msgEl = document.getElementById('error-message');
  if (msgEl) msgEl.textContent = message;
}
