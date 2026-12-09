// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Exceptions;
using Authora.Core.Application.Users.RecoverAdministrator;

namespace Authora.Api.Commands;

/// <summary>
///     The command <c>recover-admin &lt;email&gt;</c>, run on the server instead of starting it.
/// </summary>
internal static class RecoverAdministratorCommand
{
    /// <summary>
    ///     The first argument that selects the command.
    /// </summary>
    public const string Name = "recover-admin";

    /// <summary>
    ///     Recovers the administrator and prints the link to set a new password.
    /// </summary>
    /// <param name="services">The services of the application, which is not started.</param>
    /// <param name="args">The arguments, starting with <see cref="Name"/>.</param>
    /// <param name="output">Receives the link.</param>
    /// <param name="error">Receives the error messages.</param>
    /// <returns>The exit code: 0 for success, 1 if the User cannot be recovered, 2 for wrong arguments.</returns>
    public static async Task<int> RunAsync(IServiceProvider services, string[] args, TextWriter output, TextWriter error)
    {
        if (args is not [Name, var email] || string.IsNullOrWhiteSpace(email))
        {
            await error.WriteLineAsync($"Usage: {Name} <email of the administrator>");

            return 2;
        }

        await using var scope = services.CreateAsyncScope();

        try
        {
            var response = await scope.ServiceProvider.GetRequiredService<RecoverAdministratorService>().ExecuteAsync(email);

            await output.WriteLineAsync("The second factors of the administrator were removed, and all their sessions ended.");
            if (response.SignInPolicyChanged)
            {
                await output.WriteLineAsync("Sign-in with only a password was turned on for all users, so the administrator can get in. Check the sign-in settings afterwards.");
            }

            await output.WriteLineAsync($"Open this link until {response.ExpiresAt:yyyy-MM-dd HH:mm} UTC to set a new password. It works once:");
            await output.WriteLineAsync(response.Link.AbsoluteUri);

            return 0;
        }
        catch (Exception exception) when (exception is NotFoundException or ConflictException)
        {
            await error.WriteLineAsync(exception.Message);

            return 1;
        }
    }
}
