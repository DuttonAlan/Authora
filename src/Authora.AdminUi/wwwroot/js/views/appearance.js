// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

import { api } from '../api.js';
import { basePath } from '../auth.js';
import { button, formatDate, h, hint, pageHeader, panel, replace } from '../dom.js';
import { icon } from '../icons.js';
import { auditLink, confirmed, emptyToNull, imageField, run } from './common.js';

// The same rule as the server (Branding.MinimumAccentContrast): white text on the accent must stay readable.
const minimumContrast = 4.5;

// The light greys of each tone, as the server derives them (BrandingPalette), for the preview.
const tones = {
    Warm: { background: '#f7f7f4', surface: '#ffffff', surface2: '#f2f2ed', text: '#1c1d18', muted: '#5e5f56', border: '#e2e2da', borderStrong: '#cfcfc5' },
    Neutral: { background: '#f7f7f7', surface: '#ffffff', surface2: '#f1f1f1', text: '#1b1b1b', muted: '#5f5f5f', border: '#e3e3e3', borderStrong: '#cfcfcf' },
    Cool: { background: '#f5f7fa', surface: '#ffffff', surface2: '#eef1f5', text: '#171b22', muted: '#5a6270', border: '#dfe3ea', borderStrong: '#c9cfd9' }
};
const radii = { Sharp: '2px', Rounded: '8px', Round: '14px' };

// Accent colors offered with one click; white text on each reaches at least 4.5:1.
const suggestedAccents = [
    ['#3451b2', 'Indigo'],
    ['#1d4ed8', 'Blue'],
    ['#0f766e', 'Teal'],
    ['#15803d', 'Green'],
    ['#7e22ce', 'Purple'],
    ['#be123c', 'Rose'],
    ['#b45309', 'Amber'],
    ['#334155', 'Slate']
];

// The Box design has its own greys and square corners (site-box.css), whatever the tone and corners say.
const boxGreys = { background: '#f3f1ea', surface: '#fbfaf6', surface2: '#efede5', text: '#151512', muted: '#57554c', border: '#d9d5c8', borderStrong: '#a8a493' };

/**
 * The appearance of the sign-in and account pages, with a preview that follows every change before it is saved.
 * @param {object} context The context of the view.
 * @returns {Promise<HTMLElement>} The page.
 */
export async function show(context) {
    const branding = await api('GET', '/branding');
    const canUpdate = context.can('branding.update');
    const preview = previewCard(branding);

    return h('div', { class: 'stack' },
        pageHeader('Appearance', 'How the sign-in, consent and account pages look to every User.',
            h('a', { class: 'button', href: `${basePath()}/account/login`, target: '_blank', rel: 'noopener' }, 'Open sign-in page'),
            auditLink(context, 'branding', '00000000-0000-0000-0000-000000000001')),
        h('div', { class: 'appearance' },
            h('div', { class: 'stack' },
                stylePanel(context, branding, canUpdate, preview),
                imagePanel(context, branding, canUpdate, {
                    title: 'Logo',
                    hint: 'Shown next to the product name and as the icon of the browser tab.',
                    url: branding.logoUrl,
                    empty: 'No logo. The product name is shown alone.',
                    help: 'PNG, JPEG or WebP, at most 256 KiB. A wide logo about 28 pixels tall works best. SVG is not accepted, because it can contain scripts.',
                    maxBytes: 256 * 1024,
                    path: '/branding/logo',
                    noun: 'logo'
                }),
                imagePanel(context, branding, canUpdate, {
                    title: 'Background image',
                    hint: 'Shown by the Card and Split layouts. The Split layout shows the accent color without one.',
                    url: branding.backgroundUrl,
                    empty: 'No background image.',
                    help: 'PNG, JPEG or WebP, at most 1 MiB. A calm photo or pattern about 1600 pixels wide works best.',
                    maxBytes: 1024 * 1024,
                    path: '/branding/background',
                    noun: 'background image'
                })),
            h('div', { class: 'appearance-preview' },
                panel('Preview', hint('The sign-in page in its light appearance, as Users see it once you save. It follows every change.'), preview.element))));
}

