// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

import { api, query } from '../api.js';
import { badge, button, details, entityHeader, form, formatDate, formDialog, h, hint, initials, pageHeader, pager, panel, relativeTime, table, toast } from '../dom.js';
import { icon } from '../icons.js';
import { apiColumn, apiRolePicker, loadApis } from './api-roles.js';
import { auditLink, confirmed, run } from './common.js';

const pageSize = 25;

const states = ['Active', 'Inactive', 'PendingApproval', 'Deactivated', 'Deleted'];

const stateLabels = { PendingApproval: 'Awaiting approval' };

/**
 * A badge for the State of a User.
 * @param {string} state The State.
 * @returns {HTMLElement} The badge.
 */
export function stateBadge(state) {
    const kind = state === 'Active' ? 'ok' : state === 'Inactive' ? 'neutral' : state === 'PendingApproval' ? 'warn' : 'bad';

    return badge(stateLabels[state] ?? state, kind);
}

function passwordBadge(user, setKind, noneKind) {
    if (user.invitationPending) {
        return badge('Invited', 'warn');
    }

    return user.hasPassword ? badge('Set', setKind) : badge('None', noneKind);
}

/**
 * A User's name with their monogram, for lists.
 * @param {object} user The User.
 * @returns {HTMLElement} The cell content.
 */
export function userCell(user) {
    return h('span', { class: 'person' },
        h('span', { class: 'avatar', 'aria-hidden': 'true', text: initials(user.firstName, user.lastName).toUpperCase() }),
        h('span', { class: 'person-text' },
            h('span', { class: 'person-name', text: `${user.firstName} ${user.lastName}` }),
            h('span', { class: 'person-email', text: user.email })));
}

/**
 * The list of Users with search, filter and paging.
 * @param {object} context The context of the view.
 * @returns {Promise<HTMLElement>} The page.
 */
export async function list(context) {
    const search = context.parameters.get('search') ?? '';
    const state = context.parameters.get('state') ?? '';
    const page = Number(context.parameters.get('page') ?? '1');

    const result = await api('GET', `/users${query({ search, state, page, pageSize })}`);

    const show = changes => {
        const parameters = new URLSearchParams({ search, state, page: '1', ...changes });

        for (const [key, value] of [...parameters]) {
            if (value === '' || (key === 'page' && value === '1')) {
                parameters.delete(key);
            }
        }

        context.navigate(`/users${parameters.size > 0 ? `?${parameters}` : ''}`);
    };

    const searchInput = h('input', { type: 'search', value: search, placeholder: 'Search by email or name', 'aria-label': 'Search' });
    const stateSelect = h('select', { 'aria-label': 'State', onChange: () => show({ search: searchInput.value.trim(), state: stateSelect.value }) },
        h('option', { value: '' }, 'All but deleted'),
        states.map(value => h('option', { value, selected: value === state }, stateLabels[value] ?? value)));

    return h('div', { class: 'stack' },
        pageHeader('Users', 'People who sign in with Authora.',
            context.can('users.create') ? button('New User', () => openCreate(context), 'primary') : null),
        h('section', { class: 'panel flush' },
            h('form', {
                class: 'toolbar-row', role: 'search', onSubmit: event => {
                    event.preventDefault();
                    show({ search: searchInput.value.trim(), state: stateSelect.value });
                }
            },
            h('div', { class: 'search-field' }, icon('search'), searchInput),
            stateSelect,
            h('button', { type: 'submit' }, 'Search')),
            table([
                { label: 'User', render: userCell },
                { label: 'State', render: user => stateBadge(user.state) },
                { label: 'Password', render: user => passwordBadge(user, 'neutral', 'warn') }
            ], result.items, { href: user => `#/users/${user.id}`, empty: search || state ? 'No Users match the search.' : 'No Users exist yet.' }),
            pager(page, pageSize, result.total, next => show({ page: String(next) }))));
}

