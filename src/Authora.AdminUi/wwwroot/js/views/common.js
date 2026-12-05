// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

import { confirmDialog, h, toast } from '../dom.js';
import { icon } from '../icons.js';

/**
 * Runs a change, shows whether it succeeded and shows the current state afterwards.
 * @param {() => Promise<any>} action The change.
 * @param {string} successMessage The message shown after success.
 * @param {object} [context] The context of the view; if given, the view is shown again.
 * @returns {Promise<any>} The result of the action, or undefined if it failed.
 */
export async function run(action, successMessage, context) {
    try {
        const result = await action();
        toast(successMessage);

        if (context) {
            await context.reload();
        }

        return result;
    } catch (error) {
        toast(error.message, 'error');
        return undefined;
    }
}

/**
 * Asks before a change that cannot be undone or that weakens security.
 * @param {string} action The label of the button that performs the change, e.g. "Delete".
 * @param {string} message The question and what happens, e.g. "Delete alice@example.com? This cannot be undone.".
 * @returns {Promise<boolean>} True if the User chose the action.
 */
export function confirmed(action, message) {
    // The first sentence is the question, the rest explains what happens.
    const end = message.search(/[?.](\s|$)/);
    const title = end === -1 ? message : message.slice(0, end + 1);
    const rest = end === -1 ? '' : message.slice(end + 1).trim();

    return confirmDialog({ title, message: rest, confirmLabel: action });
}

/**
 * A link to the audit log, filtered by the object of a page.
 * @param {object} context The context of the view.
 * @param {string} targetType The kind of object, e.g. "user".
 * @param {string} targetId The Id of the object.
 * @returns {HTMLElement|null} The link, or null without the Permission to read the audit log.
 */
export function auditLink(context, targetType, targetId) {
    if (!context.can('audit.read')) {
        return null;
    }

    const parameters = new URLSearchParams({ targetType, targetId });
    return h('a', { class: 'button', href: `#/audit?${parameters}` }, icon('audit'), 'Show audit log');
}

/**
 * Converts an empty text to null, e.g. for optional fields.
 * @param {string} value The text.
 * @returns {string|null} The trimmed text, or null if it is empty.
 */
export function emptyToNull(value) {
    const trimmed = (value ?? '').trim();
    return trimmed === '' ? null : trimmed;
}

/**
 * A file field for an image that is sent to the API Base64-encoded, e.g. a logo.
 * @param {object} options The field.
 * @param {string} options.id The id of the input.
 * @param {string} options.label The label.
 * @param {string} options.help What the image must be.
 * @param {number} options.maxBytes The largest size the server accepts.
 * @param {(image: string) => Promise<any>} options.onImage Called with the Base64-encoded image.
 * @param {boolean} [options.disabled] Whether the field is disabled.
 * @returns {HTMLElement} The field.
 */
export function imageField({ id, label, help, maxBytes, onImage, disabled = false }) {
    const input = h('input', { id, type: 'file', accept: 'image/png,image/jpeg,image/webp', disabled, 'aria-describedby': `${id}-help` });

    input.addEventListener('change', async () => {
        const file = input.files?.[0];

        if (!file) {
            return;
        }

        if (file.size > maxBytes) {
            toast(`The image must not be larger than ${maxBytes >= 1024 * 1024 ? `${maxBytes / 1024 / 1024} MiB` : `${maxBytes / 1024} KiB`}.`, 'error');
            input.value = '';
            return;
        }

        await onImage(await readBase64(file));
    });

    return h('div', { class: 'field' },
        h('label', { for: id, text: label }),
        input,
        h('p', { class: 'help', id: `${id}-help`, text: help }));
}

function readBase64(file) {
    return new Promise((resolve, reject) => {
        const reader = new FileReader();
        reader.onload = () => resolve(String(reader.result).split(',', 2)[1] ?? '');
        reader.onerror = () => reject(reader.error);
        reader.readAsDataURL(file);
    });
}