function stylePanel(context, branding, canUpdate, preview) {
    const productName = h('input', { id: 'branding-name', name: 'productName', required: true, maxlength: 60, value: branding.productName, placeholder: 'e.g. Acme Corporation', disabled: !canUpdate });
    const colorPicker = h('input', { id: 'branding-accent-picker', type: 'color', value: branding.accentColor, disabled: !canUpdate, 'aria-label': 'Pick the accent color' });
    const colorText = h('input', { id: 'branding-accent', name: 'accentColor', required: true, pattern: '#[0-9a-fA-F]{6}', maxlength: 7, value: branding.accentColor, disabled: !canUpdate, 'aria-describedby': 'branding-contrast' });
    const contrast = h('p', { class: 'help', id: 'branding-contrast', role: 'status' });
    // Older servers do not send the design and the pattern; theirs are the default ones.
    const design = tiles({
        name: 'design', legend: 'Design', size: 'large', value: branding.design ?? 'Default', canUpdate,
        help: 'For the admin interface and the sign-in, consent and account pages.',
        options: [
            { value: 'Default', label: 'Default', hint: 'Soft cards with rounded corners, in the greys and corners you choose.', visual: () => designThumbnail('default') },
            { value: 'Box', label: 'Box', hint: 'Square boxes drawn with thin lines on warm paper, with numbered labels.', visual: () => designThumbnail('box') }
        ]
    });
    const pattern = tiles({
        name: 'backgroundPattern', legend: 'Background', value: branding.backgroundPattern ?? 'None', canUpdate,
        help: 'Behind the content, in either design. A background image of the Card layout covers it.',
        options: [
            { value: 'None', label: 'Plain', hint: 'Nothing behind the content.', visual: () => patternThumbnail(false) },
            { value: 'Grid', label: 'Grid', hint: 'A faint grid of squares, like drafting paper.', visual: () => patternThumbnail(true) }
        ]
    });
    const scheme = tiles({
        name: 'colorScheme', legend: 'Light or dark', size: 'compact', value: branding.colorScheme, canUpdate,
        help: 'For the sign-in, consent and account pages. The admin interface always follows the system.',
        options: [['System', 'System'], ['Light', 'Light'], ['Dark', 'Dark']].map(([value, label]) =>
            ({ value, label, visual: () => h('span', { class: `scheme-thumb scheme-${value.toLowerCase()}` }, h('span'), h('span'), h('span')) }))
    });
    const tone = tiles({
        name: 'neutralTone', legend: 'Greys', size: 'compact', value: branding.neutralTone, canUpdate,
        help: 'The tone of backgrounds, lines and secondary text.',
        options: [['Warm', 'Warm'], ['Neutral', 'Neutral'], ['Cool', 'Cool']].map(([value, label]) => ({ value, label, visual: () => toneSwatch(tones[value]) }))
    });
    const corners = tiles({
        name: 'cornerStyle', legend: 'Corners', size: 'compact', value: branding.cornerStyle, canUpdate,
        options: [['Sharp', 'Sharp'], ['Rounded', 'Rounded'], ['Round', 'Round']].map(([value, label]) =>
            ({ value, label, visual: () => h('span', { class: `corner-thumb corner-${value.toLowerCase()}` }) }))
    });
    const layout = tiles({
        name: 'layout', legend: 'Layout', size: 'compact', value: branding.layout, canUpdate,
        help: 'For the sign-in, consent and sign-out pages. On narrow screens, Split shows the column only.',
        options: [['Centered', 'Centered'], ['Card', 'Card'], ['Split', 'Split']].map(([value, label]) =>
            ({ value, label, visual: () => h('span', { class: `layout-thumb layout-${value.toLowerCase()}` }, h('span', { class: 'layout-thumb-aside' }), h('span', { class: 'layout-thumb-column' }, h('span'), h('span'), h('span'))) }))
    });
    const boxNote = h('p', { class: 'hint locked', text: 'The Box design brings its own warm greys and square corners, so Greys and Corners do not apply to it.' });
    const privacy = link('privacyUrl', branding.privacyUrl, 'https://example.com/privacy', canUpdate);
    const terms = link('termsUrl', branding.termsUrl, 'https://example.com/terms', canUpdate);
    const support = link('supportUrl', branding.supportUrl, 'https://example.com/help or mailto:help@example.com', canUpdate);
    const showTarget = checkbox('showSignInTarget', branding.showSignInTarget, canUpdate);

    // Accents that are readable with white text, one click away; any other color can still be picked or written.
    const swatches = h('div', { class: 'accent-swatches', role: 'group', 'aria-label': 'Suggested accent colors' },
        suggestedAccents.map(([color, label]) => {
            const swatch = h('button', { type: 'button', class: 'accent-swatch', title: `${label} ${color}`, 'aria-label': `${label}, ${color}`, disabled: !canUpdate, onClick: () => {
                colorText.value = color;
                update();
            } });
            swatch.style.setProperty('--swatch', color);
            return swatch;
        }));

    const values = () => ({
        productName: productName.value,
        accentColor: colorText.value.trim(),
        neutralTone: tone.value,
        cornerStyle: corners.value,
        colorScheme: scheme.value,
        layout: layout.value,
        design: design.value,
        backgroundPattern: pattern.value,
        privacyUrl: emptyToNull(privacy.value),
        termsUrl: emptyToNull(terms.value),
        supportUrl: emptyToNull(support.value),
        showSignInTarget: showTarget.checked
    });

    const saved = JSON.stringify(values());
    const status = h('span', { class: 'savebar-status', role: 'status' });
    const saveButton = h('button', { type: 'submit', class: 'primary' }, 'Save');
    const discardButton = h('button', { type: 'button', onClick: () => context.reload() }, 'Discard');
    const savebar = canUpdate ? h('div', { class: 'savebar' }, status, h('div', { class: 'button-row' }, discardButton, saveButton)) : null;

    function update() {
        const accent = colorText.value.trim().toLowerCase();
        const valid = /^#[0-9a-f]{6}$/.test(accent);
        const isBox = design.value === 'Box';

        if (valid) {
            colorPicker.value = accent;
        }

        for (const swatch of swatches.children) {
            swatch.setAttribute('aria-pressed', String(valid && swatch.title.endsWith(accent)));
        }

        // Box has its own greys and corners: they stay as they are, but cannot be changed while it is chosen.
        tone.disabled = !canUpdate || isBox;
        corners.disabled = !canUpdate || isBox;
        boxNote.hidden = !isBox;

        preview.update({
            productName: productName.value.trim() || branding.productName,
            accent: valid ? accent : null,
            tone: tone.value,
            corners: corners.value,
            layout: layout.value,
            design: design.value,
            pattern: pattern.value,
            links: [[privacy, 'Privacy'], [terms, 'Terms'], [support, 'Help']].filter(([input]) => input.value.trim()).map(([, label]) => label),
            showTarget: showTarget.checked
        });
        showContrast(contrast, valid ? accent : null, suggestion => {
            colorText.value = suggestion;
            update();
        });

        if (savebar) {
            const dirty = JSON.stringify(values()) !== saved;
            savebar.classList.toggle('dirty', dirty);
            replace(status, dirty ? 'Unsaved changes' : 'No changes');
            saveButton.disabled = !dirty;
            discardButton.disabled = !dirty;
        }
    }

    colorPicker.addEventListener('input', () => {
        colorText.value = colorPicker.value;
        update();
    });

    for (const input of [productName, colorText, tone.element, corners.element, scheme.element, layout.element, design.element, pattern.element, privacy, terms, support, showTarget]) {
        input.addEventListener('input', update);
    }

    const element = h('form', { class: 'form appearance-form' },
        section('Brand', 'The name and the color Users recognize you by.',
            field('branding-name', 'Organization or product name', productName, 'Replaces "Authora" at the top of every page and in the browser tab, e.g. the name of your company. "Powered by Authora" stays at the bottom of every page.'),
            h('div', { class: 'field' },
                h('label', { for: 'branding-accent', text: 'Accent color' }),
                h('div', { class: 'inline color-field' }, colorPicker, colorText),
                swatches,
                contrast)),
        section('Look', 'The design applies to the admin interface too; the rest to the sign-in, consent and account pages.',
            design.element,
            pattern.element,
            scheme.element,
            boxNote,
            h('div', { class: 'tile-row' }, tone.element, corners.element)),
        section('Sign-in pages', null,
            layout.element,
            checkField(showTarget, 'Name the application on the sign-in page',
                'When a User comes from an application, the sign-in and two-step verification pages show its logo, name and address. The consent screen always names it, because the User decides there.')),
        section('Links at the bottom of every page', null,
            field(privacy.id, 'Privacy policy', privacy),
            field(terms.id, 'Terms of use', terms),
            field(support.id, 'Help', support, 'HTTPS links; Help may also be a mailto: address. Leave a field empty to hide the link.')),
        savebar);

    update();

    element.addEventListener('submit', event => {
        event.preventDefault();
        const request = values();

        run(async () => {
            await api('PUT', '/branding', request);

            // The admin interface follows at once; on later visits js/design.js reads both from /branding.css.
            applyToAdmin(request.design, request.backgroundPattern);
        }, 'The appearance was saved. The pages show it at once.', context);
    });

    return panel('Style',
        branding.modifiedAt ? hint(`Last changed ${formatDate(branding.modifiedAt)}.`) : hint('The defaults of Authora apply.'),
        element);
}

