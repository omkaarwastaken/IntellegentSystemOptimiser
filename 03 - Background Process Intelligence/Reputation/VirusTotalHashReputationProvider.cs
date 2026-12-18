using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace UtilitySuite.BackgroundProcessIntelligence.Reputation
{
    // Optional, explicitly opt-in: this is the ONLY class in the suite that makes a network call. It looks up a
    // file's SHA-256 hash against VirusTotal's v3 API (hash only - the binary itself is never uploaded) and
    // caches results locally on disk to respect the free-tier rate limit and avoid re-querying the same hash.
    // Source: https://docs.virustotal.com/reference/overview - review VirusTotal's terms of service before
    // shipping this to end users, since a desktop tool fanning out lookups per running process can burn through
    // quota fast.
    // Requires an API key (VT_API_KEY environment variable); if none is set, Lookup always returns Found = false
    // rather than throwing, so the caller can fall back to the offline heuristic score.
    public class VirusTotalHashReputationProvider : IHashReputationProvider
    {
        private readonly string? _apiKey;
        private readonly string _cacheDir;
        private readonly HttpClient _httpClient;

        public VirusTotalHashReputationProvider(HttpClient? httpClient = null, string? apiKey = null, string? cacheDir = null)
        {
            _apiKey = apiKey ?? Environment.GetEnvironmentVariable("VT_API_KEY");
            _cacheDir = cacheDir ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "UtilitySuite", "VirusTotalCache");
            _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        }

        public HashReputationResult Lookup(string sha256Hash)
        {
            if (string.IsNullOrWhiteSpace(_apiKey))
            {
                return new HashReputationResult { Found = false, Message = "VT_API_KEY not configured - reputation lookup skipped." };
            }

            var cached = TryReadCache(sha256Hash);
            if (cached != null) return cached;

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, $"https://www.virustotal.com/api/v3/files/{sha256Hash}");
                request.Headers.Add("x-apikey", _apiKey);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                using var response = _httpClient.Send(request);

                if ((int)response.StatusCode == 404)
                {
                    var notFound = new HashReputationResult { Found = false, Message = "Hash not present in VirusTotal." };
                    WriteCache(sha256Hash, notFound);
                    return notFound;
                }

                response.EnsureSuccessStatusCode();

                using var stream = response.Content.ReadAsStream();
                using var doc = JsonDocument.Parse(stream);

                var stats = doc.RootElement.GetProperty("data").GetProperty("attributes").GetProperty("last_analysis_stats");
                var malicious = stats.GetProperty("malicious").GetInt32();
                var suspicious = stats.TryGetProperty("suspicious", out var s) ? s.GetInt32() : 0;
                var total = 0;
                foreach (var prop in stats.EnumerateObject()) total += prop.Value.GetInt32();

                var result = new HashReputationResult
                {
                    Found = true,
                    MaliciousEngineCount = malicious + suspicious,
                    TotalEngineCount = total,
                    Message = $"{malicious + suspicious}/{total} engines flagged this hash."
                };

                WriteCache(sha256Hash, result);
                return result;
            }
            catch (Exception ex)
            {
                return new HashReputationResult { Found = false, Message = $"Lookup failed: {ex.Message}" };
            }
        }

        private HashReputationResult? TryReadCache(string hash)
        {
            try
            {
                var path = Path.Combine(_cacheDir, hash + ".json");
                if (!File.Exists(path)) return null;
                // Cache entries older than 7 days are treated as stale and re-queried.
                if (DateTime.UtcNow - File.GetLastWriteTimeUtc(path) > TimeSpan.FromDays(7)) return null;
                return JsonSerializer.Deserialize<HashReputationResult>(File.ReadAllText(path));
            }
            catch
            {
                return null;
            }
        }

        private void WriteCache(string hash, HashReputationResult result)
        {
            try
            {
                Directory.CreateDirectory(_cacheDir);
                var path = Path.Combine(_cacheDir, hash + ".json");
                File.WriteAllText(path, JsonSerializer.Serialize(result));
            }
            catch
            {
                // Caching is an optimization, not a requirement - ignore failures.
            }
        }
    }
}
