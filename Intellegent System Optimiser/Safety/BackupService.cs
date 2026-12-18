using System;
using System.IO;
using System.Text.Json;

namespace IntellegentSystemOptimiser.Safety
{
    public class BackupService : IBackupService
    {
        private readonly string _backupRoot;

        public BackupService(string? backupRoot = null)
        {
            _backupRoot = backupRoot ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "IntelligentSystemOptimiser", "Backups");
        }

        public string Record(string component, string key, object payload)
        {
            Directory.CreateDirectory(_backupRoot);

            var fileName = $"{Sanitize(component)}_{Sanitize(key)}_{DateTime.UtcNow:yyyyMMddHHmmssfff}.json";
            var path = Path.Combine(_backupRoot, fileName);

            var json = JsonSerializer.Serialize(
                new { Component = component, Key = key, TimestampUtc = DateTime.UtcNow, Payload = payload },
                new JsonSerializerOptions { WriteIndented = true });

            File.WriteAllText(path, json);
            return path;
        }

        private static string Sanitize(string value)
        {
            foreach (var c in Path.GetInvalidFileNameChars())
            {
                value = value.Replace(c, '_');
            }
            return value.Length > 60 ? value[..60] : value;
        }
    }
}
