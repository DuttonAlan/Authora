// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

// Calls the admin API. The admin interface uses only these documented endpoints, the same ones every other Client
// uses; the server checks every Permission itself. The Access Token stays in the HttpOnly cookie of the
// backend for frontend, which the server turns into the Bearer token.

import { adminHeader, basePath, refresh, signIn } from './auth.js';

/**
 * An error response of the admin API.
 */
export class ApiError extends Error {
    /**
     * @param {number} status The HTTP status code.
     * @param {string} message A message for the User.
     */
    constructor(status, message) {
        super(message);
        this.status = status;
    }
}

/**
 * Calls the admin API.
 * @param {string} method The HTTP method.
 * @param {string} path The path below /api, e.g. "/users".
 * @param {object} [body] The JSON body.
 * @returns {Promise<any>} The parsed response, or null for 204 No Content.
 * @throws {ApiError} If the API answers with an error.
 */
export async function api(method, path, body) {
    let response = await send(method, path, body);

    // The Access Token expired or was revoked early, e.g. after the User's Roles changed. Try once more.
    if (response.status === 401 && await refresh()) {
        response = await send(method, path, body);
    }

    // A token without a second factor while multi-factor authentication is required for administrators (RFC 9470):
    // signing in again steps up the Session, or lets the User set up a second factor first.
    if (response.status === 401
        || (response.status === 403 && response.headers.get('WWW-Authenticate')?.includes('insufficient_user_authentication'))) {
        await signIn();
    }

    if (response.status === 204) {
        return null;
    }

    const content = await response.json().catch(() => null);

    if (!response.ok) {
        throw new ApiError(response.status, describe(response.status, content));
    }

    return content;
}

/**
 * Builds a query string from the parameters that are set.
 * @param {object} parameters The parameters.
 * @returns {string} The query string with "?", or an empty string.
 */
export function query(parameters) {
    const entries = Object.entries(parameters).filter(([, value]) => value !== null && value !== undefined && value !== '');
    return entries.length > 0 ? `?${new URLSearchParams(entries)}` : '';
}

/**
 * Downloads a file from the admin API, e.g. the audit export, and saves it. Errors are shown like those of api().
 * @param {string} path The path below /api, including the query string.
 * @param {string} filename The name the file is saved as.
 * @returns {Promise<void>} Resolves once the download started.
 * @throws {ApiError} If the API answers with an error.
 */
export async function download(path, filename) {
    let response = await send('GET', path, undefined, 'application/x-ndjson');

    if (response.status === 401 && await refresh()) {
        response = await send('GET', path, undefined, 'application/x-ndjson');
    }

    if (response.status === 401) {
        await signIn();
    }

    if (!response.ok) {
        const problem = await response.json().catch(() => null);
        throw new ApiError(response.status, describe(response.status, problem));
    }

    const url = URL.createObjectURL(await response.blob());
    const link = document.createElement('a');
    link.href = url;
    link.download = filename;
    document.body.appendChild(link);
    link.click();
    link.remove();
    // Some browsers still read the blob after the click; it is released a little later.
    setTimeout(() => URL.revokeObjectURL(url), 1000);
}

async function send(method, path, body, accept = 'application/json') {
    const headers = { Accept: accept, ...adminHeader };

    if (body !== undefined) {
        headers['Content-Type'] = 'application/json';
    }

    return await fetch(`${basePath()}/api${path}`, {
        method,
        headers,
        body: body === undefined ? undefined : JSON.stringify(body),
        // Sends the cookie with the tokens. The server only uses it together with the header above.
        credentials: 'same-origin'
    });
}

function describe(status, problem) {
    if (status === 403) {
        // A missing Permission has no body; a change that would give out more rights than the User holds says why.
        return problem?.detail ?? 'You do not have the Permission for this action.';
    }

    if (status === 429) {
        return 'Too many requests. Wait a moment and try again.';
    }

    if (problem?.errors) {
        return Object.values(problem.errors).flat().join(' ');
    }

    return problem?.detail ?? problem?.title ?? `The request failed (${status}).`;
}
