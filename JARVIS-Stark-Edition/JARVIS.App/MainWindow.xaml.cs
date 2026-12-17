using System.Diagnostics;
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
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };
    private const string OllamaUrl = "http://127.0.0.1:11434";
    private const string Model = "qwen3:8b";
    private readonly List<object> _history = new();
    private readonly SpeechService _speech = new();
    private bool _busy;

    public MainWindow()
    {
        InitializeComponent();
        ModelText.Text = Model;
        VoiceStatusText.Text = _speech.CloudConfigured
            ? "Hybride : voix neuronale + secours local"
            : $"Locale prête : {_speech.LocalVoiceDescription}";
        Loaded += async (_, _) => await CheckOllamaAsync();
        Closed += (_, _) => _speech.Dispose();
    }

    private async Task CheckOllamaAsync()
    {
        try
        {
            using var response = await Http.GetAsync($"{OllamaUrl}/api/tags");
            if (!response.IsSuccessStatusCode) throw new HttpRequestException();
            SetStatus(true, "OLLAMA CONNECTÉ");
            ConnectionText.Text = "Ollama : connecté";
        }
        catch
        {
            SetStatus(false, "CERVEAU IA HORS LIGNE");
            ConnectionText.Text = "Ollama : non détecté";
            AddMessage("SYSTÈME", "Ollama n'est pas détecté sur ce PC. Installez Ollama puis téléchargez le modèle qwen3:8b avec la commande ollama pull qwen3:8b.", false);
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
            var mode = await _speech.SpeakAsync("Bonjour. Je suis Jarvis, votre assistant personnel. Le système vocal est opérationnel.");
            VoiceStatusText.Text = mode;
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
                AddMessage("SYSTÈME", "Je n'ai pas détecté de phrase. Réessayez en parlant distinctement près du microphone.", false);
                return;
            }

            RecognitionStatusText.Text = "Compris : " + recognized;
            PromptBox.Text = recognized;
            await SendPromptAsync();
        }
        catch (Exception ex)
        {
            RecognitionStatusText.Text = "Reconnaissance indisponible";
            MessageBox.Show(
                "Impossible d'utiliser le microphone ou le service Azure Speech. Vérifiez l'autorisation du microphone dans Windows et votre connexion Internet.\n\nDétail : " + ex.Message,
                "JARVIS – Reconnaissance vocale",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            ListenButton.IsEnabled = true;
            ListenButton.Content = "Écouter 🎙";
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
        _history.Add(new { role = "user", content = prompt });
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
            _history.Add(new { role = "assistant", content = answer });
            AddMessage("JARVIS", answer.Trim(), false);

            if (SpeakRepliesCheckBox.IsChecked == true)
            {
                VoiceStatusText.Text = "JARVIS parle…";
                VoiceStatusText.Text = await _speech.SpeakAsync(answer.Trim());
            }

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

    private void Browser_Click(object sender, RoutedEventArgs e) => Process.Start(new ProcessStartInfo("https://www.google.com") { UseShellExecute = true });

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SpeechSettingsWindow(_speech) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            VoiceStatusText.Text = _speech.CloudConfigured
                ? "Hybride prêt : Azure HenriNeural + secours local Windows"
                : $"Locale prête : {_speech.LocalVoiceDescription}";
        }
    }
}
