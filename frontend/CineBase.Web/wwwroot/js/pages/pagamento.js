let orderId = null;
let ordine = null;
let creditoData = null;
let stripe = null;
let cardElement = null;
let frontendConfig = null;

document.addEventListener('DOMContentLoaded', async () => {
  if (!Auth?.isLoggedIn?.()) {
    window.location.replace('/login.html?redirect=' + encodeURIComponent(window.location.pathname + window.location.search));
    return;
  }

  const params = new URLSearchParams(window.location.search);
  orderId = parseInt(params.get('orderId'));

  if (!orderId) {
    showError('Parametro orderId mancante');
    return;
  }

  await Promise.all([loadOrdine(), loadCredito(), loadFrontendConfig()]);
  await initStripe();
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
    if (ordine.stato !== 'Pending') {
      window.location.href = `/esito-acquisto.html?orderId=${ordine.id}`;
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

async function initStripe() {
  const pkKey = getStripePublishableKey();
  if (!pkKey) {
    const stripeSection = document.getElementById('stripe-form-section');
    const errorEl = document.getElementById('stripe-error');
    if (stripeSection && errorEl) {
      errorEl.textContent = 'Configurazione Stripe publishable key mancante. Controlla STRIPE_PUBLISHABLE_API_KEY nel backend.';
      errorEl.classList.remove('hidden');
    }
    return;
  }

  stripe = Stripe(pkKey);
  const elements = stripe.elements();
  cardElement = elements.create('card', {
    style: {
      base: {
        fontFamily: 'Inter, sans-serif',
        fontSize: '16px',
        color: 'var(--brand-on-surface)',
        '::placeholder': { color: 'var(--brand-on-surface-variant)' }
      },
      invalid: { color: 'var(--brand-error)' }
    }
  });

  const mountTarget = document.getElementById('stripe-card-element');
  if (!mountTarget) return;
  mountTarget.innerHTML = '';
  cardElement.mount(mountTarget);
  cardElement.on('change', (event) => {
    const errorEl = document.getElementById('stripe-error');
    if (event.error) {
      errorEl.textContent = event.error.message;
      errorEl.classList.remove('hidden');
    } else {
      errorEl.classList.add('hidden');
    }
  });
}

function getStripePublishableKey() {
  const configKey = frontendConfig?.stripePublishableKey;
  if (configKey) return configKey;
  return '';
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
      <span class="font-medium text-brand-on-surface">${ordine.filmTitolo}</span>
    </div>
    <div class="flex justify-between text-sm">
      <span class="text-brand-on-surface-variant">Cinema</span>
      <span class="font-medium text-brand-on-surface">${ordine.cinemaNome}</span>
    </div>
    <div class="flex justify-between text-sm">
      <span class="text-brand-on-surface-variant">Sala</span>
      <span class="font-medium text-brand-on-surface">${ordine.salaNome}</span>
    </div>
    <div class="flex justify-between text-sm">
      <span class="text-brand-on-surface-variant">Data e ora</span>
      <span class="font-medium text-brand-on-surface">${dateStr}</span>
    </div>
    <div class="flex justify-between text-sm">
      <span class="text-brand-on-surface-variant">Numero biglietti</span>
      <span class="font-medium text-brand-on-surface">${ordine.numeroBiglietti}</span>
    </div>
    <div class="flex justify-between text-sm">
      <span class="text-brand-on-surface-variant">Codice ordine</span>
      <span class="font-mono text-brand-on-surface">${ordine.codiceOrdine}</span>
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
  const stripeSection = document.getElementById('stripe-form-section');
  const sliderSection = document.getElementById('credit-slider-section');
  const saldo = creditoData?.saldoAttuale || 0;
  const totale = ordine?.totaleLordo || 0;

  sliderSection.classList.add('hidden');
  stripeSection.classList.remove('hidden');

  switch (method) {
    case 'carta':
      break;
    case 'credito':
      stripeSection.classList.add('hidden');
      break;
    case 'misto':
      sliderSection.classList.remove('hidden');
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

  const stripeSection = document.getElementById('stripe-form-section');
  if (cardAmount <= 0) {
    stripeSection.classList.add('hidden');
  } else {
    stripeSection.classList.remove('hidden');
  }

  updatePayButtonText();
}

function updatePayButtonText() {
  const method = document.querySelector('input[name="payment-method"]:checked')?.value || 'carta';
  const totale = ordine?.totaleLordo || 0;
  const saldo = creditoData?.saldoAttuale || 0;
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
    await handlePayment();
  });

  btnCancel.addEventListener('click', async () => {
    btnCancel.disabled = true;
    btnCancel.innerHTML = '<i class="fa-solid fa-spinner fa-spin mr-2"></i>Annullamento...';

    try {
      await API.cancelOrdine(orderId);
      window.location.href = `/acquista.html?showId=${ordine?.showId}`;
    } catch (error) {
      handleApiError(error);
      btnCancel.disabled = false;
      btnCancel.innerHTML = '<i class="fa-solid fa-arrow-left mr-2"></i>Annulla e torna ai posti';
    }
  });
}

async function handlePayment() {
  const btnPay = document.getElementById('btn-pay');
  btnPay.disabled = true;
  btnPay.innerHTML = '<i class="fa-solid fa-spinner fa-spin mr-2"></i>Elaborazione pagamento...';

  try {
    const method = document.querySelector('input[name="payment-method"]:checked')?.value || 'carta';
    let importoCreditoRichiesto = null;

    if (method === 'credito') {
      importoCreditoRichiesto = ordine.totaleLordo;
    } else if (method === 'misto') {
      const slider = document.getElementById('credit-slider');
      importoCreditoRichiesto = parseFloat(slider.value);
    }

    const metodoPagamento = method === 'carta' ? 'Carta' :
                            method === 'credito' ? 'Credito' : 'Misto';

    const idempotencyKey = `pay-${orderId}-${Date.now()}`;
    const result = await API.payOrdine(orderId, metodoPagamento, importoCreditoRichiesto, idempotencyKey);

    if ((method === 'carta' || method === 'misto') && !stripe && (result.requiresCardAction || result.stripeClientSecret)) {
      throw { status: 500, message: 'Stripe non inizializzato correttamente. Verifica la publishable key esposta dal backend.' };
    }

    if (result.requiresCardAction && result.stripeClientSecret && stripe) {
      const { error, paymentIntent } = await stripe.confirmCardPayment(result.stripeClientSecret, {
        payment_method: { card: cardElement }
      });

      if (error) {
        showToast(error.message || 'Errore nel pagamento con carta', 'danger');
        btnPay.disabled = false;
        btnPay.innerHTML = '<i class="fa-solid fa-lock mr-2"></i><span id="pay-button-text">Riprova</span>';
        return;
      }

      if (paymentIntent.status === 'succeeded' || paymentIntent.status === 'requires_capture') {
        const finalizeResult = await API.payOrdine(orderId, metodoPagamento, importoCreditoRichiesto);

        if (finalizeResult.statoPagamento === 'Paid' || finalizeResult.ordine?.stato === 'Paid') {
          window.location.href = `/esito-acquisto.html?orderId=${orderId}&success=true`;
          return;
        }

        showToast(finalizeResult.messaggio || 'Pagamento confermato, ordine in sincronizzazione...', 'info');
        window.location.href = `/esito-acquisto.html?orderId=${orderId}`;
        return;
      }

      if (paymentIntent.status === 'processing') {
        showToast('Pagamento in elaborazione. Verifica esito tra pochi secondi.', 'info');
        window.location.href = `/esito-acquisto.html?orderId=${orderId}`;
        return;
      }
    }

    if (result.statoPagamento === 'Paid' || result.ordine?.stato === 'Paid') {
      window.location.href = `/esito-acquisto.html?orderId=${orderId}&success=true`;
    } else {
      showToast(result.messaggio || 'Pagamento in elaborazione', 'info');
      setTimeout(() => {
        window.location.href = `/esito-acquisto.html?orderId=${orderId}`;
      }, 2000);
    }
  } catch (error) {
    handleApiError(error);
    btnPay.disabled = false;
    btnPay.innerHTML = '<i class="fa-solid fa-lock mr-2"></i><span id="pay-button-text">Riprova pagamento</span>';
    updatePayButtonText();
  }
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