function openCreate(context) {
    const canInvite = context.me.emailEnabled;

    formDialog({
        title: 'New User',
        description: 'Assign Roles and Groups after the User was created.',
        content: close => {
            const element = createForm(context, canInvite, close);

            if (canInvite) {
                const { invite, password } = element.elements;
                const update = () => {
                    password.closest('.field').hidden = invite.checked;
                    password.disabled = invite.checked;
                };

                invite.addEventListener('change', update);
                update();
            }

            return element;
        }
    });
}

async function saveProfile(context, id, values) {
    const saved = await run(() => api('PUT', `/users/${id}`, values), 'The User was saved.', context);

    if (saved?.invitationSent === false) {
        toast('The new invitation could not be sent. Send it again on this page.', 'error');
    }
}

function createForm(context, canInvite, close) {
    const fields = [
        { name: 'email', label: 'Email', type: 'email', required: true, maxLength: 254 },
        { name: 'firstName', label: 'First name', required: true, maxLength: 50 },
        { name: 'lastName', label: 'Last name', required: true, maxLength: 50 },
        {
            name: 'invite', label: 'Invite by email', type: 'checkbox', value: true,
            help: context.me.passwordEnabled
                ? 'The User gets a link to set up how they sign in. Turn it off to set a password yourself.'
                : 'The User gets a link to set up how they sign in.',
            disabled: !context.me.passwordEnabled
        },
        {
            name: 'password', label: 'Initial password', type: 'password', required: true, minLength: 12, maxLength: 128,
            autocomplete: 'new-password', help: '12 to 128 characters. Give it to the User through a secure channel.'
        }
    ].filter(field => canInvite || field.name !== 'invite');

    return form(fields, 'Create User', async ({ invite, password, ...values }) => {
        try {
            const created = await api('POST', '/users', invite ? values : { ...values, password });

            if (created.invitationSent === false) {
                toast('The User was created, but the invitation could not be sent. Send it again on this page.', 'error');
            } else {
                toast(invite ? 'The User was created and invited.' : 'The User was created.');
            }

            close();
            context.navigate(`/users/${created.id}`);
        } catch (error) {
            toast(error.message, 'error');
        }
    }, { onCancel: close });
}

/**
 * The page of a User.
 * @param {object} context The context of the view.
 * @param {string} id The Id of the User.
 * @returns {Promise<HTMLElement>} The page.
 */