function applyToAdmin(design, pattern) {
    const root = document.documentElement;

    if (design === 'Box') {
        root.dataset.design = 'box';
    } else {
        delete root.dataset.design;
    }

    if (pattern === 'Grid') {
        root.dataset.pattern = 'grid';
    } else {
        delete root.dataset.pattern;
    }
}

// A group of settings with a heading, so the long form reads in steps.
function section(title, text, ...children) {
    return h('section', { class: 'form-section' },
        h('div', { class: 'form-section-head' }, h('h3', { text: title }), text ? h('p', { class: 'hint', text }) : null),
        children);
}

// The logo or the background image: the current one, a file field to replace it, and a button to remove it.
function imagePanel(context, branding, canUpdate, { title, hint: text, url, empty, help, maxBytes, path, noun }) {
    const current = url
        ? h('div', { class: 'logo-current' }, h('img', { src: `${basePath()}${url}`, alt: `Current ${noun}` }))
        : h('p', { class: 'empty', text: empty });

    return panel(title,
        hint(text),
        current,
        canUpdate ? imageField({
            id: `branding-${noun.replace(' ', '-')}`,
            label: url ? `Replace ${noun}` : `Upload ${noun}`,
            help,
            maxBytes,
            onImage: image => run(() => api('PUT', path, { image }), `The ${noun} was saved.`, context)
        }) : null,
        canUpdate && url ? h('div', { class: 'button-row panel-actions' },
            button(`Remove ${noun}`, async () => {
                if (await confirmed('Remove', `Remove the ${noun}?`)) {
                    run(() => api('DELETE', path), `The ${noun} was removed.`, context);
                }
            }, 'destructive')) : null);
}

