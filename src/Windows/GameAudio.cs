using System;
using System.Collections.Generic;
using System.IO;
using R = Raylib_cs.Raylib;
using System.Threading;

namespace ClassicChess
{
    internal enum MusicScene { Menu, Classic, Rogue, Boss, Shop, Checkers }
    internal enum AudioCue
    {
        Button, Select, Move, Capture, Check, Win, Stalemate, Loss, Round, Promotion,
        PieceLost, Castle, EnPassant, HeroAttack, HeroDefense, HeroSupport, BonusMove, SkipBonus,
        ShopEnter, Purchase, Upgrade, Refund, Reward, Achievement, Invalid, Saved, Pause, Resume,
        TimeLow, Disconnected, LifeLost, ForgeEnter, ForgeSelect, ForgeLocked
    }

    internal sealed class AudioLevels
    {
        public static readonly AudioLevels Defaults = new AudioLevels(75, 36, 76, 58, false);
        public readonly int Master, Music, Effects, Buttons;
        public readonly bool Muted;

        public AudioLevels(int master, int music, int effects, int buttons, bool muted)
        {
            Master = master;
            Music = music;
            Effects = effects;
            Buttons = buttons;
            Muted = muted;
        }

        public AudioLevels WithMuted(bool muted)
        { return new AudioLevels(Master, Music, Effects, Buttons, muted); }
    }

    internal static class GameAudio
    {
        internal const int Rate = 22050;
        private const int BlockSamples = 512;
        private static readonly AutoResetEvent Wake = new AutoResetEvent(false);
        private static readonly Queue<Sound> Pending = new Queue<Sound>();
        private static volatile AudioLevels levels = AudioLevels.Defaults;
        private static volatile MusicScene scene;
        private static volatile MusicProfile musicProfile = MusicProfile.Default;
        private static volatile MusicTrack playingTrack;
        private static MusicCommand musicCommand;
        private static volatile bool running;
        private static Thread worker;

        public static event Action<bool> MuteChanged;
        public static AudioLevels Levels { get { return levels; } }
        public static void SetLevels(AudioLevels value)
        {
            bool changed = levels.Muted != value.Muted;
            levels = value;
            if (!changed) return;
            if (value.Muted) lock (Pending) Pending.Clear();
            Wake.Set();
            if (MuteChanged != null) MuteChanged(value.Muted);
        }
        public static MusicScene Scene { get { return scene; } }
        public static MusicTrack PlayingTrack { get { return playingTrack; } }

        public static void SetMusic(MusicProfile value)
        {
            if (musicProfile == value) return;
            musicProfile = value;
            Wake.Set();
        }

        public static void ChangeTrack(string id, int step = 0)
        {
            Interlocked.Exchange(ref musicCommand, new MusicCommand(scene, id, step));
            Wake.Set();
        }

        public static void SetScene(MusicScene value)
        {
            if (scene == value) return;
            scene = value;
            Wake.Set();
        }

        public static void Start()
        {
            if (worker != null) return;
            running = true;
            worker = new Thread(PlayLoop) { Name = "Chess audio", IsBackground = true };
            worker.Start();
        }

        public static void Stop()
        {
            running = false;
            Wake.Set();
            if (worker != null) worker.Join(1000);
        }

        public static void Play(AudioCue cue, int delay = 0)
        {
            if (!running) return;
            lock (Pending)
            {
                if (levels.Muted) return;
                if (Pending.Count >= 16) Pending.Dequeue();
                Pending.Enqueue(new Sound(cue, delay));
            }
            Wake.Set();
        }

        internal sealed class Assets
        {
            public readonly Dictionary<string, short[]> Music = new Dictionary<string, short[]>(StringComparer.Ordinal);
            public readonly short[][] Effects = new short[Enum.GetValues(typeof(AudioCue)).Length][];
        }

        internal static Assets ReadAssets()
        {
            var assets = new Assets();

            foreach (var track in MusicProfile.Default.Library)
                using (var reader = new BinaryReader(GameFiles.Open("Audio/Music/" + track.Id + ".wav")))
                {
                    reader.BaseStream.Position = 40;
                    assets.Music.Add(track.Id, ReadSamples(reader, reader.ReadInt32()));
                }
            using (var reader = new BinaryReader(GameFiles.Open("Audio/effects.pack")))
                for (int i = 0; i < assets.Effects.Length; i++) assets.Effects[i] = ReadSamples(reader, reader.ReadInt32());
            return assets;
        }

