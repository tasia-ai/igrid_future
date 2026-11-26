/*
 * Plugin-owned display name storage.
 *
 * Only the TasiaDisplayNames table is created and written. No upstream
 * OpenSim table is read, migrated or modified by this plugin.
 */

using System.Text.RegularExpressions;
using MySqlConnector;
using OpenMetaverse;

namespace TasiaAddons.DisplayNameService
{
    public sealed class DisplayNameRecord
    {
        public UUID UserId { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public DateTime UpdatedAtUtc { get; set; }
        public DateTime ExpiresAtUtc { get; set; }
    }

    public sealed class DisplayNameStore
    {
        private static readonly Regex SafeIdentifier = new("^[A-Za-z0-9_]+$", RegexOptions.Compiled);

        private readonly string _connectionString;
        private readonly string _table;

        public DisplayNameStore(string connectionString, string tableName)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("A database connection string is required.", nameof(connectionString));
            if (string.IsNullOrWhiteSpace(tableName) || !SafeIdentifier.IsMatch(tableName))
                throw new ArgumentException("Table name may contain only letters, digits and underscores.", nameof(tableName));

            _connectionString = connectionString;
            _table = tableName;
        }

        public void EnsureSchema()
        {
            // CREATE TABLE IF NOT EXISTS is additive only. It never alters or drops
            // an existing table and never touches a table owned by OpenSim.
            string index = $"IX_{_table}_ExpiresAt";
            string sql = $"CREATE TABLE IF NOT EXISTS `{_table}` (" +
                         "`UserUUID` CHAR(36) NOT NULL, " +
                         "`DisplayName` VARCHAR(255) NOT NULL, " +
                         "`UpdatedAt` DATETIME NOT NULL, " +
                         "`ExpiresAt` DATETIME NOT NULL, " +
                         "PRIMARY KEY (`UserUUID`), " +
                         $"INDEX `{index}` (`ExpiresAt`)" +
                         ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4";
            ExecuteNonQuery(sql);
        }

        public IReadOnlyList<DisplayNameRecord> Get(IEnumerable<UUID> ids, DateTime nowUtc)
        {
            var unique = (ids ?? Array.Empty<UUID>())
                .Where(id => id != UUID.Zero)
                .Distinct()
                .ToList();
            if (unique.Count == 0)
                return Array.Empty<DisplayNameRecord>();

            string parameters = string.Join(", ", unique.Select((_, index) => "@id" + index));
            string sql = $"SELECT `UserUUID`, `DisplayName`, `UpdatedAt`, `ExpiresAt` " +
                         $"FROM `{_table}` WHERE `UserUUID` IN ({parameters}) AND `ExpiresAt` > @now";

            using var connection = OpenConnection();
            using var command = new MySqlCommand(sql, connection);
            for (int index = 0; index < unique.Count; index++)
                command.Parameters.AddWithValue("@id" + index, unique[index].ToString());
            command.Parameters.AddWithValue("@now", nowUtc);

            var results = new List<DisplayNameRecord>();
            using MySqlDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (!UUID.TryParse(reader.GetString(0), out UUID id))
                    continue;

                results.Add(new DisplayNameRecord
                {
                    UserId = id,
                    DisplayName = reader.GetString(1),
                    UpdatedAtUtc = DateTime.SpecifyKind(reader.GetDateTime(2), DateTimeKind.Utc),
                    ExpiresAtUtc = DateTime.SpecifyKind(reader.GetDateTime(3), DateTimeKind.Utc)
                });
            }

            return results;
        }

        public DisplayNameRecord Set(UUID userId, string displayName, DateTime updatedAtUtc, DateTime expiresAtUtc)
        {
            if (userId == UUID.Zero)
                throw new ArgumentException("A user UUID is required.", nameof(userId));

            string value = displayName ?? string.Empty;
            if (string.IsNullOrWhiteSpace(value))
            {
                ExecuteNonQuery(
                    $"DELETE FROM `{_table}` WHERE `UserUUID` = @id",
                    command => command.Parameters.AddWithValue("@id", userId.ToString()));
                return new DisplayNameRecord
                {
                    UserId = userId,
                    DisplayName = string.Empty,
                    UpdatedAtUtc = updatedAtUtc,
                    ExpiresAtUtc = expiresAtUtc
                };
            }

            string sql = $"INSERT INTO `{_table}` (`UserUUID`, `DisplayName`, `UpdatedAt`, `ExpiresAt`) " +
                         "VALUES (@id, @displayName, @updatedAt, @expiresAt) " +
                         "ON DUPLICATE KEY UPDATE `DisplayName` = VALUES(`DisplayName`), " +
                         "`UpdatedAt` = VALUES(`UpdatedAt`), `ExpiresAt` = VALUES(`ExpiresAt`)";

            ExecuteNonQuery(sql, command =>
            {
                command.Parameters.AddWithValue("@id", userId.ToString());
                command.Parameters.AddWithValue("@displayName", value);
                command.Parameters.AddWithValue("@updatedAt", updatedAtUtc);
                command.Parameters.AddWithValue("@expiresAt", expiresAtUtc);
            });

            return new DisplayNameRecord
            {
                UserId = userId,
                DisplayName = value,
                UpdatedAtUtc = updatedAtUtc,
                ExpiresAtUtc = expiresAtUtc
            };
        }

        private MySqlConnection OpenConnection()
        {
            var connection = new MySqlConnection(_connectionString);
            try
            {
                connection.Open();
                return connection;
            }
            catch
            {
                connection.Dispose();
                throw;
            }
        }

        private void ExecuteNonQuery(string sql, Action<MySqlCommand> configure = null)
        {
            using var connection = OpenConnection();
            using var command = new MySqlCommand(sql, connection);
            configure?.Invoke(command);
            command.ExecuteNonQuery();
        }
    }
}