export async function detail(context, id) {
    const [user, roles, groups, permissions, consents, mfa, identities, allRoles, apiRoles, apis] = await Promise.all([
        api('GET', `/users/${id}`),
        api('GET', `/users/${id}/roles`),
        api('GET', `/users/${id}/groups`),
        api('GET', `/users/${id}/permissions`),
        api('GET', `/users/${id}/consents`),
        api('GET', `/users/${id}/mfa`),
        api('GET', `/users/${id}/external-identities`),
        context.can('roles.read') && context.can('users.assign-roles') ? api('GET', '/roles') : Promise.resolve([]),
        api('GET', `/users/${id}/api-roles`),
        loadApis(context, context.can('users.assign-api-roles'))
    ]);

    const deleted = user.state === 'Deleted';
    const locked = user.lockoutEndAt && new Date(user.lockoutEndAt) > new Date();

    return h('div', { class: 'stack' },
        entityHeader({
            kind: 'User',
            title: `${user.firstName} ${user.lastName}`,
            subtitle: user.email,
            monogram: initials(user.firstName, user.lastName),
            status: h('span', { class: 'badge-row' }, stateBadge(user.state), locked ? badge('Locked out', 'warn') : null),
            id: user.id,
            actions: [auditLink(context, 'user', user.id)]
        }),
        h('div', { class: 'grid' },
            panel('Account',
                details([
                    ['Email', user.emailVerified
                        ? h('span', { class: 'badge-row' }, badge('Verified', 'ok'), formatDate(user.emailVerifiedAt))
                        : badge('Not verified', 'warn')],
                    ['Password', passwordBadge(user, 'ok', 'neutral')],
                    ['Way to sign in', deleted || user.invitationPending ? '–' : user.hasSignInMethod ? badge('Available', 'ok') : badge('None', 'bad')],
                    // Chosen by the User on their account page; without one, their browser decides.
                    ['Language', user.locale ?? 'Browser'],
                    ['Last sign-in', relativeTime(user.lastLoginAt)],
                    ['Failed sign-ins', String(user.failedLoginCount)],
                    ['Locked out until', formatDate(user.lockoutEndAt)],
                    ['Created', formatDate(user.createdAt)],
                    ['Modified', formatDate(user.modifiedAt)]
                ]),
                deleted ? null : accessActions(context, user)),
            mfaPanel(context, user, mfa, deleted),
            linkedAccountsPanel(context, user, identities, deleted),
            !deleted && context.can('users.update') ? panel('Profile', form([
                { name: 'email', label: 'Email', type: 'email', required: true, value: user.email, maxLength: 254 },
                { name: 'firstName', label: 'First name', required: true, value: user.firstName, maxLength: 50 },
                { name: 'lastName', label: 'Last name', required: true, value: user.lastName, maxLength: 50 }
            ], 'Save', values => saveProfile(context, id, values)),
            emailVerificationActions(context, user)) : null),
        rolesPanel(context, user, roles, allRoles, deleted),
        apiRolesPanel(context, user, apiRoles, apis, deleted),
        panel('Groups',
            hint('Memberships are managed on the page of the Group.'),
            table([
                { label: 'Group', render: group => group.displayName },
                { label: 'Name', render: group => h('code', { text: group.name }) }
            ], groups, { href: context.can('groups.read') ? group => `#/groups/${group.id}` : undefined, empty: 'The User is in no Group.' })),
        panel('Effective Permissions',
            hint('Everything the User may do, and the Roles that grant it.'),
            table([
                { label: 'Permission', render: permission => h('code', { class: 'token', text: permission.name }) },
                {
                    label: 'Granted by', render: permission => h('span', { class: 'badge-row' }, permission.grantedBy.map(role => role.isDirect
                        ? badge(`${role.displayName} · direct`)
                        : badge(`${role.displayName} · through ${role.groups.map(group => group.displayName).join(', ')}`)))
                }
            ], permissions, { empty: 'The User has no Permissions.' })),
        consentsPanel(context, user, consents),
        !deleted && context.me.passwordEnabled && context.can('users.set-password') ? panel('Password', form([
            {
                name: 'password', label: 'New password', type: 'password', required: true, minLength: 12, maxLength: 128,
                autocomplete: 'new-password', help: 'Signs the User out everywhere and revokes all their tokens.'
            }
        ], 'Set password', async (values, element) => {
            if (await run(() => api('PUT', `/users/${id}/password`, values), 'The password was set.') !== undefined) {
                element.reset();
            }
        }), passwordResetActions(user)) : null);
}

function passwordResetActions(user) {
    if (user.state === 'Deactivated' || user.state === 'PendingApproval' || user.invitationPending) {
        return null;
    }

    return [
        hint('Or let the User choose a new password themselves: a link goes to their email address. Their current password keeps working until they use it.'),
        h('div', { class: 'button-row panel-actions' }, button('Send reset link', async () => {
            if (await confirmed('Send reset link', `Send a password reset link to ${user.email}? Earlier links stop working.`)) {
                run(() => api('POST', `/users/${user.id}/password-reset`), 'The reset link was sent.');
            }
        }))
    ];
}

function emailVerificationActions(context, user) {
    if (user.emailVerified) {
        return null;
    }

    const actions = [];

    // The invitation verifies the address too.
    if (user.state !== 'Deactivated' && user.state !== 'PendingApproval' && !user.invitationPending) {
        actions.push(button('Send verification link', async () => {
            if (await confirmed('Send verification link', `Send a link to confirm ${user.email}? Earlier links stop working.`)) {
                run(() => api('POST', `/users/${user.id}/email-verification`), 'The verification link was sent.');
            }
        }));
    }

    actions.push(button('Mark as verified', async () => {
        if (await confirmed('Mark as verified', `Mark ${user.email} as verified? Applications may then trust that it belongs to this User. Only do this if you know it does.`)) {
            run(() => api('POST', `/users/${user.id}/email-verified`), 'The email address was marked as verified.', context);
        }
    }));

    return [
        hint(user.invitationPending
            ? 'The email address is verified once the User accepts the invitation. Changing it sends a new invitation.'
            : 'The email address is not verified. Changing it resets the verification and sends a new link.'),
        h('div', { class: 'button-row panel-actions' }, actions)
    ];
}

