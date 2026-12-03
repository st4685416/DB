const state = {
  user: null,
  currentView: 'dashboard',
  selectedBookId: null,
  catalogItems: [],
  filters: { authors: [], publishers: [], years: [], tags: [] },
  checkedAuthors: new Set(),
  checkedPublishers: new Set(),
  checkedYears: new Set(),
  checkedTags: new Set(),
  currentReaderId: null,
  currentProfileData: null,
  currentProfileLoans: [],
  profileReturnView: 'readers',
  editingBookId: null,
  editingReaderId: null,
  returnLoanId: null,
  payModalLoanId: null,
  modalCoverBase64: null,
  modalCoverMime: null,
  modalCoverCleared: false,
  modalSelectedPublisherId: null,
  modalSelectedAuthorIds: new Set(),
  modalSelectedTagIds: new Set(),
  modalArchivedAttachedTags: [],
  copiesBookMinYear: 1900,
  dictItemsCache: [],
  dictEditContext: null
};

const VALIDATION = {
  nameRegex: /^[a-zA-Zа-яА-ЯіїєґІЇЄҐ'\u02BC\u2019 \-]+$/,
  authorNameRegex: /^[a-zA-Zа-яА-ЯіїєґІЇЄҐ'\u02BC\u2019.\- ]+$/,
  hasLetterRegex: /[a-zA-Zа-яА-ЯіїєґІЇЄҐ]/,
  passportRegex: /^[a-zA-Zа-яА-ЯіїєґІЇЄҐ0-9]{5,14}$/,
  phoneRegex: /^\+?\d{10,13}$/,
  emailRegex: /^[^@\s]+@[^@\s]+\.[^@\s]+$/,
  usernameRegex: /^[a-zA-Z0-9_.-]{3,50}$/,
  allowedCoverMimes: new Set(['image/png', 'image/jpeg', 'image/jpg', 'image/webp', 'image/gif']),
  allowedCoverExts: /\.(png|jpe?g|webp|gif)$/i,
  maxCoverBytes: 5 * 1024 * 1024
};

function isValidPersonName(value, allowDot = false) {
  if (!value || !VALIDATION.hasLetterRegex.test(value)) return false;
  return (allowDot ? VALIDATION.authorNameRegex : VALIDATION.nameRegex).test(value);
}

const VIEW_TITLES = {
  'dashboard': 'Головна панель',
  'readers': 'Керування читачами',
  'reader-profile': 'Профіль читача',
  'catalog': 'Каталог книг',
  'inventory': 'Інвентар (Примірники)',
  'journal': 'Журнал операцій',
  'admin-db': 'Адміністрування PostgreSQL',
  'settings': 'Налаштування та довідники'
};

document.addEventListener('DOMContentLoaded', () => {
  initTheme();
  initDefaultJournalDates();
  disableBrowserAutofill();
  initDiscreteFilterScroll();
  initDiscreteTableScroll();
  initHealthMonitor();
  document.getElementById('loginForm').addEventListener('submit', async (e) => {
    e.preventDefault();
    await performLogin(
      document.getElementById('loginUsername').value.trim(),
      document.getElementById('loginPassword').value
    );
  });
  checkAuthSession();
});

function disableBrowserAutofill() {
  document.querySelectorAll('form').forEach(form => {
    form.setAttribute('autocomplete', 'off');
  });
  document.querySelectorAll('input, textarea').forEach(el => {
    if (el.type === 'checkbox' || el.type === 'radio' || el.type === 'file') return;
    el.setAttribute('autocomplete', el.type === 'password' ? 'new-password' : 'one-time-code');
    el.setAttribute('data-lpignore', 'true');
    el.setAttribute('data-form-type', 'other');
    el.setAttribute('aria-autocomplete', 'none');
  });
}

function attachDiscreteWheel(container, getPitch, lockParentScroll = false) {
  if (!container) return;
  let deltaAcc = 0;
  let resetTimer = null;

  container.addEventListener('wheel', (e) => {
    if (!e.deltaY) return;
    if (lockParentScroll) {
      e.preventDefault();
      e.stopPropagation();
    }

    const maxScroll = container.scrollHeight - container.clientHeight;
    if (maxScroll <= 1) return;

    e.preventDefault();
    e.stopPropagation();

    deltaAcc += e.deltaY;
    clearTimeout(resetTimer);
    resetTimer = setTimeout(() => { deltaAcc = 0; }, 140);

    if (Math.abs(deltaAcc) < 25) return;
    const stepDir = Math.sign(deltaAcc);
    deltaAcc = 0;

    const pitch = getPitch(container);
    if (!pitch || pitch <= 0) return;

    const currentIdx = Math.round(container.scrollTop / pitch);
    const nextIdx = Math.max(0, currentIdx + stepDir);
    container.scrollTop = Math.min(maxScroll, nextIdx * pitch);
  }, { passive: false });
}

function initDiscreteFilterScroll() {
  document.querySelectorAll('.filter-list').forEach(list => {
    attachDiscreteWheel(
      list,
      (el) => {
        const first = el.querySelector('label');
        const gap = parseFloat(getComputedStyle(el).rowGap || getComputedStyle(el).gap || '3') || 3;
        return first ? (first.offsetHeight + gap) : 25;
      },
      true
    );
  });

  const filterCard = document.querySelector('.filter-card');
  attachDiscreteWheel(
    filterCard,
    (el) => {
      const first = el.querySelector('.filter-group');
      const gap = parseFloat(getComputedStyle(el).rowGap || getComputedStyle(el).gap || '10') || 10;
      return first ? (first.offsetHeight + gap) : 198;
    },
    true
  );
}

function initDiscreteTableScroll() {
  const tableWraps = document.querySelectorAll(
    '#view-readers .table-wrap, #view-catalog .catalog-table-card .table-wrap, #view-inventory .table-wrap, #view-journal .table-wrap'
  );
  tableWraps.forEach(wrap => attachDiscreteTableWheel(wrap));
}

function attachDiscreteTableWheel(container) {
  if (!container) return;
  let deltaAcc = 0;
  let resetTimer = null;

  container.addEventListener('wheel', (e) => {
    if (!e.deltaY || e.shiftKey || Math.abs(e.deltaX) > Math.abs(e.deltaY)) return;

    const maxScroll = container.scrollHeight - container.clientHeight;
    if (maxScroll <= 1) return;

    const tbody = container.querySelector('tbody');
    const rows = tbody ? Array.from(tbody.querySelectorAll('tr')) : [];
    if (rows.length === 0) return;

    const curTop = container.scrollTop;
    const rawDir = Math.sign(e.deltaY);
    if ((rawDir < 0 && curTop <= 0) || (rawDir > 0 && curTop >= maxScroll - 1)) {
      deltaAcc = 0;
      return;
    }

    e.preventDefault();
    e.stopPropagation();

    deltaAcc += e.deltaY;
    clearTimeout(resetTimer);
    resetTimer = setTimeout(() => { deltaAcc = 0; }, 140);

    if (Math.abs(deltaAcc) < 25) return;
    const stepDir = Math.sign(deltaAcc);
    deltaAcc = 0;

    const thead = container.querySelector('thead');
    const anchorTop = container.getBoundingClientRect().top + (thead ? thead.offsetHeight : 0);

    const stops = [];
    for (const row of rows) {
      const stop = Math.min(maxScroll, Math.max(0, Math.round(curTop + (row.getBoundingClientRect().top - anchorTop))));
      if (stops.length === 0 || stop - stops[stops.length - 1] > 2) {
        stops.push(stop);
      }
    }
    if (stops.length === 0) return;
    if (maxScroll - stops[stops.length - 1] > 2) {
      stops.push(maxScroll);
    }

    if (stepDir > 0) {
      const nextStop = stops.find(s => s > curTop + 2);
      container.scrollTop = nextStop !== undefined ? nextStop : maxScroll;
    } else {
      let prevStop = 0;
      for (let i = stops.length - 1; i >= 0; i--) {
        if (stops[i] < curTop - 2) {
          prevStop = stops[i];
          break;
        }
      }
      container.scrollTop = prevStop;
    }
  }, { passive: false });
}

function initTheme() {
  const saved = localStorage.getItem('libsys_theme') || 'light';
  document.documentElement.setAttribute('data-theme', saved);
  updateThemeBtn(saved);
}

function toggleTheme() {
  const cur = document.documentElement.getAttribute('data-theme');
  const next = cur === 'dark' ? 'light' : 'dark';
  document.documentElement.setAttribute('data-theme', next);
  localStorage.setItem('libsys_theme', next);
  updateThemeBtn(next);
}

function updateThemeBtn(theme) {
  const btn = document.getElementById('themeToggleBtn');
  if (btn) btn.textContent = theme === 'dark' ? '☀️ Світла тема' : '🌙 Темна тема';
}

function initDefaultJournalDates() {
  const today = new Date();
  const past = new Date(today);
  past.setDate(past.getDate() - 30);
  document.getElementById('journalEndDate').value = today.toISOString().slice(0, 10);
  document.getElementById('journalStartDate').value = past.toISOString().slice(0, 10);
}

let healthCheckInFlight = false;

function setDbStatus(mode) {
  const badge = document.getElementById('dbStatusBadge');
  if (!badge) return;
  badge.classList.remove('status-pill-ok', 'status-pill-err');
  if (mode === 'ok') {
    badge.classList.add('status-pill-ok');
    badge.textContent = '● PostgreSQL Підключено';
  } else if (mode === 'db_error') {
    badge.classList.add('status-pill-err');
    badge.textContent = '● PostgreSQL Відключено';
  } else {
    badge.classList.add('status-pill-err');
    badge.textContent = '● Немає зв\'язку';
  }
}

async function checkDbHealth() {
  if (document.hidden || healthCheckInFlight) return;
  healthCheckInFlight = true;
  const controller = new AbortController();
  const timeoutId = setTimeout(() => controller.abort(), 3000);
  try {
    const resp = await fetch('/health', {
      cache: 'no-store',
      signal: controller.signal
    });
    if (resp.status === 503) {
      setDbStatus('db_error');
      return;
    }
    if (!resp.ok) {
      setDbStatus('offline');
      return;
    }
    const data = await resp.json().catch(() => null);
    if (data?.db === true) {
      setDbStatus('ok');
    } else if (data?.db === false) {
      setDbStatus('db_error');
    } else {
      setDbStatus('offline');
    }
  } catch {
    setDbStatus('offline');
  } finally {
    clearTimeout(timeoutId);
    healthCheckInFlight = false;
  }
}

function initHealthMonitor() {
  checkDbHealth();
  setInterval(checkDbHealth, 12000);
  document.addEventListener('visibilitychange', () => {
    if (!document.hidden) {
      checkDbHealth();
    }
  });
}

async function api(url, options = {}) {
  const opts = {
    credentials: 'same-origin',
    headers: { 'Content-Type': 'application/json', ...(options.headers || {}) },
    ...options
  };
  let resp;
  try {
    resp = await fetch(url, opts);
  } catch (err) {
    setDbStatus('offline');
    throw err;
  }
  if (resp.status === 503) {
    setDbStatus('db_error');
  } else if (resp.ok && !url.includes('/api/auth/logout')) {
    setDbStatus('ok');
  }
  if (resp.status === 401 && !url.includes('/api/auth/login') && !url.includes('/api/auth/me')) {
    showLoginScreen();
    throw new Error('Сесію завершено. Увійдіть повторно.');
  }
  const text = await resp.text();
  let data = null;
  try { data = text ? JSON.parse(text) : null; } catch { data = text; }
  if (!resp.ok) {
    let msg = data?.message || data?.detail || data?.title;
    if (!msg && data?.errors && typeof data.errors === 'object') {
      const firstKey = Object.keys(data.errors)[0];
      if (firstKey && Array.isArray(data.errors[firstKey]) && data.errors[firstKey].length > 0) {
        msg = data.errors[firstKey][0];
      }
    }
    throw new Error(msg || `Помилка (${resp.status})`);
  }
  return data;
}

function toast(message, type = 'success') {
  const container = document.getElementById('toastContainer');
  const el = document.createElement('div');
  el.className = `toast toast-${type}`;
  el.textContent = message;
  container.appendChild(el);
  setTimeout(() => el.remove(), 3600);
}

function escHtml(s) {
  if (s === null || s === undefined) return '';
  return String(s)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

function containsAllSearchTerms(source, query) {
  const q = (query || '').trim().toLowerCase();
  if (!q) return true;
  const s = (source || '').toLowerCase();
  if (!s) return false;
  return q.split(/\s+/).filter(Boolean).every(term => s.includes(term));
}

function getTodayIsoDate() {
  const d = new Date();
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, '0');
  const day = String(d.getDate()).padStart(2, '0');
  return `${y}-${m}-${day}`;
}

function getMinAgeDateIso(years = 14) {
  const d = new Date();
  d.setFullYear(d.getFullYear() - years);
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, '0');
  const day = String(d.getDate()).padStart(2, '0');
  return `${y}-${m}-${day}`;
}

// ================= AUTH =================
async function checkAuthSession() {
  try {
    const user = await api('/api/auth/me');
    onAuthenticated(user);
  } catch {
    showLoginScreen();
  }
}

async function performLogin(username, password) {
  const errEl = document.getElementById('loginError');
  errEl.classList.add('hidden');
  if (!username || !password) {
    errEl.textContent = 'Введіть логін та пароль.';
    errEl.classList.remove('hidden');
    return;
  }
  if (username.length > 50 || password.length > 100) {
    errEl.textContent = 'Перевищено допустиму довжину логіна або пароля.';
    errEl.classList.remove('hidden');
    return;
  }
  try {
    const user = await api('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ username, password })
    });
    onAuthenticated(user);
  } catch (err) {
    errEl.textContent = err.message;
    errEl.classList.remove('hidden');
  }
}

