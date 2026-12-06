// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

import { api } from '../api.js';
import { badge, button, details, entityHeader, form, formatDate, formDialog, h, hint, initials, onceOnlyValue, pageHeader, pager, panel, table, toast } from '../dom.js';
import { auditLink, confirmed, emptyToNull, filteredTable, run } from './common.js';

const pageSize = 50;

const outcomes = [
    { value: '', label: 'Succeeded and failed' },
    { value: 'Succeeded', label: 'Succeeded only' },
    { value: 'Failed', label: 'Failed only' }
];

const disabledLabels = {
    Manual: 'Disabled',
    Gone: 'Disabled: endpoint gone',
    TooManyFailures: 'Disabled: too many failures'
};

const deliveryStates = {
    Pending: { label: 'Pending', kind: 'warn' },
    Delivered: { label: 'Delivered', kind: 'ok' },
    GivenUp: { label: 'Given up', kind: 'bad' }
};

/**
 * The webhooks that receive audit events.
 * @param {object} context The context of the view.
 * @returns {Promise<HTMLElement>} The page.
 */
export async function list(context) {
    const webhooks = await api('GET', '/webhooks');

    return h('div', { class: 'stack' },
        pageHeader('Webhooks', 'Send audit events to your own systems as signed HTTPS requests. Failed deliveries are retried; a webhook whose endpoint keeps failing is disabled.',
            context.can('webhooks.manage') ? button('New webhook', () => openCreate(context), 'primary') : null),
        filteredTable(context, {
            rows: webhooks,
            columns: [
                { label: 'Name', render: webhook => webhook.name },
                { label: 'Endpoint', class: 'secondary', render: webhook => h('code', { class: 'token', text: webhook.url }) },
                { label: 'Status', render: webhook => statusBadge(webhook) },
                { label: 'Events', class: 'secondary', render: webhook => eventsText(webhook) }
            ],
            href: webhook => `#/webhooks/${webhook.id}`,
            empty: 'No webhooks yet.',
            placeholder: 'Search by name, endpoint or event',
            searchIn: webhook => [webhook.name, webhook.url, ...webhook.eventTypes],
            filters: [{
                name: 'status',
                label: 'Status',
                all: 'All statuses',
                options: [{ value: 'enabled', label: 'Enabled' }, { value: 'disabled', label: 'Disabled' }],
                test: (webhook, value) => (value === 'enabled' ? webhook.isEnabled : !webhook.isEnabled)
            }]
        }));
}

/**
 * The page of a webhook: its settings, and its recent deliveries.
 * @param {object} context The context of the view.
 * @param {string} id The Id of the webhook.
 * @returns {Promise<HTMLElement>} The page.
 */
export async function detail(context, id) {
    const page = Number(context.parameters.get('page') ?? '1');
    const [webhook, deliveries] = await Promise.all([
        api('GET', `/webhooks/${id}`),
        api('GET', `/webhooks/${id}/deliveries?page=${page}&pageSize=${pageSize}`)
    ]);

    const canManage = context.can('webhooks.manage');
    const actions = canManage
        ? [
            button(webhook.isEnabled ? 'Disable' : 'Enable', () => toggle(context, webhook), 'small'),
            button('Send test event', () => sendTest(webhook), 'small'),
            button('Edit', () => openEdit(context, webhook), 'small'),
            button('Rotate secret', () => rotate(context, webhook), 'small'),
            button('Delete', () => remove(context, webhook), 'small destructive')
        ]
        : [];

    return h('div', { class: 'stack' },
        entityHeader({
            title: webhook.name,
            subtitle: webhook.url,
            monogram: initials(webhook.name),
            kind: 'Webhook',
            status: statusBadge(webhook),
            id: webhook.id,
            actions: [auditLink(context, 'webhook', webhook.id), ...actions]
        }),
        h('div', { class: 'grid' },
            panel('Webhook',
                details([
                    ['Endpoint', h('code', { class: 'token', text: webhook.url })],
                    ['Events', eventsText(webhook)],
                    ['Created', formatDate(webhook.createdAt)],
                    ['Changed', formatDate(webhook.updatedAt)],
                    ['Failed webhooks in a row', String(webhook.consecutiveGivenUp)]
                ])),
            panel('Signing',
                hint('Each request carries webhook-id, webhook-timestamp and webhook-signature headers (Standard Webhooks). The signature is an HMAC-SHA256 of "id.timestamp.body" with the secret, base64 encoded.'),
                details([
                    ['Previous secret valid until', webhook.previousSecretExpiresAt ? formatDate(webhook.previousSecretExpiresAt) : null]
                ]))),
        panel('Deliveries',
            hint('Newest first. A delivery is retried with growing delays until the endpoint answers with a 2xx status, or it is given up.'),
            table([
                { label: 'Event', render: delivery => h('code', { class: 'token', text: delivery.eventType }) },
                { label: 'Status', render: delivery => deliveryBadge(delivery) },
                { label: 'Attempts', render: delivery => String(delivery.attempts) },
                { label: 'Last response', class: 'secondary', render: delivery => delivery.lastStatusCode ? `HTTP ${delivery.lastStatusCode}` : (delivery.lastError ?? '–') },
                { label: 'Created', class: 'secondary', render: delivery => formatDate(delivery.createdAt) },
                { label: 'Next attempt or finished', class: 'secondary', render: delivery => formatDate(delivery.deliveredAt ?? delivery.givenUpAt ?? delivery.nextAttemptAt) }
            ], deliveries.items, { empty: 'Nothing has been sent to this webhook yet.' }),
            pager(page, pageSize, deliveries.total, next => context.navigate(`/webhooks/${id}?page=${next}`))));
}

