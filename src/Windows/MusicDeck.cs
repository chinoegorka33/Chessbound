using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ClassicChess
{
    internal sealed class MusicCommand
    {
        public readonly MusicScene Scene;
        public readonly string Track;
        public readonly int Step;

        public MusicCommand(MusicScene scene, string track, int step)
        { Scene = scene; Track = track; Step = step; }
    }

    internal sealed class MusicDeck
    {
        private const int FadeSamples = GameAudio.Rate * 35 / 100;
        private readonly Dictionary<string, short[]> builtIn;
        private readonly HashSet<string> unavailable = new HashSet<string>(StringComparer.Ordinal);
        private readonly string[] savedTracks = new string[Enum.GetValues(typeof(MusicScene)).Length];
        private readonly int[] savedOffsets = new int[Enum.GetValues(typeof(MusicScene)).Length];
        private MusicProfile profile;
        private MusicScene scene;
        private Song current, outgoing;
        private TrackRead loading, preloaded;
        private int requestedOffset, fadeRemaining, fadeLength;
        public MusicTrack Track { get { return current == null || current.Scene != scene ? null : current.Track; } }

        public MusicDeck(Dictionary<string, short[]> builtIn) { this.builtIn = builtIn; }

        public void Update(MusicProfile settings, MusicScene selectedScene, MusicCommand command)
        {
            if (profile != settings || scene != selectedScene)
            {
                bool changedScene = profile == null || scene != selectedScene;
                if (current != null && current.Scene == scene && changedScene)
                {
                    savedTracks[(int)scene] = current.Track.Id;
                    savedOffsets[(int)scene] = current.Offset;
                }
                if (profile != settings) unavailable.Clear();
                profile = settings;
                scene = selectedScene;
                string previous = changedScene ? savedTracks[(int)scene] :
                    loading != null ? loading.Track.Id : Track == null ? null : Track.Id;
                var retained = Find(previous);
                Request(retained ?? Adjacent(null, 1), changedScene && retained != null ? savedOffsets[(int)scene] : 0);
            }

            if (command != null && command.Scene == scene)
            {
                var target = command.Track != null ? Find(command.Track) :
                    Adjacent(loading == null ? Track : loading.Track, command.Step);
                if (target != null) Request(target, 0);
            }

            StartWhenReady();
            if (loading != null || Track == null) return;

            var next = Adjacent(current.Track, 1);
            if (next == null) return;
            if (next.Id != current.Track.Id && (preloaded == null || preloaded.Track.Id != next.Id))
                preloaded = Read(next);
            if (current.Offset < current.Samples.Length - FadeFor(current.Samples)) return;
            if (next.Id != current.Track.Id)
            {
                Request(next, 0);
                StartWhenReady();
            }
            else if (current.Track.Imported)
                Switch(new Song(scene, current.Track, current.Samples, 0));
        }

        private MusicTrack Find(string id)
        {
            return Array.Find(profile.For(scene), track => track.Id == id && !unavailable.Contains(track.Id));
        }

        private MusicTrack Adjacent(MusicTrack track, int step)
        {
            var playlist = profile.For(scene);
            if (playlist.Length == 0) return null;
            int index = track == null ? -1 : Array.FindIndex(playlist, choice => choice.Id == track.Id);
            if (index < 0) index = step > 0 ? -1 : 0;
            for (int count = 0; count < playlist.Length; count++)
            {
                index = (index + step + playlist.Length) % playlist.Length;
                if (!unavailable.Contains(playlist[index].Id)) return playlist[index];
            }
            return null;
        }

        private void Request(MusicTrack track, int offset)
        {
            if (track == null)
            {
                loading = preloaded = null;
                if (current != null) Switch(null);
                return;
            }
            if (Track != null && Track.Id == track.Id)
            {
                loading = null;
                return;
            }
            requestedOffset = offset;
            if (loading == null || loading.Track.Id != track.Id)
                loading = preloaded != null && preloaded.Track.Id == track.Id ? preloaded : Read(track);
            preloaded = null;
        }

        private TrackRead Read(MusicTrack track)
        {
            short[] samples;
            builtIn.TryGetValue(track.Id, out samples);
            return new TrackRead(track, samples);
        }

        private void StartWhenReady()
        {
            if (loading == null || !loading.Ready) return;
            var track = loading.Track;
            var samples = loading.Samples;
            loading = null;
            if (samples == null || samples.Length == 0)
            {
                unavailable.Add(track.Id);
                Request(Adjacent(track, 1), 0);
                return;
            }
            Switch(new Song(scene, track, samples, requestedOffset));
        }

        private void Switch(Song song)
        {
            outgoing = current;
            current = song;
            if (outgoing == null && current == null) return;
            int length = FadeSamples;
            if (outgoing != null) length = Math.Min(length, Math.Min(FadeFor(outgoing.Samples), outgoing.Samples.Length - outgoing.Offset));
            if (current != null) length = Math.Min(length, FadeFor(current.Samples));
            fadeLength = fadeRemaining = length;
        }

        public float Sample()
        {
            float sample = current == null ? 0 : current.Read();
            if (fadeRemaining == 0) return sample;
            float previous = outgoing == null ? 0 : outgoing.Read();
            float fraction = fadeRemaining / (float)fadeLength;
            if (--fadeRemaining == 0) outgoing = null;
            return sample * (1 - fraction) + previous * fraction;
        }

        private static int FadeFor(short[] samples) { return Math.Max(1, Math.Min(FadeSamples, samples.Length / 4)); }

        private sealed class Song
        {
            public readonly MusicScene Scene;
            public readonly MusicTrack Track;
            public readonly short[] Samples;
            public int Offset;

            public Song(MusicScene scene, MusicTrack track, short[] samples, int offset)
            { Scene = scene; Track = track; Samples = samples; Offset = offset % samples.Length; }

            public short Read()
            {
                short value = Samples[Offset++];
                if (Offset == Samples.Length) Offset = 0;
                return value;
            }
        }

        private sealed class TrackRead
        {
            public readonly MusicTrack Track;
            private readonly short[] builtIn;
            private readonly Task<short[]> imported;
            public bool Ready { get { return imported == null || imported.IsCompleted; } }
            public short[] Samples { get { return imported == null ? builtIn : imported.Result; } }

            public TrackRead(MusicTrack track, short[] samples)
            {
                Track = track;
                builtIn = samples;
                if (track.Imported) imported = Task.Run(() => track.ReadImported());
            }
        }
    }
}
