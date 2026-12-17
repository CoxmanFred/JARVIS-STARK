using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Jarvis;

public partial class MainWindow : Window
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(10) };
    private const string OllamaUrl = "http://127.0.0.1:11434";
    private const string Model = "qwen3:8b";
    private const string VisionModel = "qwen2.5vl:3b";
    private readonly PersistentMemoryService _memory = new();
    private readonly List<ChatMessage> _history;
    private readonly SpeechService _speech = new();
    private bool _busy;
    private Process? _runtimeProcess;

    public MainWindow()
    {
        InitializeComponent();
        _history = _memory.Load();
        ModelText.Text = Model;
        VoiceStatusText.Text = _speech.CloudConfigured ? "Hybride : voix neuronale + secours local" : $"Locale prête : {_speech.LocalVoiceDescription}";
        Loaded += async (_, _) => await CheckOllamaAsync();
        Closed += (_, _) => _speech.Dispose();
    }

    private async Task CheckOllamaAsync()
    {
        try
        {
            using var response = await Http.GetAsync($"{OllamaUrl}/api/tags");
            response.EnsureSuccessStatusCode();
            SetStatus(true, "OLLAMA CONNECTÉ");
            ConnectionText.Text = "Ollama : connecté";
        }
        catch
        {
            SetStatus(false, "CERVEAU IA HORS LIGNE");
            ConnectionText.Text = "Ollama : non détecté";
            AddMessage("SYSTÈME", "Ollama n'est pas détecté sur ce PC. Installez Ollama puis téléchargez qwen3:8b.", false);
        }
    }

    private void SetStatus(bool connected, string text)
    {
        StatusDot.Fill = connected ? new SolidColorBrush(Color.FromRgb(55, 211, 151)) : new SolidColorBrush(Color.FromRgb(217, 154, 54));
        StatusText.Text = text;
    }

    private async void TestConnection_Click(object sender, RoutedEventArgs e) => await CheckOllamaAsync();

    private async void TestVoice_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            VoiceStatusText.Text = "Test vocal en cours…";
            VoiceStatusText.Text = await _speech.SpeakAsync("Bonjour. Je suis Jarvis, votre assistant personnel. Le système vocal est opérationnel.");
        }
        catch (Exception ex)
        {
            VoiceStatusText.Text = "Erreur vocale : " + ex.Message;
            MessageBox.Show(ex.Message, "JARVIS – Test vocal", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void Listen_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        ListenButton.IsEnabled = false;
        ListenButton.Content = "Écoute…";
        RecognitionStatusText.Text = "Je vous écoute…";
        try
        {
            var recognized = await _speech.RecognizeOnceAsync();
            if (string.IsNullOrWhiteSpace(recognized))
            {
                RecognitionStatusText.Text = "Aucune parole détectée";
                AddMessage("SYSTÈME", "Je n'ai pas détecté de phrase. Réessayez près du microphone.", false);
                return;
            }
            RecognitionStatusText.Text = "Compris : " + recognized;
            PromptBox.Text = recognized;
            await SendPromptAsync();
        }
        catch (Exception ex)
        {
            RecognitionStatusText.Text = "Reconnaissance indisponible";
            MessageBox.Show("Vérifiez le microphone Windows et la connexion Azure Speech.\n\nDétail : " + ex.Message, "JARVIS – Reconnaissance vocale", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            ListenButton.IsEnabled = true;
            ListenButton.Content = "Écouter 🎙";
        }
    }

    private async void AnalyzeScreen_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        _busy = true;
        VisionButton.IsEnabled = false;
        VisionButton.Content = "Analyse…";
        try
        {
            SetStatus(false, "ANALYSE VISUELLE…");
            VisionStatusText.Text = "Vérification du modèle visuel…";
            await EnsureVisionModelAsync();
            VisionStatusText.Text = "Capture de l'écran en cours…";
            var imageBase64 = await Task.Run(ScreenVisionService.CapturePrimaryScreenAsJpegBase64);
            VisionStatusText.Text = "JARVIS analyse votre écran localement…";
            const string question = "Décris précisément ce qui est visible à l'écran. Identifie les fenêtres, applications, textes lisibles et éléments importants. Si une information est illisible, indique-le sans l'inventer. Réponds en français.";
            var payload = new
            {
                model = VisionModel,
                messages = new[] { new { role = "user", content = question, images = new[] { imageBase64 } } },
                stream = false
            };
            using var response = await Http.PostAsJsonAsync($"{OllamaUrl}/api/chat", payload);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync();
            using var json = await JsonDocument.ParseAsync(stream);
            var answer = json.RootElement.GetProperty("message").GetProperty("content").GetString() ?? "Je n'ai pas pu interpréter la capture.";
            AddMessage("JARVIS • VISION", answer.Trim(), false);
            _history.Add(new ChatMessage("user", "Voici l'analyse de la capture actuelle de mon écran : " + answer.Trim()));
            _memory.Save(_history);
            VisionStatusText.Text = $"Vision prête : {VisionModel}";
            SetStatus(true, "SYSTÈME OPÉRATIONNEL");
            if (SpeakRepliesCheckBox.IsChecked == true)
                VoiceStatusText.Text = await _speech.SpeakAsync(answer.Trim());
        }
        catch (Exception ex)
        {
            VisionStatusText.Text = "Vision indisponible";
            AddMessage("SYSTÈME", "Impossible d'analyser l'écran : " + ex.Message, false);
            SetStatus(false, "ANALYSE VISUELLE INDISPONIBLE");
        }
        finally
        {
            _busy = false;
            VisionButton.IsEnabled = true;
            VisionButton.Content = "Analyser mon écran";
        }
    }

    private async Task EnsureVisionModelAsync()
    {
        using var tagsResponse = await Http.GetAsync($"{OllamaUrl}/api/tags");
        tagsResponse.EnsureSuccessStatusCode();
        using var tagsJson = await JsonDocument.ParseAsync(await tagsResponse.Content.ReadAsStreamAsync());
        var installed = tagsJson.RootElement.GetProperty("models").EnumerateArray()
            .Any(m => m.TryGetProperty("name", out var name) && name.GetString() is string n && (n == VisionModel || n.StartsWith(VisionModel + ":")));
        if (installed) return;

        VisionStatusText.Text = $"Téléchargement de {VisionModel} (première utilisation)…";
        using var pullResponse = await Http.PostAsJsonAsync($"{OllamaUrl}/api/pull", new { name = VisionModel, stream = true });
        pullResponse.EnsureSuccessStatusCode();
        await using var stream = await pullResponse.Content.ReadAsStreamAsync();
        using var reader = new StreamReader(stream);
        while (await reader.ReadLineAsync() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            using var item = JsonDocument.Parse(line);
            if (item.RootElement.TryGetProperty("status", out var status))
                VisionStatusText.Text = status.GetString() ?? "Téléchargement du modèle visuel…";
            if (item.RootElement.TryGetProperty("error", out var error))
                throw new InvalidOperationException(error.GetString() ?? "Échec du téléchargement du modèle visuel.");
        }
    }

    private async void Send_Click(object sender, RoutedEventArgs e) => await SendPromptAsync();

    private async void PromptBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && !Keyboard.IsKeyDown(Key.LeftShift) && !Keyboard.IsKeyDown(Key.RightShift))
        {
            e.Handled = true;
            await SendPromptAsync();
        }
    }

    private async Task SendPromptAsync()
    {
        var prompt = PromptBox.Text.Trim();
        if (prompt.Length == 0 || _busy) return;
        PromptBox.Clear();
        AddMessage("VOUS", prompt, true);
        _history.Add(new ChatMessage("user", prompt));
        _memory.Save(_history);
        _busy = true;
        SetStatus(false, "JARVIS RÉFLÉCHIT…");
        try
        {
            var payload = new { model = Model, messages = _history, stream = false };
            using var response = await Http.PostAsJsonAsync($"{OllamaUrl}/api/chat", payload);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync();
            using var json = await JsonDocument.ParseAsync(stream);
            var answer = json.RootElement.GetProperty("message").GetProperty("content").GetString() ?? "Je n'ai pas reçu de réponse.";
            _history.Add(new ChatMessage("assistant", answer));
            _memory.Save(_history);
            AddMessage("JARVIS", answer.Trim(), false);
            if (SpeakRepliesCheckBox.IsChecked == true)
                VoiceStatusText.Text = await _speech.SpeakAsync(answer.Trim());
            SetStatus(true, "SYSTÈME OPÉRATIONNEL");
        }
        catch (Exception ex)
        {
            AddMessage("SYSTÈME", $"Impossible de joindre Ollama ou de traiter la réponse. Vérifiez le serveur et le modèle {Model}. Détail : {ex.Message}", false);
            SetStatus(false, "CONNEXION IA INDISPONIBLE");
        }
        finally { _busy = false; }
    }

    private void AddMessage(string author, string message, bool user)
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = author, Foreground = user ? Brushes.LightSkyBlue : new SolidColorBrush(Color.FromRgb(91, 199, 255)), FontWeight = FontWeights.Bold, FontSize = 11, Margin = new Thickness(0, 0, 0, 5) });
        panel.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, FontSize = 14, Foreground = new SolidColorBrush(Color.FromRgb(220, 239, 251)) });
        var bubble = new Border { Background = user ? new SolidColorBrush(Color.FromRgb(15, 47, 70)) : new SolidColorBrush(Color.FromRgb(13, 33, 51)), BorderBrush = new SolidColorBrush(Color.FromRgb(28, 73, 103)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(13), Margin = new Thickness(0, 0, 0, 10), Child = panel };
        ChatMessages.Children.Add(bubble);
        ChatScroll.ScrollToEnd();
    }

    private void StartRuntime_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_runtimeProcess is { HasExited: false })
            {
                AddMessage("SYSTÈME", "Le moteur vocal complet est déjà lancé.", false);
                return;
            }

            var launcher = Path.Combine(AppContext.BaseDirectory, "Start-JarvisRuntime.ps1");
            if (!File.Exists(launcher))
            {
                AddMessage("SYSTÈME", "Le moteur complet n'est pas encore présent dans cette installation. Il sera disponible dans un installateur construit avec le sous-module source.", false);
                return;
            }

            _runtimeProcess = Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \\"{launcher}\\"",
                WorkingDirectory = AppContext.BaseDirectory,
                UseShellExecute = true
            });

            AddMessage("SYSTÈME", "Demande de démarrage du moteur vocal complet envoyée à Windows.", false);
        }
        catch (Exception ex)
        {
            AddMessage("SYSTÈME", "Impossible de démarrer le moteur vocal : " + ex.Message, false);
        }
    }

    private void Browser_Click(object sender, RoutedEventArgs e) => Process.Start(new ProcessStartInfo("https://www.google.com") { UseShellExecute = true });

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SpeechSettingsWindow(_speech) { Owner = this };
        if (dialog.ShowDialog() == true)
            VoiceStatusText.Text = _speech.CloudConfigured ? "Hybride prêt : Azure HenriNeural + secours local Windows" : $"Locale prête : {_speech.LocalVoiceDescription}";
    }
}