function resetClientUiState() {
  state.selectedBookId = null;
  state.catalogItems = [];
  state.checkedAuthors.clear();
  state.checkedPublishers.clear();
  state.checkedYears.clear();
  state.checkedTags.clear();
  state.currentReaderId = null;
  state.currentProfileData = null;
  state.currentProfileLoans = [];
  state.profileReturnView = 'readers';
  state.editingBookId = null;
  state.editingReaderId = null;
  state.returnLoanId = null;
  state.payModalLoanId = null;
  state.dictItemsCache = [];
  state.dictEditContext = null;

  closeAllModals();
  clearSelectedBook();

  const textResetIds = [
    'readersSearch', 'catalogSearch', 'filterAuthorsSearch', 'filterPublishersSearch',
    'filterYearsSearch', 'filterTagsSearch', 'inventorySearch', 'dictSearchInput'
  ];
  textResetIds.forEach(id => {
    const el = document.getElementById(id);
    if (el) el.value = '';
  });

  const checkStates = {
    readersDebtorsOnly: false,
    invShowAvailable: true,
    invShowLoaned: true,
    invShowLost: false,
    invShowWrittenOff: false,
    dictShowArchived: false
  };
  Object.entries(checkStates).forEach(([id, val]) => {
    const el = document.getElementById(id);
    if (el) el.checked = val;
  });

  const selDefaults = { catalogSort: '0', inventorySort: '0', dictTypeSelect: 'authors' };
  Object.entries(selDefaults).forEach(([id, val]) => {
    const el = document.getElementById(id);
    if (el) el.value = val;
  });

  initDefaultJournalDates();
}

function onAuthenticated(user) {
  resetClientUiState();
  state.user = user;
  document.getElementById('loginScreen').classList.add('hidden');
  document.getElementById('appShell').classList.remove('hidden');
  document.getElementById('currentUserFullName').textContent = user.fullName;
  document.getElementById('currentUserRole').textContent = user.role === 'admin' ? 'Адміністратор' : 'Бібліотекар';

  const isAdmin = user.role === 'admin';
  document.querySelectorAll('.admin-only').forEach(el => {
    el.classList.toggle('hidden', !isAdmin);
  });
  document.querySelectorAll('#settingsForm input').forEach(inp => {
    inp.disabled = !isAdmin;
    inp.readOnly = !isAdmin;
  });
  const roBadge = document.getElementById('settingsReadOnlyBadge');
  if (roBadge) roBadge.classList.toggle('hidden', isAdmin);

  navigateTo('dashboard');
}

function showLoginScreen() {
  state.user = null;
  resetClientUiState();
  document.getElementById('appShell').classList.add('hidden');
  document.getElementById('loginScreen').classList.remove('hidden');
}

async function logout() {
  try { await api('/api/auth/logout', { method: 'POST' }); } catch {}
  showLoginScreen();
}

// ================= NAVIGATION =================
function navigateTo(view) {
  state.currentView = view;
  document.querySelectorAll('.view-section').forEach(s => s.classList.add('hidden'));
  const target = document.getElementById(`view-${view}`);
  if (target) target.classList.remove('hidden');

  const contentArea = document.querySelector('.content-area');
  if (contentArea) contentArea.scrollTop = 0;

  document.querySelectorAll('.nav-btn').forEach(btn => {
    btn.classList.toggle('active', btn.dataset.view === view);
  });
  document.getElementById('pageTitle').textContent = VIEW_TITLES[view] || 'LibSys';

  if (view === 'dashboard') loadDashboard();
  else if (view === 'readers') loadReaders();
  else if (view === 'catalog') initCatalogView();
  else if (view === 'inventory') loadInventory();
  else if (view === 'journal') loadJournal();
  else if (view === 'admin-db') loadAdminDbView();
  else if (view === 'settings') loadSettingsView();
}

// ================= DASHBOARD =================
async function loadDashboard() {
  try {
    const d = await api('/api/dashboard');
    document.getElementById('dashboardKpis').innerHTML = `
      <div class="kpi-card">
        <div class="kpi-label">Книг у каталозі</div>
        <div class="kpi-value">${d.totalBooks}</div>
        <div class="kpi-sub">Унікальних бібліографічних позицій</div>
      </div>
      <div class="kpi-card">
        <div class="kpi-label">Доступно примірників</div>
        <div class="kpi-value" style="color:var(--success)">${d.availableCopies}</div>
        <div class="kpi-sub">Із ${d.totalCopies} інвентарних одиниць</div>
      </div>
      <div class="kpi-card">
        <div class="kpi-label">Читачів із книгами</div>
        <div class="kpi-value" style="color:var(--primary)">${d.readersWithBooks}</div>
        <div class="kpi-sub">Із ${d.totalReaders} зареєстрованих читачів</div>
      </div>
      <div class="kpi-card">
        <div class="kpi-label">Прострочення та борги</div>
        <div class="kpi-value" style="color:var(--danger)">${d.totalDebtAmount.toFixed(2)} грн</div>
        <div class="kpi-sub">Боржників: ${d.debtorsCount} • Прострочень: ${d.overdueLoansCount}</div>
      </div>
    `;

    const topBody = document.getElementById('dashboardTopBooks');
    topBody.innerHTML = d.topBooks.length
      ? d.topBooks.map(b => `<tr>
          <td><strong>${escHtml(b.title)}</strong></td>
          <td class="text-muted">${escHtml(b.authors)}</td>
          <td class="text-right"><span class="badge badge-blue">${b.loansCount}</span></td>
        </tr>`).join('')
      : `<tr><td colspan="3" class="text-muted">Ще немає записів видачі</td></tr>`;

    const opsBody = document.getElementById('dashboardRecentOps');
    opsBody.innerHTML = d.recentOperations.length
      ? d.recentOperations.map(op => `<tr>
          <td class="text-sm text-muted">${escHtml(op.date)}</td>
          <td>${escHtml(op.bookTitle)}</td>
          <td><button class="link-btn" onclick="openReaderProfile(${op.readerId}, 'dashboard')">${escHtml(op.readerName)}</button></td>
          <td>${renderOpBadge(op.operationCode, op.operationLabel)}</td>
        </tr>`).join('')
      : `<tr><td colspan="4" class="text-muted">Операції відсутні</td></tr>`;
  } catch (err) {
    toast(err.message, 'error');
  }
}

function renderOpBadge(code, label) {
  const cls = code === 'issue' ? 'badge-blue' : code === 'loss' ? 'badge-red' : 'badge-green';
  return `<span class="badge ${cls}">${escHtml(label)}</span>`;
}