function statusBadge(webhook) {
    if (webhook.isEnabled) {
        return badge('Enabled', 'ok');
    }

    return badge(disabledLabels[webhook.disabledReason] ?? 'Disabled', webhook.disabledReason === 'Manual' ? 'neutral' : 'bad');
}

function deliveryBadge(delivery) {
    const state = deliveryStates[delivery.status] ?? { label: delivery.status, kind: '' };
    return badge(state.label, state.kind);
}

function eventsText(webhook) {
    const types = webhook.eventTypes.length > 0 ? webhook.eventTypes.join(', ') : 'All events';

    return webhook.outcome ? `${types}, ${webhook.outcome.toLowerCase()} only` : types;
}

// Event types may be separated by commas, spaces or new lines.
function parseEventTypes(text) {
    return text.split(/[\s,]+/).filter(Boolean);
}

function webhookFields(values) {
    return {
        name: values.name,
        url: values.url,
        eventTypes: parseEventTypes(values.eventTypes),
        outcome: emptyToNull(values.outcome)
    };
}

function webhookFormFields(webhook) {
    return [
        { name: 'name', label: 'Name', required: true, maxLength: 100, value: webhook?.name ?? '', help: 'For your reference, e.g. SIEM.' },
        {
            name: 'url',
            label: 'Endpoint URL',
            required: true,
            maxLength: 2048,
            value: webhook?.url ?? '',
            help: 'An https:// address that Authora can reach. Addresses in private or loopback networks are refused.'
        },
        {
            name: 'eventTypes',
            label: 'Event types',
            type: 'textarea',
            value: webhook ? webhook.eventTypes.join('\n') : '',
            help: 'One per line or separated by commas, e.g. user.* or client.created. Use a trailing .* for a whole area. Leave empty for every event.'
        },
        {
            name: 'outcome',
            label: 'Outcome',
            type: 'select',
            value: webhook?.outcome ?? '',
            options: outcomes,
            help: 'Only events with this outcome are sent. Failed sign-ins and refused requests are the usual reason to pick "Failed only".'
        }
    ];
}

function openCreate(context) {
    formDialog({
        title: 'New webhook',
        description: 'Authora sends every matching audit event as a signed HTTPS POST request.',
        content: close => form(webhookFormFields(), 'Create webhook', async values => {
            const created = await run(() => api('POST', '/webhooks', webhookFields(values)), 'The webhook was created.');

            if (created) {
                close();
                showNewSecret(context, created.id, created.secret, 'The webhook was created. Its signing secret is shown once: store it where your receiver can read it.');
            }
        }, { onCancel: close })
    });
}

function openEdit(context, webhook) {
    formDialog({
        title: 'Edit webhook',
        description: 'Changing the endpoint does not change the signing secret; rotate it separately.',
        content: close => form(webhookFormFields(webhook), 'Save', async values => {
            const updated = await run(() => api('PUT', `/webhooks/${webhook.id}`, webhookFields(values)), 'The webhook was saved.');

            if (updated !== undefined) {
                close();
                await context.reload();
            }
        }, { onCancel: close })
    });
}

// The secret is only in this response, so it is shown in a dialog that stays open until the User copies it.
function showNewSecret(context, id, secret, description) {
    formDialog({
        title: 'Signing secret',
        description,
        content: close => h('div', {},
            onceOnlyValue('Signing secret', secret),
            h('div', { class: 'button-row form-actions' },
                button('Done', () => {
                    close();
                    context.navigate(`/webhooks/${id}`);
                }, 'primary')))
    });
}

async function toggle(context, webhook) {
    const enabling = !webhook.isEnabled;

    if (!enabling && !(await confirmed('Disable', `Disable the webhook "${webhook.name}"? Pending deliveries are given up as they come due, and nothing is sent until it is enabled again.`))) {
        return;
    }

    run(
        () => api('POST', `/webhooks/${webhook.id}/${enabling ? 'enable' : 'disable'}`),
        enabling ? 'The webhook was enabled.' : 'The webhook was disabled.',
        context);
}

async function sendTest(webhook) {
    try {
        const result = await api('POST', `/webhooks/${webhook.id}/test`);

        if (result.accepted) {
            toast(`The test event was accepted (HTTP ${result.statusCode}).`);
        } else {
            toast(result.error ?? `The endpoint answered HTTP ${result.statusCode ?? 'with no response'}, not with a 2xx status.`, 'error');
        }
    } catch (error) {
        toast(error.message, 'error');
    }
}

async function rotate(context, webhook) {
    if (!(await confirmed('Rotate secret', `Rotate the signing secret of "${webhook.name}"? The new secret is shown once. For 24 hours every request is signed with both secrets, so the receiver can switch without losing deliveries.`))) {
        return;
    }

    const rotated = await run(() => api('POST', `/webhooks/${webhook.id}/rotate-secret`), 'A new signing secret was created.', context);

    if (rotated) {
        showNewSecret(context, webhook.id, rotated.secret, 'Switch your receiver to the new secret. The old one keeps working for 24 hours.');
    }
}

async function remove(context, webhook) {
    if (!(await confirmed('Delete', `Delete the webhook "${webhook.name}"? Its deliveries are deleted too, and nothing more is sent to its endpoint. This cannot be undone.`))) {
        return;
    }

    const deleted = await run(() => api('DELETE', `/webhooks/${webhook.id}`), 'The webhook was deleted.');

    if (deleted !== undefined) {
        context.navigate('/webhooks');
    }
}
