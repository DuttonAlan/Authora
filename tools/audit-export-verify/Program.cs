// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Tools.AuditExportVerify;

// Verifies an NDJSON audit export offline: every line's hash, the links between consecutive lines, and the trailer.
// Usage: audit-export-verify <export.ndjson | -> [--previous-hash <hash>]
// Exit codes: 0 verified, 1 verification failed, 2 usage error.

string? path = null;
string? previousHash = null;

for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--previous-hash" when i + 1 < args.Length:
            previousHash = args[++i];
            break;

        case "-h" or "--help":
            PrintUsage();
            return 0;

        default:
            if (path is not null)
            {
                PrintUsage();
                return 2;
            }

            path = args[i];
            break;
    }
}

if (path is null)
{
    PrintUsage();
    return 2;
}

if (path != "-" && !File.Exists(path))
{
    Console.Error.WriteLine($"error: no file at '{path}'");

    return 2;
}

using var reader = path == "-" ? new StreamReader(Console.OpenStandardInput()) : new StreamReader(path);

var result = AuditExportVerifier.Verify(reader, previousHash);

foreach (var error in result.Errors)
{
    Console.Error.WriteLine($"error: {error}");
}

if (result.Errors.Count > 0)
{
    Console.Error.WriteLine($"FAILED: {result.Errors.Count} problem(s) in {result.Events} event line(s).");

    return 1;
}

Console.WriteLine(result.Summary);

return 0;

static void PrintUsage()
{
    Console.Error.WriteLine("Usage: audit-export-verify <export.ndjson | -> [--previous-hash <hash>]");
    Console.Error.WriteLine("  --previous-hash  the chain hash the export must continue from (the previous export's chain head)");
}