// ================= READERS =================
async function loadReaders() {
  try {
    const search = encodeURIComponent(document.getElementById('readersSearch').value.trim());
    const debtors = document.getElementById('readersDebtorsOnly').checked;
    const rows = await api(`/api/readers?search=${search}&debtorsOnly=${debtors}`);
    const body = document.getElementById('readersTableBody');
    body.innerHTML = rows.length
      ? rows.map(r => `
        <tr onclick="openReaderProfile(${r.id}, 'readers')">
          <td><strong>${escHtml(r.lastName)}</strong></td>
          <td>${escHtml(r.firstName)}</td>
          <td>${escHtml(r.middleName)}</td>
          <td>${escHtml(r.birthDate)}</td>
          <td><code>${escHtml(r.passportNumber)}</code></td>
          <td>${escHtml(r.phone)}</td>
          <td class="text-muted">${escHtml(r.email)}</td>
          <td>${r.totalDebt > 0
            ? `<span class="badge badge-red">${r.totalDebt.toFixed(2)} грн</span>`
            : `<span class="badge badge-green">0.00 грн</span>`}</td>
          <td class="text-right">
            <button class="btn btn-outline btn-xs" onclick="event.stopPropagation(); openReaderProfile(${r.id}, 'readers')">Профіль</button>
          </td>
        </tr>
      `).join('')
      : `<tr><td colspan="9" class="text-muted">Читачів не знайдено</td></tr>`;
  } catch (err) {
    toast(err.message, 'error');
  }
}

async function openReaderProfile(readerId, returnView = 'readers') {
  state.currentReaderId = readerId;
  state.currentProfileData = null;
  state.profileReturnView = returnView;
  navigateTo('reader-profile');
  await refreshReaderProfile();
}

function goBackFromProfile() {
  navigateTo(state.profileReturnView || 'readers');
}

async function refreshReaderProfile() {
  if (!state.currentReaderId) return;
  try {
    const p = await api(`/api/readers/${state.currentReaderId}`);
    state.currentProfileData = p;
    document.getElementById('profileFullName').textContent = p.fullName;
    const debtBadge = document.getElementById('profileDebtBadge');
    const payBtn = document.getElementById('btnPayDebt');

    if (p.totalDebt > 0) {
      debtBadge.textContent = `Борг: ${p.totalDebt.toFixed(2)} грн`;
      debtBadge.className = 'debt-pill badge-red';
      payBtn.disabled = false;
    } else {
      debtBadge.textContent = 'Борги відсутні';
      debtBadge.className = 'debt-pill badge-green';
      payBtn.disabled = true;
    }

    document.getElementById('profileMeta').innerHTML = `
      <span>🪪 Паспорт: <strong>${escHtml(p.passportNumber)}</strong></span>
      <span>📞 Тел: <strong>${escHtml(p.phone)}</strong></span>
      <span>🎂 ДН: <strong>${escHtml(p.birthDate)}</strong></span>
      <span>✉️ Email: <strong>${escHtml(p.email || 'не вказано')}</strong></span>
      <span>📚 На руках: <strong>${p.activeLoansCount}</strong></span>
    `;

    state.currentProfileLoans = p.loans;
    const body = document.getElementById('profileLoansBody');
    body.innerHTML = p.loans.length
      ? p.loans.map(l => {
        const badgeCls = l.statusCode === 'lost' ? 'badge-red'
          : l.statusCode === 'overdue' ? 'badge-amber'
          : l.statusCode === 'returned' ? 'badge-green' : 'badge-blue';
        const actions = (!l.isLost && !l.isReturned)
          ? `<button class="btn btn-primary btn-xs" onclick="openReturnModal(${l.loanId})">↩️ Повернути</button>
             <button class="btn btn-danger btn-xs" onclick="reportLoss(${l.loanId})">✕ Втрата</button>`
          : (l.currentDebt > 0 ? `<button class="btn btn-warning btn-xs" onclick="openPayDebtModal(${l.loanId})">💰 Оплатити</button>` : '—');

        return `<tr>
          <td><strong>${escHtml(l.bookTitle)}</strong></td>
          <td><code>#${l.copyId}</code></td>
          <td>${escHtml(l.issueDate)}</td>
          <td>${escHtml(l.expectedReturnDate)}</td>
          <td>${escHtml(l.actualReturnDate || '—')}</td>
          <td><span class="badge ${badgeCls}">${escHtml(l.statusLabel)}</span></td>
          <td>${l.currentDebt > 0 ? `<strong style="color:var(--danger)">${l.currentDebt.toFixed(2)} грн</strong>` : '0.00 грн'}</td>
          <td class="text-right">${actions}</td>
        </tr>`;
      }).join('')
      : `<tr><td colspan="8" class="text-muted">Історія видач порожня</td></tr>`;
  } catch (err) {
    toast(err.message, 'error');
  }
}

async function openReaderModal(readerId) {
  state.editingReaderId = readerId;
  document.getElementById('readerModalTitle').textContent = readerId ? 'Редагування профілю читача' : 'Реєстрація нового читача';
  document.getElementById('rBirthDate').max = getMinAgeDateIso(14);
  document.getElementById('rBirthDate').min = '1900-01-01';

  if (readerId) {
    try {
      const p = await api(`/api/readers/${readerId}`);
      document.getElementById('rLastName').value = p.lastName;
      document.getElementById('rFirstName').value = p.firstName;
      document.getElementById('rMiddleName').value = p.middleName || '';
      document.getElementById('rPassport').value = p.passportNumber;
      document.getElementById('rBirthDate').value = p.birthDateIso;
      document.getElementById('rPhone').value = p.phone;
      document.getElementById('rEmail').value = p.email || '';
    } catch (err) {
      toast(err.message, 'error');
      return;
    }
  } else {
    document.getElementById('rLastName').value = '';
    document.getElementById('rFirstName').value = '';
    document.getElementById('rMiddleName').value = '';
    document.getElementById('rPassport').value = '';
    document.getElementById('rBirthDate').value = '2002-01-15';
    document.getElementById('rPhone').value = '+380';
    document.getElementById('rEmail').value = '';
  }
  openModal('readerModal');
}

function editCurrentReader() {
  if (state.currentReaderId) openReaderModal(state.currentReaderId);
}

function validateReaderPayload(payload) {
  if (!payload.lastName || !payload.firstName)
    return "Прізвище та ім'я є обов'язковими.";
  if (payload.lastName.length > 80 || !isValidPersonName(payload.lastName))
    return "Прізвище має містити до 80 символів (лише літери, пробіли, дефіси та апострофи).";
  if (payload.firstName.length > 80 || !isValidPersonName(payload.firstName))
    return "Ім'я має містити до 80 символів (лише літери, пробіли, дефіси та апострофи).";
  if (payload.middleName && (payload.middleName.length > 80 || !isValidPersonName(payload.middleName)))
    return "По батькові має містити до 80 символів (лише літери, пробіли, дефіси та апострофи).";
  if (!VALIDATION.passportRegex.test(payload.passportNumber))
    return "Некоректний формат паспорта / ID-картки (5–14 літер або цифр).";
  if (!payload.birthDate || payload.birthDate < '1900-01-01' || payload.birthDate > getMinAgeDateIso(14))
    return "Дата народження має бути не ранішою за 01.01.1900, а вік читача — щонайменше 14 років.";
  if (!VALIDATION.phoneRegex.test(payload.phone))
    return "Некоректний формат телефону (+ та 10–13 цифр).";
  if (payload.email && (payload.email.length > 150 || !VALIDATION.emailRegex.test(payload.email)))
    return "Некоректний формат email-адреси (щонайбільше 150 символів).";
  return null;
}

async function submitReaderForm() {
  const payload = {
    lastName: document.getElementById('rLastName').value.trim(),
    firstName: document.getElementById('rFirstName').value.trim(),
    middleName: document.getElementById('rMiddleName').value.trim() || null,
    passportNumber: document.getElementById('rPassport').value.trim(),
    birthDate: document.getElementById('rBirthDate').value,
    phone: document.getElementById('rPhone').value.trim(),
    email: document.getElementById('rEmail').value.trim() || null
  };

  const clientErr = validateReaderPayload(payload);
  if (clientErr) {
    toast(clientErr, 'error');
    return;
  }

  try {
    const url = state.editingReaderId ? `/api/readers/${state.editingReaderId}` : '/api/readers';
    const method = state.editingReaderId ? 'PUT' : 'POST';
    const res = await api(url, { method, body: JSON.stringify(payload) });
    toast(res.message);
    closeAllModals();
    if (state.currentView === 'reader-profile') await refreshReaderProfile();
    else await loadReaders();
  } catch (err) {
    toast(err.message, 'error');
  }
}

// ================= LOANS / RETURN / LOSS / PAY =================
async function openIssueModal() {
  if (!state.currentReaderId) return;
  if (state.currentProfileData && state.currentProfileData.totalDebt > 0) {
    toast('Заборона видачі: наявна неоплачена заборгованість.', 'error');
    return;
  }
  try {
    const elig = await api(`/api/loans/eligibility/${state.currentReaderId}`);
    if (!elig.canIssue) {
      toast(elig.blockReason || 'Видача книги заборонена.', 'error');
      await refreshReaderProfile();
      return;
    }
    document.getElementById('issueSearchInput').value = '';
    openModal('issueModal');
    await loadAvailableCopies();
  } catch (err) {
    toast(err.message, 'error');
  }
}

async function loadAvailableCopies() {
  try {
    const q = encodeURIComponent(document.getElementById('issueSearchInput').value.trim());
    const copies = await api(`/api/loans/available-copies?search=${q}`);
    const body = document.getElementById('issueCopiesBody');
    body.innerHTML = copies.length
      ? copies.map(c => `<tr>
          <td><code>#${c.copyId}</code></td>
          <td><strong>${escHtml(c.title)}</strong></td>
          <td>${escHtml(c.authors)}</td>
          <td>${escHtml(c.publisher)}</td>
          <td>${c.publicationYear}</td>
          <td>${c.stateScore}/100</td>
          <td class="text-right"><button class="btn btn-success btn-xs" onclick="issueCopy(${c.copyId})">Видати</button></td>
        </tr>`).join('')
      : `<tr><td colspan="7" class="text-muted">Доступних примірників не знайдено</td></tr>`;
  } catch (err) {
    toast(err.message, 'error');
  }
}

