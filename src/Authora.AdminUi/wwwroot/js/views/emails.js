// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

import { api } from '../api.js';
import { basePath } from '../auth.js';
import { badge, button, form, formatDate, h, hint, pageHeader, panel, replace, table } from '../dom.js';
import { auditLink, confirmed, emptyToNull, run } from './common.js';

// The same syntax as the server (EmailText): {{name}}, with optional spaces inside the braces.
const placeholderPattern = /\{\{([^{}]*)\}\}/g;

/**
 * The list of the emails Authora sends.
 * @param {object} context The context of the view.
 * @returns {Promise<HTMLElement>} The page.
 */
export async function list(context) {
    const emails = await api('GET', '/email-templates');

    return h('div', { class: 'stack' },
        pageHeader('Emails', 'The texts of the emails Authora sends. Their layout follows the Appearance: the product name or logo and the accent color.'),
        panel(null,
            hint('Choose an email to change its texts. Texts you do not change stay the built-in ones.'),
            table([
                { label: 'Email', render: email => email.name },
                { label: 'When it is sent', class: 'secondary', render: email => email.description },
                { label: 'Texts', render: email => email.customizedLanguages.length > 0
                    ? badge(`Changed: ${email.customizedLanguages.map(languageName).join(', ')}`, 'ok')
                    : badge('Built-in', 'neutral') },
                { label: 'Changed', class: 'secondary', render: email => email.customized ? formatDate(email.modifiedAt) : '' }
            ], emails, { href: email => `#/emails/${email.type}` })));
}

/**
 * The editor of the texts of an email, with a preview that follows every change before it is saved.
 * @param {object} context The context of the view.
 * @param {string} type The email, e.g. "password-reset".
 * @param {string} [language] The language of the texts, e.g. "de"; the default language if left out.
 * @returns {Promise<HTMLElement>} The page.
 */
