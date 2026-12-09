// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

import { api } from '../api.js';
import { form, h, hint, pageHeader, panel, toast } from '../dom.js';
import { auditLink, confirmed, run } from './common.js';

/**
 * How Users sign in: which ways are on, and when a second step is needed.
 * @param {object} context The context of the view.
 * @returns {Promise<HTMLElement>} The page.
 */
export async function show(context) {
    const policy = await api('GET', '/sign-in-policy');
    const disabled = !context.can('sign-in-policy.update');
    const needsEmail = policy.emailEnabled ? '' : ' Needs email delivery, which is not configured.';

    const element = form([
        {
            name: 'passwordEnabled', label: 'Email and password', type: 'checkbox', value: policy.passwordEnabled, disabled,
            help: 'Users enter their email address and password.'
        },
        {
            name: 'emailCodeEnabled', label: 'Email and code', type: 'checkbox', value: policy.emailCodeEnabled,
            disabled: disabled || (!policy.emailEnabled && !policy.emailCodeEnabled),
            help: `Users get a code at their verified email address instead of entering a password.${needsEmail}`
        },
        {
            name: 'passkeyEnabled', label: 'Passkey', type: 'checkbox', value: policy.passkeyEnabled, disabled,
            help: 'Users sign in with a passkey alone. It counts as both steps. Some passkeys added before you turn this on may only work as a second step.'
        },
        {
            name: 'requireMfa', label: 'Require a second step for everyone', type: 'checkbox', value: policy.requireMfa, disabled,
            help: 'Users without an authenticator app or passkey set one up at their next sign-in. Otherwise only Users who have one are asked for it.'
        },
        {
            name: 'emailCodeAfterPassword', label: 'Send a code by email after the password', type: 'checkbox', value: policy.emailCodeAfterPassword,
            disabled: disabled || (!policy.emailEnabled && !policy.emailCodeAfterPassword),
            help: `For Users without an authenticator app or passkey. It does not count as multi-factor authentication, because whoever controls the mailbox can also reset the password.${needsEmail}`
        }
    ], 'Save', values => save(context, values));

    const boxes = element.elements;
    const update = () => {
        if (!boxes.passwordEnabled.checked) {
            boxes.emailCodeAfterPassword.checked = false;
        }
    };

    boxes.passwordEnabled.addEventListener('change', update);
    boxes.emailCodeAfterPassword.addEventListener('change', update);

    if (disabled) {
        element.querySelector('button[type="submit"]').hidden = true;
    }

    return h('div', { class: 'stack' },
        pageHeader('Sign-in', 'How every User signs in, also to this admin interface.',
            auditLink(context, 'sign-in-policy', '00000000-0000-0000-0000-000000000001')),
        panel('Ways to sign in',
            hint('Changes apply from the next sign-in on. Accounts at identity providers are turned on and off under Identity providers.'),
            element));
}

async function save(context, values) {
    let preview;

    try {
        preview = await api('POST', '/sign-in-policy/preview', values);
    } catch (error) {
        toast(error.message, 'error');

        return;
    }

    const count = preview.usersWithoutSignIn;

    if (count > 0 && !await confirmed('Save', `Save these settings? ${count} ${count === 1 ? 'User has' : 'Users have'} no way to sign in with them and will need a setup link, which you send on the page of each User.`)) {
        return;
    }

    await run(() => api('PUT', '/sign-in-policy', values), 'The sign-in settings were saved.', context);
}
