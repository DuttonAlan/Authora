// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

import { api } from '../api.js';
import { basePath } from '../auth.js';
import { button, formatDate, h, hint, pageHeader, panel, replace } from '../dom.js';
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
            panel('Preview', hint('The light appearance of the sign-in page on a wide screen, as Users see it once you save.'), preview.element)));
}

function stylePanel(context, branding, canUpdate, preview) {
    const productName = h('input', { id: 'branding-name', name: 'productName', required: true, maxlength: 60, value: branding.productName, placeholder: 'e.g. Acme Corporation', disabled: !canUpdate });
    const colorPicker = h('input', { id: 'branding-accent-picker', type: 'color', value: branding.accentColor, disabled: !canUpdate, 'aria-label': 'Pick the accent color' });
    const colorText = h('input', { id: 'branding-accent', name: 'accentColor', required: true, pattern: '#[0-9a-fA-F]{6}', maxlength: 7, value: branding.accentColor, disabled: !canUpdate, 'aria-describedby': 'branding-contrast' });
    const contrast = h('p', { class: 'help', id: 'branding-contrast', role: 'status' });
    const tone = select('neutralTone', branding.neutralTone, [['Warm', 'Warm, like paper'], ['Neutral', 'Neutral grey'], ['Cool', 'Cool, slightly blue']], canUpdate);
    const corners = select('cornerStyle', branding.cornerStyle, [['Sharp', 'Sharp'], ['Rounded', 'Rounded'], ['Round', 'Round']], canUpdate);
    const scheme = select('colorScheme', branding.colorScheme, [['System', 'Follow the system'], ['Light', 'Always light'], ['Dark', 'Always dark']], canUpdate);
    const layout = select('layout', branding.layout, [['Centered', 'Centered column'], ['Card', 'Card on the background'], ['Split', 'Split with the background']], canUpdate);
    const privacy = link('privacyUrl', branding.privacyUrl, 'https://example.com/privacy', canUpdate);
    const terms = link('termsUrl', branding.termsUrl, 'https://example.com/terms', canUpdate);
    const support = link('supportUrl', branding.supportUrl, 'https://example.com/help or mailto:help@example.com', canUpdate);
    const showTarget = checkbox('showSignInTarget', branding.showSignInTarget, canUpdate);

    const update = () => {
        const accent = colorText.value.trim().toLowerCase();
        const valid = /^#[0-9a-f]{6}$/.test(accent);

        if (valid) {
            colorPicker.value = accent;
        }

        preview.update({
            productName: productName.value.trim() || branding.productName,
            accent: valid ? accent : null,
            tone: tone.value,
            corners: corners.value,
            layout: layout.value,
            links: [[privacy, 'Privacy'], [terms, 'Terms'], [support, 'Help']].filter(([input]) => input.value.trim()).map(([, label]) => label),
            showTarget: showTarget.checked
        });
        showContrast(contrast, valid ? accent : null, suggestion => {
            colorText.value = suggestion;
            update();
        });
    };

    colorPicker.addEventListener('input', () => {
        colorText.value = colorPicker.value;
        update();
    });

    for (const input of [productName, colorText, tone, corners, scheme, layout, privacy, terms, support, showTarget]) {
        input.addEventListener('input', update);
    }

    update();

    const element = h('form', { class: 'form' },
        field('branding-name', 'Organization or product name', productName, 'Replaces "Authora" at the top of every page and in the browser tab, e.g. the name of your company. "Powered by Authora" stays at the bottom of every page.'),
        h('div', { class: 'field' },
            h('label', { for: 'branding-accent', text: 'Accent color' }),
            h('div', { class: 'inline color-field' }, colorPicker, colorText),
            contrast),
        field(tone.id, 'Greys', tone, 'The tone of backgrounds, lines and secondary text.'),
        field(corners.id, 'Corners', corners),
        field(scheme.id, 'Light or dark', scheme, 'The admin interface always follows the system.'),
        field(layout.id, 'Layout', layout, 'For the sign-in, consent and sign-out pages. On narrow screens, Split shows the column only.'),
        h('div', { class: 'subsection' },
            h('h3', { text: 'Application on the sign-in page' }),
            checkField(showTarget, 'Name the application on the sign-in page',
                'When a User comes from an application, the sign-in and two-step verification pages show its logo, name and address. The consent screen always names it, because the User decides there.')),
        h('div', { class: 'subsection' },
            h('h3', { text: 'Links at the bottom of every page' }),
            field(privacy.id, 'Privacy policy', privacy),
            field(terms.id, 'Terms of use', terms),
            field(support.id, 'Help', support, 'HTTPS links; Help may also be a mailto: address. Leave a field empty to hide the link.')),
        canUpdate ? h('div', { class: 'button-row form-actions' }, h('button', { type: 'submit', class: 'primary' }, 'Save')) : null);

    element.addEventListener('submit', event => {
        event.preventDefault();
        run(() => api('PUT', '/branding', {
            productName: productName.value,
            accentColor: colorText.value.trim(),
            neutralTone: tone.value,
            cornerStyle: corners.value,
            colorScheme: scheme.value,
            layout: layout.value,
            privacyUrl: emptyToNull(privacy.value),
            termsUrl: emptyToNull(terms.value),
            supportUrl: emptyToNull(support.value),
            showSignInTarget: showTarget.checked
        }), 'The appearance was saved. The pages show it at once.', context);
    });

    return panel('Style',
        branding.modifiedAt ? hint(`Last changed ${formatDate(branding.modifiedAt)}.`) : hint('The defaults of Authora apply.'),
        element);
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
        update({ productName, accent, tone, corners, layout, links, showTarget }) {
            name.textContent = productName;
            asideName.textContent = productName;
            replace(footerLinks, links.join(' · '));
            footerLinks.hidden = links.length === 0;
            target.hidden = !showTarget;
            element.className = `brand-preview-frame preview-${layout.toLowerCase()}`;

            const greys = tones[tone] ?? tones.Cool;

            for (const [key, value] of Object.entries(greys)) {
                element.style.setProperty(`--p-${key.replace(/[A-Z]/g, letter => `-${letter.toLowerCase()}`)}`, value);
            }

            element.style.setProperty('--p-radius', radii[corners] ?? radii.Rounded);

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

function select(name, value, options, canUpdate) {
    return h('select', { id: `branding-${name}`, name, disabled: !canUpdate },
        options.map(([optionValue, label]) => h('option', { value: optionValue, selected: optionValue === value }, label)));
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