export async function detail(context, type, language) {
    const email = await api('GET', `/email-templates/${encodeURIComponent(type)}${language ? `?language=${encodeURIComponent(language)}` : ''}`);
    // Every change is for the language shown, as the server spells it.
    const path = `/email-templates/${encodeURIComponent(type)}?language=${encodeURIComponent(email.language)}`;
    const canUpdate = context.can('email-templates.update');
    const hasButton = email.action === 'Link';
    const known = new Set(email.placeholders.map(placeholder => placeholder.name));
    const preview = previewOf(email);
    const warning = h('p', { class: 'help warning', role: 'status' });

    const fields = [
        { name: 'subject', label: 'Subject', value: changed(email, 'subject'), maxLength: 200, placeholder: email.defaults.subject, disabled: !canUpdate },
        { name: 'intro', label: 'Before the link', type: 'textarea', value: changed(email, 'intro'), maxLength: 2000, placeholder: email.defaults.intro, disabled: !canUpdate,
            help: 'With the greeting. Separate paragraphs with an empty line.' },
        hasButton
            ? { name: 'buttonText', label: 'Button', value: changed(email, 'buttonText'), maxLength: 60, placeholder: email.defaults.buttonText, disabled: !canUpdate }
            : null,
        { name: 'outro', label: 'After the link', type: 'textarea', value: changed(email, 'outro'), maxLength: 2000, placeholder: email.defaults.outro, disabled: !canUpdate }
    ].filter(Boolean);

    if (email.action === 'Code') {
        fields[1].label = 'Before the code';
        fields[fields.length - 1].label = 'After the code';
    } else if (email.action === 'None') {
        fields[1].label = 'Text';
        fields[1].help = 'Separate paragraphs with an empty line.';
        fields[fields.length - 1].label = 'Closing';
    }

    const editor = form(fields, 'Save', values => run(
        () => api('PUT', path, texts(values, hasButton)),
        'The texts were saved. The next email uses them.',
        context));

    const submitRow = editor.querySelector('.form-actions');
    submitRow.before(warning);
    submitRow.hidden = !canUpdate;

    // Placeholders are inserted where the cursor was last, by default before the link.
    let target = editor.elements.intro;
    const update = () => {
        const values = readTexts(editor, fields, email);
        preview.update(values);
        showUnknown(warning, values, known);
    };

    for (const definition of fields) {
        const input = editor.elements[definition.name];
        input.addEventListener('input', update);
        input.addEventListener('focus', () => { target = input; });
    }

    if (hasButton || email.action === 'Code') {
        editor.elements.intro.rows = 5;
    }

    update();

    const insert = name => {
        const text = `{{${name}}}`;
        const start = target.selectionStart ?? target.value.length;
        const end = target.selectionEnd ?? start;

        target.setRangeText(text, start, end, 'end');
        target.focus();
        update();
    };

    const placeholders = h('ul', { class: 'placeholder-list' }, email.placeholders.map(placeholder => h('li', {},
        canUpdate
            ? h('button', { type: 'button', class: 'small', title: 'Insert at the cursor', onClick: () => insert(placeholder.name) },
                h('code', { text: `{{${placeholder.name}}}` }))
            : h('code', { text: `{{${placeholder.name}}}` }),
        h('span', { class: 'placeholder-description', text: placeholder.description }),
        placeholder.example ? h('span', { class: 'placeholder-example', text: `e.g. ${placeholder.example}` }) : null)));

    const sendTest = canUpdate
        ? button('Send test email', () => run(
            () => api('POST', path.replace('?', '/test?'), texts(readValues(editor, fields), hasButton)),
            `A test email with these texts was sent to ${context.me.email}.`))
        : null;

    const reset = canUpdate && email.customized
        ? button('Reset to default', async () => {
            if (await confirmed('Reset', `Reset the ${languageName(email.language)} texts of the email "${email.name}" to the built-in ones? Your texts are removed.`)) {
                await run(() => api('DELETE', path), 'The built-in texts apply again.', context);
            }
        }, 'destructive')
        : null;

    const action = { Link: 'the button with the link', Code: 'the code', None: 'nothing' }[email.action];

    // The texts of each offered language are separate. An email in a language without changed texts uses the changed
    // texts of the default language, if any, so it never mixes languages.
    const languageSelect = email.languages.length > 1
        ? h('select', { 'aria-label': 'Language', onChange: event => { window.location.hash = `#/emails/${type}/${event.target.value}`; } },
            email.languages.map(code => h('option', { value: code, selected: code === email.language }, languageName(code))))
        : null;
    const fallback = email.language !== email.defaultLanguage && !email.customized
        ? ` Until you change them, emails in ${languageName(email.language)} use the changed ${languageName(email.defaultLanguage)} texts, if there are any, otherwise these built-in ones.`
        : '';

    return h('div', { class: 'stack' },
        pageHeader(email.name, email.description, languageSelect, sendTest, reset, auditLink(context, 'email-template', email.type)),
        h('div', { class: 'appearance' },
            h('div', { class: 'stack' },
                panel('Texts',
                    hint(`Plain text: HTML is shown as typed. An empty field uses the built-in text, shown greyed out. Between the texts, Authora inserts ${action}; it cannot be removed.${email.customized ? ` Changed ${formatDate(email.modifiedAt)}.` : ''}${fallback}`),
                    editor),
                panel('Placeholders',
                    hint('Replaced with the values of each email. Other placeholders are rejected when you save.'),
                    placeholders)),
            h('div', { class: 'appearance-preview' },
                panel('Preview', hint('With sample values, as the email shows in a mail client. It follows every change.'), preview.element))));
}

// The name of a language in English, e.g. "German" for "de", like the rest of the admin interface.
function languageName(code) {
    try {
        return new Intl.DisplayNames(['en'], { type: 'language' }).of(code) ?? code;
    } catch {
        return code;
    }
}

// A field starts empty while its text is the built-in one, which it then shows greyed out. So saving after changing one
// text sends the others as null, and they keep following the built-in texts, also when a later version improves them.
function changed(email, name) {
    const text = email.texts[name];

    return text === email.defaults[name] ? '' : text;
}

