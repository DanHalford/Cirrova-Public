// First-run wizard (setup mode only). Talks to /api/first-run/*; see FirstRunEndpoints.cs.
(function () {
    'use strict';

    const steps = ['code', 'database', 'site', 'finish'];
    const $ = id => document.getElementById(id);
    const errorEl = $('fr-error');

    let token = '';
    let tokenSource = 'console';
    let testedDatabase = null; // JSON of the values that last passed the test
    let lastCheck = null;
    let inContainer = false;    // from /status: Cirrova runs in a container (Docker etc.)

    // ---- helpers -------------------------------------------------------------------------

    function showError(message) {
        errorEl.textContent = message;
        errorEl.classList.remove('d-none');
    }

    function clearError() {
        errorEl.classList.add('d-none');
        errorEl.textContent = '';
    }

    function show(step) {
        clearError();
        document.querySelectorAll('.first-run-step').forEach(el =>
            el.classList.toggle('d-none', el.dataset.step !== step));
        const index = steps.indexOf(step);
        document.querySelectorAll('[data-step-marker]').forEach(li => {
            const i = steps.indexOf(li.dataset.stepMarker);
            li.classList.toggle('active', i === index);
            li.classList.toggle('done', index > i || step === 'starting');
            if (i === index) li.setAttribute('aria-current', 'step'); else li.removeAttribute('aria-current');
        });
        const first = document.querySelector(`.first-run-step[data-step="${step}"] input:not([type=checkbox])`);
        if (first) first.focus();
    }

    function busy(button, on) {
        button.disabled = on;
        const spinner = button.querySelector('.spinner-border');
        if (spinner) spinner.classList.toggle('d-none', !on);
    }

    async function api(path, body) {
        const response = await fetch('/api/first-run/' + path, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json', 'X-Setup-Token': token },
            body: JSON.stringify(body ?? {}),
        });
        let data = null;
        try { data = await response.json(); } catch { /* empty body */ }
        if (response.status === 403) {
            show('code');
            throw new Error('The setup code is missing or incorrect.');
        }
        return { ok: response.ok, status: response.status, data };
    }

    // Same rule as FirstRunState.Canonicalise: generated codes ignore case and separators.
    function canonicalise(code) {
        if (tokenSource !== 'console') return code;
        const plain = code.replace(/[^a-z0-9]/gi, '').toUpperCase();
        return (plain.match(/.{1,4}/g) || []).join('-');
    }

    function result(el, kind, lines) {
        el.className = 'first-run-result mt-2 alert alert-' + kind;
        el.replaceChildren(...lines.map(line => {
            const div = document.createElement('div');
            div.textContent = line;
            return div;
        }));
    }

    // Back buttons go to the previous step; what was entered there is kept.
    document.querySelectorAll('[data-back]').forEach(button =>
        button.addEventListener('click', () => {
            const current = button.closest('.first-run-step').dataset.step;
            const index = steps.indexOf(current);
            if (index > 0) show(steps[index - 1]);
        }));

    // ---- step 1: setup code ----------------------------------------------------------------

    document.querySelector('[data-step="code"]').addEventListener('submit', async e => {
        e.preventDefault();
        clearError();
        token = canonicalise($('fr-token').value.trim());
        if (!token) { showError('Enter the setup code.'); return; }
        try {
            const r = await api('verify');
            if (r.ok) show('database');
        } catch (err) {
            showError(err.message);
        }
    });

    // ---- step 2: database ------------------------------------------------------------------

    function databaseValues() {
        return {
            host:           $('db-host').value.trim(),
            port:           parseInt($('db-port').value, 10) || null,
            database:       $('db-name').value.trim(),
            username:       $('db-user').value.trim(),
            password:       $('db-password').value,
            sslMode:        $('db-ssl').value,
            createDatabase: $('db-create').checked,
        };
    }

    // In a container, localhost is the Cirrova container itself, never the database's.
    function isLoopback(host) {
        const h = host.trim().toLowerCase().replace(/^\[|\]$/g, '');
        return h === 'localhost' || h.endsWith('.localhost') || /^127\./.test(h) || h === '::1' || h === '0.0.0.0';
    }

    const loopbackHint =
        'Cirrova is running in a container, where this address means the Cirrova container itself. ' +
        'Use the database\'s service or host name instead: "db" for the bundled Docker Compose database, ' +
        'or "host.docker.internal" for a PostgreSQL server on the Docker host.';

    function updateHostHint() {
        $('db-host-hint').classList.toggle('d-none', !(inContainer && isLoopback($('db-host').value)));
    }

    // Any edit means the connection has to be tested again.
    document.querySelectorAll('[data-step="database"] input, [data-step="database"] select').forEach(el =>
        el.addEventListener('input', () => {
            if (testedDatabase !== JSON.stringify(databaseValues())) $('db-next').disabled = true;
        }));
    $('db-host').addEventListener('input', updateHostHint);

    $('db-test').addEventListener('click', async () => {
        clearError();
        const values = databaseValues();
        const el = $('db-result');
        busy($('db-test'), true);
        try {
            // Test without creating anything; the database is created on Finish if needed.
            const r = await api('database/test', { ...values, createDatabase: false });
            const c = r.data || {};
            lastCheck = c;

            if (c.success) {
                const lines = ['Connected. ' + (c.serverVersion ? 'PostgreSQL ' + c.serverVersion + '.' : '')];
                lines.push(c.timescaleInstalled ? 'TimescaleDB is installed.'
                    : c.timescaleAvailable ? 'TimescaleDB is available and will be enabled.'
                    : 'TimescaleDB is not available; metrics and logs will use ordinary tables.');
                if (c.existingInstall) lines.push('This database already holds a Cirrova install. It will be used, and upgraded if needed.');
                result(el, c.timescaleAvailable || c.timescaleInstalled ? 'success' : 'warning', lines);
            } else if (c.databaseMissing && values.createDatabase) {
                result(el, 'info', [`The server is reachable. Database "${values.database}" does not exist yet and will be created when you finish.`]);
                c.success = true;
            } else {
                const lines = [c.error || 'The connection test failed.'];
                if (inContainer && isLoopback(values.host)) lines.push(loopbackHint);
                result(el, 'danger', lines);
            }

            testedDatabase = c.success ? JSON.stringify(values) : null;
            $('db-next').disabled = !c.success;
        } catch (err) {
            showError(err.message);
        } finally {
            busy($('db-test'), false);
        }
    });

    document.querySelector('[data-step="database"]').addEventListener('submit', e => {
        e.preventDefault();
        if (testedDatabase !== JSON.stringify(databaseValues())) {
            showError('Test the connection first.');
            return;
        }
        show('site');
    });

    // ---- step 3: address and email ---------------------------------------------------------

    $('smtp-enabled').addEventListener('change', () =>
        $('smtp-fields').classList.toggle('d-none', !$('smtp-enabled').checked));

    function smtpValues() {
        if (!$('smtp-enabled').checked) return null;
        return {
            host:     $('smtp-host').value.trim(),
            port:     parseInt($('smtp-port').value, 10) || 587,
            username: $('smtp-user').value.trim(),
            password: $('smtp-password').value,
            security: $('smtp-security').value,
        };
    }

    $('smtp-test').addEventListener('click', async () => {
        clearError();
        const el = $('smtp-result');
        busy($('smtp-test'), true);
        try {
            const r = await api('smtp/test', smtpValues());
            const d = r.data || {};
            result(el, d.success ? 'success' : 'danger',
                [d.success ? 'Connected' + ($('smtp-user').value.trim() ? ' and signed in.' : '.') : (d.error || 'The SMTP test failed.')]);
        } catch (err) {
            showError(err.message);
        } finally {
            busy($('smtp-test'), false);
        }
    });

    function validUrl(value) {
        try {
            const u = new URL(value);
            return (u.protocol === 'http:' || u.protocol === 'https:') && !u.search && !u.hash;
        } catch { return false; }
    }

    document.querySelector('[data-step="site"]').addEventListener('submit', e => {
        e.preventDefault();
        clearError();
        if (!validUrl($('site-url').value.trim())) {
            showError('Enter the full address, starting with http:// or https://.');
            return;
        }
        const smtp = smtpValues();
        if (smtp && !smtp.host) {
            showError('Enter the SMTP server, or switch SMTP off.');
            return;
        }
        renderSummary();
        show('finish');
    });

    // ---- step 4: finish --------------------------------------------------------------------

    function renderSummary() {
        const db = databaseValues();
        const smtp = smtpValues();
        const rows = [
            ['Database', `${db.username}@${db.host}:${db.port}/${db.database}`],
            ['TLS', $('db-ssl').selectedOptions[0].textContent],
            ['Public address', $('site-url').value.trim().replace(/\/+$/, '')],
            ['Email', smtp ? `SMTP via ${smtp.host}:${smtp.port}` : 'Not configured'],
        ];
        $('fr-summary').replaceChildren(...rows.flatMap(([k, v]) => {
            const dt = document.createElement('dt'); dt.textContent = k;
            const dd = document.createElement('dd'); dd.textContent = v;
            return [dt, dd];
        }));
    }

    document.querySelector('[data-step="finish"]').addEventListener('submit', async e => {
        e.preventDefault();
        clearError();
        const button = $('fr-finish');
        busy(button, true);
        try {
            const r = await api('complete', {
                database: databaseValues(),
                appUrl:   $('site-url').value.trim(),
                smtp:     smtpValues(),
            });
            if (!r.ok) {
                showError((r.data && r.data.error) || 'Setup could not be completed.');
                return;
            }
            // /setup asks for the same code; hand it over so the owner need not type it again.
            try { sessionStorage.setItem('cirrova.setupToken', token); } catch { /* storage disabled */ }
            show('starting');
            waitForApp();
        } catch (err) {
            showError(err.message);
        } finally {
            busy(button, false);
        }
    });

    // Setup mode stops and the full app starts in its place; it answers /api/auth/setup once ready
    // (migrations applied). Setup mode itself returns 404 for every other /api path.
    async function waitForApp() {
        const started = Date.now();
        for (;;) {
            await new Promise(resolve => setTimeout(resolve, 2000));
            try {
                const response = await fetch('/api/auth/setup', { cache: 'no-store' });
                if (response.ok) {
                    const status = await response.json();
                    window.location.replace(status.required ? '/setup' : '/login');
                    return;
                }
            } catch { /* restarting */ }

            if (Date.now() - started > 120000) {
                $('fr-starting-text').textContent =
                    'This is taking longer than expected. Check the server log; this page keeps waiting.';
            }
        }
    }

    // ---- start -----------------------------------------------------------------------------

    (async function init() {
        try {
            const response = await fetch('/api/first-run/status', { cache: 'no-store' });
            if (!response.ok) {
                // Not in setup mode any more: the full app is running.
                window.location.replace('/');
                return;
            }
            const status = await response.json();
            tokenSource = status.tokenSource;
            inContainer = status.inContainer === true;
            if (tokenSource === 'configuration') {
                $('fr-token').type = 'password';
                $('fr-token-help').innerHTML = 'The value of <code>Cirrova:Setup:Token</code> in this install\'s configuration.';
            }
            const d = status.database;
            $('db-host').value = d.host;
            $('db-port').value = d.port;
            $('db-name').value = d.database;
            $('db-user').value = d.username;
            const ssl = [...$('db-ssl').options].find(o => o.value.toLowerCase() === String(d.sslMode).toLowerCase());
            if (ssl) $('db-ssl').value = ssl.value;
            updateHostHint();
        } catch {
            showError('Could not reach the server. Reload the page to try again.');
        }
        $('site-url').value = window.location.origin;
        show('code');
    })();
})();