/**
 * A small sign-in page in the colors and layout being edited. The colors are set as custom properties through the
 * CSS object model, which the Content Security Policy allows, unlike style attributes.
 */
function previewCard(branding) {
    const name = h('span', { text: branding.productName });
    const logo = branding.logoUrl ? h('img', { src: `${basePath()}${branding.logoUrl}`, alt: '' }) : null;
    const asideName = h('span', { text: branding.productName });
    const footerLinks = h('span');
    // "Powered by Authora" is always shown, whatever the name at the top.
    const footer = h('p', { class: 'brand-preview-footer' },
        footerLinks,
        h('span', { class: 'brand-preview-powered' }, 'Powered by ', h('strong', { text: 'Authora' })));
    // As _SignInTarget.cshtml renders an application without a logo.
    const target = h('div', { class: 'brand-preview-target' },
        h('span', { class: 'brand-preview-mark', text: 'N' }),
        h('span', { class: 'brand-preview-target-body' },
            h('span', { class: 'brand-preview-target-label', text: 'Continue to' }),
            h('strong', { text: 'Notes App' }),
            h('span', { class: 'brand-preview-origin', text: 'https://notes.example.com' })));

    const card = h('div', { class: 'brand-preview' },
        h('p', { class: 'brand-preview-name' }, logo, name),
        h('p', { class: 'brand-preview-title', text: 'Sign in' }),
        target,
        h('span', { class: 'brand-preview-label', text: 'Email' }),
        h('span', { class: 'brand-preview-input', text: 'you@example.com' }),
        h('span', { class: 'brand-preview-label', text: 'Password' }),
        h('span', { class: 'brand-preview-input', text: '••••••••' }),
        h('span', { class: 'brand-preview-button', text: 'Sign in' }),
        h('span', { class: 'brand-preview-link', text: 'Forgot password?' }),
        footer);

    const element = h('div', { class: 'brand-preview-frame', 'aria-hidden': 'true' },
        h('div', { class: 'brand-preview-aside' }, branding.backgroundUrl ? null : asideName),
        card);

    if (branding.backgroundUrl) {
        element.style.setProperty('--p-background-image', `url("${basePath()}${branding.backgroundUrl}")`);
    }

    return {
        element,
        update({ productName, accent, tone, corners, layout, design, pattern, links, showTarget }) {
            const isBox = design === 'Box';
            name.textContent = productName;
            asideName.textContent = productName;
            replace(footerLinks, links.join(' · '));
            footerLinks.hidden = links.length === 0;
            target.hidden = !showTarget;
            element.className = `brand-preview-frame preview-${layout.toLowerCase()}`;
            element.classList.toggle('preview-design-box', isBox);
            element.classList.toggle('preview-pattern-grid', pattern === 'Grid');

            const greys = isBox ? boxGreys : tones[tone] ?? tones.Cool;

            for (const [key, value] of Object.entries(greys)) {
                element.style.setProperty(`--p-${key.replace(/[A-Z]/g, letter => `-${letter.toLowerCase()}`)}`, value);
            }

            element.style.setProperty('--p-radius', isBox ? '0px' : radii[corners] ?? radii.Rounded);

            if (accent) {
                element.style.setProperty('--p-accent', accent);
            }
        }
    };
}

