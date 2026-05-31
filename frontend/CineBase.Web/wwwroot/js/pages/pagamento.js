let orderId = null;
let ordine = null;
let creditoData = null;
let frontendConfig = null;
let stripeCheckoutEnabled = false;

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

function createSummaryRow(label, value, valueClassName = 'font-medium text-brand-on-surface') {
  const row = document.createElement('div');
  row.className = 'flex justify-between text-sm';

  const labelElement = document.createElement('span');
  labelElement.className = 'text-brand-on-surface-variant';
  labelElement.textContent = label;

  const valueElement = document.createElement('span');
  valueElement.className = valueClassName;
  valueElement.textContent = String(value ?? '');

  row.append(labelElement, valueElement);
  return row;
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
    stripeCheckoutEnabled = frontendConfig?.stripeCheckoutEnabled === true;
  } catch {
    frontendConfig = null;
    stripeCheckoutEnabled = false;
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
  if (!container) return;

  const startDate = parseUtcDateTime(ordine.startAtUtc);
  const dateOptions = { weekday: 'short', day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' };
  const dateStr = startDate.toLocaleDateString('it-IT', dateOptions);

  container.replaceChildren(
    createSummaryRow('Film', ordine.filmTitolo),
    createSummaryRow('Cinema', ordine.cinemaNome),
    createSummaryRow('Sala', ordine.salaNome),
    createSummaryRow('Data e ora', dateStr),
    createSummaryRow('Numero biglietti', ordine.numeroBiglietti),
    createSummaryRow('Codice ordine', ordine.codiceOrdine, 'font-mono text-brand-on-surface')
  );

  document.getElementById('order-total').textContent = formatCurrency(ordine.totaleLordo);
  updatePayButtonText();
}

function setupPaymentOptions() {
  const saldo = creditoData?.saldoAttuale || 0;
  const totale = ordine?.totaleLordo || 0;

  const optionCard = document.getElementById('option-card');
  const optionCredito = document.getElementById('option-credito');
  const optionMisto = document.getElementById('option-misto');
  const creditOnlyDesc = document.getElementById('credit-only-desc');
  const stripeDisabledNotice = document.getElementById('stripe-disabled-notice');

  if (saldo < totale) {
    optionCredito.querySelector('input').disabled = true;
    optionCredito.classList.add('opacity-50', 'cursor-not-allowed');
    creditOnlyDesc.textContent = `Credito insufficiente (disponibili ${formatCurrency(saldo)})`;
  }

  if (saldo <= 0) {
    optionMisto.querySelector('input').disabled = true;
    optionMisto.classList.add('opacity-50', 'cursor-not-allowed');
  }

  if (!stripeCheckoutEnabled) {
    optionCard?.querySelector('input')?.setAttribute('disabled', 'disabled');
    optionCard?.classList.add('opacity-50', 'cursor-not-allowed');
    optionMisto?.querySelector('input')?.setAttribute('disabled', 'disabled');
    optionMisto?.classList.add('opacity-50', 'cursor-not-allowed');
    stripeDisabledNotice?.classList.remove('hidden');

    if (document.querySelector('input[name="payment-method"]:checked')?.value !== 'credito' && !optionCredito.querySelector('input').disabled) {
      optionCredito.querySelector('input').checked = true;
    }
  } else {
    stripeDisabledNotice?.classList.add('hidden');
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

  onPaymentMethodChange(document.querySelector('input[name="payment-method"]:checked')?.value || 'carta');
}

function onPaymentMethodChange(method) {
  const stripeInfoSection = document.getElementById('stripe-info-section');
  const sliderSection = document.getElementById('credit-slider-section');
  const saldo = creditoData?.saldoAttuale || 0;
  const totale = ordine?.totaleLordo || 0;

  sliderSection.classList.add('hidden');
  if (stripeCheckoutEnabled) {
    stripeInfoSection.classList.add('hidden');
  } else {
    stripeInfoSection.classList.remove('hidden');
  }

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
  if (!btnText) return;

  if (!stripeCheckoutEnabled && method !== 'credito') {
    btnText.textContent = 'Carta non disponibile nella baseline locale';
    return;
  }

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
  const method = document.querySelector('input[name="payment-method"]:checked')?.value || 'carta';

  if (!stripeCheckoutEnabled && method !== 'credito') {
    showToast('I pagamenti con carta e il pagamento misto non sono disponibili nella baseline locale. Configura Stripe in `.env.docker` per abilitarli.', 'warning');
    return;
  }

  btnPay.disabled = true;
  setButtonContent(btnPay, 'fa-solid fa-spinner fa-spin mr-2', 'Elaborazione pagamento...');

  try {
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
  if (!stripeCheckoutEnabled) return '';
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