function accessActions(context, user) {
    if (user.state === 'PendingApproval') {
        return approvalActions(context, user);
    }

    const actions = [];

    if (user.invitationPending && user.state !== 'Deactivated' && context.me.emailEnabled && context.can('users.create')) {
        actions.push(button('Send invitation again', async () => {
            if (await confirmed('Send invitation', `Send a new invitation to ${user.email}? Earlier invitations stop working.`)) {
                run(() => api('POST', `/users/${user.id}/invitation`), 'The invitation was sent.');
            }
        }));
    }

    if (!user.invitationPending && !user.hasSignInMethod && user.state !== 'Deactivated' && context.me.emailEnabled && context.can('users.create')) {
        actions.push(button('Send setup link', async () => {
            if (await confirmed('Send setup link', `Send ${user.email} a link to set up how they sign in? Earlier links stop working.`)) {
                run(() => api('POST', `/users/${user.id}/invitation`), 'The setup link was sent.');
            }
        }));
    }

    if (context.can('users.manage-access')) {
        if (user.state === 'Deactivated') {
            actions.push(button('Activate', () => run(() => api('POST', `/users/${user.id}/activate`), 'The User was activated.', context)));
        } else {
            actions.push(button('Deactivate', async () => {
                if (await confirmed('Deactivate', `Deactivate ${user.email}? The User is signed out everywhere and cannot sign in until activated again.`)) {
                    run(() => api('POST', `/users/${user.id}/deactivate`), 'The User was deactivated.', context);
                }
            }));
        }

        if (user.failedLoginCount > 0 || user.lockoutEndAt) {
            actions.push(button('Unlock', () => run(() => api('POST', `/users/${user.id}/unlock`), 'The User was unlocked.', context)));
        }

        actions.push(button('Sign out everywhere', async () => {
            if (await confirmed('Sign out everywhere',`Revoke all Sessions and tokens of ${user.email}? The User has to sign in again in every application.`)) {
                run(() => api('POST', `/users/${user.id}/revoke-sessions`), 'All Sessions and tokens were revoked.', context);
            }
        }));
    }

    if (context.can('users.delete') && user.id !== context.me.id) {
        actions.push(button('Delete', async () => {
            if (await confirmed('Delete', `Delete ${user.email}? This cannot be undone.`)) {
                run(() => api('DELETE', `/users/${user.id}`), 'The User was deleted.')
                    .then(result => result !== undefined && context.navigate('/users'));
            }
        }, 'destructive'));
    }

    return actions.length > 0 ? h('div', { class: 'button-row panel-actions' }, actions) : null;
}

// A self-registered User who waits for approval is approved, or rejected by deleting the account.
function approvalActions(context, user) {
    const actions = [];

    if (context.can('users.manage-access')) {
        actions.push(button('Approve', async () => {
            const notice = context.me.emailEnabled ? ' They get an email that they can sign in now.' : '';

            if (await confirmed('Approve', `Approve ${user.email}? The User can sign in from now on.${notice}`)) {
                run(() => api('POST', `/users/${user.id}/approve`), 'The User was approved.', context);
            }
        }, 'primary'));
    }

    if (context.can('users.delete')) {
        actions.push(button('Reject and delete', async () => {
            if (await confirmed('Reject and delete', `Reject the registration of ${user.email} and delete the account? This cannot be undone. The person is not told.`)) {
                run(() => api('DELETE', `/users/${user.id}`), 'The registration was rejected and the User deleted.')
                    .then(result => result !== undefined && context.navigate('/users'));
            }
        }, 'destructive'));
    }

    return [
        hint('The User registered themselves and cannot sign in until an administrator approves the account.'),
        actions.length > 0 ? h('div', { class: 'button-row panel-actions' }, actions) : null
    ];
}

