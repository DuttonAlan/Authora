// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Reflection;

namespace Authora.Core.Application.Users.SetPassword;

/// <summary>
///     The most common passwords that are long enough for the <see cref="PasswordPolicy"/>, from the embedded list
///     <c>common-passwords.txt</c>. Attackers try these first.
/// </summary>
internal static class CommonPasswords
{
    private const string ResourceName = "Authora.Core.common-passwords.txt";

    private static readonly Lazy<HashSet<string>> Passwords = new(Load);

    /// <summary>
    ///     Whether a password is in the list. Case does not matter.
    /// </summary>
    /// <param name="password">The password.</param>
    /// <returns><see langword="true"/> if it is a common password.</returns>
    public static bool Contains(string password) => Passwords.Value.Contains(password);

    private static HashSet<string> Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded resource '{ResourceName}' is missing.");
        using var reader = new StreamReader(stream);

        var passwords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        while (reader.ReadLine() is { } password)
        {
            passwords.Add(password);
        }

        return passwords;
    }
}
