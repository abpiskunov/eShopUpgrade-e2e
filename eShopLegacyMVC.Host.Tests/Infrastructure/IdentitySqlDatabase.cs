using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace eShopLegacyMVC.Host.Tests.Infrastructure;

internal sealed class IdentitySqlDatabase : IAsyncDisposable
{
    private IdentitySqlDatabase(string instanceName, string databaseName, string connectionString)
    {
        InstanceName = instanceName;
        DatabaseName = databaseName;
        ConnectionString = connectionString;
    }

    public string InstanceName { get; }

    public string DatabaseName { get; }

    public string ConnectionString { get; }

    public static IdentitySqlDatabase Create(string instanceName)
    {
        var databaseName = $"Identity_{Guid.NewGuid():N}";
        LocalDbUtility.CreateOrReplaceDatabase(instanceName, databaseName);
        var connectionString = LocalDbUtility.BuildConnectionString(instanceName, databaseName);
        LocalDbUtility.ExecuteBatch(connectionString, IdentitySchemaScripts.Create);
        return new IdentitySqlDatabase(instanceName, databaseName, connectionString);
    }

    public async Task InsertUserAsync(string id, string email, string passwordHash, string securityStamp, IEnumerable<string>? roles = null)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = @"
INSERT INTO [dbo].[AspNetUsers] (Id, Email, EmailConfirmed, PasswordHash, SecurityStamp, PhoneNumber, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEndDateUtc, LockoutEnabled, AccessFailedCount, UserName, Discriminator)
VALUES (@Id, @Email, 1, @PasswordHash, @SecurityStamp, NULL, 0, 0, NULL, 0, 0, @Email, 'ApplicationUser');";
            command.Parameters.AddWithValue("@Id", id);
            command.Parameters.AddWithValue("@Email", email);
            command.Parameters.AddWithValue("@PasswordHash", passwordHash);
            command.Parameters.AddWithValue("@SecurityStamp", securityStamp);
            await command.ExecuteNonQueryAsync();
        }

        if (roles is not null)
        {
            foreach (var role in roles)
            {
                await EnsureRoleAssignmentAsync(connection, id, role);
            }
        }
    }

    public async Task<string?> GetPasswordHashAsync(string userId)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT PasswordHash FROM [dbo].[AspNetUsers] WHERE Id = @Id";
        command.Parameters.AddWithValue("@Id", userId);
        return (string?)await command.ExecuteScalarAsync();
    }

    public async Task<string?> GetPasswordHashByEmailAsync(string email)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT PasswordHash FROM [dbo].[AspNetUsers] WHERE Email = @Email";
        command.Parameters.AddWithValue("@Email", email);
        return (string?)await command.ExecuteScalarAsync();
    }

    public async Task<IReadOnlyList<string>> GetUserRolesAsync(string userId)
    {
        var roles = new List<string>();
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = @"
SELECT r.Name
FROM [dbo].[AspNetUserRoles] ur
JOIN [dbo].[AspNetRoles] r ON ur.RoleId = r.Id
WHERE ur.UserId = @UserId";
        command.Parameters.AddWithValue("@UserId", userId);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            roles.Add(reader.GetString(0));
        }

        return roles;
    }

    public async Task<string> GetSchemaFingerprintAsync()
    {
        var builder = new StringBuilder();
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = @"
SELECT TABLE_NAME, COLUMN_NAME, DATA_TYPE, IS_NULLABLE, CHARACTER_MAXIMUM_LENGTH
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME LIKE 'AspNet%'
ORDER BY TABLE_NAME, ORDINAL_POSITION;";

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var table = reader.GetString(0);
                var column = reader.GetString(1);
                var type = reader.GetString(2);
                var isNullable = reader.GetString(3);
                var length = reader.IsDBNull(4) ? "NULL" : reader.GetInt32(4).ToString();
                builder.AppendLine($"{table}|{column}|{type}|{length}|{isNullable}");
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = @"
SELECT t.name AS TableName, ind.name AS IndexName, ind.is_unique, col.name AS ColumnName
FROM sys.indexes ind
JOIN sys.index_columns ic ON ind.object_id = ic.object_id AND ind.index_id = ic.index_id
JOIN sys.columns col ON ic.object_id = col.object_id AND col.column_id = ic.column_id
JOIN sys.tables t ON ind.object_id = t.object_id
WHERE t.name LIKE 'AspNet%' AND ind.is_primary_key = 0
ORDER BY t.name, ind.name, ic.key_ordinal;";

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var table = reader.GetString(0);
                var index = reader.GetString(1);
                var isUnique = reader.GetBoolean(2);
                var column = reader.GetString(3);
                builder.AppendLine($"INDEX|{table}|{index}|{isUnique}|{column}");
            }
        }

        return builder.ToString();
    }

    public ValueTask DisposeAsync()
    {
        LocalDbUtility.DropDatabase(InstanceName, DatabaseName);
        return ValueTask.CompletedTask;
    }

    private static async Task EnsureRoleAssignmentAsync(SqlConnection connection, string userId, string roleName)
    {
        var roleId = await EnsureRoleAsync(connection, roleName);

        await using var command = connection.CreateCommand();
        command.CommandText = "IF NOT EXISTS (SELECT 1 FROM [dbo].[AspNetUserRoles] WHERE UserId = @UserId AND RoleId = @RoleId) INSERT INTO [dbo].[AspNetUserRoles] (UserId, RoleId) VALUES (@UserId, @RoleId);";
        command.Parameters.AddWithValue("@UserId", userId);
        command.Parameters.AddWithValue("@RoleId", roleId);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<string> EnsureRoleAsync(SqlConnection connection, string roleName)
    {
        await using (var query = connection.CreateCommand())
        {
            query.CommandText = "SELECT Id FROM [dbo].[AspNetRoles] WHERE Name = @Name";
            query.Parameters.AddWithValue("@Name", roleName);
            var existing = (string?)await query.ExecuteScalarAsync();
            if (!string.IsNullOrEmpty(existing))
            {
                return existing;
            }
        }

        var roleId = Guid.NewGuid().ToString();
        await using var insert = connection.CreateCommand();
        insert.CommandText = "INSERT INTO [dbo].[AspNetRoles] (Id, Name) VALUES (@Id, @Name);";
        insert.Parameters.AddWithValue("@Id", roleId);
        insert.Parameters.AddWithValue("@Name", roleName);
        await insert.ExecuteNonQueryAsync();
        return roleId;
    }
}
