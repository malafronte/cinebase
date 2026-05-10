(function () {
  'use strict';

  const STATE = {
    page: 1,
    pageSize: 20,
    search: '',
    role: '',
    totalItems: 0,
    totalPages: 0,
    currentUserId: null
  };

  function roleBadgeClass(ruolo) {
    if (ruolo === 'Admin') return 'bg-brand-error/10 text-brand-error border border-brand-error/20';
    if (ruolo === 'PowerUser') return 'bg-brand-gold-dark/10 text-brand-gold-dark border border-brand-gold-dark/20';
    return 'bg-brand-cyan/10 text-brand-cyan border border-brand-cyan/20';
  }

  function roleLabel(ruolo) {
    if (ruolo === 'Admin') return 'Admin';
    if (ruolo === 'PowerUser') return 'Power';
    return 'User';
  }

  function formatDate(iso) {
    if (!iso) return '-';
    var d = new Date(iso);
    return d.toLocaleDateString('it-IT', { day: '2-digit', month: '2-digit', year: 'numeric' });
  }

  function formatDateTime(iso) {
    if (!iso) return '-';
    var d = new Date(iso);
    return d.toLocaleDateString('it-IT', { day: '2-digit', month: '2-digit', year: 'numeric' }) +
      ' ' + d.toLocaleTimeString('it-IT', { hour: '2-digit', minute: '2-digit' });
  }

  function providerBadge(providers) {
    var p = providers || [];
    if (p.length === 0) return '<span class="text-xs text-brand-on-surface-variant">-</span>';
    var html = '';
    if (p.indexOf('Google') !== -1) {
      html += '<span class="inline-block mr-1 px-1.5 py-0.5 rounded text-xs bg-brand-error/10 text-brand-error" title="Google"><i class="fa-brands fa-google"></i></span>';
    }
    if (p.indexOf('Microsoft') !== -1) {
      html += '<span class="inline-block mr-1 px-1.5 py-0.5 rounded text-xs bg-blue-600/10 text-blue-600" title="Microsoft"><i class="fa-brands fa-microsoft"></i></span>';
    }
    if (html === '') html = '<span class="text-xs text-brand-on-surface-variant">-</span>';
    return html;
  }

  function showToast(message, type) {
    type = type || 'info';
    var container = document.getElementById('toast-container');
    if (!container) return;

    var bgColor = 'bg-green-600';
    var icon = 'fa-circle-check';
    if (type === 'error') { bgColor = 'bg-red-600'; icon = 'fa-circle-exclamation'; }
    else if (type === 'warning') { bgColor = 'bg-amber-600'; icon = 'fa-triangle-exclamation'; }
    else if (type === 'info') { bgColor = 'bg-brand-surface-container-highest'; icon = 'fa-circle-info'; }

    var toast = document.createElement('div');
    toast.className = bgColor + ' text-white px-4 py-3 rounded-xl shadow-lg mb-2 flex items-center gap-3 text-sm';
    toast.innerHTML = '<i class="fa-solid ' + icon + '"></i><span>' + message + '</span>';
    container.appendChild(toast);
    setTimeout(function () {
      toast.remove();
    }, 4000);
  }

  function renderTable(users) {
    var tbody = document.getElementById('utenti-table-body');
    if (!tbody) return;

    if (!users || users.length === 0) {
      tbody.innerHTML = '<tr><td colspan="9" class="px-4 py-12 text-center text-brand-on-surface-variant"><i class="fa-solid fa-users-slash text-2xl mb-2 block"></i>Nessun utente trovato</td></tr>';
      return;
    }

    var rows = '';
    for (var i = 0; i < users.length; i++) {
      var u = users[i];
      var isMe = (STATE.currentUserId != null && u.id === STATE.currentUserId);
      var isAnonymized = !!u.anonymizedAtUtc;

      var statoBadge = '';
      if (isAnonymized) {
        statoBadge = '<span class="px-2 py-0.5 rounded-full text-xs bg-brand-error/15 text-brand-error font-medium">Anonimizzato</span>';
      } else if (u.isDisabled) {
        statoBadge = '<span class="px-2 py-0.5 rounded-full text-xs bg-brand-outline/15 text-brand-outline font-medium">Disabilitato</span>';
      } else {
        statoBadge = '<span class="px-2 py-0.5 rounded-full text-xs bg-brand-emerald/15 text-brand-emerald font-medium">Attivo</span>';
      }

      var disabledBadge = u.isDisabled ? '<span class="ml-1 px-1.5 py-0.5 rounded text-xs bg-brand-outline/15 text-brand-outline">Disabilitato</span>' : '';
      var pwBadge = u.localCredentialsEnabled
        ? '<span class="px-1.5 py-0.5 rounded text-xs bg-brand-emerald/10 text-brand-emerald" title="Credenziali locali attive"><i class="fa-solid fa-key"></i></span>'
        : '<span class="px-1.5 py-0.5 rounded text-xs bg-brand-gold-dark/10 text-brand-gold-dark" title="Solo social login"><i class="fa-solid fa-globe"></i></span>';

      rows += '<tr class="row-hover' + (isAnonymized ? ' opacity-60' : '') + '">';
      rows += '<td class="px-4 py-3 text-sm text-brand-on-surface-variant">' + u.id + '</td>';
      rows += '<td class="px-4 py-3 text-sm font-medium text-brand-on-surface">' + u.email + disabledBadge + '</td>';
      rows += '<td class="px-4 py-3 text-sm text-brand-on-surface">' + (u.nome || '-') + ' ' + (u.cognome || '-') + '</td>';
      rows += '<td class="px-4 py-3"><span class="px-2 py-0.5 rounded-full text-xs font-medium ' + roleBadgeClass(u.ruolo) + '">' + roleLabel(u.ruolo) + '</span></td>';
      rows += '<td class="px-4 py-3">' + providerBadge(u.externalProviders) + '</td>';
      rows += '<td class="px-4 py-3 text-center">' + pwBadge + '</td>';
      rows += '<td class="px-4 py-3">' + statoBadge + '</td>';
      rows += '<td class="px-4 py-3 text-xs text-brand-on-surface-variant">' + formatDate(u.dataRegistrazione) + '</td>';
      rows += '<td class="px-4 py-3"><div class="flex items-center gap-1">';
      rows += '<button onclick="CineBaseUtenti.cambiaRuolo(' + u.id + ',\'' + u.ruolo + '\',\'' + (u.email || '') + '\',' + u.localCredentialsEnabled + ',' + u.isDisabled + ')" class="p-1.5 text-brand-on-surface-variant hover:text-brand-gold rounded-lg" title="Cambia ruolo" aria-label="Cambia ruolo"><i class="fa-solid fa-user-gear"></i></button>';
      rows += '<button onclick="CineBaseUtenti.apriSecurity(' + u.id + ')" class="p-1.5 text-brand-on-surface-variant hover:text-brand-cyan rounded-lg" title="Dettaglio sicurezza" aria-label="Dettaglio sicurezza"><i class="fa-solid fa-shield-halved"></i></button>';
      if (!u.localCredentialsEnabled && !isAnonymized) {
        rows += '<button onclick="CineBaseUtenti.inviaSetupPassword(' + u.id + ')" class="p-1.5 text-brand-on-surface-variant hover:text-brand-gold-dark rounded-lg" title="Invia link setup password" aria-label="Invia link setup password"><i class="fa-solid fa-paper-plane"></i></button>';
      } else if (!isAnonymized) {
        rows += '<span class="p-1.5 text-brand-on-surface-variant/30" title="Ha già password locale"><i class="fa-solid fa-paper-plane"></i></span>';
      }
      if (!isAnonymized) {
        rows += '<button onclick="CineBaseUtenti.esportaDati(' + u.id + ')" class="p-1.5 text-brand-on-surface-variant hover:text-brand-cyan rounded-lg" title="Esporta dati" aria-label="Esporta dati"><i class="fa-solid fa-download"></i></button>';
        rows += '<button onclick="CineBaseUtenti.toggleDisabilita(' + u.id + ',' + u.isDisabled + ')" class="p-1.5 text-brand-on-surface-variant hover:text-brand-gold-dark rounded-lg" title="' + (u.isDisabled ? 'Riabilita' : 'Disabilita') + '" aria-label="' + (u.isDisabled ? 'Riabilita' : 'Disabilita') + '"><i class="fa-solid ' + (u.isDisabled ? 'fa-check-circle' : 'fa-ban') + '"></i></button>';
        var deleteDisabled = (u.ruolo === 'Admin' && isMe) ? ' opacity-40 cursor-not-allowed pointer-events-none' : '';
        var deleteTitle = (u.ruolo === 'Admin' && isMe) ? 'Non puoi cancellare il tuo account' : 'Cancella utente';
        rows += '<button onclick="CineBaseUtenti.cancellaUtente(' + u.id + ',\'' + (u.email || '') + '\',\'' + u.ruolo + '\')" class="p-1.5 text-brand-on-surface-variant hover:text-brand-error rounded-lg' + deleteDisabled + '" title="' + deleteTitle + '" aria-label="' + deleteTitle + '"><i class="fa-solid fa-trash-can"></i></button>';
      }
      rows += '</div></td>';
      rows += '</tr>';
    }
    tbody.innerHTML = rows;
  }

  function renderPagination() {
    var info = document.getElementById('pagination-info');
    var controls = document.getElementById('pagination-controls');
    if (!info || !controls) return;

    var start = (STATE.page - 1) * STATE.pageSize + 1;
    var end = Math.min(STATE.page * STATE.pageSize, STATE.totalItems);
    info.textContent = STATE.totalItems > 0
      ? 'Mostra ' + start + '-' + end + ' di ' + STATE.totalItems + ' utenti'
      : 'Nessun utente';

    var html = '';
    html += '<button onclick="CineBaseUtenti.goToPage(1)" ' + (STATE.page <= 1 ? 'disabled' : '') + ' class="btn-page px-3 py-1 rounded-lg text-sm" title="Prima pagina" aria-label="Prima pagina"><i class="fa-solid fa-angles-left"></i></button>';
    html += '<button onclick="CineBaseUtenti.goToPage(' + (STATE.page - 1) + ')" ' + (STATE.page <= 1 ? 'disabled' : '') + ' class="btn-page px-3 py-1 rounded-lg text-sm" title="Pagina precedente" aria-label="Pagina precedente"><i class="fa-solid fa-chevron-left"></i></button>';

    var maxVisible = 5;
    var half = Math.floor(maxVisible / 2);
    var startPage = Math.max(1, STATE.page - half);
    var endPage = Math.min(STATE.totalPages, startPage + maxVisible - 1);
    if (endPage - startPage < maxVisible - 1) {
      startPage = Math.max(1, endPage - maxVisible + 1);
    }

    for (var p = startPage; p <= endPage; p++) {
      var activeClass = p === STATE.page ? ' bg-brand-gold text-white' : '';
      html += '<button onclick="CineBaseUtenti.goToPage(' + p + ')" class="btn-page px-3 py-1 rounded-lg text-sm' + activeClass + '">' + p + '</button>';
    }

    html += '<button onclick="CineBaseUtenti.goToPage(' + (STATE.page + 1) + ')" ' + (STATE.page >= STATE.totalPages ? 'disabled' : '') + ' class="btn-page px-3 py-1 rounded-lg text-sm" title="Pagina successiva" aria-label="Pagina successiva"><i class="fa-solid fa-chevron-right"></i></button>';
    html += '<button onclick="CineBaseUtenti.goToPage(' + STATE.totalPages + ')" ' + (STATE.page >= STATE.totalPages ? 'disabled' : '') + ' class="btn-page px-3 py-1 rounded-lg text-sm" title="Ultima pagina" aria-label="Ultima pagina"><i class="fa-solid fa-angles-right"></i></button>';
    controls.innerHTML = html;
  }

  async function loadUsers() {
    var tbody = document.getElementById('utenti-table-body');
    if (tbody) {
      tbody.innerHTML = '<tr><td colspan="8" class="px-4 py-12 text-center text-brand-on-surface-variant"><i class="fa-solid fa-spinner fa-spin text-2xl mb-2"></i><p>Caricamento utenti...</p></td></tr>';
    }
    try {
      var data = await API.getUtenti({
        page: STATE.page,
        pageSize: STATE.pageSize,
        search: STATE.search || undefined,
        role: STATE.role || undefined
      });
      STATE.totalItems = data.totalCount || 0;
      STATE.totalPages = data.totalPages || 0;
      renderTable(data.items || []);
      renderPagination();
    } catch (err) {
      if (tbody) {
        tbody.innerHTML = '<tr><td colspan="9" class="px-4 py-12 text-center text-brand-error"><i class="fa-solid fa-triangle-exclamation text-2xl mb-2 block"></i>Errore nel caricamento degli utenti</td></tr>';
      }
      showToast('Errore nel caricamento utenti', 'error');
    }
  }

  function goToPage(page) {
    if (page < 1 || page > STATE.totalPages) return;
    STATE.page = page;
    loadUsers();
  }

  function search() {
    STATE.search = document.getElementById('search-input').value.trim();
    STATE.role = document.getElementById('filter-ruolo').value;
    STATE.page = 1;
    loadUsers();
  }

  function openInviteModal() {
    document.getElementById('modal-invito').classList.remove('hidden');
    document.getElementById('invito-error').classList.add('hidden');
    document.getElementById('form-invito').reset();
  }

  function closeInviteModal() {
    document.getElementById('modal-invito').classList.add('hidden');
  }

  async function submitInvite(e) {
    e.preventDefault();
    var errorEl = document.getElementById('invito-error');
    errorEl.classList.add('hidden');

    var email = document.getElementById('invito-email').value.trim();
    var nome = document.getElementById('invito-nome').value.trim();
    var cognome = document.getElementById('invito-cognome').value.trim();
    var ruolo = document.getElementById('invito-ruolo').value;

    if (!email || !nome || !cognome || !ruolo) {
      errorEl.textContent = 'Compila tutti i campi obbligatori.';
      errorEl.classList.remove('hidden');
      return;
    }

    try {
      var result = await API.createAdminInvite({ email: email, nome: nome, cognome: cognome, ruolo: ruolo });
      showToast('Invito inviato con successo a ' + email, 'success');
      closeInviteModal();
      loadUsers();
    } catch (err) {
      var msg = 'Errore durante la creazione dell\'invito.';
      if (err.message) {
        var parsed = tryParseError(err.message);
        if (parsed) msg = parsed;
        else msg = err.message;
      }
      errorEl.textContent = msg;
      errorEl.classList.remove('hidden');
    }
  }

  function tryParseError(raw) {
    try {
      var obj = JSON.parse(raw);
      return obj.error || null;
    } catch (e) {
      return null;
    }
  }

  function openRoleModal(userId, currentRole, email, hasLocalPw, isDisabled) {
    var info = document.getElementById('ruolo-info');
    info.innerHTML = '<strong>' + email + '</strong> &mdash; Ruolo attuale: <span class="px-2 py-0.5 rounded-full text-xs font-medium ' + roleBadgeClass(currentRole) + '">' + roleLabel(currentRole) + '</span>';

    var select = document.getElementById('ruolo-nuovo');
    select.innerHTML = '<option value="">Seleziona ruolo</option>';
    select.innerHTML += '<option value="User">User</option>';
    if (hasLocalPw && !isDisabled) {
      select.innerHTML += '<option value="PowerUser">PowerUser</option>';
      select.innerHTML += '<option value="Admin">Admin</option>';
    }

    document.getElementById('modal-ruolo').classList.remove('hidden');
    document.getElementById('ruolo-error').classList.add('hidden');
    document.getElementById('form-ruolo').dataset.userId = userId;
    document.getElementById('form-ruolo').dataset.currentRole = currentRole;
    document.getElementById('form-ruolo').dataset.hasLocalPw = hasLocalPw ? '1' : '0';
    document.getElementById('form-ruolo').dataset.isDisabled = isDisabled ? '1' : '0';
    select.value = '';

    if (!hasLocalPw) {
      document.getElementById('ruolo-error').textContent = 'Questo utente non ha credenziali locali. Per promuoverlo, invia prima un link per impostare la password.';
      document.getElementById('ruolo-error').classList.remove('hidden');
    }
    if (isDisabled) {
      document.getElementById('ruolo-error').textContent = 'Questo account è disabilitato e non può essere promosso.';
      document.getElementById('ruolo-error').classList.remove('hidden');
    }
  }

  function closeRoleModal() {
    document.getElementById('modal-ruolo').classList.add('hidden');
  }

  async function submitRoleChange(e) {
    e.preventDefault();
    var form = document.getElementById('form-ruolo');
    var userId = parseInt(form.dataset.userId);
    var currentRole = form.dataset.currentRole;
    var nuovoRuolo = document.getElementById('ruolo-nuovo').value;
    var errorEl = document.getElementById('ruolo-error');

    if (!nuovoRuolo) {
      errorEl.textContent = 'Seleziona un nuovo ruolo.';
      errorEl.classList.remove('hidden');
      return;
    }

    if (nuovoRuolo === currentRole) {
      errorEl.textContent = 'Il nuovo ruolo è uguale a quello attuale.';
      errorEl.classList.remove('hidden');
      return;
    }

    if ((nuovoRuolo === 'PowerUser' || nuovoRuolo === 'Admin') && form.dataset.hasLocalPw !== '1') {
      errorEl.textContent = 'Impossibile promuovere un utente senza credenziali locali. Invia prima un link per impostare la password.';
      errorEl.classList.remove('hidden');
      return;
    }

    if ((nuovoRuolo === 'PowerUser' || nuovoRuolo === 'Admin') && form.dataset.isDisabled === '1') {
      errorEl.textContent = 'Impossibile promuovere un account disabilitato.';
      errorEl.classList.remove('hidden');
      return;
    }

    errorEl.classList.add('hidden');

    try {
      await API.updateRuolo(userId, { nuovoRuolo: nuovoRuolo });
      showToast('Ruolo aggiornato con successo. Le sessioni sono state revocate.', 'success');
      closeRoleModal();
      loadUsers();
    } catch (err) {
      var msg = 'Errore durante il cambio ruolo.';
      if (err.message) {
        var parsed = tryParseError(err.message);
        if (parsed) msg = parsed;
        else msg = err.message;
      }
      errorEl.textContent = msg;
      errorEl.classList.remove('hidden');
    }
  }

  async function apriSecurity(userId) {
    var content = document.getElementById('security-content');
    content.innerHTML = '<p class="text-brand-on-surface-variant"><i class="fa-solid fa-spinner fa-spin mr-2"></i>Caricamento...</p>';
    document.getElementById('modal-security').classList.remove('hidden');

    try {
      var data = await API.getUserSecurity(userId);

      var providerLogins = '';
      if (data.externalLogins && data.externalLogins.length > 0) {
        for (var i = 0; i < data.externalLogins.length; i++) {
          var l = data.externalLogins[i];
          providerLogins += '<div class="flex items-center justify-between py-1.5 px-2 bg-brand-surface rounded-lg">';
          providerLogins += '<span class="font-medium">' + (l.provider || '') + '</span>';
          providerLogins += '<span class="text-xs text-brand-on-surface-variant">Collegato: ' + formatDateTime(l.linkedAtUtc) + '</span>';
          providerLogins += '</div>';
        }
      }

      content.innerHTML =
        '<div class="grid grid-cols-2 gap-2">' +
        '<div><span class="text-brand-on-surface-variant">Email</span><p class="font-medium">' + (data.email || '-') + '</p></div>' +
        '<div><span class="text-brand-on-surface-variant">Ruolo</span><p><span class="px-2 py-0.5 rounded-full text-xs font-medium ' + roleBadgeClass(data.ruolo) + '">' + roleLabel(data.ruolo) + '</span></p></div>' +
        '<div><span class="text-brand-on-surface-variant">Credenziali locali</span><p class="font-medium">' + (data.localCredentialsEnabled ? '<span class="text-brand-emerald"><i class="fa-solid fa-check mr-1"></i>Attive</span>' : '<span class="text-brand-gold-dark"><i class="fa-solid fa-globe mr-1"></i>Solo social</span>') + '</p></div>' +
        '<div><span class="text-brand-on-surface-variant">Stato</span><p class="font-medium">' + (data.isDisabled ? '<span class="text-brand-error">Disabilitato</span>' : '<span class="text-brand-emerald">Attivo</span>') + '</p></div>' +
        '<div><span class="text-brand-on-surface-variant">Auth Version</span><p class="font-medium">v' + (data.authVersion || 0) + '</p></div>' +
        '<div><span class="text-brand-on-surface-variant">Deve cambiare PW</span><p class="font-medium">' + (data.mustChangePassword ? '<span class="text-brand-gold-dark">Sì</span>' : 'No') + '</p></div>' +
        '<div><span class="text-brand-on-surface-variant">Ultimo cambio PW</span><p class="font-medium">' + formatDateTime(data.passwordChangedAtUtc) + '</p></div>' +
        '<div><span class="text-brand-on-surface-variant">Ultimo login</span><p class="font-medium">' + formatDateTime(data.lastLoginAtUtc) + '</p></div>' +
        '<div><span class="text-brand-on-surface-variant">Ultimo provider</span><p class="font-medium">' + (data.lastLoginProvider || '-') + '</p></div>' +
        '<div><span class="text-brand-on-surface-variant">Registrato il</span><p class="font-medium">' + formatDateTime(data.dataRegistrazione) + '</p></div>' +
        '</div>' +
        '<div class="mt-3"><span class="text-brand-on-surface-variant text-xs">Provider esterni collegati</span>' +
        (providerLogins || '<p class="text-xs text-brand-on-surface-variant">Nessuno</p>') +
        '</div>';
    } catch (err) {
      content.innerHTML = '<p class="text-brand-error">Errore nel caricamento dei dati di sicurezza.</p>';
    }
  }

  function closeSecurityModal() {
    document.getElementById('modal-security').classList.add('hidden');
  }

  var confirmResolve = null;

  function showConfirm(title, messageOrHtml, confirmLabel) {
    return new Promise(function (resolve) {
      confirmResolve = resolve;
      document.getElementById('modal-confirm-title').textContent = title || 'Conferma Azione';
      var msgEl = document.getElementById('modal-confirm-message');
      msgEl.innerHTML = messageOrHtml || '';
      var okBtn = document.getElementById('btn-confirm-ok');
      if (okBtn) okBtn.textContent = confirmLabel || 'Conferma';
      document.getElementById('modal-confirm').classList.remove('hidden');
    });
  }

  function closeConfirm(result) {
    document.getElementById('modal-confirm').classList.add('hidden');
    if (confirmResolve) {
      confirmResolve(result);
      confirmResolve = null;
    }
  }

  async function inviaSetupPassword(userId) {
    var ok = await showConfirm('Invio Link Password', 'Inviare il link per impostare la password a questo utente?');
    if (!ok) return;
    try {
      await API.sendPasswordSetup(userId);
      showToast('Link per impostare la password inviato con successo.', 'success');
    } catch (err) {
      var msg = 'Errore nell\'invio del link.';
      if (err.message) {
        var parsed = tryParseError(err.message);
        if (parsed) msg = parsed;
      }
      showToast(msg, 'error');
    }
  }

  function bindEvents() {
    var searchInput = document.getElementById('search-input');
    if (searchInput) {
      searchInput.addEventListener('keydown', function (e) {
        if (e.key === 'Enter') search();
      });
    }

    var filterRuolo = document.getElementById('filter-ruolo');
    if (filterRuolo) {
      filterRuolo.addEventListener('change', function () {
        STATE.role = filterRuolo.value;
        STATE.page = 1;
        loadUsers();
      });
    }

    var btnSearch = document.getElementById('btn-search');
    if (btnSearch) btnSearch.addEventListener('click', search);

    var btnApriInvito = document.getElementById('btn-apri-invito');
    if (btnApriInvito) btnApriInvito.addEventListener('click', openInviteModal);

    var btnChiudiInvito = document.getElementById('btn-chiudi-invito');
    var btnAnnullaInvito = document.getElementById('btn-annulla-invito');
    var modalInvitoBackdrop = document.getElementById('modal-invito-backdrop');
    if (btnChiudiInvito) btnChiudiInvito.addEventListener('click', closeInviteModal);
    if (btnAnnullaInvito) btnAnnullaInvito.addEventListener('click', closeInviteModal);
    if (modalInvitoBackdrop) modalInvitoBackdrop.addEventListener('click', closeInviteModal);

    var formInvito = document.getElementById('form-invito');
    if (formInvito) formInvito.addEventListener('submit', submitInvite);

    var btnChiudiRuolo = document.getElementById('btn-chiudi-ruolo');
    var btnAnnullaRuolo = document.getElementById('btn-annulla-ruolo');
    var modalRuoloBackdrop = document.getElementById('modal-ruolo-backdrop');
    if (btnChiudiRuolo) btnChiudiRuolo.addEventListener('click', closeRoleModal);
    if (btnAnnullaRuolo) btnAnnullaRuolo.addEventListener('click', closeRoleModal);
    if (modalRuoloBackdrop) modalRuoloBackdrop.addEventListener('click', closeRoleModal);

    var formRuolo = document.getElementById('form-ruolo');
    if (formRuolo) formRuolo.addEventListener('submit', submitRoleChange);

    var btnChiudiSecurity = document.getElementById('btn-chiudi-security');
    var btnChiudiSecurityBottom = document.getElementById('btn-chiudi-security-bottom');
    var modalSecurityBackdrop = document.getElementById('modal-security-backdrop');
    if (btnChiudiSecurity) btnChiudiSecurity.addEventListener('click', closeSecurityModal);
    if (btnChiudiSecurityBottom) btnChiudiSecurityBottom.addEventListener('click', closeSecurityModal);
    if (modalSecurityBackdrop) modalSecurityBackdrop.addEventListener('click', closeSecurityModal);

    var btnConfirmAnnulla = document.getElementById('btn-confirm-annulla');
    var btnConfirmOk = document.getElementById('btn-confirm-ok');
    var modalConfirmBackdrop = document.getElementById('modal-confirm-backdrop');
    if (btnConfirmAnnulla) btnConfirmAnnulla.addEventListener('click', function () { closeConfirm(false); });
    if (btnConfirmOk) btnConfirmOk.addEventListener('click', function () { closeConfirm(true); });
    if (modalConfirmBackdrop) modalConfirmBackdrop.addEventListener('click', function () { closeConfirm(false); });
  }

  function init() {
    var user = (typeof Auth !== 'undefined' && Auth && typeof Auth.getUser === 'function') ? Auth.getUser() : null;
    if (user && user.id) {
      STATE.currentUserId = user.id;
    }

    bindEvents();
    loadUsers();
  }

  document.addEventListener('DOMContentLoaded', init);

  window.CineBaseUtenti = {
    goToPage: goToPage,
    cambiaRuolo: openRoleModal,
    apriSecurity: apriSecurity,
    inviaSetupPassword: inviaSetupPassword,
    esportaDati: esportaDati,
    toggleDisabilita: toggleDisabilita,
    cancellaUtente: cancellaUtente
  };

  function esportaDati(userId) {
    showConfirm(
      'Esporta dati utente',
      '<p class="text-sm">Scaricherai un file JSON con tutti i dati personali.</p>',
      'Esporta'
    ).then(async function (ok) {
      if (!ok) return;
      try {
        var data = await API.adminExportUserData(userId);
        var blob = new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' });
        var url = URL.createObjectURL(blob);
        var a = document.createElement('a');
        a.href = url;
        a.download = 'cinebase-export-utente-' + userId + '.json';
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        URL.revokeObjectURL(url);
        showToast('Dati esportati con successo', 'success');
      } catch (err) {
        showToast(err.message || 'Errore nell\'esportazione', 'error');
      }
    });
  }

  function toggleDisabilita(userId, isDisabled) {
    var action = isDisabled ? 'Riabilita' : 'Disabilita';
    var msg = isDisabled
      ? '<p class="text-sm">Stai per riabilitare questo account. L\'utente potrà nuovamente accedere a CineBase.</p>'
      : '<p class="text-sm">Stai per disabilitare questo account. L\'utente non potrà accedere fino a quando l\'account non verrà riabilitato.</p>';

    showConfirm(action + ' account', msg, action).then(async function (ok) {
      if (!ok) return;
      try {
        if (isDisabled) {
          await API.adminEnableUser(userId);
        } else {
          await API.adminDisableUser(userId);
        }
        showToast('Account ' + (isDisabled ? 'riabilitato' : 'disabilitato') + ' con successo', 'success');
        loadUsers();
      } catch (err) {
        var emsg = 'Errore nell\'operazione.';
        if (err.message) {
          var parsed = tryParseError(err.message);
          if (parsed) emsg = parsed;
          else emsg = err.message;
        }
        showToast(emsg, 'error');
      }
    });
  }

  function cancellaUtente(userId, email, ruolo) {
    var msg = '<div class="text-left">'
        + '<div class="bg-brand-error-container/20 border border-brand-error/20 rounded-lg p-3 mb-3">'
          + '<p class="text-xs"><strong class="text-brand-error">Attenzione:</strong> stai per anonimizzare tutti i dati personali di questo utente.</p>'
          + '<p class="text-xs mt-1">Ordini e biglietti saranno conservati in forma anonima. Operazione irreversibile.</p>'
          + '<p class="text-xs mt-1"><strong>Email:</strong> ' + email + ' | <strong>Ruolo:</strong> ' + roleLabel(ruolo) + '</p>'
        + '</div>'
        + '<p class="text-xs">Scrivi <strong>CANCELLA</strong> per confermare:</p>'
        + '<input type="text" id="delete-confirm-input" class="ghost-input w-full px-3 py-2 text-sm rounded-lg mt-2" placeholder="CANCELLA" autocomplete="off">'
      + '</div>';

    (function confirmLoop() {
      showConfirm('Cancella utente', msg, 'Cancella utente').then(async function (ok) {
        if (!ok) return;

        var input = document.getElementById('delete-confirm-input');
        if (!input || input.value.trim() !== 'CANCELLA') {
          showToast('Scrivi CANCELLA per confermare', 'error');
          confirmLoop();
          return;
        }

        try {
          await API.adminDeleteUser(userId);
          showToast('Utente cancellato con successo', 'success');
          loadUsers();
        } catch (err) {
          var emsg = 'Errore nella cancellazione.';
          if (err.message) {
            var parsed = tryParseError(err.message);
            if (parsed) emsg = parsed;
            else emsg = err.message;
          }
          showToast(emsg, 'error');
        }
      });
    })();
  }
})();
