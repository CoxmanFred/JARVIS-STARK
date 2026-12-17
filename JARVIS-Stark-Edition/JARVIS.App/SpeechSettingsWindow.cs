using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Jarvis;

public sealed class SpeechSettingsWindow : Window
{
    private readonly SpeechService _speech;
    private readonly PasswordBox _keyBox = new();
    private readonly TextBox _regionBox = new();

    public SpeechSettingsWindow(SpeechService speech)
    {
        _speech = speech;
        Title = "JARVIS – Paramètres vocaux";
        Width = 560;
        Height = 390;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(7, 17, 31));
        Foreground = new SolidColorBrush(Color.FromRgb(220, 239, 251));

        var root = new StackPanel { Margin = new Thickness(26) };
        root.Children.Add(new TextBlock
        {
            Text = "CONFIGURATION DE LA VOIX AZURE",
            FontSize = 19,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(85, 197, 255)),
            Margin = new Thickness(0, 0, 0, 12)
        });
        root.Children.Add(new TextBlock
        {
            Text = "La clé est chiffrée avec la protection Windows (DPAPI) et reste sur ce compte utilisateur.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 18)
        });

        root.Children.Add(new TextBlock { Text = "Clé Azure – Clé 1", Margin = new Thickness(0, 0, 0, 5) });
        _keyBox.Password = string.Empty;
        _keyBox.Padding = new Thickness(10);
        _keyBox.FontSize = 14;
        _keyBox.Background = new SolidColorBrush(Color.FromRgb(9, 24, 39));
        _keyBox.Foreground = Brushes.White;
        _keyBox.BorderBrush = new SolidColorBrush(Color.FromRgb(34, 85, 120));
        _keyBox.ToolTip = "Colle ici la Clé 1 depuis Azure. Ne l'envoie à personne.";
        root.Children.Add(_keyBox);

        root.Children.Add(new TextBlock { Text = "Région Azure", Margin = new Thickness(0, 16, 0, 5) });
        _regionBox.Text = speech.AzureRegion;
        _regionBox.Padding = new Thickness(10);
        _regionBox.FontSize = 14;
        _regionBox.Background = new SolidColorBrush(Color.FromRgb(9, 24, 39));
        _regionBox.Foreground = Brushes.White;
        _regionBox.BorderBrush = new SolidColorBrush(Color.FromRgb(34, 85, 120));
        root.Children.Add(_regionBox);

        root.Children.Add(new TextBlock
        {
            Text = "Région de ta ressource : francecentral. Si une clé est déjà enregistrée, laisse le champ clé vide pour la conserver.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Color.FromRgb(113, 149, 174)),
            FontSize = 11,
            Margin = new Thickness(0, 9, 0, 12)
        });

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "Annuler", MinWidth = 100, Margin = new Thickness(4) };
        cancel.Click += (_, _) => DialogResult = false;
        var save = new Button { Content = "Enregistrer de façon sécurisée", MinWidth = 220, Margin = new Thickness(4) };
        save.Click += Save_Click;
        buttons.Children.Add(cancel);
        buttons.Children.Add(save);
        root.Children.Add(buttons);
        Content = root;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _speech.ConfigureAzure(_keyBox.Password, _regionBox.Text);
            MessageBox.Show(
                "Configuration enregistrée sur ce PC. La voix Azure sera utilisée avec Internet ; la voix Windows restera le secours hors ligne.",
                "JARVIS – Configuration vocale",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "JARVIS – Configuration vocale", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