async function issueCopy(copyId) {
  if (!state.currentReaderId || !Number.isInteger(copyId) || copyId <= 0) {
    toast('Некоректні дані для видачі примірника.', 'error');
    return;
  }
  try {
    const res = await api('/api/loans/issue', {
      method: 'POST',
      body: JSON.stringify({ readerId: state.currentReaderId, bookCopyId: copyId })
    });
    toast(res.message);
    closeAllModals();
    await refreshReaderProfile();
  } catch (err) {
    toast(err.message, 'error');
  }
}

function openReturnModal(loanId) {
  const loan = state.currentProfileLoans.find(x => x.loanId === loanId);
  if (!loan) return;
  state.returnLoanId = loanId;
  document.getElementById('returnBookInfo').innerHTML = `Книга: <strong>${escHtml(loan.bookTitle)}</strong><br>Інв. номер: <code>#${loan.copyId}</code>`;
  document.getElementById('returnStateInput').value = loan.copyStateScore;
  openModal('returnModal');
}

async function submitReturnBook() {
  const rawVal = document.getElementById('returnStateInput').value.trim();
  const newStateScore = Number(rawVal);
  if (!rawVal || !Number.isInteger(newStateScore) || newStateScore < 0 || newStateScore > 100) {
    toast('Оцінка стану примірника має бути цілим числом від 0 до 100.', 'error');
    return;
  }
  try {
    const res = await api(`/api/loans/${state.returnLoanId}/return`, {
      method: 'POST',
      body: JSON.stringify({ newStateScore })
    });
    toast(res.message);
    closeAllModals();
    await refreshReaderProfile();
  } catch (err) {
    toast(err.message, 'error');
  }
}

async function reportLoss(loanId) {
  const loan = state.currentProfileLoans.find(x => x.loanId === loanId);
  const title = loan ? loan.bookTitle : `#${loanId}`;
  if (!confirm(`Зафіксувати ВТРАТУ книги «${title}»? На баланс читача буде нараховано борг (вартість + пеня).`)) return;
  try {
    const res = await api(`/api/loans/${loanId}/loss`, { method: 'POST' });
    toast(res.message);
    await refreshReaderProfile();
  } catch (err) {
    toast(err.message, 'error');
  }
}

async function openPayDebtModal(targetLoanId = null) {
  try {
    state.payModalLoanId = targetLoanId;
    const p = await api(`/api/readers/${state.currentReaderId}`);
    const titleEl = document.getElementById('payDebtModalTitle');
    if (titleEl) {
      titleEl.textContent = targetLoanId ? 'Погашення заборгованості за видачею' : 'Погашення заборгованостей';
    }
    const debts = targetLoanId
      ? p.unpaidDebts.filter(d => d.loanId === targetLoanId)
      : p.unpaidDebts;

    const body = document.getElementById('payDebtTableBody');
    body.innerHTML = debts.length
      ? debts.map(d => `<tr>
          <td><strong>${escHtml(d.bookTitle)}</strong></td>
          <td><code>#${d.copyId}</code></td>
          <td>${escHtml(d.statusLabel)}</td>
          <td><strong style="color:var(--danger)">${d.debtAmount.toFixed(2)} грн</strong></td>
          <td class="text-right">
            ${d.isPayable
              ? `<button class="btn btn-success btn-xs" onclick="paySingleDebt(${d.loanId})">Оплатити</button>`
              : `<span class="text-muted text-sm">Потрібно повернути</span>`}
          </td>
        </tr>`).join('')
      : `<tr><td colspan="5" class="text-muted">Несплачених боргів немає</td></tr>`;
    openModal('payDebtModal');
  } catch (err) {
    toast(err.message, 'error');
  }
}

async function paySingleDebt(loanId) {
  try {
    const res = await api(`/api/loans/${loanId}/pay`, { method: 'POST' });
    toast(res.message);
    await refreshReaderProfile();
    if (state.payModalLoanId) {
      closeAllModals();
    } else {
      await openPayDebtModal(null);
    }
  } catch (err) {
    toast(err.message, 'error');
  }
}

// ================= CATALOG =================
async function initCatalogView() {
  await loadCatalogFilters();
  await loadCatalog();
}

async function loadCatalogFilters() {
  state.filters = await api('/api/catalog/filters');
  const activeAuthorIds = new Set(state.filters.authors.map(a => a.id));
  const activePublisherIds = new Set(state.filters.publishers.map(p => p.id));
  const activeYears = new Set(state.filters.years);
  const activeTagIds = new Set(state.filters.tags.map(t => t.id));
  state.checkedAuthors.forEach(id => { if (!activeAuthorIds.has(id)) state.checkedAuthors.delete(id); });
  state.checkedPublishers.forEach(id => { if (!activePublisherIds.has(id)) state.checkedPublishers.delete(id); });
  state.checkedYears.forEach(y => { if (!activeYears.has(y)) state.checkedYears.delete(y); });
  state.checkedTags.forEach(id => { if (!activeTagIds.has(id)) state.checkedTags.delete(id); });

  const aSearch = document.getElementById('filterAuthorsSearch')?.value || '';
  const pSearch = document.getElementById('filterPublishersSearch')?.value || '';
  const ySearch = document.getElementById('filterYearsSearch')?.value || '';
  const tSearch = document.getElementById('filterTagsSearch')?.value || '';
  renderFilterCheckboxes('authors', aSearch);
  renderFilterCheckboxes('publishers', pSearch);
  renderFilterCheckboxes('years', ySearch);
  renderFilterCheckboxes('tags', tSearch);
}

function renderFilterCheckboxes(group, query) {
  const q = (query || '').trim();
  if (group === 'authors') {
    const box = document.getElementById('filterAuthorsList');
    const items = state.filters.authors.filter(a => containsAllSearchTerms(a.displayName, q));
    box.innerHTML = items.length
      ? items.map(a => `
        <label title="${escHtml(a.displayName)}"><input type="checkbox" ${state.checkedAuthors.has(a.id) ? 'checked' : ''} onchange="toggleFilterItem('authors', ${a.id}, this.checked)"><span>${escHtml(a.displayName)}</span></label>
      `).join('')
      : `<div class="text-muted text-sm">Не знайдено</div>`;
  } else if (group === 'publishers') {
    const box = document.getElementById('filterPublishersList');
    const items = state.filters.publishers.filter(p => containsAllSearchTerms(p.name, q));
    box.innerHTML = items.length
      ? items.map(p => `
        <label title="${escHtml(p.name)}"><input type="checkbox" ${state.checkedPublishers.has(p.id) ? 'checked' : ''} onchange="toggleFilterItem('publishers', ${p.id}, this.checked)"><span>${escHtml(p.name)}</span></label>
      `).join('')
      : `<div class="text-muted text-sm">Не знайдено</div>`;
  } else if (group === 'years') {
    const box = document.getElementById('filterYearsList');
    const items = state.filters.years.filter(y => !q || String(y).includes(q));
    box.innerHTML = items.length
      ? items.map(y => `
        <label title="${y}"><input type="checkbox" ${state.checkedYears.has(y) ? 'checked' : ''} onchange="toggleFilterItem('years', ${y}, this.checked)"><span>${y}</span></label>
      `).join('')
      : `<div class="text-muted text-sm">Не знайдено</div>`;
  } else if (group === 'tags') {
    const box = document.getElementById('filterTagsList');
    const items = state.filters.tags.filter(t => containsAllSearchTerms(t.name, q));
    box.innerHTML = items.length
      ? items.map(t => `
        <label title="${escHtml(t.name)}"><input type="checkbox" ${state.checkedTags.has(t.id) ? 'checked' : ''} onchange="toggleFilterItem('tags', ${t.id}, this.checked)"><span>${escHtml(t.name)}</span></label>
      `).join('')
      : `<div class="text-muted text-sm">Не знайдено</div>`;
  }
}

function toggleFilterItem(group, val, checked) {
  const map = { authors: state.checkedAuthors, publishers: state.checkedPublishers, years: state.checkedYears, tags: state.checkedTags };
  if (checked) map[group].add(val); else map[group].delete(val);
  loadCatalog();
}

function clearFilterGroup(group) {
  const map = { authors: state.checkedAuthors, publishers: state.checkedPublishers, years: state.checkedYears, tags: state.checkedTags };
  const searchIds = {
    authors: 'filterAuthorsSearch',
    publishers: 'filterPublishersSearch',
    years: 'filterYearsSearch',
    tags: 'filterTagsSearch'
  };
  map[group].clear();
  if (searchIds[group]) {
    const el = document.getElementById(searchIds[group]);
    if (el) el.value = '';
  }
  renderFilterCheckboxes(group, '');
  loadCatalog();
}

async function loadCatalog() {
  try {
    const params = new URLSearchParams({
      search: document.getElementById('catalogSearch').value.trim(),
      sort: document.getElementById('catalogSort').value,
      authorIds: [...state.checkedAuthors].join(','),
      publisherIds: [...state.checkedPublishers].join(','),
      years: [...state.checkedYears].join(','),
      tagIds: [...state.checkedTags].join(',')
    });

    const items = await api(`/api/catalog?${params.toString()}`);
    state.catalogItems = items;

    const body = document.getElementById('catalogTableBody');
    body.innerHTML = items.length
      ? items.map(b => `
        <tr class="${state.selectedBookId === b.id ? 'selected-row' : ''}" onclick="selectBook(${b.id})">
          <td><strong>${escHtml(b.title)}</strong></td>
          <td>${escHtml(b.publisher)}</td>
          <td>${b.publicationYear}</td>
          <td>${b.price.toFixed(0)} грн</td>
          <td>${escHtml(b.authors)}</td>
          <td class="text-muted text-sm">${escHtml(b.tags)}</td>
          <td>${b.totalCopies === 0
            ? `<span class="badge badge-gray">0 шт</span>`
            : b.availableCopies > 0
              ? `<span class="badge badge-green">${b.availableCopies} / ${b.totalCopies}</span>`
              : `<span class="badge badge-amber">0 / ${b.totalCopies}</span>`}</td>
        </tr>
      `).join('')
      : `<tr><td colspan="7" class="text-muted">Книг за обраними критеріями не знайдено</td></tr>`;

    if (items.length > 0 && !items.some(x => x.id === state.selectedBookId)) {
      selectBook(items[0].id);
    } else if (items.length === 0) {
      clearSelectedBook();
    } else if (state.selectedBookId) {
      selectBook(state.selectedBookId);
    }
  } catch (err) {
    toast(err.message, 'error');
  }
}

