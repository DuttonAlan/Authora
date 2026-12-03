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

    // The API whose Roles the Role list shows, or null while they load or after loading failed. Assigning checks it,
    // so a Role of a previously chosen API can never be assigned.
    let loadedApiId = null;

    const roleSelect = h('select', { 'aria-label': 'Role of the API', disabled: true });
    const assign = button('Assign Role', () => {
        if (loadedApiId === null || loadedApiId !== apiSelect.value || roleSelect.value === '') {
            return undefined;
        }

        return run(() => api('PUT', `${path}/${roleSelect.value}`), 'The Role was assigned.', context);
    }, 'primary');
    assign.disabled = true;

    const apiSelect = h('select', { 'aria-label': 'API', onChange: () => load() },
        apis.map(client => h('option', { value: client.id }, client.name)));

    async function load() {
        const apiId = apiSelect.value;

        // Nothing of the previous API stays selectable while the Roles of this one load.
        loadedApiId = null;
        replace(roleSelect, h('option', { value: '' }, 'Loading…'));
        roleSelect.disabled = true;
        assign.disabled = true;

        let apiRoles;

        try {
            apiRoles = await api('GET', `/clients/${apiId}/api-roles`);
        } catch (error) {
            if (apiSelect.value === apiId) {
                replace(roleSelect, h('option', { value: '' }, 'Roles could not be loaded'));
                toast(error.message, 'error');
            }

            return;
        }

        // A response for an API that is no longer chosen, e.g. one that finished after a later request.
        if (apiSelect.value !== apiId) {
            return;
        }

        const available = apiRoles.filter(apiRole => apiRole.clientId === apiId && !assignedIds.has(apiRole.id));

        replace(roleSelect, available.length > 0
            ? available.map(apiRole => h('option', { value: apiRole.id }, `${apiRole.displayName} (${apiRole.name})`))
            : h('option', { value: '' }, 'No Role left to assign'));

        loadedApiId = apiId;
        roleSelect.disabled = available.length === 0;
        assign.disabled = available.length === 0;
    }

    load();

    return h('div', { class: 'inline add-row' }, apiSelect, roleSelect, assign);
}
