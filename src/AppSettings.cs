using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace FreefallWin
{
    internal sealed class AppSettings
    {
        public string Endpoint { get; set; } = "https://api.openai.com/v1";
        public string Model { get; set; } = "gpt-4o-mini";
        public string TranscriptionModel { get; set; } = "whisper-1";
        public string ProtectedApiKey { get; set; }

        [ScriptIgnore]
        public string ApiKey { get; set; }
    }

    internal sealed class SettingsStore
    {
        private readonly string filePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "FreefallWin",
            "settings.json");

        private readonly JavaScriptSerializer serializer = new JavaScriptSerializer
        {
            MaxJsonLength = 1024 * 1024
        };

        public AppSettings Load()
        {
            if (!File.Exists(filePath))
            {
                return new AppSettings();
            }

            var settings = serializer.Deserialize<AppSettings>(File.ReadAllText(filePath));
            if (settings == null)
            {
                throw new InvalidDataException("The saved settings file is empty or invalid.");
            }

            if (!string.IsNullOrWhiteSpace(settings.ProtectedApiKey))
            {
                var encrypted = Convert.FromBase64String(settings.ProtectedApiKey);
                var clear = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
                settings.ApiKey = Encoding.UTF8.GetString(clear);
            }

            settings.Endpoint = string.IsNullOrWhiteSpace(settings.Endpoint)
                ? "https://api.openai.com/v1"
                : settings.Endpoint.Trim();
            settings.Model = string.IsNullOrWhiteSpace(settings.Model)
                ? "gpt-4o-mini"
                : settings.Model.Trim();
            settings.TranscriptionModel = string.IsNullOrWhiteSpace(settings.TranscriptionModel)
                ? "whisper-1"
                : settings.TranscriptionModel.Trim();

            return settings;
        }

        public void Save(AppSettings settings, bool clearApiKey)
        {
            var directory = Path.GetDirectoryName(filePath);
            Directory.CreateDirectory(directory);

            if (clearApiKey)
            {
                settings.ApiKey = null;
                settings.ProtectedApiKey = null;
            }
            else if (!string.IsNullOrEmpty(settings.ApiKey))
            {
                var clear = Encoding.UTF8.GetBytes(settings.ApiKey);
                var encrypted = ProtectedData.Protect(clear, null, DataProtectionScope.CurrentUser);
                settings.ProtectedApiKey = Convert.ToBase64String(encrypted);
            }

            settings.Endpoint = settings.Endpoint.Trim().TrimEnd('/');
            settings.Model = settings.Model.Trim();
            settings.TranscriptionModel = settings.TranscriptionModel.Trim();
            File.WriteAllText(filePath, serializer.Serialize(settings), Encoding.UTF8);
        }
    }
}