        private static short[] ReadSamples(BinaryReader reader, int length)
        {
            if (length < 0 || length % 2 != 0 || length > reader.BaseStream.Length - reader.BaseStream.Position)
                throw new InvalidDataException("Incomplete PCM audio.");
            var samples = new short[length / 2];
            reader.BaseStream.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(samples.AsSpan()));
            return samples;
        }

        private static unsafe void PlayLoop()
        {
            R.InitAudioDevice();
            if (!R.IsAudioDeviceReady()) { running = false; return; }
            R.SetAudioStreamBufferSizeDefault(BlockSamples);
            var stream = R.LoadAudioStream(Rate, 16, 1);
            try
            {
                if (!R.IsAudioStreamValid(stream)) return;
                var mixer = new Mixer(ReadAssets());
                var samples = new short[BlockSamples];
                R.PlayAudioStream(stream);
                while (running)
                {
                    if (!R.IsAudioStreamProcessed(stream)) { Wake.WaitOne(5); continue; }
                    lock (Pending)
                        while (Pending.Count > 0)
                        {
                            var sound = Pending.Dequeue();
                            mixer.Enqueue(sound.Cue, sound.Delay);
                        }
                    mixer.Fill(samples, levels, scene, musicProfile, Interlocked.Exchange(ref musicCommand, null));
                    playingTrack = mixer.Track;
                    fixed (short* data = samples) R.UpdateAudioStream(stream, data, samples.Length);
                }
            }
            catch (IOException) { }
            catch (InvalidDataException) { }
            finally
            {
                running = false;
                playingTrack = null;
                if (R.IsAudioStreamValid(stream)) R.UnloadAudioStream(stream);
                R.CloseAudioDevice();
            }
        }

        private struct Sound
        {
            public readonly AudioCue Cue;
            public readonly int Delay;
            public Sound(AudioCue cue, int delay) { Cue = cue; Delay = delay; }
        }

        internal sealed class Mixer
        {
            private sealed class Voice
            {
                public readonly AudioCue Cue;
                public int Offset;
                public Voice(AudioCue cue, int delay) { Cue = cue; Offset = -delay * Rate / 1000; }
            }

            private readonly Assets assets;
            private readonly List<Voice> voices = new List<Voice>();
            private readonly MusicDeck deck;
            private float musicGain, effectsGain, buttonGain, duck = 1;
            public MusicTrack Track { get { return deck.Track; } }

            public Mixer(Assets assets)
            {
                this.assets = assets;
                deck = new MusicDeck(assets.Music);
            }

            public void Enqueue(AudioCue cue, int delay = 0)
            {
                if (voices.Count == 16) voices.RemoveAt(0);
                voices.Add(new Voice(cue, delay));
            }

            public void Fill(short[] buffer, AudioLevels volume, MusicScene scene = MusicScene.Menu,
                MusicProfile profile = null, MusicCommand command = null)
            {
                deck.Update(profile ?? MusicProfile.Default, scene, command);
                if (volume.Muted)
                {
                    voices.Clear();
                    musicGain = effectsGain = buttonGain = 0;
                    duck = 1;
                    Array.Clear(buffer, 0, buffer.Length);
                    for (int i = 0; i < buffer.Length; i++) deck.Sample();
                    return;
                }
                float master = volume.Master / 100f;
                float targetMusic = master * volume.Music / 100;
                float targetEffect = master * volume.Effects / 100;
                float targetButton = master * volume.Buttons / 100;
                for (int i = 0; i < buffer.Length; i++)
                {
                    musicGain += (targetMusic - musicGain) * .007f;
                    effectsGain += (targetEffect - effectsGain) * .007f;
                    buttonGain += (targetButton - buttonGain) * .007f;
                    float sample = 0;
                    bool gameplaySound = false;
                    for (int v = voices.Count - 1; v >= 0; v--)
                    {
                        var voice = voices[v];
                        if (voice.Offset < 0) { voice.Offset++; continue; }
                        var clip = assets.Effects[(int)voice.Cue];
                        bool button = voice.Cue == AudioCue.Button;
                        gameplaySound |= !button && voice.Cue != AudioCue.Select;
                        sample += clip[voice.Offset++] * (button ? buttonGain : effectsGain);
                        if (voice.Offset == clip.Length) voices.RemoveAt(v);
                    }
                    float targetDuck = gameplaySound ? 1 - effectsGain * .38f : 1;
                    duck += (targetDuck - duck) * (gameplaySound ? .003f : .00055f);
                    sample += deck.Sample() * musicGain * duck;
                    buffer[i] = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, sample));
                }
            }
        }

    }
}
