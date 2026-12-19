#if DEBUG
#if !VEPMOD_NO_VAD
using System;
using System.IO;
using VepMod.VepFramework.Audio;
#endif
using UnityEngine;
using VepMod.Enemies.Whispral;
using VepMod.VepFramework;
using static VepMod.Dev.DevTools;

namespace VepMod.Dev;

/// <summary>Captures the tester's voice, and replays the Voice Samples through the VAD.</summary>
internal sealed class VoiceDevPage : IDevPage
{
    private static readonly VepLogger LOG = VepLogger.Create<VoiceDevPage>();

    public string Title => "Voice";

    public void ReadKeys()
    {
        if (Pressed(KeyCode.KeypadEnter, true)) RequestCapture();
#if !VEPMOD_NO_VAD
        if (Pressed(KeyCode.Keypad6, true)) ReplayWavFolderThroughVad();
#endif
    }

    public void WriteHud(DevHud hud)
    {
        hud.Key("Ctrl+NumEnter", "capture your voice now");
#if !VEPMOD_NO_VAD
        hud.Key("Ctrl+Num6", "replay AudioFiles through VAD (see log)");
#endif

        hud.Status($"Last Capture: {VoiceSampleSharing.LastCaptureVerdict ?? "none yet"}");
    }

    private static void RequestCapture()
    {
        if (!SemiFunc.RunIsLevel())
        {
            LOG.Warning("DevTools: Captures are saved in a level only.");
            return;
        }

        LOG.Info("DevTools: Capture requested, it starts when you talk.");
        VepMod.VoiceRecorder.RequestCapture();
    }

#if !VEPMOD_NO_VAD
    /// <summary>
    ///     Replays every captured WAV (AudioFiles/) through the production VAD at the current sensitivity, and logs
    ///     accept or reject with the speech ratio per file, then the totals. A diagnostic without a microphone: it
    ///     checks the runtime decision, with the real native DLL the game loads, on real Voice Samples.
    /// </summary>
    private static void ReplayWavFolderThroughVad()
    {
        var folder = VepMod.VoiceBanks.RootFolder;
        if (!Directory.Exists(folder))
        {
            LOG.Warning($"DevTools: no Voice Bank folder at {folder}.");
            return;
        }

        var files = Directory.GetFiles(folder, "*.wav", SearchOption.AllDirectories);
        if (files.Length == 0)
        {
            LOG.Warning("DevTools: no .wav files to replay through VAD.");
            return;
        }

        var sensitivity = VepMod.ConfigVadSensitivity.Value;
        var criteria = VadValidationCriteria.FromSensitivity(sensitivity);
        using var validator = new VadAudioValidator(criteria);

        var accepted = 0;
        var total = 0;
        var ratioSum = 0f;
        LOG.Info($"DevTools: replaying {files.Length} WAV through VAD (sensitivity={sensitivity}, ratio>={criteria.MinSpeechRatio:F2})");

        foreach (var file in files)
        {
            VoiceSample sample;
            try
            {
                sample = WavCodec.Decode(File.ReadAllBytes(file));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException)
            {
                LOG.Warning($"  skip (unreadable: {ex.Message}): {Path.GetFileName(file)}");
                continue;
            }

            var result = validator.Validate(sample.Samples, sample.SampleRate);
            total++;
            var ratio = result.Analysis?.SpeechRatio ?? 0f;
            ratioSum += ratio;
            if (result.IsValid) accepted++;

            LOG.Info($"  {(result.IsValid ? "ACCEPT" : "REJECT")} ratio={ratio:P0} [{sample.SampleRate}Hz] {Path.GetFileName(file)}");
        }

        var meanRatio = total > 0 ? ratioSum / total : 0f;
        LOG.Info($"DevTools: VAD replay done — accepted {accepted}/{total} (rejected {total - accepted}), mean speechRatio={meanRatio:P0}. " +
                 "Note: whole-clip analysis (no trailing-silence trim), matches the offline benchmark.");
    }
#endif
}
#endif