function mfaPanel(context, user, mfa, deleted) {
    const app = mfa.authenticatorApp;
    const codes = mfa.recoveryCodes;
    const passkeys = mfa.passkeys ?? [];
    const canChange = !deleted && context.can('users.reset-mfa');
    const canReset = canChange && (app || codes || passkeys.length > 0);

    return panel('Two-step verification',
        details([
            ['Authenticator app', app
                ? h('span', { class: 'badge-row' }, badge('On', 'ok'), formatDate(app.enrolledAt))
                : badge('Off', 'neutral')],
            ['Last code', app ? relativeTime(app.lastUsedAt) : '–'],
            ['Recovery codes left', codes ? `${codes.remaining} of ${codes.total}` : '–'],
            ['Last recovery code', codes ? relativeTime(codes.lastUsedAt) : '–'],
            ['Passkeys', passkeys.length > 0 ? badge(`${passkeys.length}`, 'ok') : badge('None', 'neutral')]
        ]),
        passkeys.length > 0 ? table([
            { label: 'Passkey', render: passkey => passkey.name },
            { label: 'Kind', render: passkey => badge(passkey.isSynced ? 'Synced' : 'Device-bound', 'neutral') },
            { label: 'Added', render: passkey => formatDate(passkey.createdAt) },
            { label: 'Last used', render: passkey => relativeTime(passkey.lastUsedAt) },
            {
                label: '', class: 'actions-cell', render: passkey => canChange
                    ? button('Remove', async () => {
                        if (await confirmed('Remove passkey', `Remove the passkey "${passkey.name}" of ${user.email}? The User is signed out everywhere.`)) {
                            run(() => api('DELETE', `/users/${user.id}/passkeys/${passkey.id}`), 'The passkey was removed.', context);
                        }
                    }, 'small destructive')
                    : null
            }
        ], passkeys) : null,
        canReset ? [
            hint('Resetting removes the authenticator app, the recovery codes and all passkeys, e.g. after the User lost their phone. They then sign in without a second step until they set up a new one. If the passkey was their only way to sign in, send them a setup link afterwards.'),
            h('div', { class: 'button-row panel-actions' }, button('Reset two-step verification', async () => {
                if (await confirmed('Reset two-step verification', `Remove the authenticator app, the recovery codes and the passkeys of ${user.email}? The User is signed out everywhere and can then sign in without a second step.`)) {
                    run(() => api('DELETE', `/users/${user.id}/mfa`), 'Two-step verification was reset.', context);
                }
            }, 'destructive'))
        ] : null);
}

function linkedAccountsPanel(context, user, identities, deleted) {
    const canRemove = !deleted && context.can('users.manage-access');

    return panel('Linked accounts',
        hint(user.hasPassword
            ? 'Accounts at identity providers the User signs in with, in addition to the password.'
            : user.invitationPending
                ? 'The User was invited and has not chosen a password yet. They can link accounts after their first sign-in.'
                : 'The User has no password. An account that is their only way to sign in cannot be removed.'),
        table([
            { label: 'Provider', render: identity => identity.isProviderEnabled ? identity.providerName : h('span', { class: 'badge-row' }, identity.providerName, badge('Disabled', 'bad')) },
            { label: 'Email at link time', class: 'secondary', render: identity => identity.email ?? '–' },
            { label: 'Linked', render: identity => formatDate(identity.createdAt) },
            { label: 'Last used', render: identity => relativeTime(identity.lastUsedAt) },
            {
                label: '', class: 'actions-cell', render: identity => canRemove
                    ? button('Remove', async () => {
                        if (await confirmed('Remove linked account', `Remove the ${identity.providerName} account of ${user.email}? It can no longer be used to sign in. Existing Sessions stay; use "Sign out everywhere" to end them.`)) {
                            run(() => api('DELETE', `/users/${user.id}/external-identities/${identity.id}`), 'The linked account was removed.', context);
                        }
                    }, 'small destructive')
                    : null
            }
        ], identities, {
            href: context.can('identity-providers.read') ? identity => `#/identity-providers/${identity.providerId}` : undefined,
            empty: 'No accounts are linked.'
        }));
}