function selectBook(bookId) {
  state.selectedBookId = bookId;
  const book = state.catalogItems.find(x => x.id === bookId);
  document.querySelectorAll('#catalogTableBody tr').forEach((tr, idx) => {
    const item = state.catalogItems[idx];
    tr.classList.toggle('selected-row', item && item.id === bookId);
  });

  document.getElementById('btnEditSelectedBook').disabled = !book;
  document.getElementById('btnAddCopiesSelectedBook').disabled = !book;
  if (!book) return;

  const coverBox = document.getElementById('selectedBookCoverBox');
  coverBox.innerHTML = book.hasCover
    ? `<img src="/api/books/${book.id}/cover?v=${Date.now()}" alt="${escHtml(book.title)}">`
    : `<span class="text-muted">Без обкладинки</span>`;

  document.getElementById('selectedBookSummary').innerHTML = `
    <div class="summary-clamp" title="${escHtml(book.title)}"><strong>${escHtml(book.title)}</strong></div>
    <div class="text-muted text-sm summary-clamp" title="${escHtml(book.authors)}">${escHtml(book.authors)}</div>
    <div class="text-muted text-sm summary-clamp" title="${escHtml(book.publisher)} • ${book.publicationYear} р. • ${book.price.toFixed(2)} грн">${escHtml(book.publisher)} • ${book.publicationYear} р. • ${book.price.toFixed(2)} грн</div>
  `;
}

function clearSelectedBook() {
  state.selectedBookId = null;
  document.getElementById('btnEditSelectedBook').disabled = true;
  document.getElementById('btnAddCopiesSelectedBook').disabled = true;
  document.getElementById('selectedBookCoverBox').innerHTML = '<span class="text-muted">Оберіть книгу</span>';
  document.getElementById('selectedBookSummary').innerHTML = '';
}

async function openBookModal(bookId) {
  state.editingBookId = bookId;
  state.modalCoverBase64 = null;
  state.modalCoverMime = null;
  state.modalCoverCleared = false;
  state.modalSelectedPublisherId = null;
  state.modalSelectedAuthorIds = new Set();
  state.modalSelectedTagIds = new Set();
  state.modalArchivedAttachedTags = [];

  document.getElementById('bookCoverFile').value = '';
  document.getElementById('bookCoverStatus').textContent = '';
  document.getElementById('bookYearInput').max = String(new Date().getFullYear());
  document.getElementById('bookPubSearch').value = '';
  document.getElementById('bookAuthorSearch').value = '';
  document.getElementById('bookTagSearch').value = '';
  closeQuickAddOverlay('pub');
  closeQuickAddOverlay('author');
  closeQuickAddOverlay('tag');

  try {
    await loadCatalogFilters();
    document.getElementById('bookModalTitle').textContent = bookId ? 'Редагування книги' : 'Додавання нової книги';

    if (bookId) {
      const b = await api(`/api/books/${bookId}`);
      document.getElementById('bookTitleInput').value = b.title;
      document.getElementById('bookYearInput').value = b.publicationYear;
      document.getElementById('bookPriceInput').value = b.price;
      state.modalSelectedPublisherId = b.publisherId;
      b.authorIds.forEach(id => state.modalSelectedAuthorIds.add(id));
      b.tagIds.forEach(id => state.modalSelectedTagIds.add(id));
      state.modalArchivedAttachedTags = b.archivedAttachedTags || [];
      if (b.hasCover) document.getElementById('bookCoverStatus').textContent = 'Обкладинка збережена в PostgreSQL';
    } else {
      document.getElementById('bookTitleInput').value = '';
      document.getElementById('bookYearInput').value = new Date().getFullYear();
      document.getElementById('bookPriceInput').value = 300;
    }
    renderBookModalLists();
    openModal('bookModal');
  } catch (err) {
    toast(err.message, 'error');
  }
}

function editSelectedBook() {
  if (state.selectedBookId) openBookModal(state.selectedBookId);
}

function renderBookModalLists() {
  renderBookModalPublishers();
  renderBookModalAuthors();
  renderBookModalTags();
}

function renderBookModalPublishers() {
  const q = document.getElementById('bookPubSearch').value;
  const items = state.filters.publishers.filter(p => containsAllSearchTerms(p.name, q));
  const box = document.getElementById('bookPublishersCheckboxes');
  box.innerHTML = items.length
    ? items.map(p => `
      <label><input type="checkbox" ${state.modalSelectedPublisherId === p.id ? 'checked' : ''} onchange="toggleModalPublisher(${p.id}, this.checked)"> <span>${escHtml(p.name)}</span></label>
    `).join('')
    : `<div class="text-muted text-sm">Видавництва не знайдено</div>`;

  const countEl = document.getElementById('bookPubCount');
  if (countEl) countEl.textContent = state.modalSelectedPublisherId ? '(обрано: 1)' : '';
}

function toggleModalPublisher(pubId, checked) {
  state.modalSelectedPublisherId = checked ? pubId : null;
  renderBookModalPublishers();
}

function renderBookModalAuthors() {
  const q = document.getElementById('bookAuthorSearch').value;
  const items = state.filters.authors.filter(a => containsAllSearchTerms(a.displayName, q));
  const box = document.getElementById('bookAuthorsCheckboxes');
  box.innerHTML = items.length
    ? items.map(a => `
      <label><input type="checkbox" ${state.modalSelectedAuthorIds.has(a.id) ? 'checked' : ''} onchange="toggleModalAuthor(${a.id}, this.checked)"> <span>${escHtml(a.displayName)}</span></label>
    `).join('')
    : `<div class="text-muted text-sm">Авторів не знайдено</div>`;

  const countEl = document.getElementById('bookAuthorsCount');
  if (countEl) countEl.textContent = state.modalSelectedAuthorIds.size > 0 ? `(обрано: ${state.modalSelectedAuthorIds.size})` : '';
}

function toggleModalAuthor(authorId, checked) {
  if (checked) state.modalSelectedAuthorIds.add(authorId);
  else state.modalSelectedAuthorIds.delete(authorId);
  const countEl = document.getElementById('bookAuthorsCount');
  if (countEl) countEl.textContent = state.modalSelectedAuthorIds.size > 0 ? `(обрано: ${state.modalSelectedAuthorIds.size})` : '';
}

function renderBookModalTags() {
  const q = document.getElementById('bookTagSearch').value;
  const mergedTags = [
    ...state.filters.tags,
    ...state.modalArchivedAttachedTags.filter(at => !state.filters.tags.some(t => t.id === at.id))
  ];
  const items = mergedTags.filter(t => containsAllSearchTerms(t.name, q));
  const box = document.getElementById('bookTagsCheckboxes');
  box.innerHTML = items.length
    ? items.map(t => `
      <label><input type="checkbox" ${state.modalSelectedTagIds.has(t.id) ? 'checked' : ''} onchange="toggleModalTag(${t.id}, this.checked)"> <span>${escHtml(t.name)}${t.isArchived ? ' [архів]' : ''}</span></label>
    `).join('')
    : `<div class="text-muted text-sm">Тегів не знайдено</div>`;

  const countEl = document.getElementById('bookTagsCount');
  if (countEl) countEl.textContent = state.modalSelectedTagIds.size > 0 ? `(обрано: ${state.modalSelectedTagIds.size})` : '';
}

function toggleModalTag(tagId, checked) {
  if (checked) state.modalSelectedTagIds.add(tagId);
  else state.modalSelectedTagIds.delete(tagId);
  const countEl = document.getElementById('bookTagsCount');
  if (countEl) countEl.textContent = state.modalSelectedTagIds.size > 0 ? `(обрано: ${state.modalSelectedTagIds.size})` : '';
}

function openQuickAddOverlay(kind) {
  const overlayMap = { pub: 'pubAddOverlay', author: 'authorAddOverlay', tag: 'tagAddOverlay' };
  const focusMap = { pub: 'quickPubName', author: 'qaLast', tag: 'quickTagName' };
  const el = document.getElementById(overlayMap[kind]);
  if (el) el.classList.remove('hidden');
  const inp = document.getElementById(focusMap[kind]);
  if (inp) inp.focus();
}

function closeQuickAddOverlay(kind) {
  const overlayMap = { pub: 'pubAddOverlay', author: 'authorAddOverlay', tag: 'tagAddOverlay' };
  const el = document.getElementById(overlayMap[kind]);
  if (el) el.classList.add('hidden');
}

async function quickCreatePublisher() {
  const name = document.getElementById('quickPubName').value.trim();
  if (!name) {
    toast('Введіть назву видавництва.', 'error');
    return;
  }
  if (name.length > 150) {
    toast('Назва видавництва не може перевищувати 150 символів.', 'error');
    return;
  }
  try {
    const res = await api('/api/dictionaries/publishers', { method: 'POST', body: JSON.stringify({ name }) });
    document.getElementById('quickPubName').value = '';
    document.getElementById('bookPubSearch').value = '';
    closeQuickAddOverlay('pub');
    state.modalSelectedPublisherId = res.id;
    await loadCatalogFilters();
    renderBookModalLists();
    toast(res.message);
  } catch (err) { toast(err.message, 'error'); }
}

function validateAndBuildAuthorPayload(lastRaw, firstRaw, middleRaw, pseudoRaw) {
  const lastName = (lastRaw || '').trim() || null;
  const firstName = (firstRaw || '').trim() || null;
  const middleName = (middleRaw || '').trim() || null;
  const pseudonym = (pseudoRaw || '').trim() || null;

  const hasAnyRealPart = Boolean(lastName || firstName || middleName);
  const hasFullRealName = Boolean(lastName && firstName);
  const hasPseudo = Boolean(pseudonym);

  if (hasAnyRealPart && !hasFullRealName)
    return { error: "Якщо вказуєте реальне ім'я, обов'язково заповніть Прізвище та Ім'я." };
  if (!hasFullRealName && !hasPseudo)
    return { error: "Заповніть (Прізвище та Ім'я) і/або (Псевдонім)." };
  if ((lastName && lastName.length > 80) || (firstName && firstName.length > 80) || (middleName && middleName.length > 80))
    return { error: "Прізвище, ім'я та по батькові не можуть перевищувати 80 символів." };
  if (pseudonym && pseudonym.length > 100)
    return { error: 'Псевдонім не може перевищувати 100 символів.' };
  if ((lastName && !isValidPersonName(lastName, true)) ||
      (firstName && !isValidPersonName(firstName, true)) ||
      (middleName && !isValidPersonName(middleName, true))) {
    return { error: 'ПІБ автора може містити лише літери, пробіли, дефіси, крапки та апострофи.' };
  }
  return { payload: { lastName, firstName, middleName, pseudonym } };
}

