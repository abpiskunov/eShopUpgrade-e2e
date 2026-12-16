using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Data.SqlClient;
using System.IO;
using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.EntityFramework;
using eShopLegacyMVC.Models;

namespace LegacyIdentityVerifier;

internal static class Program
{
    private const string VerifyPasswordCommand = "verify-password";
    private const string DumpSchemaCommand = "dump-schema";
    private const string DumpLegacySchemaCommand = "dump-legacy-schema";

    static Program()
    {
        Database.SetInitializer<LegacyIdentityProbeContext>(null);
    }

    private static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            return Fail("Missing command. Use 'verify-password' or 'dump-schema'.");
        }

        var command = args[0].ToLowerInvariant();
        var options = ParseOptions(args);

        try
        {
            return command switch
            {
                VerifyPasswordCommand => VerifyPassword(options),
                DumpSchemaCommand => DumpSchema(options),
                DumpLegacySchemaCommand => DumpLegacySchema(options),
                _ => Fail($"Unknown command '{command}'.")
            };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.ToString());
            return 99;
        }
    }

    private static int VerifyPassword(Dictionary<string, string> options)
    {
        var connection = Require(options, "connection");
        var userIdentifier = Require(options, "user");
        var password = Require(options, "password");

        using var context = new LegacyIdentityProbeContext(connection);
        using var store = new UserStore<IdentityUser>(context);
        using var manager = BuildUserManager(store);

        var user = manager.FindByName(userIdentifier) ?? manager.FindByEmail(userIdentifier);
        if (user is null)
        {
            return Fail($"User '{userIdentifier}' was not found.");
        }

        var success = manager.CheckPassword(user, password);
        Console.WriteLine(success ? "VERIFIED" : "REJECTED");
        return success ? 0 : 2;
    }

    private static int DumpSchema(Dictionary<string, string> options)
    {
        var connection = Require(options, "connection");
        var output = options.TryGetValue("output", out var path) ? path : null;

        var fingerprint = SchemaFingerprintGenerator.Generate(connection);
        if (!string.IsNullOrWhiteSpace(output))
        {
            File.WriteAllText(output!, fingerprint);
        }
        else
        {
            Console.WriteLine(fingerprint);
        }

        return 0;
    }

    private static int DumpLegacySchema(Dictionary<string, string> options)
    {
        var output = options.TryGetValue("output", out var path) ? path : null;
        Database.SetInitializer(new CreateDatabaseIfNotExists<ApplicationDbContext>());
        using var context = new ApplicationDbContext();
        context.Database.Initialize(false);
        var fingerprint = SchemaFingerprintGenerator.Generate(context.Database.Connection.ConnectionString);

        if (!string.IsNullOrWhiteSpace(output))
        {
            File.WriteAllText(output!, fingerprint);
        }
        else
        {
            Console.WriteLine(fingerprint);
        }

        return 0;
    }

    private static UserManager<IdentityUser> BuildUserManager(UserStore<IdentityUser> store)
    {
        var manager = new UserManager<IdentityUser>(store);
        manager.UserValidator = new UserValidator<IdentityUser>(manager)
        {
            AllowOnlyAlphanumericUserNames = false,
            RequireUniqueEmail = true
        };

        manager.PasswordValidator = new PasswordValidator
        {
            RequiredLength = 6,
            RequireDigit = true,
            RequireLowercase = true,
            RequireUppercase = true,
            RequireNonLetterOrDigit = true
        };

        manager.UserLockoutEnabledByDefault = true;
        manager.DefaultAccountLockoutTimeSpan = TimeSpan.FromMinutes(5);
        manager.MaxFailedAccessAttemptsBeforeLockout = 5;
        return manager;
    }

    private static Dictionary<string, string> ParseOptions(string[] args)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; i < args.Length; i++)
        {
            var token = args[i];
            if (!token.StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Unexpected argument '{token}'.");
            }

            var key = token.Substring(2);
            if (i + 1 >= args.Length)
            {
                throw new ArgumentException($"Missing value for '{key}'.");
            }

            var value = args[++i];
            result[key] = value;
        }

        return result;
    }

    private static string Require(Dictionary<string, string> options, string name)
    {
        if (options.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        throw new ArgumentException($"Missing required option '--{name}'.");
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine(message);
        return 1;
    }

    private sealed class LegacyIdentityProbeContext : IdentityDbContext<IdentityUser>
    {
        public LegacyIdentityProbeContext(string connectionString)
            : base(connectionString, throwIfV1Schema: false)
        {
            Configuration.ProxyCreationEnabled = false;
            Configuration.LazyLoadingEnabled = false;
        }
    }

    private static class SchemaFingerprintGenerator
    {
        public static string Generate(string connectionString)
        {
            using var connection = new SqlConnection(connectionString);
            connection.Open();

            using var command = connection.CreateCommand();
            command.CommandText = @"
SELECT TABLE_NAME, COLUMN_NAME, DATA_TYPE, IS_NULLABLE, CHARACTER_MAXIMUM_LENGTH
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME LIKE 'AspNet%'
ORDER BY TABLE_NAME, ORDINAL_POSITION;";

            using var reader = command.ExecuteReader();
            var writer = new StringWriter();
            while (reader.Read())
            {
                writer.WriteLine($"{reader.GetString(0)}|{reader.GetString(1)}|{reader.GetString(2)}|{NullableLength(reader, 4)}|{reader.GetString(3)}");
            }
            reader.Close();

            command.CommandText = @"
SELECT t.name AS TableName, ind.name AS IndexName, ind.is_unique, col.name AS ColumnName
FROM sys.indexes ind
JOIN sys.index_columns ic ON ind.object_id = ic.object_id AND ind.index_id = ic.index_id
JOIN sys.columns col ON ic.object_id = col.object_id AND col.column_id = ic.column_id
JOIN sys.tables t ON ind.object_id = t.object_id
WHERE t.name LIKE 'AspNet%' AND ind.is_primary_key = 0
ORDER BY t.name, ind.name, ic.key_ordinal;";

            using var indexReader = command.ExecuteReader();
            while (indexReader.Read())
            {
                var isUnique = indexReader.GetBoolean(2) ? "1" : "0";
                writer.WriteLine($"INDEX|{indexReader.GetString(0)}|{indexReader.GetString(1)}|{isUnique}|{indexReader.GetString(3)}");
            }

            return writer.ToString();
        }

        private static string NullableLength(SqlDataReader reader, int ordinal)
        {
            return reader.IsDBNull(ordinal) ? "NULL" : reader.GetInt32(ordinal).ToString();
        }
    }
}
