// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace Authora.Infrastructure.Persistence;

/// <summary>
///     Helpers to tell apart and handle the causes of a failed save.
/// </summary>
internal static class DbUpdateExceptionExtensions
{
    /// <summary>
    ///     The detail the API also returns for a unique violation that reaches it unhandled.
    /// </summary>
    public const string UniqueViolationMessage = "The resource conflicts with an existing resource.";

    /// <summary>
    ///     Checks whether the save failed because a unique index or primary key was violated, e.g. by a concurrent
    ///     request that inserted the same row first.
    /// </summary>
    /// <param name="exception">The exception of the failed save.</param>
    /// <returns>True if a unique index or primary key was violated.</returns>
    public static bool IsUniqueViolation(this DbUpdateException exception)
    {
        return exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
    }

    /// <summary>
    ///     Saves the changes, leaving out rows that another request deleted in the meantime, e.g. the deliveries of a
    ///     webhook that was deleted while they were sent.
    /// </summary>
    /// <param name="context">The DbContext with the changes.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the changes of the remaining rows are saved.</returns>
    /// <exception cref="DbUpdateConcurrencyException">Thrown when a row was changed, not deleted, by another request.</exception>
    public static async Task SaveChangesOfExistingRowsAsync(this AuthoraContext context, CancellationToken cancellationToken)
    {
        while (true)
        {
            try
            {
                await context.SaveChangesAsync(cancellationToken);

                return;
            }
            catch (DbUpdateConcurrencyException exception)
            {
                var foundDeleted = false;

                foreach (var entry in exception.Entries)
                {
                    if (await entry.GetDatabaseValuesAsync(cancellationToken) is null)
                    {
                        entry.State = EntityState.Detached;
                        foundDeleted = true;
                    }
                }

                // Every further attempt has fewer rows, so this ends.
                if (!foundDeleted)
                {
                    throw;
                }
            }
        }
    }
}