async function quickCreateAuthor() {
  const validated = validateAndBuildAuthorPayload(
    document.getElementById('qaLast').value,
    document.getElementById('qaFirst').value,
    document.getElementById('qaMiddle').value,
    document.getElementById('qaPseudo').value
  );
  if (validated.error) {
    toast(validated.error, 'error');
    return;
  }

  try {
    const res = await api('/api/dictionaries/authors', {
      method: 'POST',
      body: JSON.stringify(validated.payload)
    });
    ['qaLast', 'qaFirst', 'qaMiddle', 'qaPseudo'].forEach(id => document.getElementById(id).value = '');
    document.getElementById('bookAuthorSearch').value = '';
    closeQuickAddOverlay('author');
    state.modalSelectedAuthorIds.add(res.id);
    await loadCatalogFilters();
    renderBookModalLists();
    toast(res.message);
  } catch (err) { toast(err.message, 'error'); }
}

async function quickCreateTag() {
  const name = document.getElementById('quickTagName').value.trim();
  if (!name) {
    toast('Введіть назву жанру / тегу.', 'error');
    return;
  }
  if (name.length > 80) {
    toast('Назва жанру / тегу не може перевищувати 80 символів.', 'error');
    return;
  }
  try {
    const res = await api('/api/dictionaries/tags', { method: 'POST', body: JSON.stringify({ name }) });
    document.getElementById('quickTagName').value = '';
    document.getElementById('bookTagSearch').value = '';
    closeQuickAddOverlay('tag');
    state.modalSelectedTagIds.add(res.id);
    await loadCatalogFilters();
    renderBookModalLists();
    toast(res.message);
  } catch (err) { toast(err.message, 'error'); }
}

function handleCoverUpload(input) {
  const file = input.files[0];
  if (!file) return;
  const mime = (file.type || '').toLowerCase();
  const mimeOk = mime ? VALIDATION.allowedCoverMimes.has(mime) : VALIDATION.allowedCoverExts.test(file.name);
  if (!mimeOk) {
    toast('Дозволені лише зображення форматів PNG, JPEG, WEBP або GIF.', 'error');
    input.value = '';
    return;
  }
  if (file.size === 0) {
    toast('Файл обкладинки порожній.', 'error');
    input.value = '';
    return;
  }
  if (file.size > VALIDATION.maxCoverBytes) {
    toast('Розмір зображення обкладинки не може перевищувати 5 МБ.', 'error');
    input.value = '';
    return;
  }
  const reader = new FileReader();
  reader.onload = () => {
    state.modalCoverBase64 = reader.result;
    state.modalCoverMime = mime || null;
    state.modalCoverCleared = false;
    document.getElementById('bookCoverStatus').textContent = `Обрано файл: ${file.name}`;
  };
  reader.readAsDataURL(file);
}

function clearModalCover() {
  state.modalCoverBase64 = null;
  state.modalCoverMime = null;
  state.modalCoverCleared = true;
  document.getElementById('bookCoverFile').value = '';
  document.getElementById('bookCoverStatus').textContent = 'Обкладинку буде видалено';
}

async function submitBookForm() {
  const title = document.getElementById('bookTitleInput').value.trim();
  const rawYear = document.getElementById('bookYearInput').value.trim();
  const rawPrice = document.getElementById('bookPriceInput').value.trim();
  const publicationYear = Number(rawYear);
  const price = Number(rawPrice);
  const currentYear = new Date().getFullYear();

  if (!title) {
    toast("Назва книги є обов'язковою.", 'error');
    return;
  }
  if (title.length > 250) {
    toast('Назва книги не може перевищувати 250 символів.', 'error');
    return;
  }
  if (!rawYear || !Number.isInteger(publicationYear) || publicationYear < 1450 || publicationYear > currentYear) {
    toast(`Рік видання має бути цілим числом у межах 1450–${currentYear}.`, 'error');
    return;
  }
  if (rawPrice === '' || !Number.isFinite(price) || price < 0 || price > 9999999.99) {
    toast('Вартість книги має бути в межах 0–9 999 999.99 грн.', 'error');
    return;
  }
  if (!state.modalSelectedPublisherId) {
    toast('Необхідно обрати видавництво.', 'error');
    return;
  }
  if (state.modalSelectedAuthorIds.size === 0) {
    toast('Необхідно обрати хоча б одного автора.', 'error');
    return;
  }

  const payload = {
    title,
    publicationYear,
    price,
    publisherId: state.modalSelectedPublisherId,
    authorIds: [...state.modalSelectedAuthorIds],
    tagIds: [...state.modalSelectedTagIds],
    coverBase64: state.modalCoverBase64,
    coverMime: state.modalCoverMime,
    clearCover: state.modalCoverCleared
  };

  try {
    const url = state.editingBookId ? `/api/books/${state.editingBookId}` : '/api/books';
    const method = state.editingBookId ? 'PUT' : 'POST';
    const res = await api(url, { method, body: JSON.stringify(payload) });
    state.selectedBookId = res.id;
    toast(res.message);
    closeAllModals();
    await initCatalogView();
  } catch (err) {
    toast(err.message, 'error');
  }
}

function openAddCopiesModal() {
  const book = state.catalogItems.find(x => x.id === state.selectedBookId);
  if (!book) return;
  document.getElementById('copiesBookLabel').textContent = `Книга: «${book.title}»`;
  document.getElementById('copiesQtyInput').value = 1;
  document.getElementById('copiesStateInput').value = 100;
  const todayIso = getTodayIsoDate();
  const minYear = Math.max(1900, Number(book.publicationYear) || 1900);
  state.copiesBookMinYear = minYear;
  const arrInput = document.getElementById('copiesArrivalInput');
  arrInput.max = todayIso;
  arrInput.min = `${minYear}-01-01`;
  arrInput.value = todayIso;
  openModal('copiesModal');
}

async function submitCopiesForm() {
  const rawQty = document.getElementById('copiesQtyInput').value.trim();
  const rawState = document.getElementById('copiesStateInput').value.trim();
  const arrivalDate = document.getElementById('copiesArrivalInput').value;
  const quantity = Number(rawQty);
  const initialState = Number(rawState);
  const todayIso = getTodayIsoDate();
  const minYear = state.copiesBookMinYear || 1900;
  const minIso = `${minYear}-01-01`;

  if (!rawQty || !Number.isInteger(quantity) || quantity < 1 || quantity > 100) {
    toast('Кількість примірників має бути цілим числом від 1 до 100.', 'error');
    return;
  }
  if (!rawState || !Number.isInteger(initialState) || initialState < 0 || initialState > 100) {
    toast('Початковий стан примірника має бути цілим числом від 0 до 100.', 'error');
    return;
  }
  if (!arrivalDate || arrivalDate > todayIso || arrivalDate < '1900-01-01') {
    toast('Дата надходження має бути в межах від 01.01.1900 до сьогоднішньої дати.', 'error');
    return;
  }
  if (arrivalDate < minIso) {
    toast(`Дата надходження не може бути ранішою за рік видання книги (${minYear}).`, 'error');
    return;
  }

  try {
    const res = await api(`/api/books/${state.selectedBookId}/copies`, {
      method: 'POST',
      body: JSON.stringify({ quantity, initialState, arrivalDate })
    });
    toast(res.message);
    closeAllModals();
    await loadCatalog();
  } catch (err) {
    toast(err.message, 'error');
  }
}

// ================= INVENTORY =================
async function loadInventory() {
  try {
    const params = new URLSearchParams({
      search: document.getElementById('inventorySearch').value.trim(),
      sort: document.getElementById('inventorySort').value,
      available: document.getElementById('invShowAvailable').checked,
      loaned: document.getElementById('invShowLoaned').checked,
      lost: document.getElementById('invShowLost').checked,
      writtenOff: document.getElementById('invShowWrittenOff').checked
    });

    const rows = await api(`/api/inventory?${params.toString()}`);
    document.getElementById('inventoryCountLabel').textContent = `Знайдено примірників: ${rows.length}`;
    const body = document.getElementById('inventoryTableBody');
    body.innerHTML = rows.length
      ? rows.map(c => {
        const badgeCls = c.statusCode === 'available' ? 'badge-green'
          : c.statusCode === 'loaned' ? 'badge-amber'
          : c.statusCode === 'lost' ? 'badge-red' : 'badge-gray';
        const barColor = c.stateScore >= 80 ? 'var(--success)' : c.stateScore >= 50 ? 'var(--warning)' : 'var(--danger)';
        const archBadge = c.isBookArchived ? ` <span class="badge badge-gray">Архів</span>` : '';

        return `<tr>
          <td><code>#${c.copyId}</code></td>
          <td><strong>${escHtml(c.title)}</strong>${archBadge}</td>
          <td>${escHtml(c.authors)}</td>
          <td>${escHtml(c.publisher)}</td>
          <td>${c.publicationYear}</td>
          <td>
            <div class="state-bar-wrap">
              <div class="state-bar"><div class="state-bar-fill" style="width:${c.stateScore}%;background:${barColor}"></div></div>
              <span>${c.stateScore}</span>
            </div>
          </td>
          <td><span class="badge ${badgeCls}">${escHtml(c.statusLabel)}</span></td>
          <td>${escHtml(c.arrivalDate)}</td>
          <td class="text-right">
            ${(c.statusCode === 'available' || c.statusCode === 'lost')
              ? `<button class="btn btn-danger btn-xs" onclick="writeOffCopy(${c.copyId})">Списати</button>`
              : '—'}
          </td>
        </tr>`;
      }).join('')
      : `<tr><td colspan="9" class="text-muted">Примірників не знайдено</td></tr>`;
  } catch (err) {
    toast(err.message, 'error');
  }
}

