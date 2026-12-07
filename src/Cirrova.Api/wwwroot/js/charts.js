/**
 * charts.js — Shared chart utilities for Cirrova.
 * Included globally via _Layout.cshtml after Chart.js and api.js.
 */

// ─── Theme & palette ──────────────────────────────────────────────────────────

function chartTheme() {
    const dark = document.documentElement.getAttribute('data-bs-theme') === 'dark';
    return {
        gridColor:   dark ? '#1e293b' : '#f3f4f6',
        tickColor:   dark ? '#94a3b8' : '#6b7280',
        borderColor: dark ? '#0f172a' : '#fff'
    };
}

function generateColors(count) {
    const palette = ['#3b82f6','#10b981','#f59e0b','#ef4444','#8b5cf6','#06b6d4','#f97316','#84cc16','#ec4899','#6b7280'];
    return Array.from({ length: count }, (_, i) => palette[i % palette.length]);
}

// ─── Common dataset builder ───────────────────────────────────────────────────

/**
 * Build a Chart.js line dataset with sensible defaults.
 * @param {string}  label
 * @param {number[]} data
 * @param {string}  color  - Hex colour string
 * @param {boolean} fill   - Whether to fill area under the line
 */
function buildLineDataset(label, data, color, fill) {
    return {
        type: 'line', label, data,
        borderColor: color,
        backgroundColor: fill ? color + '18' : 'transparent',
        fill, tension: 0.3, pointRadius: data.length > 60 ? 0 : 2, borderWidth: 2
    };
}

// ─── Period helpers ───────────────────────────────────────────────────────────

const _periodLabels = {
    'today':          'Today',
    'week':           'This week',
    'month':          'This month',
    '7':              'Last 7 days',
    '30':             'Last 30 days',
    '90':             'Last 90 days',
    '365':            'Last 365 days',
    'this-quarter':   'This quarter',
    'this-year':      'This year',
    'last-month':     'Last month',
    'last-quarter':   'Last quarter',
    'last-3-months':  'Last 3 months',
    'last-6-months':  'Last 6 months',
    'last-12-months': 'Last 12 months'
};

/**
 * Compute { from, to } ISO date strings for a named period key.
 * @param {string}      period
 * @param {string|null} fromDate  - Only used when period === 'custom'
 * @param {string|null} toDate    - Only used when period === 'custom'
 * @returns {{ from: string, to: string }}
 */
function computePeriod(period, fromDate = null, toDate = null) {
    const today = new Date(); today.setHours(0, 0, 0, 0);
    const fmt = d => d.toISOString().slice(0, 10);
    switch (period) {
        case 'today':   return { from: fmt(today), to: fmt(today) };
        case 'week': {
            const dow = today.getDay();
            const mon = new Date(today.getTime() - (dow === 0 ? 6 : dow - 1) * 86400000);
            return { from: fmt(mon), to: fmt(today) };
        }
        case 'month': {
            const fom = new Date(today.getFullYear(), today.getMonth(), 1);
            return { from: fmt(fom), to: fmt(today) };
        }
        case '7':    return { from: fmt(new Date(today.getTime() -  6 * 86400000)), to: fmt(today) };
        case '30':   return { from: fmt(new Date(today.getTime() - 29 * 86400000)), to: fmt(today) };
        case '90':   return { from: fmt(new Date(today.getTime() - 89 * 86400000)), to: fmt(today) };
        case '365':  return { from: fmt(new Date(today.getTime() - 364 * 86400000)), to: fmt(today) };
        case 'this-quarter': {
            const q = Math.floor(today.getMonth() / 3);
            return { from: fmt(new Date(today.getFullYear(), q * 3, 1)), to: fmt(today) };
        }
        case 'this-year':  return { from: fmt(new Date(today.getFullYear(), 0, 1)), to: fmt(today) };
        case 'last-month': {
            const lmd = new Date(today.getFullYear(), today.getMonth(), 0);
            return { from: fmt(new Date(lmd.getFullYear(), lmd.getMonth(), 1)), to: fmt(lmd) };
        }
        case 'last-quarter': {
            const q = Math.floor(today.getMonth() / 3);
            const lqEnd = new Date(today.getFullYear(), q * 3, 0);
            return { from: fmt(new Date(lqEnd.getFullYear(), lqEnd.getMonth() - 2, 1)), to: fmt(lqEnd) };
        }
        case 'last-3-months':  return { from: fmt(new Date(today.getFullYear(), today.getMonth() - 3, 1)), to: fmt(today) };
        case 'last-6-months':  return { from: fmt(new Date(today.getFullYear(), today.getMonth() - 6, 1)), to: fmt(today) };
        case 'last-12-months': return { from: fmt(new Date(today.getFullYear(), today.getMonth() - 12, 1)), to: fmt(today) };
        default:               return { from: fromDate, to: toDate };
    }
}

/**
 * Return the last day of the current period if the period extends to the future
 * (i.e. today is still inside it), or null for past / relative periods.
 * Used to project a forecast to the end of the current calendar unit.
 */
function getForecastEnd(period) {
    const today = new Date(); today.setHours(0, 0, 0, 0);
    if (period === 'month') return new Date(today.getFullYear(), today.getMonth() + 1, 0);
    if (period === 'this-quarter') {
        const q = Math.floor(today.getMonth() / 3);
        return new Date(today.getFullYear(), (q + 1) * 3, 0);
    }
    if (period === 'this-year') return new Date(today.getFullYear(), 12, 0);
    return null;
}

/**
 * Return a human-readable label for a period key.
 * @param {string}      period
 * @param {string|null} fromDate  - Only used when period === 'custom'
 * @param {string|null} toDate    - Only used when period === 'custom'
 * @returns {string}
 */
function periodLabel(period, fromDate = null, toDate = null) {
    if (period === 'custom' && fromDate && toDate)
        return fromDate === toDate ? fromDate : fromDate + ' – ' + toDate;
    return _periodLabels[period] || period;
}
