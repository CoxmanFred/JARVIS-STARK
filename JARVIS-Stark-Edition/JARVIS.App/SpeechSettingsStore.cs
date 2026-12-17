using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Jarvis;

internal sealed record SpeechSettings(string AzureKey, string AzureRegion);

internal static class SpeechSettingsStore
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "JARVIS", "speech-settings.dat");

    public static SpeechSettings? Load()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return null;
            var encrypted = File.ReadAllBytes(SettingsPath);
            var clear = ProtectedData.Unprotect(encrypted, optionalEntropy: null, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<SpeechSettings>(Encoding.UTF8.GetString(clear));
        }
        catch
        {
            // A missing or unreadable settings file must not prevent offline JARVIS from starting.
            return null;
        }
    }

    public static void Save(SpeechSettings settings)
    {
        var directory = Path.GetDirectoryName(SettingsPath)!;
        Directory.CreateDirectory(directory);
        var clear = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(settings));
        var encrypted = ProtectedData.Protect(clear, optionalEntropy: null, DataProtectionScope.CurrentUser);
        var temporaryPath = SettingsPath + ".tmp";
        File.WriteAllBytes(temporaryPath, encrypted);
        File.Move(temporaryPath, SettingsPath, overwrite: true);
    }
}
