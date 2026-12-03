// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

// API Roles are the Roles an API (a Client with a Resource Identifier) defines for its own authorization. They are
// assigned to Users and Groups and released as "roles" only in tokens meant for their API. They are defined on the
// page of the API, see clients.js.

import { api } from '../api.js';
import { button, h, replace, toast } from '../dom.js';
import { run } from './common.js';

/**
 * Loads the APIs whose Roles can be assigned, if the User may read Clients.
 * @param {object} context The context of the view.
 * @param {boolean} canAssign Whether the User may assign API Roles on the page.
 * @returns {Promise<Array<object>>} The Clients with a Resource Identifier, ordered by Name, or an empty list.
 */
export async function loadApis(context, canAssign) {
    if (!canAssign || !context.can('clients.read')) {
        return [];
    }

    const clients = await api('GET', '/clients');
    return clients.filter(client => client.resourceIdentifier).sort((a, b) => a.name.localeCompare(b.name));
}

/**
 * The column with the API of an API Role, linked to its page if the User may read Clients.
 * @param {object} context The context of the view.
 * @returns {object} The column for table().
 */
export function apiColumn(context) {
    return {
        label: 'API',
        render: apiRole => context.can('clients.read')
            ? h('a', { href: `#/clients/${apiRole.clientId}`, text: apiRole.clientName })
            : apiRole.clientName
    };
}

/**
 * A row to assign an API Role: choose the API, then one of its Roles that is not assigned yet.
 * @param {object} context The context of the view.
 * @param {Array<object>} apis The APIs to choose from, see loadApis().
 * @param {Set<string>} assignedIds The Ids of the API Roles that are already assigned.
 * @param {string} path The path to PUT the chosen API Role to, without its Id, e.g. "/groups/{id}/api-roles".
 * @returns {HTMLElement|null} The row, or null if there is no API.
 */
export function apiRolePicker(context, apis, assignedIds, path) {
    if (apis.length === 0) {
        return null;
    }

    const roleSelect = h('select', { 'aria-label': 'Role of the API', disabled: true });
    const assign = button('Assign Role', () => run(() => api('PUT', `${path}/${roleSelect.value}`), 'The Role was assigned.', context), 'primary');
    assign.disabled = true;

    const apiSelect = h('select', {
        'aria-label': 'API',
        onChange: () => load().catch(error => toast(error.message, 'error'))
    }, apis.map(client => h('option', { value: client.id }, client.name)));

    async function load() {
        const apiRoles = (await api('GET', `/clients/${apiSelect.value}/api-roles`)).filter(apiRole => !assignedIds.has(apiRole.id));

        replace(roleSelect, apiRoles.length > 0
            ? apiRoles.map(apiRole => h('option', { value: apiRole.id }, `${apiRole.displayName} (${apiRole.name})`))
            : h('option', { value: '' }, 'No Role left to assign'));

        roleSelect.disabled = apiRoles.length === 0;
        assign.disabled = apiRoles.length === 0;
    }

    load().catch(error => toast(error.message, 'error'));

    return h('div', { class: 'inline add-row' }, apiSelect, roleSelect, assign);
}
