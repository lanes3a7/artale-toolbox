using System.Media;
using Windows.Media.SpeechSynthesis;

namespace ArtaleToolbox.Common;

/// <summary>
/// 用 Windows 內建的語音唸一句話（優先選繁體中文（台灣）的語音，例如 Hanhan、Yating、Zhiwei）。
/// 不需要另外打包語音檔。多句話依序排隊唸，不會互相蓋掉；電腦沒有語音或出錯時安靜略過。
/// </summary>
public static class VoiceAnnouncer
{
    private static readonly SemaphoreSlim Queue = new(1, 1);
    private static SpeechSynthesizer? _synth;

    public static void Speak(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;
        _ = Task.Run(async () =>
        {
            await Queue.WaitAsync();
            try
            {
                using var wav = new MemoryStream(await SynthesizeAsync(text));
                using var player = new SoundPlayer(wav);
                player.PlaySync(); // 在背景執行緒唸完才換下一句
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // 沒有安裝語音、音效裝置不能用等：不影響計時，略過這一句
            }
            finally
            {
                Queue.Release();
            }
        });
    }

    /// <summary>把一句話合成成 WAV 檔內容（冒煙測試也用它確認語音能用）。</summary>
    internal static async Task<byte[]> SynthesizeAsync(string text)
    {
        var synth = _synth ??= CreateSynthesizer();
        using var stream = await synth.SynthesizeTextToStreamAsync(text);
        using var wav = new MemoryStream();
        await stream.AsStreamForRead().CopyToAsync(wav);
        return wav.ToArray();
    }

    private static SpeechSynthesizer CreateSynthesizer()
    {
        var synth = new SpeechSynthesizer();
        var voice = SpeechSynthesizer.AllVoices.FirstOrDefault(v => v.Language.Equals("zh-TW", StringComparison.OrdinalIgnoreCase))
                    ?? SpeechSynthesizer.AllVoices.FirstOrDefault(v => v.Language.StartsWith("zh", StringComparison.OrdinalIgnoreCase));
        if (voice is not null)
            synth.Voice = voice;
        return synth;
    }
}