async function writeOffCopy(copyId) {
  if (!confirm(`Остаточно СПИСАТИ інвентарний примірник №${copyId}?`)) return;
  try {
    const res = await api(`/api/inventory/${copyId}/write-off`, { method: 'POST' });
    toast(res.message);
    await loadInventory();
  } catch (err) {
    toast(err.message, 'error');
  }
}

// ================= JOURNAL =================
async function loadJournal() {
  try {
    const start = document.getElementById('journalStartDate').value;
    const end = document.getElementById('journalEndDate').value;
    const rows = await api(`/api/journal?startDate=${encodeURIComponent(start)}&endDate=${encodeURIComponent(end)}`);
    document.getElementById('journalCountLabel').textContent = `Операцій за період: ${rows.length}`;

    const body = document.getElementById('journalTableBody');
    body.innerHTML = rows.length
      ? rows.map(j => `<tr>
          <td>${escHtml(j.date)}</td>
          <td><code>#${j.copyId}</code></td>
          <td><strong>${escHtml(j.bookTitle)}</strong></td>
          <td class="text-muted">${escHtml(j.authors)}</td>
          <td><button class="link-btn" onclick="openReaderProfile(${j.readerId}, 'journal')">${escHtml(j.readerName)}</button></td>
          <td>${renderOpBadge(j.operationCode, j.operationLabel)}</td>
        </tr>`).join('')
      : `<tr><td colspan="6" class="text-muted">Операцій за обраний період не зафіксовано</td></tr>`;
  } catch (err) {
    toast(err.message, 'error');
  }
}

// ================= ADMIN DB =================
async function loadAdminDbView() {
  try {
    const data = await api('/api/admin/overview');
    document.getElementById('adminDbKpis').innerHTML = `
      <div class="kpi-card">
        <div class="kpi-label">Версія СУБД</div>
        <div class="kpi-value" style="font-size:18px">${escHtml(data.postgresVersion)}</div>
        <div class="kpi-sub">БД: <code>${escHtml(data.databaseName)}</code></div>
      </div>
      <div class="kpi-card">
        <div class="kpi-label">Обсяг бази даних</div>
        <div class="kpi-value">${escHtml(data.databaseSizePretty)}</div>
        <div class="kpi-sub">Таблиць у схемі public: ${data.tables.length}</div>
      </div>
      <div class="kpi-card">
        <div class="kpi-label">Індекси та тригери</div>
        <div class="kpi-value">${data.indexes.length} / ${data.triggers.length}</div>
        <div class="kpi-sub">Індексів / Активних тригерів</div>
      </div>
      <div class="kpi-card">
        <div class="kpi-label">Активні з'єднання</div>
        <div class="kpi-value">${data.activeConnections}</div>
        <div class="kpi-sub">Моніторинг pg_stat_activity</div>
      </div>
    `;

    const sizeFormatter = new Intl.NumberFormat('uk-UA', { maximumFractionDigits: 2 });
    const sizeUnits = ['Б', 'КБ', 'МБ', 'ГБ', 'ТБ', 'ПБ'];
    const formatSize = bytes => {
      let size = bytes;
      let unit = 0;
      while (size >= 1024 && unit < sizeUnits.length - 1) {
        size /= 1024;
        unit++;
      }
      return `${sizeFormatter.format(size)} ${sizeUnits[unit]}`;
    };
    document.getElementById('adminTablesBody').innerHTML = data.tables.map(t => `
      <tr>
        <td><code>${escHtml(t.tableName)}</code></td>
        <td class="text-right">${t.rowCount}</td>
        <td class="text-right"><strong>${formatSize(t.totalSizeBytes)}</strong></td>
        <td class="text-right">${formatSize(t.dataSizeBytes)}</td>
        <td class="text-right">${formatSize(t.indexSizeBytes)}</td>
      </tr>
    `).join('');

    document.getElementById('adminIndexesBody').innerHTML = data.indexes.map(ix => `
      <tr>
        <td><code>${escHtml(ix.tableName)}</code></td>
        <td><code>${escHtml(ix.indexName)}</code></td>
        <td class="text-sm text-muted"><code>${escHtml(ix.indexDef)}</code></td>
      </tr>
    `).join('');

    document.getElementById('adminTriggersBody').innerHTML = data.triggers.map(tr => `
      <tr>
        <td><code>${escHtml(tr.triggerName)}</code></td>
        <td><code>${escHtml(tr.tableName)}</code></td>
        <td><span class="badge badge-blue">${escHtml(tr.eventManipulation)}</span></td>
        <td>${escHtml(tr.actionTiming)}</td>
      </tr>
    `).join('');

    document.getElementById('adminAuditBody').innerHTML = data.recentAuditLogs.map(a => `
      <tr>
        <td class="text-sm text-muted">${escHtml(a.createdAt)}</td>
        <td><code>${escHtml(a.tableName)}</code></td>
        <td><span class="badge badge-amber">${escHtml(a.action)}</span></td>
        <td><code>${escHtml(a.actorUsername)}</code></td>
        <td>${escHtml(a.details)}</td>
      </tr>
    `).join('');
  } catch (err) {
    toast(err.message, 'error');
  }
}

function switchAdminTab(tab, btn) {
  document.querySelectorAll('.admin-tab').forEach(t => t.classList.add('hidden'));
  document.getElementById(`adminTab-${tab}`).classList.remove('hidden');
  document.querySelectorAll('.tab-btn').forEach(b => b.classList.remove('active'));
  btn.classList.add('active');
}

function setSqlPreset(n) {
  const presets = {
    1: "SELECT id, title, publisher_name, authors_list, total_copies, available_copies\nFROM v_catalog_overview\nORDER BY available_copies DESC, title;",
    2: "SELECT reader_id, full_name, passport_number, phone, unpaid_loans_count, total_debt\nFROM v_active_debtors\nORDER BY total_debt DESC;",
    3: "SELECT loan_id, reader_name, book_title, copy_id, expected_return_date, overdue_days, current_debt\nFROM v_overdue_loans\nORDER BY overdue_days DESC;",
    4: "EXPLAIN ANALYZE\nSELECT b.id, b.title, p.name AS publisher\nFROM books b\nJOIN publishers p ON p.id = b.publisher_id\nWHERE b.is_archived = FALSE AND b.publication_year >= 2015\nORDER BY b.publication_year DESC;"
  };
  document.getElementById('sqlConsoleInput').value = presets[n] || presets[1];
  runReadOnlySql();
}

async function runReadOnlySql() {
  const errBox = document.getElementById('sqlErrorBox');
  const wrap = document.getElementById('sqlResultWrap');
  const meta = document.getElementById('sqlMetaInfo');
  errBox.classList.add('hidden');

  const sql = document.getElementById('sqlConsoleInput').value;
  if (!sql.trim()) {
    errBox.textContent = 'SQL-запит не може бути порожнім.';
    errBox.classList.remove('hidden');
    return;
  }

  try {
    const res = await api('/api/admin/query', { method: 'POST', body: JSON.stringify({ sql }) });
    meta.textContent = `Повернуто рядків: ${res.rowCount} • Час виконання PostgreSQL: ${res.executionTimeMs} мс`;

    if (res.columns.length === 0) {
      wrap.innerHTML = '<div class="text-muted">Запит не повернув стовпців.</div>';
      return;
    }

    wrap.innerHTML = `
      <table class="data-table">
        <thead><tr>${res.columns.map(c => `<th>${escHtml(c)}</th>`).join('')}</tr></thead>
        <tbody>
          ${res.rows.map(r => `<tr>${res.columns.map(c => `<td>${escHtml(r[c] ?? 'NULL')}</td>`).join('')}</tr>`).join('')}
        </tbody>
      </table>
    `;
  } catch (err) {
    errBox.textContent = err.message;
    errBox.classList.remove('hidden');
    wrap.innerHTML = '';
  }
}

async function downloadSqlBackup() {
  try {
    let resp;
    try {
      resp = await fetch('/api/admin/backup', { credentials: 'same-origin' });
    } catch (err) {
      setDbStatus('offline');
      throw err;
    }
    if (resp.status === 503) {
      setDbStatus('db_error');
    } else if (resp.ok) {
      setDbStatus('ok');
    }
    if (resp.status === 401) {
      showLoginScreen();
      throw new Error('Сесію завершено. Увійдіть повторно.');
    }
    if (!resp.ok) {
      const txt = await resp.text();
      let data = null;
      try { data = txt ? JSON.parse(txt) : null; } catch {}
      throw new Error(data?.message || `Помилка експорту (${resp.status})`);
    }
    const blob = await resp.blob();
    const disp = resp.headers.get('Content-Disposition') || '';
    const match = disp.match(/filename="?([^";]+)"?/i);
    const filename = match ? match[1] : `libsys_backup_${getTodayIsoDate()}.sql`;
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = filename;
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
    toast('SQL-резервну копію успішно сформовано та завантажено.');
  } catch (err) {
    toast(err.message, 'error');
  }
}

// ================= SETTINGS & DICTIONARIES =================
async function loadSettingsView() {
  try {
    const s = await api('/api/settings');
    document.getElementById('setMaxBooks').value = s.maxBooksPerReader;
    document.getElementById('setShortDays').value = s.shortLoanDays;
    document.getElementById('setLongDays').value = s.longLoanDays;
    document.getElementById('setBanDays').value = s.banDaysForShortLoan;
    document.getElementById('setPenaltyBase').value = s.penaltyBaseAmount;
    document.getElementById('setPenaltyPercent').value = s.penaltyPercentDisplay;
    document.getElementById('setNewBookAge').value = s.newBookAgeThreshold;
    document.getElementById('setRareThreshold').value = s.rareBookCopiesThreshold;
    await loadDictionaryList();
    if (state.user?.role === 'admin') await loadStaffList();
  } catch (err) {
    toast(err.message, 'error');
  }
}

