/*
 * Region-side client for the Robust-owned display name store.
 * No display name is written to the host's user account service.
 */

using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using log4net;
using OpenMetaverse;

namespace TasiaAddons.DisplayNameCaps
{
    public sealed class DisplayNameEntry
    {
        public UUID UserId { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public DateTime UpdatedAtUtc { get; set; }
        public DateTime ExpiresAtUtc { get; set; }
    }

    public sealed class DisplayNameServiceClient : IDisposable
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(DisplayNameServiceClient));

        private sealed class CachedDisplayName
        {
            public DisplayNameEntry Entry { get; set; }
            public DateTime CacheUntilUtc { get; set; }
        }

        private readonly HttpClient _http;
        private readonly string _endpoint;
        private readonly int _cacheMinutes;
        private readonly ConcurrentDictionary<UUID, CachedDisplayName> _cache = new();

        public DisplayNameServiceClient(string endpoint, string apiKey, int timeoutSeconds, int cacheMinutes)
        {
            if (string.IsNullOrWhiteSpace(endpoint))
                throw new ArgumentException("ServiceURI is required.", nameof(endpoint));
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new ArgumentException("ApiKey is required.", nameof(apiKey));

            _endpoint = endpoint.Trim().TrimEnd('/') + "/";
            _cacheMinutes = Math.Max(0, cacheMinutes);

            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(Math.Max(1, timeoutSeconds)) };
            _http.DefaultRequestHeaders.Accept.Clear();
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            _http.DefaultRequestHeaders.TryAddWithoutValidation("X-Api-Key", apiKey.Trim());
        }

        public IReadOnlyList<DisplayNameEntry> Get(IEnumerable<UUID> ids)
        {
            List<UUID> unique = (ids ?? Array.Empty<UUID>())
                .Where(id => id != UUID.Zero)
                .Distinct()
                .ToList();
            if (unique.Count == 0)
                return Array.Empty<DisplayNameEntry>();

            DateTime now = DateTime.UtcNow;
            var result = new Dictionary<UUID, DisplayNameEntry>();
            var missing = new List<UUID>();

            foreach (UUID id in unique)
            {
                if (_cache.TryGetValue(id, out CachedDisplayName cached) &&
                    cached.CacheUntilUtc > now &&
                    cached.Entry.ExpiresAtUtc > now)
                {
                    result[id] = cached.Entry;
                }
                else
                {
                    missing.Add(id);
                }
            }

            if (missing.Count > 0)
            {
                try
                {
                    string url = _endpoint + "?ids=" + Uri.EscapeDataString(string.Join(",", missing));
                    string json = _http.GetStringAsync(url).GetAwaiter().GetResult();
                    using JsonDocument document = JsonDocument.Parse(json);
                    if (document.RootElement.TryGetProperty("names", out JsonElement names) &&
                        names.ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement item in names.EnumerateArray())
                        {
                            DisplayNameEntry entry = ParseEntry(item);
                            if (entry == null || entry.ExpiresAtUtc <= now)
                                continue;

                            result[entry.UserId] = entry;
                            DateTime cacheUntil = now.AddMinutes(_cacheMinutes);
                            if (cacheUntil > entry.ExpiresAtUtc)
                                cacheUntil = entry.ExpiresAtUtc;
                            _cache[entry.UserId] = new CachedDisplayName
                            {
                                Entry = entry,
                                CacheUntilUtc = cacheUntil
                            };
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.WarnFormat("[TASIA DISPLAY NAMES]: Could not read display names from Robust: {0}", ex.Message);
                }
            }

            return result.Values.ToList();
        }

        public DisplayNameEntry Set(UUID userId, string displayName, DateTime expiresAtUtc)
        {
            var payload = new
            {
                id = userId.ToString(),
                display_name = displayName ?? string.Empty,
                expires_at = expiresAtUtc.ToString("O", CultureInfo.InvariantCulture)
            };
            var content = new StringContent(
                JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            using HttpResponseMessage response = _http.PostAsync(_endpoint, content).GetAwaiter().GetResult();
            string body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"Robust rejected the display name update (HTTP {(int)response.StatusCode}).");

            using JsonDocument document = JsonDocument.Parse(body);
            DisplayNameEntry saved = ParseEntry(document.RootElement);
            if (saved == null || saved.UserId != userId)
                throw new InvalidOperationException("Robust returned an invalid display name response.");

            if (!string.IsNullOrWhiteSpace(saved.DisplayName))
            {
                _cache[userId] = new CachedDisplayName
                {
                    Entry = saved,
                    CacheUntilUtc = DateTime.UtcNow.AddMinutes(_cacheMinutes)
                };
            }
            else
            {
                _cache.TryRemove(userId, out _);
            }

            return saved;
        }

        public void Dispose()
        {
            _http.Dispose();
        }

        private static DisplayNameEntry ParseEntry(JsonElement element)
        {
            if (element.ValueKind != JsonValueKind.Object) return null;
            if (!element.TryGetProperty("id", out JsonElement idElement) ||
                !UUID.TryParse(idElement.GetString(), out UUID id))
                return null;

            string displayName = string.Empty;
            if (element.TryGetProperty("display_name", out JsonElement nameElement) &&
                nameElement.ValueKind == JsonValueKind.String)
                displayName = nameElement.GetString() ?? string.Empty;

            DateTime updated = DateTime.UtcNow;
            DateTime expires = DateTime.UtcNow;
            if (element.TryGetProperty("updated_at", out JsonElement updatedElement))
                updated = ParseUtc(updatedElement.GetString()) ?? updated;
            if (element.TryGetProperty("expires_at", out JsonElement expiresElement))
                expires = ParseUtc(expiresElement.GetString()) ?? expires;

            return new DisplayNameEntry
            {
                UserId = id,
                DisplayName = displayName,
                UpdatedAtUtc = updated,
                ExpiresAtUtc = expires
            };
        }

        private static DateTime? ParseUtc(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            return DateTime.TryParse(value, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out DateTime parsed)
                ? DateTime.SpecifyKind(parsed, DateTimeKind.Utc)
                : null;
        }
    }
}
