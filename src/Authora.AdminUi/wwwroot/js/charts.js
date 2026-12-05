// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

// Small charts for the overview, built from HTML and CSS: the Content Security Policy forbids style attributes, so
// sizes are set as custom properties through the CSS object model (element.style.setProperty), which it allows.
// Every chart has a table view, so no value is reachable only by hovering, and its colors were checked for color
// blindness (--chart-* in admin.css).

import { h } from './dom.js';

const namespace = 'http://www.w3.org/2000/svg';
const compact = new Intl.NumberFormat(undefined, { notation: 'compact', maximumFractionDigits: 1 });
const full = new Intl.NumberFormat();

/**
 * Formats a count: in full below 10,000, compact above (12.9K).
 * @param {number} value The count.
 * @returns {string} The formatted count.
 */
export function formatCount(value) {
    return Math.abs(value) < 10000 ? full.format(value) : compact.format(value);
}

/**
 * A column chart over days, stacked when it has more than one series, with a tooltip on hover and on the arrow keys.
 * @param {object} options The chart.
 * @param {string} options.label What the chart shows, for screen readers and the table.
 * @param {string[]} options.categories The label of each column, e.g. the day.
 * @param {{ name: string, className: string, values: number[] }[]} options.series The series, bottom first.
 * @param {string} [options.empty] The text instead of the chart if every value is 0.
 * @returns {HTMLElement} The chart.
 */
export function columnChart({ label, categories, series, empty = 'Nothing in this period.' }) {
    const totals = categories.map((_, index) => series.reduce((sum, item) => sum + item.values[index], 0));
    const max = Math.max(...totals);

    if (max === 0) {
        return h('p', { class: 'empty chart-empty', text: empty });
    }

    const ticks = niceTicks(max);
    const top = ticks[ticks.length - 1];
    const tooltip = h('div', { class: 'chart-tooltip', 'aria-hidden': 'true', hidden: true });
    const live = h('p', { class: 'visually-hidden', 'aria-live': 'polite' });

    const grid = h('div', { class: 'chart-grid', 'aria-hidden': 'true' }, ticks.map(tick => {
        const line = h('div', { class: 'chart-tick' }, h('span', { text: formatCount(tick) }));
        line.style.setProperty('--at', String(tick / top));
        return line;
    }));

    const columns = categories.map((category, index) => {
        const stack = h('span', { class: 'chart-stack' }, series.map(item => {
            if (item.values[index] === 0) {
                return null;
            }

            const segment = h('span', { class: `chart-segment ${item.className}` });
            segment.style.setProperty('--value', String(item.values[index]));
            return segment;
        }));
        stack.style.setProperty('--share', String(totals[index] / top));

        return h('div', {
            class: 'chart-column',
            onPointerenter: () => select(index),
            onPointerleave: () => select(null)
        }, stack);
    });

    // Every few days a label, counted back from the last (today), so they never collide.
    const every = Math.ceil(categories.length / 7);
    const axis = h('div', { class: 'chart-axis', 'aria-hidden': 'true' }, categories.map((category, index) =>
        h('span', { text: (categories.length - 1 - index) % every === 0 ? category : '' })));

    const plot = h('div', { class: 'chart-plot' }, grid, h('div', { class: 'chart-columns' }, columns), tooltip);
    plot.style.setProperty('--count', String(categories.length));
    axis.style.setProperty('--count', String(categories.length));

    let current = null;

    function select(index) {
        columns[current]?.classList.remove('selected');
        current = index;

        if (index === null) {
            tooltip.hidden = true;
            return;
        }

        columns[index].classList.add('selected');
        tooltip.replaceChildren(
            h('p', { class: 'chart-tooltip-title', text: categories[index] }),
            [...series].reverse().map(item => h('p', { class: 'chart-tooltip-row' },
                h('span', { class: `chart-key ${item.className}` }),
                h('strong', { text: full.format(item.values[index]) }),
                h('span', { text: item.name }))));
        tooltip.hidden = false;
        tooltip.style.setProperty('--x', String((index + 0.5) / categories.length));
        tooltip.classList.toggle('flip', index > categories.length / 2);
        live.textContent = `${categories[index]}: ${series.map(item => `${full.format(item.values[index])} ${item.name}`).join(', ')}`;
    }

    // One tab stop for the whole chart; the arrow keys move between the columns.
    const figure = h('figure', {
        class: 'chart',
        tabindex: 0,
        'aria-label': `${label}. Use the arrow keys to read the values, or open the table below.`,
        onKeydown: event => {
            const last = categories.length - 1;
            const moves = { ArrowRight: 1, ArrowLeft: -1, Home: -Infinity, End: Infinity };

            if (event.key === 'Escape') {
                select(null);
                return;
            }

            if (!(event.key in moves)) {
                return;
            }

            event.preventDefault();
            const start = current ?? (moves[event.key] > 0 ? -1 : last + 1);
            select(Math.min(last, Math.max(0, start + moves[event.key])));
        },
        onBlur: () => select(null)
    }, plot, axis, live);

    return h('div', { class: 'chart-block' },
        series.length > 1 ? legend(series) : null,
        figure,
        tableView(label, categories, series));
}

