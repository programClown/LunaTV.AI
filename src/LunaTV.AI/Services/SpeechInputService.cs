using System;
using System.Globalization;
using System.Linq;
using System.Runtime.Versioning;
using System.Speech.Recognition;
using System.Threading;
using System.Threading.Tasks;

namespace LunaTV.AI.Services;

/// <summary>
/// 语音输入：用 Windows 自带的 SAPI 识别引擎听一句话。
/// 只用一次识别（不下常听），说完自动返回文本；引擎缺失时给出可读的提示而不是崩掉。
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class SpeechInputService
{
    private readonly object _gate = new();
    private SpeechRecognitionEngine? _engine;

    /// <summary>本机是否有可用的识别引擎（中文优先，没有就用默认语言）。</summary>
    public bool IsAvailable => PickRecognizer() is not null;

    /// <summary>听一句，识别不出返回 null；<paramref name="timeout"/> 内没声音就退出。</summary>
    public Task<string?> ListenAsync(TimeSpan timeout, CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            lock (_gate)
            {
                try
                {
                    var engine = EnsureEngine(timeout);
                    if (engine is null) return null;

                    var result = engine.Recognize(timeout);
                    return string.IsNullOrWhiteSpace(result?.Text) ? null : result!.Text.Trim();
                }
                catch (Exception)
                {
                    return null;
                }
                finally
                {
                    ResetEngine();
                }
            }
        }, cancellationToken);

    private SpeechRecognitionEngine? EnsureEngine(TimeSpan timeout)
    {
        if (_engine is not null) return _engine;

        var recognizer = PickRecognizer();
        if (recognizer is null) return null;

        var engine = new SpeechRecognitionEngine(recognizer);
        engine.LoadGrammar(new DictationGrammar());
        engine.SetInputToDefaultAudioDevice();

        // 一直没检测到人声就按超时退出，让界面自己收起「正在听」的状态。
        engine.InitialSilenceTimeout = timeout;
        engine.BabbleTimeout = timeout;

        _engine = engine;
        return engine;
    }

    /// <summary>引擎是单次持有的资源，用完就丢，下次再建，避免麦克风被长期占用。</summary>
    private void ResetEngine()
    {
        try { _engine?.Dispose(); }
        catch (Exception) { /* 释放失败无所谓 */ }

        _engine = null;
    }

    private static RecognizerInfo? PickRecognizer()
    {
        try
        {
            var all = SpeechRecognitionEngine.InstalledRecognizers();
            if (all.Count == 0) return null;

            return all.FirstOrDefault(r => r.Culture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                   ?? all.FirstOrDefault(r => r.Culture.Name == CultureInfo.CurrentUICulture.Name)
                   ?? all[0];
        }
        catch (Exception)
        {
            return null;
        }
    }
}
