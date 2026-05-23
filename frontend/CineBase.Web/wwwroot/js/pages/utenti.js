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

  const INVITE_STATE = {
    rolesLoaded: false,
    cinemasLoaded: false,
    roles: [],
    cinemas: [],
    selectedCinemaIds: [],
    capabilitiesByCinemaId: {}
  };

  function roleBadgeClass(ruolo) {
    if (ruolo === 'Admin') return 'bg-brand-error/10 text-brand-error border border-brand-error/20';
    if (ruolo === 'PowerUser') return 'bg-brand-gold-dark/10 text-brand-gold-dark border border-brand-gold-dark/20';
    if (ruolo === 'CinemaStaff') return 'bg-purple-600/10 text-purple-600 border border-purple-600/20';
    return 'bg-brand-cyan/10 text-brand-cyan border border-brand-cyan/20';
  }

  function roleLabel(ruolo) {
    if (ruolo === 'Admin') return 'Admin';
    if (ruolo === 'PowerUser') return 'Power';
    if (ruolo === 'CinemaStaff') return 'Staff';
    return 'User';
  }

  function escapeHtml(value) {
    return String(value == null ? '' : value)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  function createElement(tagName, className, textContent) {
    var element = document.createElement(tagName);
    if (className) element.className = className;
    if (textContent != null) element.textContent = String(textContent);
    return element;
  }

  function createIcon(className) {
    return createElement('i', className);
  }

  function createOption(value, label) {
    var option = document.createElement('option');
    option.value = value == null ? '' : String(value);
    option.textContent = label;
    return option;
  }

  function replaceElementChildren(element) {
    if (!element) return;
    element.replaceChildren.apply(element, Array.prototype.slice.call(arguments, 1).filter(Boolean));
  }

  function setSelectOptions(select, options) {
    if (!select) return;
    var children = Array.isArray(options) ? options : [options];
    replaceElementChildren.apply(null, [select].concat(children));
  }

  function createTableMessageRow(colSpan, message, textClassName, iconClassName) {
    var row = createElement('tr');
    var cell = createElement('td', 'px-4 py-12 text-center ' + textClassName);
    cell.colSpan = colSpan;
    if (iconClassName) {
      var icon = createIcon(iconClassName);
      icon.classList.add('text-2xl', 'mb-2', 'block');
      cell.appendChild(icon);
    }
    cell.appendChild(document.createTextNode(message));
    row.appendChild(cell);
    return row;
  }

  function createProviderBadge(provider, className, title, iconClassName) {
    var badge = createElement('span', className);
    badge.title = title;
    badge.appendChild(createIcon(iconClassName));
    return badge;
  }

  function createConfirmMessageContent(content) {
    if (content == null) return [];
    if (Array.isArray(content)) return content.filter(Boolean);
    if (content instanceof Node) return [content];
    return [createElement('p', 'text-sm', content)];
  }

  function cinemaLabel(cinema) {
    var parts = [];
    if (cinema && cinema.citta) parts.push(cinema.citta);
    if (cinema && cinema.nome) parts.push(cinema.nome);
    return parts.length > 0 ? parts.join(' - ') : 'Cinema #' + (cinema ? cinema.id : '');
  }

  function getRoleDefinition(value) {
    for (var i = 0; i < INVITE_STATE.roles.length; i++) {
      if (INVITE_STATE.roles[i].value === value) return INVITE_STATE.roles[i];
    }
    return null;
  }

  function roleRequiresCinemaAssignments(value) {
    var role = getRoleDefinition(value);
    return role ? !!role.requiresCinemaAssignments : value === 'CinemaStaff';
  }

  function formatDate(iso) {
    if (!iso) return '-';
    var d = parseUtcDateTime(iso);
    return d.toLocaleDateString('it-IT', { day: '2-digit', month: '2-digit', year: 'numeric' });
  }

  function formatDateTime(iso) {
    if (!iso) return '-';
    var d = parseUtcDateTime(iso);
    return d.toLocaleDateString('it-IT', { day: '2-digit', month: '2-digit', year: 'numeric' }) +
      ' ' + d.toLocaleTimeString('it-IT', { hour: '2-digit', minute: '2-digit' });
  }

  function providerBadge(providers) {
    var p = providers || [];
    var fragment = document.createDocumentFragment();
    var hasProvider = false;
    if (p.indexOf('Google') !== -1) {
      fragment.appendChild(createProviderBadge('Google', 'inline-block mr-1 px-1.5 py-0.5 rounded text-xs bg-brand-error/10 text-brand-error', 'Google', 'fa-brands fa-google'));
      hasProvider = true;
    }
    if (p.indexOf('Microsoft') !== -1) {
      fragment.appendChild(createProviderBadge('Microsoft', 'inline-block mr-1 px-1.5 py-0.5 rounded text-xs bg-blue-600/10 text-blue-600', 'Microsoft', 'fa-brands fa-microsoft'));
      hasProvider = true;
    }
    if (!hasProvider) fragment.appendChild(createElement('span', 'text-xs text-brand-on-surface-variant', '-'));
    return fragment;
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
    var iconElement = document.createElement('i');
    iconElement.className = 'fa-solid ' + icon;

    var textElement = document.createElement('span');
    textElement.textContent = String(message == null ? '' : message);

    toast.appendChild(iconElement);
    toast.appendChild(textElement);
    container.appendChild(toast);
    setTimeout(function () {
      toast.remove();
    }, 4000);
  }

  function toDataFlag(value) {
    return value ? '1' : '0';
  }

  function createUserRoleBadge(ruolo) {
    return createElement('span', 'px-2 py-0.5 rounded-full text-xs font-medium ' + roleBadgeClass(ruolo), roleLabel(ruolo));
  }

  function createUserStatusBadge(user, isAnonymized) {
    if (isAnonymized) return createElement('span', 'px-2 py-0.5 rounded-full text-xs bg-brand-error/15 text-brand-error font-medium', 'Anonimizzato');
    if (user.isDisabled) return createElement('span', 'px-2 py-0.5 rounded-full text-xs bg-brand-outline/15 text-brand-outline font-medium', 'Disabilitato');
    return createElement('span', 'px-2 py-0.5 rounded-full text-xs bg-brand-emerald/15 text-brand-emerald font-medium', 'Attivo');
  }

  function createPasswordBadge(localCredentialsEnabled) {
    var badge = createElement(
      'span',
      localCredentialsEnabled
        ? 'px-1.5 py-0.5 rounded text-xs bg-brand-emerald/10 text-brand-emerald'
        : 'px-1.5 py-0.5 rounded text-xs bg-brand-gold-dark/10 text-brand-gold-dark'
    );
    badge.title = localCredentialsEnabled ? 'Credenziali locali attive' : 'Solo social login';
    badge.appendChild(createIcon(localCredentialsEnabled ? 'fa-solid fa-key' : 'fa-solid fa-globe'));
    return badge;
  }

  function createUserActionButton(action, userId, className, title, iconClassName, datasets, disabled) {
    var button = createElement('button', className);
    button.type = 'button';
    button.title = title;
    button.setAttribute('aria-label', title);
    if (action) button.setAttribute('data-user-action', action);
    if (userId != null) button.setAttribute('data-user-id', String(userId));
    if (datasets) {
      Object.keys(datasets).forEach(function (key) {
        if (datasets[key] != null) button.setAttribute(key, String(datasets[key]));
      });
    }
    if (disabled) button.disabled = true;
    button.appendChild(createIcon(iconClassName));
    return button;
  }

  function createMutedActionIcon(title, iconClassName) {
    var span = createElement('span', 'p-1.5 text-brand-on-surface-variant/30');
    span.title = title;
    span.appendChild(createIcon(iconClassName));
    return span;
  }

  function createTextMessage(className, text, iconClassName) {
    var wrapper = createElement('p', className);
    if (iconClassName) wrapper.appendChild(createIcon(iconClassName));
    wrapper.appendChild(document.createTextNode(text));
    return wrapper;
  }

  function createSecurityField(label, value, valueNode) {
    var wrapper = createElement('div');
    wrapper.appendChild(createElement('span', 'text-brand-on-surface-variant', label));
    var paragraph = createElement('p', 'font-medium');
    if (valueNode) paragraph.appendChild(valueNode);
    else paragraph.textContent = value;
    wrapper.appendChild(paragraph);
    return wrapper;
  }

  function createStatusTextNode(className, iconClassName, text) {
    var span = createElement('span', className);
    span.appendChild(createIcon(iconClassName));
    span.appendChild(document.createTextNode(text));
    return span;
  }

  function createProviderLoginRow(login) {
    var row = createElement('div', 'flex items-center justify-between py-1.5 px-2 bg-brand-surface rounded-lg');
    row.append(
      createElement('span', 'font-medium', login.provider || ''),
      createElement('span', 'text-xs text-brand-on-surface-variant', 'Collegato: ' + formatDateTime(login.linkedAtUtc))
    );
    return row;
  }

  function createDeleteUserConfirmContent(email, ruolo) {
    var wrapper = createElement('div', 'text-left');
    var alertBox = createElement('div', 'bg-brand-error-container/20 border border-brand-error/20 rounded-lg p-3 mb-3');

    var warning = createElement('p', 'text-xs');
    warning.append(
      createElement('strong', 'text-brand-error', 'Attenzione:'),
      document.createTextNode(' stai per anonimizzare tutti i dati personali di questo utente.')
    );

    var retention = createElement('p', 'text-xs mt-1', 'Ordini e biglietti saranno conservati in forma anonima. Operazione irreversibile.');
    var details = createElement('p', 'text-xs mt-1');
    details.append(
      createElement('strong', null, 'Email:'),
      document.createTextNode(' ' + (email || '-') + ' | '),
      createElement('strong', null, 'Ruolo:'),
      document.createTextNode(' ' + roleLabel(ruolo))
    );

    alertBox.append(warning, retention, details);

    var prompt = createElement('p', 'text-xs');
    prompt.append(document.createTextNode('Scrivi '), createElement('strong', null, 'CANCELLA'), document.createTextNode(' per confermare:'));

    var input = createElement('input', 'ghost-input w-full px-3 py-2 text-sm rounded-lg mt-2');
    input.type = 'text';
    input.id = 'delete-confirm-input';
    input.placeholder = 'CANCELLA';
    input.autocomplete = 'off';

    wrapper.append(alertBox, prompt, input);
    return wrapper;
  }

  function createAssignmentCapabilityLabel(cinemaId, capability, checked, text) {
    var label = createElement('label', 'text-xs flex items-center gap-1');
    var input = document.createElement('input');
    input.type = 'checkbox';
    input.className = 'assignment-cap-' + cinemaId;
    input.setAttribute('data-cap', capability);
    input.checked = !!checked;
    label.append(input, document.createTextNode(' ' + text));
    return label;
  }

  function createPageButton(page, disabled, title, iconClassName) {
    var button = createElement('button', 'btn-page px-3 py-1 rounded-lg text-sm');
    button.type = 'button';
    button.setAttribute('data-page', String(page));
    button.title = title;
    button.setAttribute('aria-label', title);
    button.disabled = !!disabled;
    button.appendChild(createIcon(iconClassName));
    return button;
  }

  function createPageNumberButton(page, isActive) {
    var button = createElement('button', 'btn-page px-3 py-1 rounded-lg text-sm' + (isActive ? ' bg-brand-gold text-white' : ''), page);
    button.type = 'button';
    button.setAttribute('data-page', String(page));
    return button;
  }

  function createTableLoadingRow() {
    var row = createElement('tr');
    var cell = createElement('td', 'px-4 py-12 text-center text-brand-on-surface-variant');
    cell.colSpan = 9;
    var icon = createIcon('fa-solid fa-spinner fa-spin');
    icon.classList.add('text-2xl', 'mb-2');
    cell.append(icon, createElement('p', null, 'Caricamento utenti...'));
    row.appendChild(cell);
    return row;
  }

  function createInviteCapabilityRow(cinema, caps) {
    var wrapper = createElement('div', 'border border-brand-outline-variant/20 rounded-lg p-3');
    wrapper.appendChild(createElement('div', 'text-sm font-medium text-brand-on-surface mb-2', cinemaLabel(cinema)));

    var grid = createElement('div', 'grid grid-cols-1 sm:grid-cols-3 gap-2');
    [
      ['validatetickets', caps.canValidateTickets, 'Valida biglietti'],
      ['topupcredit', caps.canTopUpCredit, 'Ricarica credito'],
      ['manageshows', caps.canManageShows, 'Gestisce show']
    ].forEach(function (entry) {
      var label = createElement('label', 'text-xs flex items-center gap-2 rounded-lg bg-brand-surface px-3 py-2');
      var input = document.createElement('input');
      input.type = 'checkbox';
      input.className = 'invite-capability-check';
      input.setAttribute('data-cinema-id', String(cinema.id));
      input.setAttribute('data-cap', entry[0]);
      input.checked = !!entry[1];
      label.append(input, document.createTextNode(' ' + entry[2]));
      grid.appendChild(label);
    });
    wrapper.appendChild(grid);
    return wrapper;
  }

  function createAssignmentRow(cinema, assignment) {
    var isActive = assignment ? assignment.isActive : false;
    var wrapper = createElement('div', 'border border-brand-outline-variant/20 rounded-lg p-3');

    var header = createElement('div', 'flex items-center justify-between mb-2');
    header.appendChild(createElement('span', 'text-sm font-medium text-brand-on-surface', (cinema.citta || '') + ' - ' + (cinema.nome || '')));
    var toggleLabel = createElement('label', 'flex items-center gap-1 text-xs');
    var toggle = document.createElement('input');
    toggle.type = 'checkbox';
    toggle.className = 'assignment-check';
    toggle.setAttribute('data-cinema-id', String(cinema.id));
    toggle.setAttribute('data-assignment-toggle', String(cinema.id));
    toggle.checked = !!isActive;
    toggleLabel.append(toggle, document.createTextNode(' Attiva'));
    header.appendChild(toggleLabel);
    wrapper.appendChild(header);

    var row = createElement('div', 'assignment-row-' + cinema.id + (isActive ? '' : ' hidden'));
    row.setAttribute('data-assignment-row', String(cinema.id));
    var capabilities = createElement('div', 'flex flex-wrap gap-2');
    capabilities.append(
      createAssignmentCapabilityLabel(cinema.id, 'validatetickets', assignment && assignment.canValidateTickets, 'Valida'),
      createAssignmentCapabilityLabel(cinema.id, 'topupcredit', assignment && assignment.canTopUpCredit, 'Ricarica'),
      createAssignmentCapabilityLabel(cinema.id, 'manageshows', assignment && assignment.canManageShows, 'Show')
    );
    row.appendChild(capabilities);
    wrapper.appendChild(row);
    return wrapper;
  }

  function renderTable(users) {
    var tbody = document.getElementById('utenti-table-body');
    if (!tbody) return;

    if (!users || users.length === 0) {
      replaceElementChildren(tbody, createTableMessageRow(9, 'Nessun utente trovato', 'text-brand-on-surface-variant', 'fa-solid fa-users-slash'));
      return;
    }

    var fragment = document.createDocumentFragment();
    for (var i = 0; i < users.length; i++) {
      var u = users[i];
      var isMe = (STATE.currentUserId != null && u.id === STATE.currentUserId);
      var isAnonymized = !!u.anonymizedAtUtc;
      var row = createElement('tr', 'row-hover' + (isAnonymized ? ' opacity-60' : ''));
      row.appendChild(createElement('td', 'px-4 py-3 text-sm text-brand-on-surface-variant', u.id));

      var emailCell = createElement('td', 'px-4 py-3 text-sm font-medium text-brand-on-surface');
      emailCell.appendChild(document.createTextNode(u.email || '-'));
      if (u.isDisabled) emailCell.appendChild(createElement('span', 'ml-1 px-1.5 py-0.5 rounded text-xs bg-brand-outline/15 text-brand-outline', 'Disabilitato'));
      row.appendChild(emailCell);

      row.appendChild(createElement('td', 'px-4 py-3 text-sm text-brand-on-surface', ((u.nome || '-') + ' ' + (u.cognome || '-')).trim()));

      var roleCell = createElement('td', 'px-4 py-3');
      roleCell.appendChild(createUserRoleBadge(u.ruolo));
      row.appendChild(roleCell);

      var providerCell = createElement('td', 'px-4 py-3');
      providerCell.appendChild(providerBadge(u.externalProviders));
      row.appendChild(providerCell);

      var pwCell = createElement('td', 'px-4 py-3 text-center');
      pwCell.appendChild(createPasswordBadge(u.localCredentialsEnabled));
      row.appendChild(pwCell);

      var statusCell = createElement('td', 'px-4 py-3');
      statusCell.appendChild(createUserStatusBadge(u, isAnonymized));
      row.appendChild(statusCell);

      row.appendChild(createElement('td', 'px-4 py-3 text-xs text-brand-on-surface-variant', formatDate(u.dataRegistrazione)));

      var actionsCell = createElement('td', 'px-4 py-3');
      var actions = createElement('div', 'flex items-center gap-1');
      actions.appendChild(createUserActionButton('change-role', u.id, 'p-1.5 text-brand-on-surface-variant hover:text-brand-gold rounded-lg', 'Cambia ruolo', 'fa-solid fa-user-gear', {
        'data-current-role': u.ruolo || '',
        'data-email': u.email || '',
        'data-has-local-pw': toDataFlag(u.localCredentialsEnabled),
        'data-is-disabled': toDataFlag(u.isDisabled)
      }));
      actions.appendChild(createUserActionButton('security', u.id, 'p-1.5 text-brand-on-surface-variant hover:text-brand-cyan rounded-lg', 'Dettaglio sicurezza', 'fa-solid fa-shield-halved'));
      if (u.ruolo === 'CinemaStaff') {
        actions.appendChild(createUserActionButton('assignments', u.id, 'p-1.5 text-brand-on-surface-variant hover:text-purple-600 rounded-lg', 'Gestisci assegnazioni cinema', 'fa-solid fa-building-circle-check'));
      }
      if (!u.localCredentialsEnabled && !isAnonymized) {
        actions.appendChild(createUserActionButton('send-password-setup', u.id, 'p-1.5 text-brand-on-surface-variant hover:text-brand-gold-dark rounded-lg', 'Invia link setup password', 'fa-solid fa-paper-plane'));
      } else if (!isAnonymized) {
        actions.appendChild(createMutedActionIcon('Ha già password locale', 'fa-solid fa-paper-plane'));
      }
      if (!isAnonymized) {
        actions.appendChild(createUserActionButton('export-data', u.id, 'p-1.5 text-brand-on-surface-variant hover:text-brand-cyan rounded-lg', 'Esporta dati', 'fa-solid fa-download'));
        actions.appendChild(createUserActionButton('toggle-disabled', u.id, 'p-1.5 text-brand-on-surface-variant hover:text-brand-gold-dark rounded-lg', u.isDisabled ? 'Riabilita' : 'Disabilita', u.isDisabled ? 'fa-solid fa-check-circle' : 'fa-solid fa-ban', {
          'data-is-disabled': toDataFlag(u.isDisabled)
        }));
        var deleteTitle = (u.ruolo === 'Admin' && isMe) ? 'Non puoi cancellare il tuo account' : 'Cancella utente';
        actions.appendChild(createUserActionButton('delete-user', u.id, 'p-1.5 text-brand-on-surface-variant hover:text-brand-error rounded-lg' + ((u.ruolo === 'Admin' && isMe) ? ' opacity-40 cursor-not-allowed pointer-events-none' : ''), deleteTitle, 'fa-solid fa-trash-can', {
          'data-email': u.email || '',
          'data-role': u.ruolo || ''
        }, u.ruolo === 'Admin' && isMe));
      }
      actionsCell.appendChild(actions);
      row.appendChild(actionsCell);
      fragment.appendChild(row);
    }
    replaceElementChildren(tbody, fragment);
    bindTableActions(tbody);
  }

  function bindTableActions(tbody) {
    if (tbody.dataset.actionsBound === 'true') return;

    tbody.addEventListener('click', function (event) {
      var button = event.target.closest('[data-user-action]');
      if (!button || !tbody.contains(button) || button.disabled) return;

      var action = button.getAttribute('data-user-action');
      var userId = parseInt(button.getAttribute('data-user-id'), 10);
      if (!userId) return;

      if (action === 'change-role') {
        openRoleModal(
          userId,
          button.getAttribute('data-current-role') || '',
          button.getAttribute('data-email') || '',
          button.getAttribute('data-has-local-pw') === '1',
          button.getAttribute('data-is-disabled') === '1'
        );
        return;
      }

      if (action === 'security') {
        apriSecurity(userId);
        return;
      }

      if (action === 'assignments') {
        apriAssegnazioni(userId);
        return;
      }

      if (action === 'send-password-setup') {
        inviaSetupPassword(userId);
        return;
      }

      if (action === 'export-data') {
        esportaDati(userId);
        return;
      }

      if (action === 'toggle-disabled') {
        toggleDisabilita(userId, button.getAttribute('data-is-disabled') === '1');
        return;
      }

      if (action === 'delete-user') {
        cancellaUtente(userId, button.getAttribute('data-email') || '', button.getAttribute('data-role') || '');
      }
    });

    tbody.dataset.actionsBound = 'true';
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

    var fragment = document.createDocumentFragment();
    fragment.appendChild(createPageButton(1, STATE.page <= 1, 'Prima pagina', 'fa-solid fa-angles-left'));
    fragment.appendChild(createPageButton(STATE.page - 1, STATE.page <= 1, 'Pagina precedente', 'fa-solid fa-chevron-left'));

    var maxVisible = 5;
    var half = Math.floor(maxVisible / 2);
    var startPage = Math.max(1, STATE.page - half);
    var endPage = Math.min(STATE.totalPages, startPage + maxVisible - 1);
    if (endPage - startPage < maxVisible - 1) {
      startPage = Math.max(1, endPage - maxVisible + 1);
    }

    for (var p = startPage; p <= endPage; p++) {
      fragment.appendChild(createPageNumberButton(p, p === STATE.page));
    }

    fragment.appendChild(createPageButton(STATE.page + 1, STATE.page >= STATE.totalPages, 'Pagina successiva', 'fa-solid fa-chevron-right'));
    fragment.appendChild(createPageButton(STATE.totalPages, STATE.page >= STATE.totalPages, 'Ultima pagina', 'fa-solid fa-angles-right'));
    replaceElementChildren(controls, fragment);
    bindPaginationControls(controls);
  }

  function bindPaginationControls(controls) {
    if (controls.dataset.bound === 'true') return;

    controls.addEventListener('click', function (event) {
      var button = event.target.closest('[data-page]');
      if (!button || !controls.contains(button) || button.disabled) return;

      goToPage(parseInt(button.getAttribute('data-page'), 10));
    });

    controls.dataset.bound = 'true';
  }

  async function loadUsers() {
    var tbody = document.getElementById('utenti-table-body');
    if (tbody) {
      replaceElementChildren(tbody, createTableLoadingRow());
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
        replaceElementChildren(tbody, createTableMessageRow(9, 'Errore nel caricamento degli utenti', 'text-brand-error', 'fa-solid fa-triangle-exclamation'));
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
    resetInviteCinemaSelection();
    populateInviteRoleSelect();
    renderInviteCinemaPicker();
    renderInviteSelectedCinemas();
    renderInviteStaffSection();
    loadInviteMetadata();
  }

  function closeInviteModal() {
    document.getElementById('modal-invito').classList.add('hidden');
  }

  function normalizeCinemasResult(result) {
    if (Array.isArray(result)) return result;
    if (result && Array.isArray(result.items)) return result.items;
    return [];
  }

  function resetInviteCinemaSelection() {
    INVITE_STATE.selectedCinemaIds = [];
    INVITE_STATE.capabilitiesByCinemaId = {};
    var searchInput = document.getElementById('invito-cinema-search');
    if (searchInput) searchInput.value = '';
  }

  async function loadInviteMetadata() {
    var errorEl = document.getElementById('invito-error');

    try {
      var results = await Promise.all([
        ensureAdminRolesLoaded(),
        INVITE_STATE.cinemasLoaded ? Promise.resolve(INVITE_STATE.cinemas) : API.getCinemas()
      ]);

      INVITE_STATE.cinemas = normalizeCinemasResult(results[1]);
      INVITE_STATE.cinemasLoaded = true;

      populateInviteRoleSelect();
      renderInviteCinemaPicker();
      renderInviteSelectedCinemas();
      renderInviteStaffSection();
    } catch (err) {
      if (errorEl) {
        errorEl.textContent = 'Errore nel caricamento di ruoli o cinema: ' + (err.message || 'riprova');
        errorEl.classList.remove('hidden');
      }
      populateInviteRoleSelect();
      renderInviteCinemaPicker();
    }
  }

  async function ensureAdminRolesLoaded() {
    if (INVITE_STATE.rolesLoaded) return INVITE_STATE.roles;

    var roles = await API.getAdminAssignableRoles();
    INVITE_STATE.roles = Array.isArray(roles) ? roles : [];
    INVITE_STATE.rolesLoaded = true;
    return INVITE_STATE.roles;
  }

  function populateInviteRoleSelect() {
    var select = document.getElementById('invito-ruolo');
    if (!select) return;

    var currentValue = select.value;
    if (!INVITE_STATE.rolesLoaded) {
      setSelectOptions(select, [createOption('', 'Caricamento ruoli...')]);
      return;
    }

    var roles = INVITE_STATE.roles.filter(function (role) { return role.canInvite !== false; });
    var options = [createOption('', 'Seleziona ruolo')];
    roles.forEach(function (role) {
      options.push(createOption(role.value, role.label || role.value));
    });
    setSelectOptions(select, options);

    if (roles.some(function (role) { return role.value === currentValue; })) {
      select.value = currentValue;
    }
  }

  function populateRoleChangeSelect(hasLocalPw, isDisabled) {
    var select = document.getElementById('ruolo-nuovo');
    if (!select) return;

    var currentValue = select.value;
    if (!INVITE_STATE.rolesLoaded) {
      setSelectOptions(select, [createOption('', 'Caricamento ruoli...')]);
      return;
    }

    var roles = INVITE_STATE.roles.filter(function (role) { return role.canAssignExisting !== false; });
    var options = [createOption('', 'Seleziona ruolo')];
    roles.forEach(function (role) {
      if (role.value !== 'User' && (!hasLocalPw || isDisabled)) return;
      options.push(createOption(role.value, role.label || role.value));
    });
    setSelectOptions(select, options);

    if (roles.some(function (role) { return role.value === currentValue; })) {
      select.value = currentValue;
    }
  }

  function getSelectedInviteCinemas() {
    return INVITE_STATE.selectedCinemaIds
      .map(function (id) {
        return INVITE_STATE.cinemas.find(function (cinema) { return cinema.id === id; });
      })
      .filter(Boolean);
  }

  function getAvailableInviteCinemas() {
    var search = (document.getElementById('invito-cinema-search')?.value || '').trim().toLowerCase();
    return INVITE_STATE.cinemas.filter(function (cinema) {
      if (INVITE_STATE.selectedCinemaIds.indexOf(cinema.id) !== -1) return false;
      if (!search) return true;
      var searchable = [cinema.nome, cinema.citta, cinema.indirizzo].join(' ').toLowerCase();
      return searchable.indexOf(search) !== -1;
    });
  }

  function renderInviteCinemaPicker() {
    var picker = document.getElementById('invito-cinema-picker');
    var addButton = document.getElementById('btn-invito-add-cinema');
    if (!picker) return;

    if (!INVITE_STATE.cinemasLoaded) {
      setSelectOptions(picker, [createOption('', 'Caricamento cinema...')]);
      if (addButton) addButton.disabled = true;
      return;
    }

    if (INVITE_STATE.cinemas.length === 0) {
      setSelectOptions(picker, [createOption('', 'Nessun cinema disponibile')]);
      if (addButton) addButton.disabled = true;
      return;
    }

    var cinemas = getAvailableInviteCinemas();
    if (cinemas.length === 0) {
      setSelectOptions(picker, [createOption('', 'Nessun cinema da aggiungere')]);
      if (addButton) addButton.disabled = true;
      return;
    }

    var options = [createOption('', 'Seleziona cinema')];
    cinemas.forEach(function (cinema) {
      options.push(createOption(cinema.id, cinemaLabel(cinema)));
    });
    setSelectOptions(picker, options);
    if (addButton) addButton.disabled = false;
  }

  function addInviteCinema() {
    var picker = document.getElementById('invito-cinema-picker');
    if (!picker || !picker.value) return;

    var cinemaId = parseInt(picker.value);
    if (!cinemaId || INVITE_STATE.selectedCinemaIds.indexOf(cinemaId) !== -1) return;

    INVITE_STATE.selectedCinemaIds.push(cinemaId);
    INVITE_STATE.capabilitiesByCinemaId[cinemaId] = INVITE_STATE.capabilitiesByCinemaId[cinemaId] || {
      canValidateTickets: false,
      canTopUpCredit: false,
      canManageShows: false
    };
    renderInviteCinemaPicker();
    renderInviteSelectedCinemas();
    renderInviteStaffSection();
  }

  function removeInviteCinema(cinemaId) {
    INVITE_STATE.selectedCinemaIds = INVITE_STATE.selectedCinemaIds.filter(function (id) { return id !== cinemaId; });
    delete INVITE_STATE.capabilitiesByCinemaId[cinemaId];
    renderInviteCinemaPicker();
    renderInviteSelectedCinemas();
    renderInviteStaffSection();
  }

  function renderInviteSelectedCinemas() {
    var container = document.getElementById('invito-selected-cinemas');
    var count = document.getElementById('invito-cinema-count');
    if (!container) return;

    var selected = getSelectedInviteCinemas();
    if (count) {
      count.textContent = selected.length === 1 ? '1 selezionato' : selected.length + ' selezionati';
    }

    if (selected.length === 0) {
      replaceElementChildren(container, createElement('p', 'text-xs text-brand-on-surface-variant', 'Nessun cinema selezionato.'));
      return;
    }

    var fragment = document.createDocumentFragment();
    selected.forEach(function (cinema) {
      var chip = createElement('span', 'inline-flex items-center gap-2 rounded-full border border-brand-outline-variant/20 bg-brand-surface px-3 py-1 text-xs text-brand-on-surface');
      chip.appendChild(document.createTextNode(cinemaLabel(cinema)));
      var button = createElement('button', 'text-brand-on-surface-variant hover:text-brand-error');
      button.type = 'button';
      button.setAttribute('data-remove-invite-cinema', String(cinema.id));
      button.title = 'Rimuovi cinema';
      button.setAttribute('aria-label', 'Rimuovi cinema');
      button.appendChild(createIcon('fa-solid fa-xmark'));
      chip.appendChild(button);
      fragment.appendChild(chip);
    });
    replaceElementChildren(container, fragment);
  }

  function syncInviteCapabilitiesFromDom() {
    document.querySelectorAll('.invite-capability-check').forEach(function (check) {
      var cinemaId = parseInt(check.getAttribute('data-cinema-id'));
      var cap = check.getAttribute('data-cap');
      if (!cinemaId || !cap) return;

      var item = INVITE_STATE.capabilitiesByCinemaId[cinemaId] || {
        canValidateTickets: false,
        canTopUpCredit: false,
        canManageShows: false
      };

      if (cap === 'validatetickets') item.canValidateTickets = check.checked;
      if (cap === 'topupcredit') item.canTopUpCredit = check.checked;
      if (cap === 'manageshows') item.canManageShows = check.checked;
      INVITE_STATE.capabilitiesByCinemaId[cinemaId] = item;
    });
  }

  function renderInviteStaffSection() {
    syncInviteCapabilitiesFromDom();

    var ruolo = document.getElementById('invito-ruolo')?.value;
    var section = document.getElementById('invito-staff-section');
    var body = document.getElementById('invito-staff-assignments');
    if (!section || !body) return;

    if (!roleRequiresCinemaAssignments(ruolo)) {
      section.classList.add('hidden');
      replaceElementChildren(body, createElement('p', 'text-sm text-brand-on-surface-variant text-center py-4', 'Seleziona i cinema e poi il ruolo CinemaStaff.'));
      return;
    }

    section.classList.remove('hidden');

    var selected = getSelectedInviteCinemas();
    if (selected.length === 0) {
      replaceElementChildren(body, createElement('p', 'text-sm text-brand-error text-center py-4', 'Seleziona prima almeno un cinema operativo.'));
      return;
    }

    var fragment = document.createDocumentFragment();
    selected.forEach(function (cinema) {
      var caps = INVITE_STATE.capabilitiesByCinemaId[cinema.id] || {};
      fragment.appendChild(createInviteCapabilityRow(cinema, caps));
    });
    replaceElementChildren(body, fragment);
  }

  function collectInviteStaffAssignments() {
    syncInviteCapabilitiesFromDom();

    if (INVITE_STATE.selectedCinemaIds.length === 0) {
      return { ok: false, message: 'Per CinemaStaff devi assegnare almeno un cinema.' };
    }

    var assignments = [];
    var invalidCinema = null;
    INVITE_STATE.selectedCinemaIds.forEach(function (cinemaId) {
      var caps = INVITE_STATE.capabilitiesByCinemaId[cinemaId] || {};
      var item = {
        cinemaId: cinemaId,
        canValidateTickets: !!caps.canValidateTickets,
        canTopUpCredit: !!caps.canTopUpCredit,
        canManageShows: !!caps.canManageShows,
        isActive: true
      };
      if (!item.canValidateTickets && !item.canTopUpCredit && !item.canManageShows) {
        invalidCinema = cinemaId;
      }
      assignments.push(item);
    });

    if (invalidCinema != null) {
      return { ok: false, message: 'Ogni cinema assegnato deve avere almeno una capability attiva.' };
    }

    return { ok: true, assignments: assignments };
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

    var payload = { email: email, nome: nome, cognome: cognome, ruolo: ruolo };
    if (roleRequiresCinemaAssignments(ruolo)) {
      var staffAssignments = collectInviteStaffAssignments();
      if (!staffAssignments.ok) {
        errorEl.textContent = staffAssignments.message;
        errorEl.classList.remove('hidden');
        return;
      }
      payload.assignments = staffAssignments.assignments;
    }

    try {
      var result = await API.createAdminInvite(payload);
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
    replaceElementChildren(info);
    info.append(
      createElement('strong', null, email || '-'),
      document.createTextNode(' - Ruolo attuale: '),
      createUserRoleBadge(currentRole)
    );

    var select = document.getElementById('ruolo-nuovo');
    populateRoleChangeSelect(hasLocalPw, isDisabled);
    ensureAdminRolesLoaded()
      .then(function () { populateRoleChangeSelect(hasLocalPw, isDisabled); })
      .catch(function () {
        document.getElementById('ruolo-error').textContent = 'Errore nel caricamento dei ruoli disponibili.';
        document.getElementById('ruolo-error').classList.remove('hidden');
      });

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

    if (nuovoRuolo !== 'User' && form.dataset.hasLocalPw !== '1') {
      errorEl.textContent = 'Impossibile promuovere un utente senza credenziali locali. Invia prima un link per impostare la password.';
      errorEl.classList.remove('hidden');
      return;
    }

    if (form.dataset.isDisabled === '1') {
      errorEl.textContent = 'Impossibile modificare il ruolo di un account disabilitato.';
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
    replaceElementChildren(content, createTextMessage('text-brand-on-surface-variant', 'Caricamento...', 'fa-solid fa-spinner fa-spin mr-2'));
    document.getElementById('modal-security').classList.remove('hidden');

    try {
      var data = await API.getUserSecurity(userId);
      var detailsGrid = createElement('div', 'grid grid-cols-2 gap-2');
      detailsGrid.append(
        createSecurityField('Email', data.email || '-'),
        createSecurityField('Ruolo', null, createUserRoleBadge(data.ruolo)),
        createSecurityField('Credenziali locali', null, data.localCredentialsEnabled
          ? createStatusTextNode('text-brand-emerald', 'fa-solid fa-check mr-1', 'Attive')
          : createStatusTextNode('text-brand-gold-dark', 'fa-solid fa-globe mr-1', 'Solo social')),
        createSecurityField('Stato', null, createElement('span', data.isDisabled ? 'text-brand-error' : 'text-brand-emerald', data.isDisabled ? 'Disabilitato' : 'Attivo')),
        createSecurityField('Auth Version', 'v' + (data.authVersion || 0)),
        createSecurityField('Deve cambiare PW', null, createElement('span', data.mustChangePassword ? 'text-brand-gold-dark' : null, data.mustChangePassword ? 'Sì' : 'No')),
        createSecurityField('Ultimo cambio PW', formatDateTime(data.passwordChangedAtUtc)),
        createSecurityField('Ultimo login', formatDateTime(data.lastLoginAtUtc)),
        createSecurityField('Ultimo provider', data.lastLoginProvider || '-'),
        createSecurityField('Registrato il', formatDateTime(data.dataRegistrazione))
      );

      var providerSection = createElement('div', 'mt-3');
      providerSection.appendChild(createElement('span', 'text-brand-on-surface-variant text-xs', 'Provider esterni collegati'));
      if (data.externalLogins && data.externalLogins.length > 0) {
        data.externalLogins.forEach(function (login) {
          providerSection.appendChild(createProviderLoginRow(login));
        });
      } else {
        providerSection.appendChild(createElement('p', 'text-xs text-brand-on-surface-variant', 'Nessuno'));
      }

      replaceElementChildren(content, detailsGrid, providerSection);
    } catch (err) {
      replaceElementChildren(content, createElement('p', 'text-brand-error', 'Errore nel caricamento dei dati di sicurezza.'));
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
      replaceElementChildren.apply(null, [msgEl].concat(createConfirmMessageContent(messageOrHtml)));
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

    var invitoRuolo = document.getElementById('invito-ruolo');
    if (invitoRuolo) invitoRuolo.addEventListener('change', renderInviteStaffSection);

    var invitoCinemaSearch = document.getElementById('invito-cinema-search');
    if (invitoCinemaSearch) invitoCinemaSearch.addEventListener('input', renderInviteCinemaPicker);

    var btnInvitoAddCinema = document.getElementById('btn-invito-add-cinema');
    if (btnInvitoAddCinema) btnInvitoAddCinema.addEventListener('click', addInviteCinema);

    var selectedInviteCinemas = document.getElementById('invito-selected-cinemas');
    if (selectedInviteCinemas) {
      selectedInviteCinemas.addEventListener('click', function (e) {
        var button = e.target.closest('[data-remove-invite-cinema]');
        if (!button) return;
        removeInviteCinema(parseInt(button.getAttribute('data-remove-invite-cinema')));
      });
    }

    var inviteStaffAssignments = document.getElementById('invito-staff-assignments');
    if (inviteStaffAssignments) inviteStaffAssignments.addEventListener('change', syncInviteCapabilitiesFromDom);

    var assegnazioniBody = document.getElementById('assegnazioni-body');
    if (assegnazioniBody && assegnazioniBody.dataset.bound !== 'true') {
      assegnazioniBody.addEventListener('change', function (e) {
        var checkbox = e.target.closest('[data-assignment-toggle]');
        if (!checkbox) return;

        var cinemaId = checkbox.getAttribute('data-assignment-toggle');
        var row = assegnazioniBody.querySelector('[data-assignment-row="' + cinemaId + '"]');
        if (row) {
          row.classList.toggle('hidden', !checkbox.checked);
        }
      });

      assegnazioniBody.dataset.bound = 'true';
    }

    var btnChiudiRuolo = document.getElementById('btn-chiudi-ruolo');
    var btnAnnullaRuolo = document.getElementById('btn-annulla-ruolo');
    var modalRuoloBackdrop = document.getElementById('modal-ruolo-backdrop');
    if (btnChiudiRuolo) btnChiudiRuolo.addEventListener('click', closeRoleModal);
    if (btnAnnullaRuolo) btnAnnullaRuolo.addEventListener('click', closeRoleModal);
    if (modalRuoloBackdrop) modalRuoloBackdrop.addEventListener('click', closeRoleModal);

    var formRuolo = document.getElementById('form-ruolo');
    if (formRuolo) formRuolo.addEventListener('submit', submitRoleChange);

    var btnChiudiAssegnazioni = document.getElementById('btn-chiudi-assegnazioni');
    var btnAnnullaAssegnazioni = document.getElementById('btn-annulla-assegnazioni');
    var modalAssegnazioniBackdrop = document.getElementById('modal-assegnazioni-backdrop');
    var formAssegnazioni = document.getElementById('form-assegnazioni');
    if (btnChiudiAssegnazioni) btnChiudiAssegnazioni.addEventListener('click', closeAssegnazioniModal);
    if (btnAnnullaAssegnazioni) btnAnnullaAssegnazioni.addEventListener('click', closeAssegnazioniModal);
    if (modalAssegnazioniBackdrop) modalAssegnazioniBackdrop.addEventListener('click', closeAssegnazioniModal);
    if (formAssegnazioni) formAssegnazioni.addEventListener('submit', submitAssignments);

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
      createElement('p', 'text-sm', 'Scaricherai un file JSON con tutti i dati personali.'),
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
      ? createElement('p', 'text-sm', 'Stai per riabilitare questo account. L\'utente potrà nuovamente accedere a CineBase.')
      : createElement('p', 'text-sm', 'Stai per disabilitare questo account. L\'utente non potrà accedere fino a quando l\'account non verrà riabilitato.');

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
    (function confirmLoop() {
      showConfirm('Cancella utente', createDeleteUserConfirmContent(email, ruolo), 'Cancella utente').then(async function (ok) {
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

  function apriAssegnazioni(userId) {
    loadAssegnazioniModal(userId).then(function () {
      if (document.getElementById('modal-assegnazioni')) {
        document.getElementById('modal-assegnazioni').classList.remove('hidden');
        document.getElementById('form-assegnazioni').dataset.userId = userId;
      }
    });
  }

  async function loadAssegnazioniModal(userId) {
    var container = document.getElementById('assegnazioni-body');
    if (!container) return;

    replaceElementChildren(container, createTableMessageRow(1, 'Caricamento assegnazioni...', 'text-brand-on-surface-variant', 'fa-solid fa-spinner fa-spin'));

    try {
      var [assignments, cinemasResult] = await Promise.all([
        API.getUserCinemaAssignments(userId),
        API.getCinemas()
      ]);

      var cinemas = Array.isArray(cinemasResult) ? cinemasResult : (cinemasResult && cinemasResult.items ? cinemasResult.items : []);
      var existingMap = {};
      assignments.forEach(function (a) {
        existingMap[a.cinemaId] = a;
      });

      var fragment = document.createDocumentFragment();
      cinemas.forEach(function (cinema) {
        fragment.appendChild(createAssignmentRow(cinema, existingMap[cinema.id]));
      });

      if (cinemas.length === 0) {
        fragment.appendChild(createElement('p', 'text-sm text-brand-on-surface-variant text-center py-4', 'Nessun cinema disponibile'));
      }

      replaceElementChildren(container, fragment);
    } catch (err) {
      container.textContent = `Errore nel caricamento: ${err.message || ''}`;
      container.className = 'text-sm text-brand-error text-center py-4';
    }
  }

  async function submitAssignments(e) {
    e.preventDefault();
    var form = document.getElementById('form-assegnazioni');
    var userId = parseInt(form.dataset.userId);
    if (!userId) return;

    var assignments = [];
    document.querySelectorAll('.assignment-check').forEach(function (check) {
      var cinemaId = parseInt(check.getAttribute('data-cinema-id'));
      if (check.checked) {
        var valida = document.querySelector('.assignment-cap-' + cinemaId + '[data-cap="validatetickets"]');
        var ricarica = document.querySelector('.assignment-cap-' + cinemaId + '[data-cap="topupcredit"]');
        var show = document.querySelector('.assignment-cap-' + cinemaId + '[data-cap="manageshows"]');
        assignments.push({
          cinemaId: cinemaId,
          canValidateTickets: valida ? valida.checked : false,
          canTopUpCredit: ricarica ? ricarica.checked : false,
          canManageShows: show ? show.checked : false,
          isActive: true
        });
      } else {
        assignments.push({
          cinemaId: cinemaId,
          canValidateTickets: false,
          canTopUpCredit: false,
          canManageShows: false,
          isActive: false
        });
      }
    });

    try {
      await API.updateUserCinemaAssignments(userId, { assignments: assignments });
      showToast('Assegnazioni aggiornate. Sessioni revocate.', 'success');
      closeAssegnazioniModal();
      loadUsers();
    } catch (err) {
      var emsg = 'Errore nell\'aggiornamento assegnazioni.';
      if (err.message) {
        var parsed = tryParseError(err.message);
        if (parsed) emsg = parsed;
        else emsg = err.message;
      }
      showToast(emsg, 'error');
    }
  }

  function closeAssegnazioniModal() {
    document.getElementById('modal-assegnazioni').classList.add('hidden');
  }

  Object.assign(window.CineBaseUtenti, {
    apriAssegnazioni: apriAssegnazioni,
    submitAssignments: submitAssignments,
    closeAssegnazioniModal: closeAssegnazioniModal
  });
})();
