/* ─── HTML escaping ──────────────────────────────────────────────────────── */

function escHtml(str) {
    if (!str) return '';
    return String(str).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;').replace(/'/g, '&#039;');
}

/* ─── Auth token management ──────────────────────────────────────────────── */

function getToken() {
    return localStorage.getItem('cirrova_token');
}

function setAuth(authResponse) {
    localStorage.setItem('cirrova_token', authResponse.token);
    localStorage.setItem('cirrova_user', JSON.stringify(authResponse.user));
    localStorage.setItem('cirrova_org', JSON.stringify(authResponse.organisation));
    localStorage.setItem('cirrova_expires', authResponse.expiresAt);
    // Store the org list if provided (populated during login for multi-org accounts).
    if (authResponse.organisations) {
        localStorage.setItem('cirrova_orgs', JSON.stringify(authResponse.organisations));
    }
}

function clearAuth() {
    localStorage.removeItem('cirrova_token');
    localStorage.removeItem('cirrova_user');
    localStorage.removeItem('cirrova_org');
    localStorage.removeItem('cirrova_expires');
    localStorage.removeItem('cirrova_orgs');
    localStorage.removeItem('cirrova_licence');
}

function isAuthenticated() {
    const token = getToken();
    if (!token) return false;
    const expires = localStorage.getItem('cirrova_expires');
    if (expires && new Date(expires) < new Date()) {
        clearAuth();
        return false;
    }
    return true;
}

function requireAuth() {
    if (!isAuthenticated()) {
        window.location.href = '/login';
        return false;
    }
    return true;
}

function getCurrentUser() {
    const raw = localStorage.getItem('cirrova_user');
    return raw ? JSON.parse(raw) : null;
}

function getCurrentOrg() {
    const raw = localStorage.getItem('cirrova_org');
    return raw ? JSON.parse(raw) : null;
}

function getOrgList() {
    const raw = localStorage.getItem('cirrova_orgs');
    return raw ? JSON.parse(raw) : null;
}

async function switchOrg(orgId) {
    const r = await apiFetch('/api/auth/switch-org', {
        method: 'POST',
        body: JSON.stringify({ organisationId: orgId })
    });
    if (!r.ok) throw new Error('Failed to switch organisation');
    const data = await r.json();
    // Preserve the org list across the switch so the switcher still works after reload.
    const existingOrgs = getOrgList();
    setAuth(data);
    if (existingOrgs && !data.organisations) {
        localStorage.setItem('cirrova_orgs', JSON.stringify(existingOrgs));
    }
    window.location.reload();
}

function logout() {
    clearAuth();
    window.location.href = '/login';
}

/* ─── API fetch wrapper ──────────────────────────────────────────────────── */

async function apiFetch(path, options = {}) {
    const token = getToken();
    const headers = { 'Content-Type': 'application/json', ...(options.headers || {}) };
    if (token) headers['Authorization'] = `Bearer ${token}`;

    const response = await fetch(path, { ...options, headers });

    if (response.status === 401) {
        clearAuth();
        window.location.href = '/login';
        throw new Error('Unauthorized');
    }

    return response;
}

async function apiGet(path) {
    const r = await apiFetch(path);
    if (!r.ok) throw new Error(`GET ${path} → ${r.status}`);
    return r.json();
}

async function apiPost(path, body) {
    const r = await apiFetch(path, { method: 'POST', body: JSON.stringify(body) });
    return r;
}

async function apiPut(path, body) {
    const r = await apiFetch(path, { method: 'PUT', body: JSON.stringify(body) });
    return r;
}

async function apiPatch(path, body) {
    const r = await apiFetch(path, { method: 'PATCH', body: JSON.stringify(body) });
    return r;
}

async function apiDelete(path, body) {
    const opts = { method: 'DELETE' };
    if (body !== undefined) opts.body = JSON.stringify(body);
    const r = await apiFetch(path, opts);
    return r;
}

/* ─── Toast notifications ────────────────────────────────────────────────── */

(function () {
    const container = document.createElement('div');
    container.id = 'toast-container';
    document.body.appendChild(container);
})();

function showToast(message, type = 'info', durationMs = 3500) {
    const container = document.getElementById('toast-container');
    const el = document.createElement('div');
    el.className = `toast-item toast-${type}`;
    el.textContent = message;
    container.appendChild(el);
    setTimeout(() => el.remove(), durationMs);
}

/* ─── Not-found page state ───────────────────────────────────────── */

/**
 * Replaces the page content with a standard "not found" state. Used by detail
 * pages when the requested item does not exist, or is outside the signed-in
 * user's organisation — the two cases are deliberately indistinguishable so the
 * page never confirms that an inaccessible item exists.
 */
function showNotFoundPage(title, message, backHref, backLabel) {
    const host = document.getElementById('main-content');
    if (!host) return;

    document.title = title + ' — Cirrova';
    host.innerHTML = `
        <div class="empty-state" style="padding-top:5rem;">
            <i class="bi bi-slash-circle"></i>
            <p class="fw-semibold" style="font-size:1.125rem;color:#6b7280;"></p>
            <p class="mt-2"></p>
            <a class="btn btn-sm btn-outline-secondary mt-4"><span class="bi bi-arrow-left me-1"></span></a>
        </div>`;

    const [titleEl, messageEl] = host.querySelectorAll('p');
    titleEl.textContent = title;
    messageEl.textContent = message;

    const back = host.querySelector('a');
    back.href = backHref || '/';
    back.append(backLabel || 'Back');
}

/* ─── Formatting helpers ─────────────────────────────────────────────────── */