function rolesPanel(context, user, roles, allRoles, deleted) {
    const canAssign = context.can('users.assign-roles') && !deleted;
    const assigned = new Set(roles.filter(role => role.isDirect).map(role => role.id));
    const available = allRoles.filter(role => !assigned.has(role.id));
    const roleSelect = h('select', { 'aria-label': 'Role' }, available.map(role => h('option', { value: role.id }, `${role.displayName} (${role.name})`)));

    return panel('Roles',
        table([
            { label: 'Role', render: role => role.displayName },
            { label: 'From', render: role => h('span', { class: 'badge-row' }, role.isDirect ? badge('Direct', 'ok') : null, role.groups.map(group => badge(group.displayName))) },
            {
                label: '', class: 'actions-cell', render: role => canAssign && role.isDirect
                    ? button('Remove', () => run(() => api('DELETE', `/users/${user.id}/roles/${role.id}`), 'The Role was removed.', context), 'small')
                    : null
            }
        ], roles, { href: context.can('roles.read') ? role => `#/roles/${role.id}` : undefined, empty: 'The User has no Roles.' }),
        canAssign && available.length > 0
            ? h('div', { class: 'inline add-row' },
                roleSelect,
                button('Assign Role', () => run(() => api('PUT', `/users/${user.id}/roles/${roleSelect.value}`), 'The Role was assigned.', context), 'primary'))
            : null);
}

function apiRolesPanel(context, user, apiRoles, apis, deleted) {
    const canAssign = context.can('users.assign-api-roles') && !deleted;
    const assigned = new Set(apiRoles.filter(apiRole => apiRole.isDirect).map(apiRole => apiRole.id));

    return panel('API Roles',
        hint('Roles that APIs define for themselves. Tokens meant for an API carry the User\'s Roles of that API in the roles claim.'),
        table([
            { label: 'Role', render: apiRole => h('span', { class: 'badge-row' }, apiRole.displayName, h('code', { text: apiRole.name })) },
            apiColumn(context),
            { label: 'From', render: apiRole => h('span', { class: 'badge-row' }, apiRole.isDirect ? badge('Direct', 'ok') : null, apiRole.groups.map(group => badge(group.displayName))) },
            {
                label: '', class: 'actions-cell', render: apiRole => canAssign && apiRole.isDirect
                    ? button('Remove', () => run(() => api('DELETE', `/users/${user.id}/api-roles/${apiRole.id}`), 'The Role was removed.', context), 'small')
                    : null
            }
        ], apiRoles, { empty: 'The User has no Roles of APIs.' }),
        canAssign ? apiRolePicker(context, apis, assigned, `/users/${user.id}/api-roles`) : null);
}

function consentsPanel(context, user, consents) {
    const canRevoke = context.can('users.manage-access');

    return panel('Consents',
        hint('The applications the User allowed to access their account. Revoking a Consent also revokes the application\'s tokens for the User, who is asked again on the next sign-in.'),
        table([
            { label: 'Client', render: consent => consent.clientName },
            { label: 'Scopes', render: consent => h('span', { class: 'badge-row' }, consent.scopes.map(scope => h('code', { class: 'token', text: scope.name }))) },
            { label: 'Allowed', render: consent => formatDate(consent.createdAt) },
            {
                label: '', class: 'actions-cell', render: consent => canRevoke
                    ? button('Revoke', async () => {
                        if (await confirmed('Revoke Consent', `Revoke the Consent of ${user.email} for ${consent.clientName}? Its tokens for the User stop working.`)) {
                            run(() => api('DELETE', `/users/${user.id}/consents/${consent.clientId}`), 'The Consent was revoked.', context);
                        }
                    }, 'small')
                    : null
            }
        ], consents, { href: context.can('clients.read') ? consent => `#/clients/${consent.clientId}` : undefined, empty: 'The User has not allowed any application.' }));
}
