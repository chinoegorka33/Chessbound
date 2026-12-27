using System;
using System.IO;
using R = Raylib_cs.Raylib;

namespace ClassicChess;

internal static class MusicImport
{
    public const int MaxSamples = GameAudio.Rate * 60 * 30;

    public static unsafe void ConvertToPcm(string source, Stream output)
    {
        var ext = Path.GetExtension(source).ToLowerInvariant();
        if (ext is not (".mp3" or ".wav") || new FileInfo(source).Length > 384L * 1024 * 1024)
            throw new InvalidDataException("Expected MP3 or WAV up to 384 MiB.");
        var wave = R.LoadWaveFromMemory(ext, File.ReadAllBytes(source));
        try
        {
            if (!R.IsWaveValid(wave) || wave.FrameCount > 1800L * wave.SampleRate)
                throw new InvalidDataException("Invalid audio or duration above 30 minutes.");
            R.WaveFormat(ref wave, GameAudio.Rate, 16, 1);
            if (!R.IsWaveValid(wave) || wave.SampleRate != GameAudio.Rate || wave.SampleSize != 16 ||
                wave.Channels != 1 || wave.FrameCount is < GameAudio.Rate / 2 or > MaxSamples)
                throw new InvalidDataException("Audio conversion failed.");
            output.Write(new ReadOnlySpan<byte>(wave.Data, checked((int)wave.FrameCount * 2)));
        }
        finally { R.UnloadWave(wave); }
    }
}
