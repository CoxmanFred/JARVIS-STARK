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
    private bool _busy;

    public MainWindow()
    {
        InitializeComponent();
        ModelText.Text = Model;
        Loaded += async (_, _) => await CheckOllamaAsync();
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
            AddMessage("SYSTÈME", "Ollama n'est pas détecté sur ce PC. Installez Ollama puis téléchargez le modèle qwen3:8b avec la commande `ollama pull qwen3:8b`.", false);
        }
    }

    private void SetStatus(bool connected, string text)
    {
        StatusDot.Fill = connected ? new SolidColorBrush(Color.FromRgb(55, 211, 151)) : new SolidColorBrush(Color.FromRgb(217, 154, 54));
        StatusText.Text = text;
    }

    private async void TestConnection_Click(object sender, RoutedEventArgs e) => await CheckOllamaAsync();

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
            SetStatus(true, "SYSTÈME OPÉRATIONNEL");
        }
        catch (Exception ex)
        {
            AddMessage("SYSTÈME", $"Impossible de joindre le modèle local. Vérifiez qu'Ollama fonctionne et que le modèle {Model} est installé. Détail : {ex.Message}", false);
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
    private void Settings_Click(object sender, RoutedEventArgs e) => MessageBox.Show("La configuration avancée sera ajoutée dans une prochaine version.\n\nServeur Ollama : " + OllamaUrl + "\nModèle : " + Model, "JARVIS – Configuration", MessageBoxButton.OK, MessageBoxImage.Information);
}
