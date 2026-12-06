// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

import { api } from '../api.js';
import { badge, button, formatDate, h, hint, pageHeader, panel, table } from '../dom.js';
import { icon } from '../icons.js';
import { confirmed, run } from './common.js';

const states = {
    Next: { label: 'Next', kind: 'warn' },
    Active: { label: 'Active', kind: 'ok' },
    Retired: { label: 'Retired', kind: 'neutral' },
    Removed: { label: 'Removed', kind: '' },
    Revoked: { label: 'Revoked', kind: 'bad' },
    Published: { label: 'Published', kind: 'neutral' }
};

/**
 * The keys that sign ID Tokens, Logout Tokens and JWT Access Tokens, with their schedule.
 * @param {object} context The context of the view.
 * @returns {Promise<HTMLElement>} The page.
 */
export async function show(context) {
    const signingKeys = await api('GET', '/signing-keys');
    const automatic = signingKeys.keyManagement === 'Automatic';
    const canRotate = automatic && context.can('signing-keys.rotate');
    const next = signingKeys.keys.find(key => key.state === 'Next');
    const automaticKeys = signingKeys.keys.filter(key => key.source === 'Automatic');
    const fileKeys = signingKeys.keys.filter(key => key.source === 'File');

    return h('div', { class: 'stack' },
        pageHeader('Signing keys', automatic
            ? 'Authora generates, publishes, rotates and retires these keys itself.'
            : 'The keys come from key files, which you create and replace.',
        canRotate && !next ? button('Rotate now', () => rotate(context), 'primary') : null,
        context.can('audit.read') ? h('a', { class: 'button', href: '#/audit?targetType=signing-key' }, icon('audit'), 'Show audit log') : null),
        automatic ? panel('Keys Authora manages',
            hint('A next key is published before it signs, so Clients that cache the JWKS know it in time. A retired key stays published until the tokens it signed have expired.'),
            table([
                { label: 'Key Id', render: key => h('code', { class: 'token', text: key.keyId }) },
                { label: 'State', render: key => stateBadge(key) },
                { label: 'Created', class: 'secondary', render: key => formatDate(key.createdAt) },
                { label: 'Signs from', render: key => formatDate(key.activatesAt) },
                { label: 'Signs until', render: key => formatDate(key.retiresAt) },
                { label: 'Removed', class: 'secondary', render: key => formatDate(key.revokedAt ?? key.removedAt ?? key.removesAt) },
                { label: '', render: key => canRotate && ['Next', 'Active', 'Retired'].includes(key.state) ? button('Revoke', () => revoke(context, key), 'small destructive') : null }
            ], automaticKeys, { empty: 'No keys yet.' })) : null,
        fileKeys.length > 0 ? panel(automatic ? 'Key files' : 'Keys',
            hint(automatic
                ? 'Keys of Authora:Oidc:AdditionalKeyPaths, published until you remove them from the configuration, e.g. once the tokens of the last key file have expired.'
                : 'Rotate them by replacing the files, see "Rotate signing keys" in the documentation. To let Authora manage its keys, set Authora:Oidc:KeyManagement to Automatic.'),
            table([
                { label: 'Key Id', render: key => h('code', { class: 'token', text: key.keyId }) },
                { label: 'State', render: key => stateBadge(key) },
                { label: 'Algorithm', class: 'secondary', render: key => key.algorithm }
            ], fileKeys)) : null);
}

function stateBadge(key) {
    const state = states[key.state] ?? { label: key.state, kind: '' };
    return badge(state.label, state.kind);
}

async function rotate(context) {
    if (await confirmed('Rotate now', 'Start a rotation now? A new key is published at once and signs after the publish lead (Authora:Oidc:AutomaticKeys:PublishLead); the active key retires then.')) {
        run(() => api('POST', '/signing-keys/rotate'), 'A new key was published. It signs after the publish lead.', context);
    }
}

async function revoke(context, key) {
    const consequence = key.state === 'Active'
        ? 'It is removed from the JWKS at once, and another key signs from now on without a lead time. Every token it signed stops validating once Clients fetch the JWKS again, and Clients that cached the JWKS reject the new tokens until they do. Users may have to sign in again.'
        : key.state === 'Next'
            ? 'It is removed from the JWKS at once and never signs. A new next key is created when the rotation is due.'
            : 'It is removed from the JWKS at once. Tokens it signed that have not expired yet stop validating once Clients fetch the JWKS again.';

    if (await confirmed('Revoke key', `Revoke the ${key.state.toLowerCase()} key ${key.keyId}? ${consequence} This cannot be undone.`)) {
        run(() => api('POST', `/signing-keys/${key.id}/revoke`), 'The key was revoked.', context);
    }
}
