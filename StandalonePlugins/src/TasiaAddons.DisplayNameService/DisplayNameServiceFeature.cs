/*
 * TasiaAddons.DisplayNameService
 *
 * Robust-side HTTP feature for plugin-owned display names. It owns a single
 * table (default: TasiaDisplayNames) in the configured MySQL database and never
 * reads or writes an upstream OpenSim table.
 */

using System.Collections;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using log4net;
using Nini.Config;
using OpenMetaverse;
using OpenSim.Framework.Servers.HttpServer;
using TasiaAddons.RobustLoader;

namespace TasiaAddons.DisplayNameService
{
    public sealed class DisplayNameServiceFeature : ITasiaRobustFeature
    {
        private const string HandlerPath = "/tasia-display-names";
        private const string JsonContentType = "application/json; charset=utf-8";

        private static readonly ILog Log = LogManager.GetLogger(typeof(DisplayNameServiceFeature));

        private DisplayNameStore _store;
        private string _apiKey = string.Empty;
        private bool _allowRemote = true;
        private int _maxDisplayNameLength = 128;
        private int _maxIdsPerRequest = 100;

        public string Name => "TasiaDisplayNameService";

        public void Initialize(IConfigSource config, IHttpServer server, string configName)
        {
            IConfig section = config?.Configs?["TasiaDisplayNameService"];
            if (section == null || !section.GetBoolean("Enabled", false))
            {
                Log.Info("[TASIA DISPLAY NAMES SERVICE]: Disabled. Add [TasiaDisplayNameService] Enabled=true.");
                return;
            }

            _apiKey = section.GetString("ApiKey", string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(_apiKey))
            {
                Log.Error("[TASIA DISPLAY NAMES SERVICE]: No ApiKey configured. Handler NOT registered.");
                return;
            }

            string connectionString = section.GetString("ConnectionString", string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(connectionString))
                connectionString = config?.Configs?["DatabaseService"]?.GetString("ConnectionString", string.Empty).Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                Log.Error("[TASIA DISPLAY NAMES SERVICE]: No ConnectionString in [TasiaDisplayNameService] or [DatabaseService]. Handler NOT registered.");
                return;
            }

            string table = section.GetString("Table", "TasiaDisplayNames").Trim();
            _allowRemote = section.GetBoolean("AllowRemote", true);
            _maxDisplayNameLength = Math.Max(1, section.GetInt("MaxDisplayNameLength", 128));
            _maxIdsPerRequest = Math.Max(1, section.GetInt("MaxIdsPerRequest", 100));

            try
            {
                _store = new DisplayNameStore(connectionString, table);
                _store.EnsureSchema();
            }
            catch (Exception ex)
            {
                Log.Error("[TASIA DISPLAY NAMES SERVICE]: Could not prepare plugin-owned table. Handler NOT registered.", ex);
                _store = null;
                return;
            }

            server.AddHTTPHandler(HandlerPath, HandleRequest);
            Log.InfoFormat(
                "[TASIA DISPLAY NAMES SERVICE]: {0} registered. table={1}, allowRemote={2}",
                HandlerPath, table, _allowRemote);
        }

        public void Stop()
        {
            _store = null;
        }

