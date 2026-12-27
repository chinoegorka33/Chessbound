using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;

namespace ClassicChess
{
    internal sealed class MusicTrack
    {
        public readonly string Id, Title, FilePath;
        public string Name { get { return Id == "quiet-gambit" ? Lang.Get(Title) : Title; } }
        public bool Imported { get { return FilePath != null; } }

        public MusicTrack(string id, string title, string filePath = null)
        {
            Id = id;
            Title = title;
            FilePath = filePath;
        }

        public override string ToString() { return Name; }

        public static MusicTrack Import(string source, string folder)
        {
            string id = Guid.NewGuid().ToString("N");
            string path = Path.Combine(folder, id + ".pcm");
            Directory.CreateDirectory(folder);
            try
            {
                using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    MusicImport.ConvertToPcm(source, output);
                return new MusicTrack(id, Path.GetFileNameWithoutExtension(source), path);
            }
            catch
            {
                RemoveFile(path);
                throw;
            }
        }

        public static void RemoveFile(string path)
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
        }

        public short[] ReadImported()
        {
            try
            {
                using (var stream = File.OpenRead(FilePath))
                {
                    long length = stream.Length;
                    if (length < GameAudio.Rate || length > 2L * MusicImport.MaxSamples || length % 2 != 0) return null;
                    var samples = new short[length / 2];
                    stream.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(samples.AsSpan()));
                    return samples;
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (SecurityException) { return null; }
        }
    }

    internal sealed class MusicProfile
    {
        private static readonly MusicTrack[] BuiltIn =
        {
            new MusicTrack("quiet-gambit", "Тихий гамбит"),
            new MusicTrack("first-rank", "First Rank"),
            new MusicTrack("pixel-tempo", "Pixel Tempo"),
            new MusicTrack("cross-file", "Cross File"),
            new MusicTrack("hidden-depths", "Hidden Depths"),
            new MusicTrack("fog-of-war", "Fog of War"),
            new MusicTrack("clockwork-vault", "Clockwork Vault"),
            new MusicTrack("last-rampart", "Last Rampart"),
            new MusicTrack("black-banner", "Black Banner"),
            new MusicTrack("copper-counter", "Copper Counter"),
            new MusicTrack("token-jukebox", "Token Jukebox")
        };

        public static readonly MusicProfile Default = new MusicProfile(new MusicTrack[0], new[]
        {
            new[] { "quiet-gambit" },
            new[] { "first-rank", "pixel-tempo", "cross-file" },
            new[] { "hidden-depths", "fog-of-war", "clockwork-vault" },
            new[] { "last-rampart", "black-banner" },
            new[] { "copper-counter", "token-jukebox" },
            new[] { "token-jukebox", "copper-counter" }
        });

        private readonly MusicTrack[] library;
        private readonly MusicTrack[][] playlists;
        public IEnumerable<MusicTrack> Library { get { return library.Select(track => track); } }

        public MusicProfile(IEnumerable<MusicTrack> imported, string[][] lists)
        {
            library = BuiltIn.Concat(imported).ToArray();
            var tracksById = library.ToDictionary(track => track.Id, StringComparer.Ordinal);
            playlists = lists.Select(list => list.Where(tracksById.ContainsKey).Distinct()
                .Select(id => tracksById[id]).ToArray()).ToArray();
        }

        public MusicTrack[] For(MusicScene scene) { return playlists[(int)scene]; }

        public static MusicProfile Load(IEnumerable<string> lines, string folder)
        {
            var imported = new Dictionary<string, MusicTrack>(StringComparer.Ordinal);
            var lists = Default.CopyIds();
            foreach (string line in lines)
            {
                string[] parts = line.Split(new[] { ' ' }, 3);
                if (parts.Length != 3) continue;
                MusicScene scene;
                Guid id;
                if (parts[0] == "playlist" && Enum.TryParse(parts[1], out scene) && Enum.IsDefined(typeof(MusicScene), scene))
                    lists[(int)scene] = parts[2].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                else if (parts[0] == "track" && Guid.TryParseExact(parts[1], "N", out id))
                {
                    try
                    {
                        string name = Encoding.UTF8.GetString(Convert.FromBase64String(parts[2]));
                        string trackId = id.ToString("N");
                        if (!string.IsNullOrWhiteSpace(name))
                            imported[trackId] = new MusicTrack(trackId, name, Path.Combine(folder, trackId + ".pcm"));
                    }
                    catch (FormatException) { }
                }
            }
            return new MusicProfile(imported.Values, lists);
        }

        public string[][] CopyIds() { return playlists.Select(list => list.Select(track => track.Id).ToArray()).ToArray(); }

        public IEnumerable<string> Serialize()
        {
            foreach (var track in library.Where(track => track.Imported))
                yield return "track " + track.Id + " " + Convert.ToBase64String(Encoding.UTF8.GetBytes(track.Title));
            foreach (MusicScene scene in Enum.GetValues(typeof(MusicScene)))
                yield return "playlist " + scene + " " + string.Join(",", For(scene).Select(track => track.Id));
        }
    }
}
