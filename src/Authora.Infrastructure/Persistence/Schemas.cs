// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain;

namespace Authora.Infrastructure.Persistence;

/// <summary>
///     Names of the database schemas and shared column sizes.
/// </summary>
internal static class Schemas
{
    /// <summary>
    ///     Users, Groups, Clients, Roles, Permissions and Scopes, and the settings: Branding, policies and email texts.
    /// </summary>
    public const string Identity = "identity";

    /// <summary>
    ///     The OAuth runtime state: Sessions, Authorization Codes, Consents, Grants, Access Tokens and Refresh Tokens,
    ///     the one-time tokens of email links, the self-registrations that wait for confirmation, the outbox of back-channel logout notifications, the webhooks with their
    ///     outbox and deliveries, and the signing keys Authora manages itself.
    /// </summary>
    public const string Auth = "auth";

    /// <summary>
    ///     The audit log. A schema of its own, so database permissions can allow the application
    ///     only to insert and delete. Tables whose rows are updated, e.g. those of the webhooks, belong in <see cref="Auth"/>.
    /// </summary>
    public const string Audit = "audit";

    /// <summary>
    ///     Maximum length of a stored hash of a code or token (SHA-256, Base64Url encoded: 43 characters).
    /// </summary>
    public const int HashMaxLength = 64;

    /// <summary>
    ///     Maximum length of a space-delimited list of Scopes.
    /// </summary>
    public const int ScopeMaxLength = ScopeList.MaxLength;
}