        private Hashtable HandleRequest(Hashtable request)
        {
            try
            {
                Hashtable headers = request?["headers"] as Hashtable ?? new Hashtable();
                string remoteIp = GetRemoteIp(headers);
                string method = request?["http-method"] as string ?? string.Empty;

                if (!KeysMatch(ExtractApiKey(headers, request), _apiKey))
                {
                    Log.WarnFormat("[TASIA DISPLAY NAMES SERVICE]: rejected request from {0} (bad or missing API key)", remoteIp);
                    return Respond(401, "unauthorized", "Invalid or missing API key.");
                }

                if (!_allowRemote && !IsLocal(remoteIp))
                {
                    Log.WarnFormat("[TASIA DISPLAY NAMES SERVICE]: rejected remote request from {0}", remoteIp);
                    return Respond(403, "forbidden", "Endpoint is restricted to local requests.");
                }

                if (_store == null)
                    return Respond(503, "unavailable", "Display name store is not available.");

                if (string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase))
                    return HandleGet(request);
                if (string.Equals(method, "POST", StringComparison.OrdinalIgnoreCase))
                    return HandlePost(request);

                return Respond(405, "method_not_allowed", "Only GET and POST are supported.");
            }
            catch (Exception ex)
            {
                Log.Error("[TASIA DISPLAY NAMES SERVICE]: unhandled error", ex);
                return Respond(500, "server_error", "Internal error.");
            }
        }

        private Hashtable HandleGet(Hashtable request)
        {
            string rawIds = request?["ids"]?.ToString() ?? string.Empty;
            var ids = new List<UUID>();
            foreach (string part in rawIds.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (UUID.TryParse(part.Trim(), out UUID id) && id != UUID.Zero)
                    ids.Add(id);
            }

            if (ids.Count > _maxIdsPerRequest)
                return Respond(400, "bad_request", $"At most {_maxIdsPerRequest} user ids may be requested at once.");

            IReadOnlyList<DisplayNameRecord> records = _store.Get(ids, DateTime.UtcNow);
            var payload = new List<object>(records.Count);
            foreach (DisplayNameRecord record in records)
            {
                payload.Add(new
                {
                    id = record.UserId.ToString(),
                    display_name = record.DisplayName,
                    updated_at = FormatUtc(record.UpdatedAtUtc),
                    expires_at = FormatUtc(record.ExpiresAtUtc)
                });
            }

            return Respond(200, null, null, new Dictionary<string, object> { { "names", payload } });
        }

        private Hashtable HandlePost(Hashtable request)
        {
            string body = GetRequestBody(request);
            if (string.IsNullOrWhiteSpace(body))
                return Respond(400, "bad_request", "Body is empty.");

            DisplayNameUpdate update;
            try
            {
                update = JsonSerializer.Deserialize<DisplayNameUpdate>(body);
            }
            catch (JsonException)
            {
                return Respond(400, "bad_request", "Body is not valid JSON.");
            }

            if (update == null || !UUID.TryParse(update.Id, out UUID userId) || userId == UUID.Zero)
                return Respond(400, "bad_request", "A valid user UUID is required.");

            string displayName = update.DisplayName ?? string.Empty;
            if (displayName.Length > _maxDisplayNameLength)
                return Respond(400, "bad_request", $"Display name may not exceed {_maxDisplayNameLength} characters.");

            DateTime now = DateTime.UtcNow;
            DateTime expires;
            if (!string.IsNullOrWhiteSpace(update.ExpiresAt))
            {
                if (!DateTime.TryParse(update.ExpiresAt, CultureInfo.InvariantCulture,
                        DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out expires))
                    return Respond(400, "bad_request", "expires_at is not a valid UTC timestamp.");
                if (expires <= now)
                    return Respond(400, "bad_request", "expires_at must be in the future.");
            }
            else
            {
                expires = now.AddDays(7);
            }

            DisplayNameRecord saved = _store.Set(userId, displayName, now, expires);
            return Respond(200, null, null, new Dictionary<string, object>
            {
                { "id", saved.UserId.ToString() },
                { "display_name", saved.DisplayName },
                { "updated_at", FormatUtc(saved.UpdatedAtUtc) },
                { "expires_at", FormatUtc(saved.ExpiresAtUtc) }
            });
        }

        private static string ExtractApiKey(Hashtable headers, Hashtable request)
        {
            if (TryGetHeader(headers, "X-Api-Key", out string apiKey))
                return apiKey;

            string body = GetRequestBody(request);
            if (string.IsNullOrWhiteSpace(body))
                return string.Empty;
            try
            {
                using JsonDocument document = JsonDocument.Parse(body);
                if (document.RootElement.TryGetProperty("apiKey", out JsonElement element) && element.ValueKind == JsonValueKind.String)
                    return element.GetString()?.Trim() ?? string.Empty;
            }
            catch (JsonException)
            {
                // Body validation happens in HandlePost.
            }
            return string.Empty;
        }

        private static string GetRequestBody(Hashtable request)
        {
            if (request == null) return string.Empty;
            foreach (string key in new[] { "body", "requestbody" })
            {
                if (request[key] is string value && !string.IsNullOrWhiteSpace(value))
                    return value;
            }
            return string.Empty;
        }

        private static bool TryGetHeader(Hashtable headers, string name, out string value)
        {
            value = string.Empty;
            if (headers == null) return false;

            foreach (DictionaryEntry entry in headers)
            {
                if (entry.Key is string key &&
                    string.Equals(key, name, StringComparison.OrdinalIgnoreCase) &&
                    entry.Value != null)
                {
                    value = entry.Value.ToString().Trim();
                    return value.Length > 0;
                }
            }
            return false;
        }

        private static string GetRemoteIp(Hashtable headers)
        {
            // OpenSim's HTTP server provides remote_addr. Only trust forwarded
            // headers when no direct peer address is available.
            if (TryGetHeader(headers, "remote_addr", out string remote))
                return remote;
            if (TryGetHeader(headers, "X-Forwarded-For", out string forwarded))
                return forwarded.Split(',')[0].Trim();
            if (TryGetHeader(headers, "X-Real-IP", out string real))
                return real;
            return string.Empty;
        }

        private static bool IsLocal(string ip)
        {
            if (string.IsNullOrWhiteSpace(ip)) return false;
            return IPAddress.TryParse(ip, out IPAddress parsed) && IPAddress.IsLoopback(parsed);
        }

        private static bool KeysMatch(string presented, string configured)
        {
            if (string.IsNullOrEmpty(presented) || string.IsNullOrEmpty(configured)) return false;
            byte[] a = Encoding.UTF8.GetBytes(presented);
            byte[] b = Encoding.UTF8.GetBytes(configured);
            return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
        }

        private static string FormatUtc(DateTime value)
        {
            return DateTime.SpecifyKind(value, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);
        }

        private static Hashtable Respond(int code, string status, string message,
                                         IDictionary<string, object> extra = null)
        {
            var payload = new Dictionary<string, object> { { "ok", code is >= 200 and <= 299 } };
            if (message != null) payload["error"] = message;
            if (extra != null)
                foreach (KeyValuePair<string, object> pair in extra)
                    payload[pair.Key] = pair.Value;

            return new Hashtable
            {
                { "int_response_code", code },
                { "content_type", JsonContentType },
                { "str_response_string", JsonSerializer.Serialize(payload) },
                { "error_status_text", status ?? string.Empty },
                { "keepalive", false }
            };
        }

        private sealed class DisplayNameUpdate
        {
            [JsonPropertyName("id")]
            public string Id { get; set; }

            [JsonPropertyName("display_name")]
            public string DisplayName { get; set; }

            [JsonPropertyName("expires_at")]
            public string ExpiresAt { get; set; }
        }
    }
}