function showContrast(element, accent, apply) {
    if (!accent) {
        replace(element, 'Write the color as #rrggbb, e.g. #3451b2.');
        element.className = 'help warning';
        return;
    }

    const ratio = contrast(accent, '#ffffff');

    if (ratio >= minimumContrast) {
        replace(element, `White text on it has a contrast of ${ratio.toFixed(1)}:1, readable.`);
        element.className = 'help';
        return;
    }

    const suggestion = readableShade(accent);
    replace(element,
        `Too light: white text on it has a contrast of ${ratio.toFixed(1)}:1, at least ${minimumContrast}:1 is needed. `,
        button(`Use ${suggestion}`, () => apply(suggestion), 'link'));
    element.className = 'help warning';
}

/**
 * A choice as tiles with a small picture each, like the theme picker of a developer portal, instead of a list. The
 * tiles are labels of radio buttons, so arrow keys move between them and screen readers name the choice.
 * @param {object} options The choice.
 * @param {string} options.name The name of the value, e.g. "design".
 * @param {string} options.legend The label of the choice.
 * @param {string} [options.help] A sentence below the tiles.
 * @param {string} options.value The current value.
 * @param {boolean} options.canUpdate Whether the value can be changed.
 * @param {'large' | 'normal' | 'compact'} [options.size] How large the tiles and their pictures are.
 * @param {{ value: string, label: string, hint?: string, visual: () => Node }[]} options.options The values.
 * @returns {{ element: HTMLFieldSetElement, readonly value: string, disabled: boolean }} The tiles and the value.
 */
function tiles({ name, legend, help, value, canUpdate, size = 'normal', options }) {
    const inputs = options.map(option => h('input', {
        type: 'radio', name, value: option.value, class: 'visually-hidden', checked: option.value === value,
        'aria-describedby': option.hint ? `branding-${name}-${option.value.toLowerCase()}` : null
    }));

    const element = h('fieldset', { class: `field tile-picker ${size}`, disabled: !canUpdate },
        h('legend', { text: legend }),
        h('div', { class: 'tile-options' }, options.map((option, index) =>
            h('label', { class: 'tile' },
                inputs[index],
                h('span', { class: 'tile-visual', 'aria-hidden': 'true' }, option.visual()),
                h('span', { class: 'tile-text' },
                    h('span', { class: 'tile-name' }, h('span', { text: option.label }), h('span', { class: 'tile-check', 'aria-hidden': 'true' }, icon('check'))),
                    option.hint ? h('span', { class: 'tile-hint', id: `branding-${name}-${option.value.toLowerCase()}`, text: option.hint }) : null)))),
        help ? h('p', { class: 'help', text: help }) : null);

    return {
        element,
        get value() {
            return inputs.find(input => input.checked)?.value ?? value;
        },
        get disabled() {
            return element.disabled;
        },
        set disabled(disabled) {
            element.disabled = disabled;
        }
    };
}

