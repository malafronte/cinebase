let orderId = null;
let ordine = null;
let creditoData = null;
let frontendConfig = null;

function escapeHtml(value) {
  return String(value == null ? '' : value)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function setButtonContent(button, iconClass, text, textElementId = null) {
  if (!button) return;
  button.replaceChildren();
  const icon = document.createElement('i');
  icon.className = iconClass;
  button.appendChild(icon);
  if (textElementId) {
    const span = document.createElement('span');
    span.id = textElementId;
    span.textContent = text;
    button.appendChild(span);
    return;
  }
  button.appendChild(document.createTextNode(text));
}

document.addEventListener('DOMContentLoaded', async () => {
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

  const routeParams = window.Routes?.getParams?.(window.location.pathname)?.params || {};
  orderId = parseInt(routeParams.orderId, 10);

  if (!orderId) {
    showError('Parametro orderId mancante');
    return;
  }

  await Promise.all([loadOrdine(), loadCredito(), loadFrontendConfig()]);

  if (!ordine) return;
  if (ordine.stato !== 'Pending') {
    window.location.href = getEsitoPath(ordine.id);
    return;
  }

  renderOrderSummary();
  setupPaymentOptions();
  setupActions();
});

async function loadFrontendConfig() {
  try {
    frontendConfig = await API.getFrontendConfig();
  } catch {
    frontendConfig = null;
  }
}

async function loadOrdine() {
  try {
    ordine = await API.getOrdine(orderId);
    if (!ordine) {
      showError('Ordine non trovato');
      return;
    }
  } catch (error) {
    showError(error.message || 'Errore caricamento ordine');
  }
}

async function loadCredito() {
  try {
    creditoData = await API.getCreditoMe();
  } catch {
    creditoData = { saldoAttuale: 0 };
  }
}

function renderOrderSummary() {
  hideLoading();
  document.getElementById('main-content').classList.remove('hidden');

  document.getElementById('credit-balance').textContent = formatCurrency(creditoData?.saldoAttuale || 0);

  const container = document.getElementById('order-summary');
  const startDate = new Date(ordine.startAtUtc);
  const dateOptions = { weekday: 'short', day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' };
  const dateStr = startDate.toLocaleDateString('it-IT', dateOptions);

  container.innerHTML = `
    <div class="flex justify-between text-sm">
      <span class="text-brand-on-surface-variant">Film</span>
      <span class="font-medium text-brand-on-surface">${escapeHtml(ordine.filmTitolo)}</span>
    </div>
    <div class="flex justify-between text-sm">
      <span class="text-brand-on-surface-variant">Cinema</span>
      <span class="font-medium text-brand-on-surface">${escapeHtml(ordine.cinemaNome)}</span>
    </div>
    <div class="flex justify-between text-sm">
      <span class="text-brand-on-surface-variant">Sala</span>
      <span class="font-medium text-brand-on-surface">${escapeHtml(ordine.salaNome)}</span>
    </div>
    <div class="flex justify-between text-sm">
      <span class="text-brand-on-surface-variant">Data e ora</span>
      <span class="font-medium text-brand-on-surface">${escapeHtml(dateStr)}</span>
    </div>
    <div class="flex justify-between text-sm">
      <span class="text-brand-on-surface-variant">Numero biglietti</span>
      <span class="font-medium text-brand-on-surface">${escapeHtml(ordine.numeroBiglietti)}</span>
    </div>
    <div class="flex justify-between text-sm">
      <span class="text-brand-on-surface-variant">Codice ordine</span>
      <span class="font-mono text-brand-on-surface">${escapeHtml(ordine.codiceOrdine)}</span>
    </div>
  `;

  document.getElementById('order-total').textContent = formatCurrency(ordine.totaleLordo);
  updatePayButtonText();
}

function setupPaymentOptions() {
  const saldo = creditoData?.saldoAttuale || 0;
  const totale = ordine?.totaleLordo || 0;

  const optionCredito = document.getElementById('option-credito');
  const optionMisto = document.getElementById('option-misto');
  const creditOnlyDesc = document.getElementById('credit-only-desc');

  if (saldo < totale) {
    optionCredito.querySelector('input').disabled = true;
    optionCredito.classList.add('opacity-50', 'cursor-not-allowed');
    creditOnlyDesc.textContent = `Credito insufficiente (disponibili ${formatCurrency(saldo)})`;
  }

  if (saldo <= 0) {
    optionMisto.querySelector('input').disabled = true;
    optionMisto.classList.add('opacity-50', 'cursor-not-allowed');
  }

  const slider = document.getElementById('credit-slider');
  slider.max = Math.min(saldo, totale);
  slider.value = 0;

  document.querySelectorAll('input[name="payment-method"]').forEach(radio => {
    radio.addEventListener('change', () => {
      onPaymentMethodChange(radio.value);
    });
  });

  slider.addEventListener('input', () => {
    updateSplitDisplay();
  });
}

function onPaymentMethodChange(method) {
  const stripeInfoSection = document.getElementById('stripe-info-section');
  const sliderSection = document.getElementById('credit-slider-section');
  const saldo = creditoData?.saldoAttuale || 0;
  const totale = ordine?.totaleLordo || 0;

  sliderSection.classList.add('hidden');
  stripeInfoSection.classList.add('hidden');

  switch (method) {
    case 'carta':
      stripeInfoSection.classList.remove('hidden');
      break;
    case 'credito':
      break;
    case 'misto':
      sliderSection.classList.remove('hidden');
      stripeInfoSection.classList.remove('hidden');
      const slider = document.getElementById('credit-slider');
      slider.max = Math.min(saldo, totale);
      slider.value = Math.min(saldo, totale);
      updateSplitDisplay();
      break;
  }

  updatePayButtonText();
}

function updateSplitDisplay() {
  const slider = document.getElementById('credit-slider');
  const creditAmount = parseFloat(slider.value);
  const totale = ordine?.totaleLordo || 0;
  const cardAmount = totale - creditAmount;

  document.getElementById('credit-amount-label').textContent = `Credito: ${formatCurrency(creditAmount)}`;
  document.getElementById('card-amount-label').textContent = `Carta: ${formatCurrency(cardAmount)}`;

  updatePayButtonText();
}

function updatePayButtonText() {
  const method = document.querySelector('input[name="payment-method"]:checked')?.value || 'carta';
  const totale = ordine?.totaleLordo || 0;
  let amount = totale;

  if (method === 'credito') {
    amount = totale;
  } else if (method === 'misto') {
    const slider = document.getElementById('credit-slider');
    const creditUsed = parseFloat(slider?.value || 0);
    amount = totale - creditUsed;
  }

  const btnText = document.getElementById('pay-button-text');
  if (method === 'credito') {
    btnText.textContent = `Paga ${formatCurrency(totale)} con credito`;
  } else if (method === 'misto' && amount <= 0) {
    btnText.textContent = `Paga ${formatCurrency(totale)} con credito`;
  } else {
    btnText.textContent = `Paga ${formatCurrency(amount)} con carta`;
  }
}

function setupActions() {
  const btnPay = document.getElementById('btn-pay');
  const btnCancel = document.getElementById('btn-cancel');

  btnPay.addEventListener('click', async () => {
    const acceptCheckbox = document.getElementById('accept-checkout-terms');
    const legalError = document.getElementById('checkout-legal-error');
    if (acceptCheckbox && !acceptCheckbox.checked) {
      if (legalError) {
        legalError.textContent = 'Devi accettare le Condizioni di Vendita e l\'Informativa Privacy per proseguire.';
        legalError.classList.remove('hidden');
      }
      return;
    }
    if (legalError) legalError.classList.add('hidden');
    await handlePayment();
  });

  btnCancel.addEventListener('click', async () => {
    btnCancel.disabled = true;
    setButtonContent(btnCancel, 'fa-solid fa-spinner fa-spin mr-2', 'Annullamento...');

    try {
      await API.cancelOrdine(orderId);
      window.location.href = getPostiPath(ordine?.showId);
    } catch (error) {
      handleApiError(error);
      btnCancel.disabled = false;
      setButtonContent(btnCancel, 'fa-solid fa-arrow-left mr-2', 'Annulla e torna ai posti');
    }
  });
}

async function handlePayment() {
  const btnPay = document.getElementById('btn-pay');
  btnPay.disabled = true;
  setButtonContent(btnPay, 'fa-solid fa-spinner fa-spin mr-2', 'Elaborazione pagamento...');

  try {
    const method = document.querySelector('input[name="payment-method"]:checked')?.value || 'carta';
    let importoCreditoRichiesto = null;

    if (method === 'credito') {
      importoCreditoRichiesto = ordine.totaleLordo;
    } else if (method === 'misto') {
      const slider = document.getElementById('credit-slider');
      importoCreditoRichiesto = parseFloat(slider.value);
    }

    if (method === 'credito' && (creditoData?.saldoAttuale || 0) >= ordine.totaleLordo) {
      const metodoPagamento = 'Credito';
      const idempotencyKey = `pay-${orderId}-${Date.now()}`;
      const result = await API.payOrdine(orderId, metodoPagamento, importoCreditoRichiesto, idempotencyKey);

      if (result.statoPagamento === 'Paid' || result.ordine?.stato === 'Paid') {
        window.location.href = getEsitoPath(orderId, { success: 'true' });
      } else {
        showToast(result.messaggio || 'Pagamento in elaborazione', 'info');
        setTimeout(() => {
          window.location.href = getEsitoPath(orderId);
        }, 2000);
      }
      return;
    }

    if (method === 'misto' && importoCreditoRichiesto > 0 && (creditoData?.saldoAttuale || 0) >= importoCreditoRichiesto) {
      const idempotencyKey = `checkout-${orderId}-${Date.now()}`;
      const session = await API.createStripeCheckoutSession(orderId, {
        metodoPagamento: 'Misto',
        importoCreditoRichiesto
      }, idempotencyKey);

      if (session?.stripeCheckoutUrl) {
        window.location.href = session.stripeCheckoutUrl;
        return;
      }

      showToast('Errore nella creazione della sessione Stripe Checkout', 'danger');
      btnPay.disabled = false;
      setButtonContent(btnPay, 'fa-solid fa-lock mr-2', 'Riprova pagamento', 'pay-button-text');
      return;
    }

    const idempotencyKey = `checkout-${orderId}-${Date.now()}`;
    const session = await API.createStripeCheckoutSession(orderId, {
      metodoPagamento: 'Carta'
    }, idempotencyKey);

    if (session?.stripeCheckoutUrl) {
      window.location.href = session.stripeCheckoutUrl;
    } else {
      showToast('Errore nella creazione della sessione di pagamento', 'danger');
      btnPay.disabled = false;
      setButtonContent(btnPay, 'fa-solid fa-lock mr-2', 'Riprova pagamento', 'pay-button-text');
    }
  } catch (error) {
    handleApiError(error);
    btnPay.disabled = false;
    setButtonContent(btnPay, 'fa-solid fa-lock mr-2', 'Riprova pagamento', 'pay-button-text');
    updatePayButtonText();
  }
}

function getStripePublishableKey() {
  const configKey = frontendConfig?.stripePublishableKey;
  if (configKey) return configKey;
  return '';
}

function getPostiPath(showId) {
  return window.Routes?.getPath?.(window.Routes.NAMES.PRENOTAZIONE_POSTI, { showId }) || `/prenotazione/posti/${encodeURIComponent(showId)}`;
}

function getEsitoPath(id, query) {
  const path = window.Routes?.getPath?.(window.Routes.NAMES.PRENOTAZIONE_ESITO, { orderId: id }) || `/prenotazione/esito/${encodeURIComponent(id)}`;
  return window.Routes?.appendQuery?.(path, query) || `${path}${query?.success ? '?success=true' : ''}`;
}

function formatCurrency(amount) {
  return new Intl.NumberFormat('it-IT', { style: 'currency', currency: 'EUR' }).format(amount);
}

function hideLoading() {
  document.getElementById('loading-state').classList.add('hidden');
}

function showError(message) {
  document.getElementById('loading-state').classList.add('hidden');
  document.getElementById('error-state').classList.remove('hidden');
  document.getElementById('main-content').classList.add('hidden');
  const msgEl = document.getElementById('error-message');
  if (msgEl) msgEl.textContent = message;
}