/**
 * Horizontal bars for a ranking, one series, the value at the tip of each bar.
 * @param {{ label: string, value: number, href?: string }[]} rows The rows, largest first.
 * @param {string} [empty] The text if there are no rows.
 * @returns {HTMLElement} The list.
 */
export function barList(rows, empty = 'Nothing in this period.') {
    if (rows.length === 0) {
        return h('p', { class: 'empty chart-empty', text: empty });
    }

    const max = Math.max(...rows.map(row => row.value));

    return h('ol', { class: 'bar-list' }, rows.map(row => {
        const bar = h('span', { class: 'bar-list-bar', 'aria-hidden': 'true' }, h('span', { class: 'bar-list-fill' }));
        bar.style.setProperty('--share', String(row.value / max));

        const content = [
            h('span', { class: 'bar-list-label', text: row.label }),
            h('span', { class: 'bar-list-value', text: formatCount(row.value) }),
            bar
        ];

        return h('li', {}, row.href ? h('a', { href: row.href, class: 'bar-list-row' }, content) : h('span', { class: 'bar-list-row' }, content));
    }));
}

/**
 * A sparkline: the shape of a series, without axes. Decorative: the value next to it carries the meaning.
 * @param {number[]} values The values, oldest first.
 * @returns {SVGSVGElement} The sparkline.
 */
export function sparkline(values) {
    const svg = document.createElementNS(namespace, 'svg');
    svg.setAttribute('viewBox', '0 0 100 32');
    svg.setAttribute('preserveAspectRatio', 'none');
    svg.setAttribute('class', 'sparkline');
    svg.setAttribute('aria-hidden', 'true');
    svg.setAttribute('focusable', 'false');

    const max = Math.max(...values, 1);
    const step = values.length > 1 ? 100 / (values.length - 1) : 100;
    const points = values.map((value, index) => [index * step, 30 - (value / max) * 27]);
    const line = points.map(([x, y], index) => `${index === 0 ? 'M' : 'L'}${x.toFixed(2)} ${y.toFixed(2)}`).join(' ');

    const area = document.createElementNS(namespace, 'path');
    area.setAttribute('d', `${line} L100 32 L0 32 Z`);
    area.setAttribute('class', 'sparkline-area');

    const stroke = document.createElementNS(namespace, 'path');
    stroke.setAttribute('d', line);
    stroke.setAttribute('class', 'sparkline-line');
    stroke.setAttribute('vector-effect', 'non-scaling-stroke');

    svg.append(area, stroke);
    return svg;
}

function legend(series) {
    return h('ul', { class: 'chart-legend' }, [...series].reverse().map(item =>
        h('li', {}, h('span', { class: `chart-swatch ${item.className}`, 'aria-hidden': 'true' }), h('span', { text: item.name }))));
}

function tableView(label, categories, series) {
    return h('details', { class: 'chart-table' },
        h('summary', { text: 'Show as table' }),
        h('div', { class: 'table-wrapper' },
            h('table', {},
                h('caption', { class: 'visually-hidden', text: label }),
                h('thead', {}, h('tr', {}, h('th', { scope: 'col', text: 'Day' }), series.map(item => h('th', { scope: 'col', class: 'number', text: item.name })))),
                h('tbody', {}, categories.map((category, index) => h('tr', {},
                    h('th', { scope: 'row', text: category }),
                    series.map(item => h('td', { class: 'number', text: full.format(item.values[index]) }))))))));
}

// Round steps (1, 2, 5 × 10ⁿ), about four lines, the top one at or above the maximum.
function niceTicks(max) {
    const raw = max / 4;
    const magnitude = 10 ** Math.floor(Math.log10(raw));
    // Counts are whole numbers, so no step below 1.
    const step = Math.max(1, [1, 2, 5, 10].map(factor => factor * magnitude).find(candidate => candidate >= raw));
    const ticks = [];

    for (let tick = 0; tick < max + step; tick += step) {
        ticks.push(tick);

        if (tick >= max) {
            break;
        }
    }

    return ticks;
}
