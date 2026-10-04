using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Employment.Application;
using A.Square.InternalSystem.FileStorage.Infrastructure;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace A.Square.InternalSystem.Bootstrap.Cli;

internal static class Program
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || IsHelp(args[0]))
        {
            PrintHelp();
            return 0;
        }

        try
        {
            return args[0] switch
            {
                "company-workforce" => await RunWorkforceAsync(args[1..]),
                "identity-link" => await RunIdentityLinkAsync(args[1..]),
                "migrate" => await RunMigrateAsync(args[1..]),
                "backup" => await RunBackupAsync(args[1..]),
                "restore" => await RunRestoreAsync(args[1..]),
                "reset" => await RunResetAsync(args[1..]),
                "dev-sample-seed" => await RunSampleSeedAsync(args[1..]),
                _ => FailUsage($"Unknown command '{args[0]}'."),
            };
        }
        catch (Exception ex)
        {
            await WriteResultAsync(CompanyBootstrapResult.Unexpected(Redact(ex.Message)));
            return BootstrapCliExitCodes.Map(CompanyBootstrapOutcomeKind.UnexpectedFailure);
        }
    }

    private static async Task<int> RunWorkforceAsync(string[] args)
    {
        var options = ParseCommonManifestOptions(args);
        if (options.Error is not null)
        {
            return FailUsage(options.Error);
        }

        if (!options.ValidateOnly && !options.DryRun && !options.Apply)
        {
            return FailUsage("Specify --validate-only, --dry-run, or --apply.");
        }

        if ((options.DryRun || options.Apply) && !options.ConfirmCompanyBootstrap)
        {
            return FailUsage("--confirm-company-bootstrap is required for dry-run/apply.");
        }

        var mode = options.ValidateOnly
            ? CompanyBootstrapMode.ValidateOnly
            : options.DryRun
                ? CompanyBootstrapMode.DryRun
                : CompanyBootstrapMode.Apply;

        var (manifest, parseIssues) = CompanyManifestParser.TryParseAndValidateStructure(
            await File.ReadAllTextAsync(options.ManifestPath!));
        if (manifest is null)
        {
            var validation = CompanyBootstrapResult.Validation(parseIssues);
            await WriteResultAsync(validation);
            return BootstrapCliExitCodes.Map(validation.Outcome);
        }

        using var host = CreateHost();
        return await BootstrapCliServiceScope.ExecuteAsync(host, async services =>
        {
            var service = services.GetRequiredService<ICompanyWorkforceBootstrapService>();
            var result = await service.ExecuteAsync(manifest, mode);
            await WriteResultAsync(result);
            return BootstrapCliExitCodes.Map(result.Outcome);
        });
    }

    private static async Task<int> RunIdentityLinkAsync(string[] args)
    {
        var options = ParseCommonManifestOptions(args);
        if (options.Error is not null)
        {
            return FailUsage(options.Error);
        }

        if (!options.ValidateOnly && !options.Apply)
        {
            return FailUsage("Specify --validate-only or --apply.");
        }

        if (options.Apply && !options.ConfirmIdentityLink)
        {
            return FailUsage("--confirm-identity-link is required for apply.");
        }

        var mode = options.ValidateOnly ? CompanyBootstrapMode.ValidateOnly : CompanyBootstrapMode.Apply;
        var (manifest, parseIssues) = CompanyManifestParser.TryParseAndValidateStructure(
            await File.ReadAllTextAsync(options.ManifestPath!));
        if (manifest is null)
        {
            var validation = CompanyBootstrapResult.Validation(parseIssues);
            await WriteResultAsync(validation);
            return BootstrapCliExitCodes.Map(validation.Outcome);
        }

        using var host = CreateHost();
        return await BootstrapCliServiceScope.ExecuteAsync(host, async services =>
        {
            var service = services.GetRequiredService<ICompanyIdentityLinkBootstrapService>();
            var result = await service.ExecuteAsync(manifest, mode);
            await WriteResultAsync(result);
            return BootstrapCliExitCodes.Map(result.Outcome);
        });
    }

    private static async Task<int> RunMigrateAsync(string[] args)
    {
        var confirm = HasFlag(args, "--confirm-dev-migrate");
        if (!confirm)
        {
            return FailUsage("--confirm-dev-migrate is required.");
        }

        using var host = CreateHost();
        return await BootstrapCliServiceScope.ExecuteAsync(host, async services =>
        {
            var environment = services.GetRequiredService<IHostEnvironment>();
            if (environment.IsProduction() || !environment.IsDevelopment())
            {
                await WriteResultAsync(CompanyBootstrapResult.Refused("migrate refuses Production/non-Development."));
                return BootstrapCliExitCodes.Map(CompanyBootstrapOutcomeKind.EnvironmentRefused);
            }

            var database = services.GetRequiredService<InternalSystemDbContext>();
            var connection = database.Database.GetConnectionString() ?? string.Empty;
            var builder = new NpgsqlConnectionStringBuilder(connection);
            if (BootstrapEnvironmentGuard.IsForbiddenDatabaseName(builder.Database ?? string.Empty))
            {
                await WriteResultAsync(CompanyBootstrapResult.Refused("migrate refuses Testcontainers database names."));
                return BootstrapCliExitCodes.Map(CompanyBootstrapOutcomeKind.EnvironmentRefused);
            }

            Console.Error.WriteLine($"Migrating database '{builder.Database}' on '{builder.Host}:{builder.Port}' using central Persistence assembly.");
            await database.Database.MigrateAsync();
            await WriteResultAsync(CompanyBootstrapResult.Success("migrate completed.", 0, 0));
            return 0;
        });
    }

    private static async Task<int> RunBackupAsync(string[] args)
    {
        var output = GetOption(args, "--output");
        if (string.IsNullOrWhiteSpace(output))
        {
            return FailUsage("--output <path> is required.");
        }

        using var host = CreateHost();
        return await BootstrapCliServiceScope.ExecuteAsync(host, async services =>
        {
            var environment = services.GetRequiredService<IHostEnvironment>();
            if (environment.IsProduction() || !environment.IsDevelopment())
            {
                await WriteResultAsync(CompanyBootstrapResult.Refused("backup refuses Production/non-Development."));
                return BootstrapCliExitCodes.Map(CompanyBootstrapOutcomeKind.EnvironmentRefused);
            }

            var database = services.GetRequiredService<InternalSystemDbContext>();
            var builder = new NpgsqlConnectionStringBuilder(database.Database.GetConnectionString());
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
            var exit = await RunPgToolAsync(
                "pg_dump",
                $"--format=custom --file \"{output}\" --dbname=\"{builder.ConnectionString}\"");
            if (exit != 0)
            {
                await WriteResultAsync(CompanyBootstrapResult.Unexpected("pg_dump failed."));
                return 1;
            }

            await WriteResultAsync(CompanyBootstrapResult.Success($"backup written to {output}.", 0, 0));
            return 0;
        });
    }

    private static async Task<int> RunRestoreAsync(string[] args)
    {
        var input = GetOption(args, "--input");
        var target = GetOption(args, "--target-database");
        var confirm = HasFlag(args, "--confirm-restore");
        if (string.IsNullOrWhiteSpace(input) || string.IsNullOrWhiteSpace(target) || !confirm)
        {
            return FailUsage("--input, --target-database, and --confirm-restore are required.");
        }

        using var host = CreateHost();
        return await BootstrapCliServiceScope.ExecuteAsync(host, async services =>
        {
            var environment = services.GetRequiredService<IHostEnvironment>();
            if (environment.IsProduction() || !environment.IsDevelopment())
            {
                await WriteResultAsync(CompanyBootstrapResult.Refused("restore refuses Production/non-Development."));
                return BootstrapCliExitCodes.Map(CompanyBootstrapOutcomeKind.EnvironmentRefused);
            }

            var database = services.GetRequiredService<InternalSystemDbContext>();
            var builder = new NpgsqlConnectionStringBuilder(database.Database.GetConnectionString());
            if (!string.Equals(builder.Database, target, StringComparison.Ordinal))
            {
                await WriteResultAsync(CompanyBootstrapResult.Refused(
                    $"restore target-database '{target}' does not match connection database '{builder.Database}'."));
                return BootstrapCliExitCodes.Map(CompanyBootstrapOutcomeKind.EnvironmentRefused);
            }

            if (BootstrapEnvironmentGuard.IsForbiddenDatabaseName(target))
            {
                await WriteResultAsync(CompanyBootstrapResult.Refused("restore refuses Testcontainers database names."));
                return BootstrapCliExitCodes.Map(CompanyBootstrapOutcomeKind.EnvironmentRefused);
            }

            Console.Error.WriteLine($"Restoring into verified database '{target}'.");
            var exit = await RunPgToolAsync(
                "pg_restore",
                $"--clean --if-exists --dbname=\"{builder.ConnectionString}\" \"{input}\"");
            if (exit != 0)
            {
                await WriteResultAsync(CompanyBootstrapResult.Unexpected("pg_restore failed."));
                return 1;
            }

            await WriteResultAsync(CompanyBootstrapResult.Success("restore completed.", 0, 0));
            return 0;
        });
    }

    private static async Task<int> RunResetAsync(string[] args)
    {
        var target = GetOption(args, "--target-database") ?? CompanyBootstrapConstants.DefaultDevelopmentDatabaseName;
        var confirm = HasFlag(args, "--confirm-reset");
        var understand = HasFlag(args, "--i-understand-destructive");
        var yes = HasFlag(args, "--yes");
        if (!confirm || !understand)
        {
            return FailUsage("--confirm-reset and --i-understand-destructive are required.");
        }

        if (!yes)
        {
            Console.Error.WriteLine($"Type the database name '{target}' to confirm destructive reset:");
            var typed = Console.ReadLine();
            if (!string.Equals(typed, target, StringComparison.Ordinal))
            {
                await WriteResultAsync(CompanyBootstrapResult.Refused("Confirmation text did not match target database."));
                return BootstrapCliExitCodes.Map(CompanyBootstrapOutcomeKind.EnvironmentRefused);
            }
        }

        using var host = CreateHost();
        return await BootstrapCliServiceScope.ExecuteAsync(host, async services =>
        {
            var environment = services.GetRequiredService<IHostEnvironment>();
            if (environment.IsProduction() || !environment.IsDevelopment())
            {
                await WriteResultAsync(CompanyBootstrapResult.Refused("reset refuses Production/non-Development."));
                return BootstrapCliExitCodes.Map(CompanyBootstrapOutcomeKind.EnvironmentRefused);
            }

            if (!string.Equals(target, CompanyBootstrapConstants.DefaultDevelopmentDatabaseName, StringComparison.Ordinal) ||
                BootstrapEnvironmentGuard.IsForbiddenDatabaseName(target))
            {
                await WriteResultAsync(CompanyBootstrapResult.Refused(
                    $"reset only allows the dedicated Development database '{CompanyBootstrapConstants.DefaultDevelopmentDatabaseName}'."));
                return BootstrapCliExitCodes.Map(CompanyBootstrapOutcomeKind.EnvironmentRefused);
            }

            var database = services.GetRequiredService<InternalSystemDbContext>();
            var appBuilder = new NpgsqlConnectionStringBuilder(database.Database.GetConnectionString());
            if (!string.Equals(appBuilder.Database, target, StringComparison.Ordinal))
            {
                await WriteResultAsync(CompanyBootstrapResult.Refused(
                    $"Connection database '{appBuilder.Database}' does not match --target-database '{target}'."));
                return BootstrapCliExitCodes.Map(CompanyBootstrapOutcomeKind.EnvironmentRefused);
            }

            Console.Error.WriteLine($"Dropping and recreating verified Development database '{target}' via maintenance connection.");
            var maintenance = new NpgsqlConnectionStringBuilder(appBuilder.ConnectionString)
            {
                Database = "postgres",
            };

            await using (var connection = new NpgsqlConnection(maintenance.ConnectionString))
            {
                await connection.OpenAsync();
                await using (var terminate = connection.CreateCommand())
                {
                    terminate.CommandText =
                        "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = @db AND pid <> pg_backend_pid();";
                    terminate.Parameters.AddWithValue("db", target);
                    await terminate.ExecuteNonQueryAsync();
                }

                await using (var drop = connection.CreateCommand())
                {
                    drop.CommandText = $"DROP DATABASE IF EXISTS \"{target.Replace("\"", "\"\"", StringComparison.Ordinal)}\";";
                    await drop.ExecuteNonQueryAsync();
                }

                await using (var create = connection.CreateCommand())
                {
                    create.CommandText = $"CREATE DATABASE \"{target.Replace("\"", "\"\"", StringComparison.Ordinal)}\";";
                    await create.ExecuteNonQueryAsync();
                }
            }

            await WriteResultAsync(CompanyBootstrapResult.Success(
                "reset completed. Run migrate, then company-workforce, then optional dev-sample-seed.",
                0,
                0));
            return 0;
        });
    }

    private static async Task<int> RunSampleSeedAsync(string[] args)
    {
        if (!HasFlag(args, "--i-understand-development-only"))
        {
            return FailUsage("--i-understand-development-only is required.");
        }

        using var host = CreateHost();
        return await BootstrapCliServiceScope.ExecuteAsync(host, async services =>
        {
            var service = services.GetRequiredService<IDevelopmentSampleDataService>();
            var result = await service.SeedAsync();
            await WriteResultAsync(result);
            return BootstrapCliExitCodes.Map(result.Outcome);
        });
    }

    private static HostApplicationBuilder CreateHostBuilder()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton<IExternalRequestIdentityAccessor, UnauthenticatedBootstrapIdentityAccessor>();
        builder.Services.AddInternalPersistence(builder.Configuration);
        // Persistence's Projects query reads Chat's project-conversation directory; the tooling host has no Chat module.
        builder.Services.AddSingleton<IChatProjectConversationDirectory, UnavailableChatProjectConversationDirectory>();
        // Tooling composition: same adapters, but nothing is validated or touched until used, so DI validates without a storage root or scanner.
        builder.Services.AddFileStorageInfrastructure(
            builder.Configuration,
            builder.Environment,
            FileStorageCompositionKind.ToolingHost);
        return builder;
    }

    /// <summary>
    /// Test seam for composition-root regression coverage. Production commands use <see cref="CreateHost"/>.
    /// </summary>
    internal static HostApplicationBuilder CreateHostBuilderForTests() => CreateHostBuilder();

    private static IHost CreateHost() => CreateHostBuilder().Build();

    private static ParsedOptions ParseCommonManifestOptions(string[] args)
    {
        var options = new ParsedOptions
        {
            ManifestPath = GetOption(args, "--manifest"),
            ValidateOnly = HasFlag(args, "--validate-only"),
            DryRun = HasFlag(args, "--dry-run"),
            Apply = HasFlag(args, "--apply"),
            ConfirmCompanyBootstrap = HasFlag(args, "--confirm-company-bootstrap"),
            ConfirmIdentityLink = HasFlag(args, "--confirm-identity-link"),
        };

        if (string.IsNullOrWhiteSpace(options.ManifestPath))
        {
            options.Error = "--manifest <path> is required.";
        }

        return options;
    }

    private static string? GetOption(string[] args, string name)
    {
        for (var index = 0; index < args.Length - 1; index++)
        {
            if (string.Equals(args[index], name, StringComparison.Ordinal))
            {
                return args[index + 1];
            }
        }

        return null;
    }

    private static bool HasFlag(string[] args, string name)
    {
        foreach (var arg in args)
        {
            if (string.Equals(arg, name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static async Task WriteResultAsync(CompanyBootstrapResult result)
    {
        var payload = new
        {
            outcome = result.Outcome.ToString(),
            summary = result.Summary,
            createdCount = result.CreatedCount,
            matchedCount = result.MatchedCount,
            failedCount = result.FailedCount,
            issues = result.Issues.Select(issue => new { path = issue.Path, message = Redact(issue.Message) }),
        };
        await Console.Out.WriteLineAsync(JsonSerializer.Serialize(payload, JsonOptions));
    }

    private static int FailUsage(string message)
    {
        Console.Error.WriteLine(message);
        PrintHelp();
        return 4;
    }

    private static bool IsHelp(string value) =>
        value is "-h" or "--help" or "help";

    private static void PrintHelp()
    {
        Console.Error.WriteLine(
            """
            Bootstrap.Cli commands:
              company-workforce --manifest <path> (--validate-only | --dry-run|--apply --confirm-company-bootstrap)
              identity-link --manifest <path> (--validate-only | --apply --confirm-identity-link)
              migrate --confirm-dev-migrate
              backup --output <path>
              restore --input <path> --target-database a_square_internal_dev --confirm-restore
              reset --target-database a_square_internal_dev --confirm-reset --i-understand-destructive [--yes]
              dev-sample-seed --i-understand-development-only
            """);
    }

    private static async Task<int> RunPgToolAsync(string tool, string arguments)
    {
        var start = new System.Diagnostics.ProcessStartInfo
        {
            FileName = tool,
            Arguments = arguments,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        using var process = System.Diagnostics.Process.Start(start);
        if (process is null)
        {
            return 1;
        }

        var stderr = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0 && !string.IsNullOrWhiteSpace(stderr))
        {
            Console.Error.WriteLine(Redact(stderr));
        }

        return process.ExitCode;
    }

    private static string Redact(string value)
    {
        var redacted = value;
        redacted = System.Text.RegularExpressions.Regex.Replace(
            redacted,
            "(Password|Pwd)=([^;]+)",
            "$1=***",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        redacted = System.Text.RegularExpressions.Regex.Replace(
            redacted,
            "postgresql://([^:]+):([^@]+)@",
            "postgresql://$1:***@",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return redacted;
    }

    private sealed class ParsedOptions
    {
        public string? ManifestPath { get; set; }
        public bool ValidateOnly { get; set; }
        public bool DryRun { get; set; }
        public bool Apply { get; set; }
        public bool ConfirmCompanyBootstrap { get; set; }
        public bool ConfirmIdentityLink { get; set; }
        public string? Error { get; set; }
    }

    private sealed class UnauthenticatedBootstrapIdentityAccessor : IExternalRequestIdentityAccessor
    {
        public ValueTask<ExternalRequestIdentity> ReadAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(new ExternalRequestIdentity(false, null, null, null));
    }
}
