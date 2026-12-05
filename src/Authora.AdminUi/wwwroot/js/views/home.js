// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

import { api, query } from '../api.js';
import { barList, columnChart, formatCount, sparkline } from '../charts.js';
import { h, pageHeader, panel } from '../dom.js';
import { icon } from '../icons.js';
import { chain } from './audit.js';

const ranges = [7, 14, 30];
const defaultRange = 14;

// Each count is one cheap call; lists that are not paged are counted in the browser.
const areas = [
    { path: '/users', label: 'Users', icon: 'users', permission: 'users.read', count: async () => (await api('GET', `/users${query({ pageSize: 1 })}`)).total },
    { path: '/groups', label: 'Groups', icon: 'groups', permission: 'groups.read', count: async () => (await api('GET', '/groups')).length },
    { path: '/roles', label: 'Roles', icon: 'roles', permission: 'roles.read', count: async () => (await api('GET', '/roles')).length },
    { path: '/clients', label: 'Clients', icon: 'clients', permission: 'clients.read', count: async () => (await api('GET', '/clients')).length },
    { path: '/scopes', label: 'Scopes', icon: 'scopes', permission: 'scopes.read', count: async () => (await api('GET', '/scopes')).length },
    { path: '/identity-providers', label: 'Identity providers', icon: 'signIn', permission: 'identity-providers.read', count: async () => (await api('GET', '/identity-providers')).length }
];

// The areas of the audit log, as the audit page names them.
const eventAreas = {
    account: 'Sign-in and account',
    user: 'Users',
    group: 'Groups',
    role: 'Roles',
    'api-role': 'API Roles',
    client: 'Clients',
    scope: 'Scopes',
    consent: 'Consents',
    mfa: 'Multi-factor',
    passkey: 'Passkeys',
    'external-identity': 'External identities',
    oauth: 'Attacks on tokens',
    system: 'Authora'
};

const signIn = 'account.sign-in';
const tokenIssued = 'client.token-issued';
const userAdded = ['user.created', 'user.provisioned'];

/**
 * The start page: how Authora is used, the size of the directory and the latest events.
 * @param {object} context The context of the view.
 * @returns {Promise<HTMLElement>} The page.
 */
export async function show(context) {
    const visibleAreas = areas.filter(area => context.can(area.permission));
    const canAudit = context.can('audit.read');
    const range = ranges.includes(Number(context.parameters.get('range'))) ? Number(context.parameters.get('range')) : defaultRange;
    const header = pageHeader(`${greeting()}, ${context.me.firstName}`, `Here is what happened in Authora in the last ${range} days.`, canAudit ? rangePicker(range) : null);

    if (visibleAreas.length === 0 && !canAudit) {
        return h('div', { class: 'stack' }, pageHeader(`${greeting()}, ${context.me.firstName}`, `Signed in as ${context.me.email}`),
            panel('No Permissions', h('p', { text: 'You can sign in to the admin interface, but have no Permissions yet. Ask an administrator to assign you a Role.' })));
    }

    const period = periodOf(range);

    // A failing call only leaves out its own part of the page.
    const [counts, recent, activity] = await Promise.all([
        Promise.allSettled(visibleAreas.map(area => area.count())),
        canAudit ? api('GET', `/audit-events${query({ pageSize: 6 })}`).catch(() => null) : Promise.resolve(null),
        canAudit ? loadActivity(period).catch(() => null) : Promise.resolve(null)
    ]);

    const userCount = visibleAreas.findIndex(area => area.path === '/users');
    const users = userCount >= 0 && counts[userCount].status === 'fulfilled' ? counts[userCount].value : null;

    // Two columns that stack their cards on their own, so a short card leaves no gap next to a tall one.
    const main = canAudit ? h('div', { class: 'dashboard-column' },
        h('section', { class: 'panel' },
            cardHeader('Sign-ins', 'Per day, succeeded and failed', h('a', { href: auditHref(period, { type: signIn }), class: 'more-link' }, 'Details', icon('chevron'))),
            activity === null
                ? h('p', { class: 'empty', text: 'The activity could not be loaded.' })
                : columnChart({
                    label: `Sign-ins per day, last ${range} days`,
                    categories: period.days.map(formatDay),
                    series: [
                        { name: 'Succeeded', className: 'series-1', values: activity.current(signIn, 'Succeeded') },
                        { name: 'Failed', className: 'series-failed', values: activity.current(signIn, 'Failed') }
                    ],
                    empty: 'Nobody has signed in during this period.'
                })),
        h('section', { class: 'panel' },
            cardHeader('Recent activity', null, h('a', { href: '#/audit', class: 'more-link' }, 'Open audit log', icon('chevron'))),
            recent === null
                ? h('p', { class: 'empty', text: 'The latest events could not be loaded.' })
                : chain(context, recent.items, { compact: true, empty: 'Nothing has happened yet.' }))) : null;

    const side = h('div', { class: 'dashboard-column' },
        canAudit ? h('section', { class: 'panel' },
            cardHeader('Activity by area', 'All events in this period'),
            activity === null
                ? h('p', { class: 'empty', text: 'The activity could not be loaded.' })
                : barList(activity.byArea().slice(0, 6).map(([area, value]) => ({
                    label: eventAreas[area] ?? area,
                    value,
                    href: auditHref(period, { type: area })
                })), 'No events in this period.')) : null,
        visibleAreas.length > 0 ? h('section', { class: 'panel flush' },
            h('div', { class: 'padded' }, cardHeader('Directory', null)),
            h('ul', { class: 'nav-list' }, visibleAreas.map((area, index) => h('li', {},
                h('a', { href: `#${area.path}` },
                    h('span', { class: 'nav-list-icon' }, icon(area.icon)),
                    h('span', { class: 'nav-list-label', text: area.label }),
                    h('span', { class: 'nav-list-value', text: counts[index].status === 'fulfilled' ? counts[index].value.toLocaleString() : '–' }),
                    icon('chevron', 'nav-list-chevron')))))) : null);

    return h('div', { class: 'stack' },
        header,
        kpis(period, activity, users),
        h('div', { class: 'dashboard' }, main, side));
}

