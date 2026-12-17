using System.IO;
using System.Net.Http;
using System.Speech.Synthesis;
using System.Text;
using System.Windows;
using System.Windows.Media;
using Microsoft.CognitiveServices.Speech;
using Microsoft.CognitiveServices.Speech.Audio;
using SpeechSynthesizer = System.Speech.Synthesis.SpeechSynthesizer;

namespace Jarvis;

/// <summary>
/// Hybrid French speech output: Azure neural speech online, Windows SAPI offline.
/// Azure credentials are stored encrypted for the current Windows user with DPAPI.
/// </summary>
public sealed class SpeechService : IDisposable
{
    private readonly SpeechSynthesizer _local = new();
    private readonly MediaPlayer _player = new();
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private string? _azureKey;
    private string _azureRegion = "francecentral";

    public SpeechService()
    {
        var saved = SpeechSettingsStore.Load();
        _azureKey = saved?.AzureKey ?? Environment.GetEnvironmentVariable("JARVIS_AZURE_SPEECH_KEY");
        _azureRegion = saved?.AzureRegion ?? Environment.GetEnvironmentVariable("JARVIS_AZURE_SPEECH_REGION") ?? "francecentral";

        try
        {
            var frenchVoices = _local.GetInstalledVoices()
                .Where(v => v.Enabled && v.VoiceInfo.Culture.Name.StartsWith("fr", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var maleFrench = frenchVoices.FirstOrDefault(v => v.VoiceInfo.Gender == VoiceGender.Male);
            var selected = maleFrench ?? frenchVoices.FirstOrDefault();
            if (selected is not null)
                _local.SelectVoice(selected.VoiceInfo.Name);

            _local.Rate = -2;
            _local.Volume = 100;
        }
        catch
        {
            // Keep the Windows default voice if voice enumeration is restricted.
        }
    }

    public string LocalVoiceDescription
    {
        get { try { return _local.Voice.Name; } catch { return "Voix Windows par défaut"; } }
    }

    public string AzureRegion => _azureRegion;

    public bool CloudConfigured =>
        !string.IsNullOrWhiteSpace(_azureKey) &&
        !string.IsNullOrWhiteSpace(_azureRegion);

    public void ConfigureAzure(string key, string region)
    {
        var normalizedRegion = region.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedRegion))
            throw new ArgumentException("Indique la région Azure, par exemple francecentral.", nameof(region));

        var effectiveKey = string.IsNullOrWhiteSpace(key) ? _azureKey : key.Trim();
        if (string.IsNullOrWhiteSpace(effectiveKey))
            throw new ArgumentException("La clé Azure est obligatoire lors de la première configuration.", nameof(key));

        _azureKey = effectiveKey;
        _azureRegion = normalizedRegion;
        SpeechSettingsStore.Save(new SpeechSettings(_azureKey, _azureRegion));
    }

    public async Task<string> SpeakAsync(string text, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "Aucun texte à lire.";

        string? azureFailure = null;
        if (CloudConfigured)
        {
            try
            {
                await SpeakAzureAsync(text, cancellationToken);
                return "Voix neuronale en ligne (Azure – HenriNeural).";
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Keep offline speech available, but expose the actual Azure failure for diagnosis.
                azureFailure = ex.Message;
            }
        }
        else
        {
            azureFailure = "Aucune clé Azure chargée. Rouvre les paramètres et enregistre la clé.";
        }

        await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            _local.Speak(text);
        }, cancellationToken);

        return string.IsNullOrWhiteSpace(azureFailure)
            ? "Voix locale Windows (hors ligne)."
            : $"Voix locale Windows (secours) — Échec Azure : {azureFailure}";
    }

    public async Task<string?> RecognizeOnceAsync(CancellationToken cancellationToken = default)
    {
        if (!CloudConfigured)
            throw new InvalidOperationException("La reconnaissance vocale nécessite une clé Azure Speech enregistrée.");

        var config = SpeechConfig.FromSubscription(_azureKey!, _azureRegion);
        config.SpeechRecognitionLanguage = "fr-FR";

        using var audio = AudioConfig.FromDefaultMicrophoneInput();
        using var recognizer = new SpeechRecognizer(config, audio);
        var result = await recognizer.RecognizeOnceAsync().WaitAsync(cancellationToken);

        return result.Reason switch
        {
            ResultReason.RecognizedSpeech => result.Text,
            ResultReason.NoMatch => null,
            ResultReason.Canceled => throw new InvalidOperationException(
                CancellationDetails.FromResult(result).ErrorDetails is { Length: > 0 } details
                    ? details
                    : "La reconnaissance vocale Azure a été annulée."),
            _ => throw new InvalidOperationException($"Résultat vocal inattendu : {result.Reason}.")
        };
    }

    private async Task SpeakAzureAsync(string text, CancellationToken cancellationToken)
    {
        var endpoint = $"https://{_azureRegion}.tts.speech.microsoft.com/cognitiveservices/v1";
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Add("Ocp-Apim-Subscription-Key", _azureKey);
        request.Headers.Add("X-Microsoft-OutputFormat", "audio-24khz-48kbitrate-mono-mp3");
        request.Headers.UserAgent.ParseAdd("JARVIS-Stark-Edition/0.2.0");

        var safeText = System.Security.SecurityElement.Escape(text) ?? string.Empty;
        var ssml = $"""
            <speak version="1.0" xmlns="http://www.w3.org/2001/10/synthesis" xml:lang="fr-FR">
              <voice name="fr-FR-HenriNeural">
                {safeText}
              </voice>
            </speak>
            """;

        request.Content = new StringContent(ssml, Encoding.UTF8, "application/ssml+xml");
        using var response = await _http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var details = await response.Content.ReadAsStringAsync(cancellationToken);
            if (details.Length > 300) details = details[..300];
            throw new HttpRequestException(
                $"HTTP {(int)response.StatusCode} ({response.ReasonPhrase}). {details}".Trim());
        }

        var audio = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var tempFile = Path.Combine(Path.GetTempPath(), $"jarvis-voice-{Guid.NewGuid():N}.mp3");
        await File.WriteAllBytesAsync(tempFile, audio, cancellationToken);

        try
        {
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                _player.Stop();
                _player.Open(new Uri(tempFile));
                _player.Play();
            });

            await Task.Delay(500, cancellationToken);
        }
        finally
        {
            _ = Task.Delay(TimeSpan.FromMinutes(2)).ContinueWith(_ =>
            {
                try { File.Delete(tempFile); } catch { }
            }, TaskScheduler.Default);
        }
    }

    public void Stop()
    {
        try { _local.SpeakAsyncCancelAll(); } catch { }
        try { _player.Stop(); } catch { }
    }

    public void Dispose()
    {
        Stop();
        _local.Dispose();
        _player.Close();
        _http.Dispose();
    }
}
