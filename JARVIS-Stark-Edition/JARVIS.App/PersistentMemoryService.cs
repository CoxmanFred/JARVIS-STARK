using System.IO;
using System.Text.Json;

namespace Jarvis;

/// <summary>
/// Local conversation memory. Data stays in the current Windows user's
/// LocalAppData folder and is never committed to the repository.
/// </summary>
public sealed class PersistentMemoryService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _filePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "JARVIS", "memory", "conversation.json");

    private const int MaxMessages = 100;

    public List<ChatMessage> Load()
    {
        try
        {
            if (!File.Exists(_filePath))
                return new List<ChatMessage>();

            var json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<List<ChatMessage>>(json, JsonOptions)
                   ?? new List<ChatMessage>();
        }
        catch
        {
            // A damaged memory file must not prevent JARVIS from starting.
            return new List<ChatMessage>();
        }
    }

    public void Save(IReadOnlyCollection<ChatMessage> messages)
    {
        try
        {
            var directory = Path.GetDirectoryName(_filePath)!;
            Directory.CreateDirectory(directory);

            var recent = messages.TakeLast(MaxMessages).ToList();
            var json = JsonSerializer.Serialize(recent, JsonOptions);
            var temporaryPath = _filePath + ".tmp";
            File.WriteAllText(temporaryPath, json);

            if (File.Exists(_filePath))
                File.Replace(temporaryPath, _filePath, null);
            else
                File.Move(temporaryPath, _filePath);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("JARVIS memory save failed: " + ex.Message);
        }
    }

    public void Clear()
    {
        try
        {
            if (File.Exists(_filePath))
                File.Delete(_filePath);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("JARVIS memory clear failed: " + ex.Message);
        }
    }
}

public sealed record ChatMessage(string role, string content);