// The key figures, each compared with the period before. Without 'audit.read' only the number of Users is left.
function kpis(period, activity, users) {
    const tiles = [];

    if (activity !== null) {
        tiles.push(
            tile({
                label: 'Sign-ins',
                values: activity.current(signIn, 'Succeeded'),
                previous: activity.previousTotal(signIn, 'Succeeded'),
                range: period.range,
                href: auditHref(period, { type: signIn, outcome: 'Succeeded' })
            }),
            tile({
                label: 'Failed sign-ins',
                values: activity.current(signIn, 'Failed'),
                previous: activity.previousTotal(signIn, 'Failed'),
                range: period.range,
                upIsGood: false,
                href: auditHref(period, { type: signIn, outcome: 'Failed' })
            }),
            // Only tokens Clients get for themselves (client_credentials) are recorded in the audit log, not those for
            // Users, so the label says so.
            tile({
                label: 'Client tokens issued',
                values: activity.current(tokenIssued, 'Succeeded'),
                previous: activity.previousTotal(tokenIssued, 'Succeeded'),
                range: period.range,
                href: auditHref(period, { type: tokenIssued })
            }));
    }

    if (users !== null) {
        // New Users per day: created by an administrator or provisioned at their first external sign-in.
        const perDay = activity === null
            ? null
            : userAdded.map(type => activity.current(type, 'Succeeded')).reduce((sum, values) => sum.map((value, index) => value + values[index]));
        const added = perDay === null ? null : total(perDay);

        // Only counted with 'users.read', so the link always works.
        tiles.push(h('a', { class: 'kpi', href: '#/users' },
            h('p', { class: 'kpi-label', text: 'Users' }),
            h('p', { class: 'kpi-value', text: formatCount(users) }),
            h('p', { class: 'kpi-delta' },
                added === null
                    ? h('span', { text: 'In the directory' })
                    : [h('strong', { class: added > 0 ? 'good' : null, text: `+${formatCount(added)}` }), h('span', { text: ` new in ${period.range} days` })]),
            perDay === null ? null : sparkline(perDay)));
    }

    if (tiles.length === 0) {
        return null;
    }

    // The strip has as many columns as tiles (at most four), so no cell stays empty; see .kpis in admin.css.
    const strip = h('div', { class: 'kpis' }, tiles);
    strip.style.setProperty('--tiles', String(tiles.length));

    return h('div', { class: 'kpis-frame' }, strip);
}