async function saveSettings(e) {
  e.preventDefault();
  if (state.user?.role !== 'admin') {
    toast('Зміна глобальних параметрів доступна лише адміністратору.', 'error');
    return;
  }

  const dto = {
    maxBooksPerReader: Number(document.getElementById('setMaxBooks').value),
    shortLoanDays: Number(document.getElementById('setShortDays').value),
    longLoanDays: Number(document.getElementById('setLongDays').value),
    banDaysForShortLoan: Number(document.getElementById('setBanDays').value),
    penaltyBaseAmount: Number(document.getElementById('setPenaltyBase').value),
    penaltyPercentDisplay: Number(document.getElementById('setPenaltyPercent').value),
    newBookAgeThreshold: Number(document.getElementById('setNewBookAge').value),
    rareBookCopiesThreshold: Number(document.getElementById('setRareThreshold').value)
  };

  if (!Number.isInteger(dto.maxBooksPerReader) || dto.maxBooksPerReader < 1 || dto.maxBooksPerReader > 50)
    return toast('Ліміт книг «на руках» має бути цілим числом від 1 до 50.', 'error');
  if (!Number.isInteger(dto.shortLoanDays) || dto.shortLoanDays < 1 || dto.shortLoanDays > 120)
    return toast('Дедлайн для рідкісних книг має бути цілим числом від 1 до 120 днів.', 'error');
  if (!Number.isInteger(dto.longLoanDays) || dto.longLoanDays < dto.shortLoanDays || dto.longLoanDays > 365)
    return toast('Стандартний дедлайн має бути не меншим за дедлайн рідкісних книг і не більшим за 365 днів.', 'error');
  if (!Number.isInteger(dto.banDaysForShortLoan) || dto.banDaysForShortLoan < 0 || dto.banDaysForShortLoan > 90)
    return toast('Тривалість бану має бути цілим числом від 0 до 90 днів.', 'error');
  if (!Number.isFinite(dto.penaltyBaseAmount) || dto.penaltyBaseAmount < 0 || dto.penaltyBaseAmount > 10000)
    return toast('Базовий штраф має бути в межах від 0 до 10 000 грн.', 'error');
  if (!Number.isFinite(dto.penaltyPercentDisplay) || dto.penaltyPercentDisplay < 0 || dto.penaltyPercentDisplay > 100)
    return toast('Пеня від ціни книги має бути в межах від 0 до 100%.', 'error');
  if (!Number.isInteger(dto.newBookAgeThreshold) || dto.newBookAgeThreshold < 0 || dto.newBookAgeThreshold > 20)
    return toast('Вік «нової» книги має бути цілим числом від 0 до 20 років.', 'error');
  if (!Number.isInteger(dto.rareBookCopiesThreshold) || dto.rareBookCopiesThreshold < 0 || dto.rareBookCopiesThreshold > 100)
    return toast('Поріг «рідкісної» книги має бути цілим числом від 0 до 100 шт.', 'error');

  try {
    const res = await api('/api/settings', { method: 'PUT', body: JSON.stringify(dto) });
    toast(res.message);
  } catch (err) {
    toast(err.message, 'error');
  }
}

async function loadDictionaryList() {
  try {
    const type = document.getElementById('dictTypeSelect').value;
    const archived = document.getElementById('dictShowArchived').checked;
    const search = encodeURIComponent(document.getElementById('dictSearchInput').value.trim());
    const rows = await api(`/api/settings/dictionaries/${type}?archived=${archived}&search=${search}`);
    state.dictItemsCache = rows;
    const isAdmin = state.user?.role === 'admin';
    const box = document.getElementById('dictListBox');

    box.innerHTML = rows.length
      ? rows.map(item => {
        const label = item.displayName || item.name;
        let actions = '';
        if (isAdmin) {
          if (archived) {
            actions = `<button class="btn btn-success btn-xs" onclick="restoreDictItem('${type}', ${item.id})">Відновити</button>`;
          } else {
            const editBtn = type !== 'books'
              ? `<button class="btn btn-outline btn-xs" onclick="openDictEditModal('${type}', ${item.id})">✏️ Редаг.</button>`
              : '';
            actions = `<div class="dict-actions">${editBtn}<button class="btn btn-danger btn-xs" onclick="archiveDictItem('${type}', ${item.id})">Архівувати</button></div>`;
          }
        }
        return `<div class="dict-row"><span>${escHtml(label)}</span>${actions}</div>`;
      }).join('')
      : `<div class="dict-row text-muted">Записів не знайдено</div>`;
  } catch (err) {
    toast(err.message, 'error');
  }
}

function openDictEditModal(type, id) {
  const item = state.dictItemsCache.find(x => x.id === id);
  if (!item) return;
  state.dictEditContext = { type, id };

  const titleEl = document.getElementById('dictEditTitle');
  const nameWrap = document.getElementById('dictEditNameWrap');
  const authorWrap = document.getElementById('dictEditAuthorWrap');
  const nameInput = document.getElementById('dictEditNameInput');

  if (type === 'authors') {
    titleEl.textContent = 'Редагування автора';
    nameWrap.classList.add('hidden');
    authorWrap.classList.remove('hidden');
    document.getElementById('deLast').value = item.lastName || '';
    document.getElementById('deFirst').value = item.firstName || '';
    document.getElementById('deMiddle').value = item.middleName || '';
    document.getElementById('dePseudo').value = item.pseudonym || '';
  } else {
    const isPub = type === 'publishers';
    titleEl.textContent = isPub ? 'Редагування видавництва' : 'Редагування тегу / жанру';
    authorWrap.classList.add('hidden');
    nameWrap.classList.remove('hidden');
    nameInput.maxLength = isPub ? 150 : 80;
    nameInput.value = item.name || '';
  }
  openModal('dictEditModal');
}

async function submitDictEdit() {
  if (!state.dictEditContext) return;
  const { type, id } = state.dictEditContext;
  let bodyPayload;

  if (type === 'authors') {
    const validated = validateAndBuildAuthorPayload(
      document.getElementById('deLast').value,
      document.getElementById('deFirst').value,
      document.getElementById('deMiddle').value,
      document.getElementById('dePseudo').value
    );
    if (validated.error) {
      toast(validated.error, 'error');
      return;
    }
    bodyPayload = validated.payload;
  } else {
    const name = document.getElementById('dictEditNameInput').value.trim();
    const maxLen = type === 'publishers' ? 150 : 80;
    if (!name) {
      toast('Назва не може бути порожньою.', 'error');
      return;
    }
    if (name.length > maxLen) {
      toast(`Назва не може перевищувати ${maxLen} символів.`, 'error');
      return;
    }
    bodyPayload = { name };
  }

  try {
    const res = await api(`/api/settings/dictionaries/${type}/${id}`, {
      method: 'PUT',
      body: JSON.stringify(bodyPayload)
    });
    toast(res.message);
    closeAllModals();
    await loadDictionaryList();
  } catch (err) {
    toast(err.message, 'error');
  }
}

async function archiveDictItem(type, id) {
  try {
    const impact = await api(`/api/settings/dictionaries/${type}/${id}/impact`);
    if (!confirm(`${impact.message}\n\nПродовжити?`)) return;
    const res = await api(`/api/settings/dictionaries/${type}/${id}/archive?confirmed=true`, { method: 'POST' });
    toast(res.message);
    await loadDictionaryList();
  } catch (err) {
    toast(err.message, 'error');
  }
}

async function restoreDictItem(type, id) {
  try {
    const impact = await api(`/api/settings/dictionaries/${type}/${id}/restore-impact`);
    if (impact.requiresConfirmation) {
      if (!confirm(impact.message)) return;
    }
    const res = await api(`/api/settings/dictionaries/${type}/${id}/restore?cascade=true`, { method: 'POST' });
    toast(res.message);
    await loadDictionaryList();
  } catch (err) {
    toast(err.message, 'error');
  }
}

async function loadStaffList() {
  const rows = await api('/api/auth/staff');
  document.getElementById('staffTableBody').innerHTML = rows.map(u => `
    <tr>
      <td>${u.id}</td>
      <td><code>${escHtml(u.username)}</code></td>
      <td><strong>${escHtml(u.fullName)}</strong></td>
      <td><span class="badge ${u.role === 'admin' ? 'badge-blue' : 'badge-gray'}">${escHtml(u.role)}</span></td>
      <td class="text-muted text-sm">${u.lastLoginAt ? new Date(u.lastLoginAt).toLocaleString('uk-UA') : '—'}</td>
    </tr>
  `).join('');
}

async function submitStaffCreate() {
  const username = document.getElementById('newStaffUsername').value.trim();
  const fullName = document.getElementById('newStaffFullName').value.trim();
  const password = document.getElementById('newStaffPassword').value;
  const role = document.getElementById('newStaffRole').value;

  if (!username || !fullName || !password) {
    toast("Заповніть усі обов'язкові поля.", 'error');
    return;
  }
  if (!VALIDATION.usernameRegex.test(username)) {
    toast("Логін має містити 3–50 символів (латинські літери, цифри, '_', '-', '.').", 'error');
    return;
  }
  if (fullName.length < 2 || fullName.length > 150 || !isValidPersonName(fullName)) {
    toast('ПІБ має містити 2–150 символів (літери, пробіли, дефіси та апострофи).', 'error');
    return;
  }
  if (password.length < 6 || password.length > 100) {
    toast('Пароль має містити від 6 до 100 символів.', 'error');
    return;
  }
  if (role !== 'admin' && role !== 'librarian') {
    toast('Оберіть коректну роль.', 'error');
    return;
  }

  try {
    const res = await api('/api/auth/staff', {
      method: 'POST',
      body: JSON.stringify({ username, fullName, password, role })
    });
    document.getElementById('newStaffUsername').value = '';
    document.getElementById('newStaffFullName').value = '';
    document.getElementById('newStaffPassword').value = '';
    toast(res.message);
    closeAllModals();
    await loadStaffList();
  } catch (err) {
    toast(err.message, 'error');
  }
}

// ================= MODALS =================
function openModal(modalId) {
  document.getElementById('modalBackdrop').classList.remove('hidden');
  document.querySelectorAll('#modalBackdrop .modal').forEach(m => m.classList.add('hidden'));
  document.getElementById(modalId).classList.remove('hidden');
}

function closeAllModals() {
  document.getElementById('modalBackdrop').classList.add('hidden');
  document.querySelectorAll('#modalBackdrop .modal').forEach(m => m.classList.add('hidden'));
}