// The texts for the API: an empty text keeps the built-in one, and only emails with a link have a button.
function texts(values, hasButton) {
    return {
        subject: emptyToNull(values.subject),
        intro: emptyToNull(values.intro),
        buttonText: hasButton ? emptyToNull(values.buttonText) : null,
        outro: emptyToNull(values.outro)
    };
}

function readValues(editor, fields) {
    return Object.fromEntries(fields.map(definition => [definition.name, editor.elements[definition.name].value]));
}

// The texts that apply: an empty field shows the built-in text, as the server does.
function readTexts(editor, fields, email) {
    const values = readValues(editor, fields);

    return {
        subject: values.subject?.trim() || email.defaults.subject,
        intro: values.intro?.trim() || email.defaults.intro,
        buttonText: values.buttonText?.trim() || email.defaults.buttonText,
        outro: values.outro?.trim() || email.defaults.outro
    };
}

function showUnknown(element, values, known) {
    const unknown = new Set();

    for (const text of Object.values(values)) {
        for (const match of (text ?? '').matchAll(placeholderPattern)) {
            if (!known.has(match[1].trim())) {
                unknown.add(match[0]);
            }
        }
    }

    element.textContent = unknown.size > 0
        ? `Unknown ${unknown.size === 1 ? 'placeholder' : 'placeholders'} ${[...unknown].join(', ')}. Saving is refused until ${unknown.size === 1 ? 'it is' : 'they are'} removed.`
        : '';
    element.hidden = unknown.size === 0;
}

/**
 * The email as a mail client shows it, built like the server lays it out (EmailRenderer). The accent color is set as
 * a custom property through the CSS object model, which the Content Security Policy allows, unlike style attributes.
 */
function previewOf(email) {
    const values = new Map(email.placeholders.map(placeholder => [placeholder.name, placeholder.example]));
    const subject = h('strong');
    const intro = h('div');
    const outro = h('div');
    const buttonLabel = h('span', { class: 'email-preview-button' });

    const action = {
        Link: [buttonLabel, h('p', { class: 'email-preview-url', text: email.preview.link })],
        Code: [h('p', { class: 'email-preview-code', text: email.preview.code })],
        None: []
    }[email.action] ?? [];

    const brand = email.preview.logoUrl
        ? h('img', { src: `${basePath()}${email.preview.logoUrl}`, alt: email.preview.productName })
        : h('span', { text: email.preview.productName });

    const element = h('div', { class: 'email-preview-frame' },
        h('p', { class: 'email-preview-subject' }, h('span', { class: 'email-preview-label', text: 'Subject' }), subject),
        h('div', { class: 'email-preview' },
            h('p', { class: 'email-preview-brand' }, brand),
            h('div', { class: 'email-preview-card' }, intro, action, outro)));

    element.style.setProperty('--e-accent', email.preview.accentColor);

    return {
        element,
        update(texts) {
            subject.textContent = fill(texts.subject, values);
            replace(intro, paragraphs(texts.intro, values));
            replace(outro, paragraphs(texts.outro, values));
            buttonLabel.textContent = texts.buttonText ? fill(texts.buttonText, values) : email.preview.link;
        }
    };
}

// An unknown placeholder stays as typed, as on the server.
function fill(text, values) {
    return (text ?? '').replace(placeholderPattern, (match, name) => values.has(name.trim()) ? values.get(name.trim()) ?? '' : match);
}

// Paragraphs are separated by an empty line; a paragraph with an empty optional placeholder is left out.
function paragraphs(text, values) {
    return (text ?? '').split(/\n[ \t]*\n/)
        .map(paragraph => paragraph.trim())
        .filter(paragraph => paragraph !== '')
        .filter(paragraph => ![...paragraph.matchAll(placeholderPattern)].some(match => values.has(match[1].trim()) && !values.get(match[1].trim())))
        .map(paragraph => h('p', {}, fill(paragraph, values).split('\n').flatMap((line, index) => index === 0 ? [line] : [h('br'), line])));
}