function tile({ label, values, previous, range, upIsGood = true, href }) {
    const current = total(values);

    return h('a', { class: 'kpi', href },
        h('p', { class: 'kpi-label', text: label }),
        h('p', { class: 'kpi-value', text: formatCount(current) }),
        h('p', { class: 'kpi-delta' }, delta(current, previous, upIsGood), h('span', { text: ` vs previous ${range} days` })),
        sparkline(values));
}

// Signed and colored by whether the change is good, with an arrow, so the color is not the only sign.
function delta(current, previous, upIsGood) {
    if (current === previous) {
        return h('strong', { text: '±0' });
    }

    const up = current > previous;
    const tone = up === upIsGood ? 'good' : 'bad';
    const text = previous === 0 ? `+${formatCount(current)}` : `${up ? '+' : '−'}${Math.round(Math.abs(current - previous) / previous * 100)}%`;

    return h('strong', { class: `${up ? 'up' : 'down'} ${tone}` }, icon(up ? 'trendUp' : 'trendDown'), text);
}

function rangePicker(selected) {
    return h('nav', { class: 'range-picker', 'aria-label': 'Period' }, ranges.map(days =>
        h('a', { href: `#/?range=${days}`, 'aria-current': days === selected ? 'true' : null, text: `${days} days` })));
}

function cardHeader(title, subtitle, action = null) {
    return h('div', { class: 'card-header' },
        h('div', {}, h('h2', { text: title }), subtitle ? h('p', { class: 'hint', text: subtitle }) : null),
        action);
}

// The days of the period and of the period before, in the local time zone: today and the days before it.
function periodOf(range) {
    const today = new Date();
    today.setHours(0, 0, 0, 0);

    const days = [];

    for (let offset = 2 * range - 1; offset >= 0; offset--) {
        const date = new Date(today);
        date.setDate(today.getDate() - offset);
        days.push(date);
    }

    return { range, previousDays: days.slice(0, range), days: days.slice(range), from: days[0] };
}

// The server counts hours from 'from', the local midnight, so every hour lies within one local day, also at offsets
// such as +05:30; this adds the hours up into those days.
async function loadActivity(period) {
    const result = await api('GET', `/audit-events/activity${query({ from: period.from.toISOString(), to: new Date().toISOString() })}`);
    const allDays = [...period.previousDays, ...period.days];
    const index = new Map(allDays.map((date, position) => [dayKey(date), position]));
    const series = new Map();

    for (const bucket of result.buckets) {
        const position = index.get(dayKey(new Date(bucket.hour)));

        if (position === undefined) {
            continue;
        }

        const key = `${bucket.type}|${bucket.outcome}`;

        if (!series.has(key)) {
            series.set(key, new Array(allDays.length).fill(0));
        }

        series.get(key)[position] += bucket.count;
    }

    const valuesOf = (type, outcome) => series.get(`${type}|${outcome}`) ?? new Array(allDays.length).fill(0);

    return {
        current: (type, outcome) => valuesOf(type, outcome).slice(period.range),
        previousTotal: (type, outcome) => total(valuesOf(type, outcome).slice(0, period.range)),
        byArea: () => {
            const counts = new Map();

            for (const [key, values] of series) {
                const area = key.split('.')[0];
                counts.set(area, (counts.get(area) ?? 0) + total(values.slice(period.range)));
            }

            return [...counts].filter(([, value]) => value > 0).sort((a, b) => b[1] - a[1]);
        }
    };
}

// The audit page, filtered to the current period.
function auditHref(period, filters) {
    const parameters = new URLSearchParams({ ...filters, from: localInput(period.days[0]) });
    return `#/audit?${parameters}`;
}

// The audit page takes local times, as its datetime-local inputs do.
function localInput(date) {
    return new Date(date.getTime() - date.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
}

function dayKey(date) {
    return `${date.getFullYear()}-${date.getMonth()}-${date.getDate()}`;
}

const dayFormat = new Intl.DateTimeFormat(undefined, { month: 'short', day: 'numeric' });

function formatDay(date) {
    return dayFormat.format(date);
}

function total(values) {
    return values.reduce((sum, value) => sum + value, 0);
}

function greeting() {
    const hour = new Date().getHours();
    return hour < 5 ? 'Good evening' : hour < 12 ? 'Good morning' : hour < 18 ? 'Good afternoon' : 'Good evening';
}