// The background behind a small card: plain, or with the grid.
function patternThumbnail(grid) {
    return h('span', { class: `pattern-thumb${grid ? ' grid' : ''}` }, h('span', { class: 'pattern-thumb-card' }, h('span'), h('span')));
}

// The greys of a tone: the background, a card on it with a line, and the secondary text.
function toneSwatch(greys) {
    const swatch = h('span', { class: 'tone-thumb' }, h('span', { class: 'tone-thumb-card' }, h('span'), h('span')));

    for (const [key, value] of Object.entries(greys)) {
        swatch.style.setProperty(`--t-${key.replace(/[A-Z]/g, letter => `-${letter.toLowerCase()}`)}`, value);
    }

    return swatch;
}

// A small admin interface in the design: the navigation with the current page, the top bar, two cards and a button.
function designThumbnail(name) {
    const card = () => h('span', { class: 'thumb-card' }, h('span', { class: 'thumb-line strong' }), h('span', { class: 'thumb-line' }), h('span', { class: 'thumb-line short' }));

    return h('span', { class: `design-thumb design-thumb-${name.toLowerCase()}`, 'aria-hidden': 'true' },
        h('span', { class: 'thumb-sidebar' },
            h('span', { class: 'thumb-logo' }),
            h('span', { class: 'thumb-nav active' }),
            h('span', { class: 'thumb-nav' }),
            h('span', { class: 'thumb-nav' }),
            h('span', { class: 'thumb-nav' })),
        h('span', { class: 'thumb-main' },
            h('span', { class: 'thumb-bar' }),
            h('span', { class: 'thumb-title' }),
            h('span', { class: 'thumb-cards' }, card(), card()),
            h('span', { class: 'thumb-button' })));
}

function field(id, label, input, help) {
    return h('div', { class: 'field' },
        h('label', { for: id, text: label }),
        input,
        help ? h('p', { class: 'help', text: help }) : null);
}

function checkbox(name, value, canUpdate) {
    // Older servers do not send the value; it is on by default.
    return h('input', { id: `branding-${name}`, name, type: 'checkbox', checked: value !== false, disabled: !canUpdate, 'aria-describedby': `branding-${name}-help` });
}

function checkField(input, label, help) {
    return h('div', { class: 'field' },
        h('label', { class: 'check' }, input, h('span', { text: label })),
        h('p', { class: 'help', id: `${input.id}-help`, text: help }));
}

function link(name, value, placeholder, canUpdate) {
    return h('input', { id: `branding-${name}`, name, type: 'text', inputmode: 'url', maxlength: 2048, value: value ?? '', placeholder, disabled: !canUpdate });
}


// WCAG 2 contrast, as RgbColor.ContrastWith on the server.
function contrast(first, second) {
    const [lighter, darker] = [luminance(first), luminance(second)].sort((a, b) => b - a);
    return (lighter + 0.05) / (darker + 0.05);
}

function luminance(hex) {
    const [r, g, b] = rgb(hex).map(channel => {
        const value = channel / 255;
        return value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4;
    });

    return (0.2126 * r) + (0.7152 * g) + (0.0722 * b);
}

function rgb(hex) {
    return [1, 3, 5].map(index => parseInt(hex.slice(index, index + 2), 16));
}

// The lightest darker shade that is readable, as Branding.SuggestReadableAccent on the server.
function readableShade(hex) {
    const channels = rgb(hex);

    for (let amount = 0.05; amount < 1; amount += 0.05) {
        const shade = `#${channels.map(channel => Math.round(channel * (1 - amount)).toString(16).padStart(2, '0')).join('')}`;

        if (contrast(shade, '#ffffff') >= minimumContrast) {
            return shade;
        }
    }

    return '#000000';
}