function getDefaultCurrency() {
    const org = getCurrentOrg();
    return (org && org.defaultCurrency) ? org.defaultCurrency : 'USD';
}

function formatCost(value, currency) {
    if (value == null || value === 0) return null;
    const ccy = currency || getDefaultCurrency();
    return new Intl.NumberFormat(undefined, { style: 'currency', currency: ccy, minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(value);
}

function getDateMode() {
    return localStorage.getItem('cirrova_date_mode') || 'local';
}

function getCostGraphMode() {
    return localStorage.getItem('cirrova_cost_graph_mode') || 'cumulative';
}

// Ensure the ISO string is always parsed as UTC, even if the server omits the
// trailing 'Z' (which happens when EF Core returns DateTime with Kind=Unspecified).
function _asUtc(iso) {
    if (!iso) return iso;
    return /[Zz]|[+-]\d{2}:?\d{2}$/.test(iso) ? iso : iso + 'Z';
}

function formatDate(iso) {
    if (!iso) return '—';
    const opts = { dateStyle: 'medium', timeStyle: 'short' };
    if (getDateMode() === 'utc') opts.timeZone = 'UTC';
    return new Date(_asUtc(iso)).toLocaleString(undefined, opts);
}

function formatDateShort(iso) {
    if (!iso) return '—';
    const opts = { day: 'numeric', month: 'short' };
    if (getDateMode() === 'utc') opts.timeZone = 'UTC';
    return new Date(_asUtc(iso)).toLocaleDateString(undefined, opts);
}

function formatDuration(startIso, endIso) {
    if (!startIso || !endIso) return '—';
    const ms = new Date(endIso) - new Date(startIso);
    if (ms < 1000) return `${ms}ms`;
    if (ms < 60000) return `${(ms / 1000).toFixed(1)}s`;
    const mins = Math.floor(ms / 60000);
    const secs = Math.floor((ms % 60000) / 1000);
    return `${mins}m ${secs}s`;
}

function runStatusBadge(status) {
    const s = (status || '').toLowerCase();
    return `<span class="run-status-badge badge-${s}">${s}</span>`;
}

function friendlyResourceType(armType, friendlyName) {
    if (friendlyName) return friendlyName;
    if (!armType) return '—';
    const parts = armType.split('/');
    return parts[parts.length - 1];
}

/* ─── Clipboard helper ───────────────────────────────────────────────────── */

function copyText(text, btn) {
    navigator.clipboard.writeText(text).then(() => {
        const icon = btn.querySelector('i') || btn;
        const original = icon.className;
        icon.className = icon.className.replace('bi-copy', 'bi-check2');
        setTimeout(() => icon.className = original, 2000);
    });
}

/* ─── Event marker annotations ──────────────────────────────────────────── */

/**
 * Fetches event markers for a date range.
 * @param {string} from ISO datetime string (inclusive)
 * @param {string} to   ISO datetime string (inclusive)
 * @param {string|null} tenancyId Optional tenancy filter
 */
async function fetchEventsForChart(from, to, tenancyId = null) {
    try {
        const params = { from, to };
        if (tenancyId) params.tenancyId = tenancyId;
        return await apiGet('/api/events' + buildQuery(params));
    } catch {
        return [];
    }
}

/**
 * Builds a chartjs-plugin-annotation config object from event markers.
 * @param {Array}       events       Event objects with occurredAt, title, category, id, tagKey, tagValue
 * @param {Array}       isoDates     Array of 'YYYY-MM-DD' strings matching chart x-axis positions
 * @param {Object|null} resourceTags Optional {key: value} map of tags on the viewed resource/RG.
 *                                   When provided, only events with no tag or a matching tag are shown.
 */
function buildEventAnnotations(events, isoDates, resourceTags = null) {
    const visible = resourceTags
        ? events.filter(ev => !ev.tagKey || resourceTags[ev.tagKey] === ev.tagValue)
        : events;
    // Colours chosen to avoid conflicts with chart series colours:
    // blue (#3b82f6) = actual spend, green (#10b981) = 7-day avg, amber (#f59e0b) = forecast
    const colors = {
        Deployment: '#8b5cf6',
        Launch:     '#06b6d4',
        Campaign:   '#ec4899',
        Incident:   '#ef4444',
        Other:      '#6b7280',
    };
    const annotations = {};
    for (const ev of visible) {
        const d   = ev.occurredAt.slice(0, 10);
        const idx = isoDates.indexOf(d);
        if (idx === -1) continue;
        const color = colors[ev.category] ?? '#6b7280';
        const key   = `ev_${ev.id.replace(/-/g, '')}`;
        annotations[key] = {
            type:        'line',
            scaleID:     'x',
            value:       idx,
            borderColor: color,
            borderWidth: 3,
            label: {
                display:         false,
                content:         ev.title,
                position:        'start',
                backgroundColor: color,
                color:           '#fff',
                font:            { size: 11 },
                padding:         { x: 6, y: 3 },
                borderRadius:    4,
            },
            enter(ctx) {
                const ann = ctx.chart.options.plugins.annotation.annotations;
                if (ann && ann[key]) { ann[key].label.display = true; ctx.chart.update('none'); }
            },
            leave(ctx) {
                const ann = ctx.chart.options.plugins.annotation.annotations;
                if (ann && ann[key]) { ann[key].label.display = false; ctx.chart.update('none'); }
            },
        };
    }
    return annotations;
}

/* ─── Build query string ─────────────────────────────────────────────────── */

function buildQuery(params) {
    const q = new URLSearchParams();
    for (const [k, v] of Object.entries(params)) {
        if (v !== null && v !== undefined && v !== '') q.append(k, v);
    }
    const s = q.toString();
    return s ? `?${s}` : '';
}
