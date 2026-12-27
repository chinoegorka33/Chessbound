using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading.Tasks;
using static ClassicChess.BattleArt;

namespace ClassicChess
{
    internal sealed class MusicWindow : RoyalDialog
    {
        private static readonly string[] SceneNames =
            { "Главное меню", "Классика", "Рогалик", "Бой с боссом", "Торговая лавка", "Шашечная" };
        private readonly MusicProfile original;
        private readonly string folder;
        private readonly List<MusicTrack> library;
        private readonly List<string>[] lists;
        private readonly ListBox libraryView, queueView;
        private readonly ComboBox sceneList;
        private readonly Label nowPlaying, notice;
        private readonly PixelButton addToQueue, removeFromQueue, moveUp, moveDown, play, removeImport, import, done;
        private readonly Timer playerTimer = new Timer { Interval = 180 };
        private bool importing;
        public readonly List<MusicTrack> Added = new List<MusicTrack>();
        public MusicProfile Result { get; private set; }

        public MusicWindow(MusicProfile settings, string folder, Size? size = null)
            : base("Музыкальные плейлисты", size ?? ReadingSize(null, 1160, 748), DialogArt.Sound)
        {
            original = settings;
            this.folder = folder;
            library = settings.Library.ToList();
            lists = settings.CopyIds().Select(list => list.ToList()).ToArray();

            var r = Rectangle.FromLTRB(Pad, Head + Gap, Width - Pad, Height - Pad);
            Rectangle Cell(int x, int y, int w, int h) => Royal.Part(r, x, y, w, h);
            nowPlaying = new RoyalLabel("", Cell(0, 0, 81, 9), Gold, TextSize);
            Controls.Add(nowPlaying);
            var previous = Button("<", Cell(83, 0, 8, 9), () => ChangeTrack(-1));
            previous.AccessibleName = Lang.Get("Предыдущий трек");
            var next = Button(">", Cell(92, 0, 8, 9), () => ChangeTrack(1));
            next.AccessibleName = Lang.Get("Следующий трек");

            sceneList = new ComboBox
            {
                Bounds = Cell(51, 11, 49, 8),
                AccessibleName = Lang.Get("Сцена")
            };
            StyleCombo(sceneList);
            sceneList.Items.AddRange(SceneNames.Select(Lang.Get).Cast<object>().ToArray());
            Controls.Add(sceneList);
            Controls.Add(new RoyalLabel(Lang.Get("Медиатека"), Cell(0, 11, 49, 8), Ink, TextSize + 1));
            libraryView = ListAt(Cell(0, 20, 49, 47), Lang.Get("Медиатека"));
            queueView = ListAt(Cell(51, 20, 49, 47), Lang.Get("Порядок воспроизведения"));
            libraryView.SelectedIndexChanged += delegate { UpdateButtons(); };
            queueView.SelectedIndexChanged += delegate { UpdateButtons(); };
            sceneList.SelectedIndexChanged += delegate { ShowQueue(); };

            addToQueue = Button("В очередь", Cell(0, 68, 18, 9), AddToQueue);
            import = Button("Импорт…", Cell(19, 68, 15, 9), ImportFiles);
            removeImport = Button("Удалить", Cell(35, 68, 14, 9), RemoveImported);
            removeFromQueue = Button("Убрать", Cell(51, 68, 14, 9), RemoveFromQueue);
            moveUp = Button("↑", Cell(66, 68, 7, 9), () => MoveQueueItem(-1));
            moveUp.AccessibleName = Lang.Get("Поднять трек");
            moveDown = Button("↓", Cell(74, 68, 7, 9), () => MoveQueueItem(1));
            moveDown.AccessibleName = Lang.Get("Опустить трек");
            play = Button("Включить", Cell(82, 68, 18, 9), PlaySelected);
            libraryView.DoubleClick += delegate { if (addToQueue.Enabled) AddToQueue(); };
            queueView.DoubleClick += delegate { if (play.Enabled) PlaySelected(); };

            notice = new RoyalCopy("", TextSize - 2, Muted, 0) { Bounds = Cell(0, 78, 100, 11) };
            Controls.Add(notice);
            notice.Text = Lang.Get("Один трек повторяется, пустой список выключает музыку сцены.");
            Button("Вернуть умолчания", Cell(0, 90, 35, 10), () =>
            {
                lists[(int)SelectedScene] = MusicProfile.Default.For(SelectedScene).Select(track => track.Id).ToList();
                ShowQueue();
            });
            done = Button("Готово", Cell(74, 90, 26, 10), () =>
            {
                Result = Draft();
                DialogResult = DialogResult.OK;
            }, true);

            ShowLibrary();
            sceneList.SelectedIndex = (int)GameAudio.Scene;
            playerTimer.Tick += delegate { UpdatePlayer(); };
            UpdatePlayer();
            playerTimer.Start();
            FormClosing += delegate (object sender, FormClosingEventArgs e) { e.Cancel |= importing; };
            FormClosed += delegate
            {
                if (DialogResult == DialogResult.OK) return;
                GameAudio.SetMusic(original);
                foreach (var track in Added) MusicTrack.RemoveFile(track.FilePath);
            };
        }

        private MusicScene SelectedScene { get { return (MusicScene)sceneList.SelectedIndex; } }
        private List<string> SelectedQueue { get { return lists[sceneList.SelectedIndex]; } }

        private ListBox ListAt(Rectangle bounds, string name)
        {
            var list = new ListBox
            {
                Bounds = bounds,
                BackColor = Royal.Tile,
                ForeColor = Ink,
                AccessibleName = name,
                ItemHeight = Math.Max(26, bounds.Height / 7)
            };
            list.DrawItem += (_, e) =>
            {
                var rect = ListRow(list, e);
                Title(e.Graphics, list.GetItemText(list.Items[e.Index]), rect, TextSize - 1,
                    e.State.HasFlag(DrawItemState.Selected) ? Mint : Ink, -1);
            };
            list.MouseMove += (_, e) =>
            {
                int i = list.IndexFromPoint(e.Location);
                list.Tip = i < 0 ? null : list.GetItemText(list.Items[i]);
                list.Invalidate();
            };
            list.MouseLeave += delegate { list.Invalidate(); };
            Controls.Add(list);
            return list;
        }

        private PixelButton Button(string title, Rectangle bounds, Action click, bool primary = false)
        {
            Color face = primary ? Gold : Purple;
            var button = new PixelButton(Lang.Get(title), face) { Bounds = bounds, BattleFace = face };
            if (title == "↑" || title == "↓")
                button.RoyalPaint = (g, r, over) =>
                {
                    Royal.TileBox(g, r, false, over);
                    string[] arrow = ["...#...", "..###..", ".#####.", "##.#.##", "...#...", "...#...", "...#..."];
                    if (title == "↓") Array.Reverse(arrow);
                    Glyph(g, arrow, Royal.Part(r, 20, 20, 60, 60), button.Enabled ? Ink : Royal.Border);
                };
            button.Click += delegate { click(); };
            Controls.Add(button);
            return button;
        }

        private void ShowLibrary(MusicTrack select = null)
        {
            libraryView.Items.Clear();
            libraryView.Items.AddRange(library.Cast<object>().ToArray());
            if (select != null) libraryView.SelectedItem = select;
            else if (library.Count > 0) libraryView.SelectedIndex = 0;
        }

        private void ShowQueue(int select = 0)
        {
            queueView.Items.Clear();
            var tracks = SelectedQueue.Select(id => (object)library.First(track => track.Id == id)).ToArray();
            queueView.Items.AddRange(tracks);
            if (tracks.Length > 0) queueView.SelectedIndex = Math.Min(select, tracks.Length - 1);
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            if (sceneList.SelectedIndex < 0) return;
            var track = libraryView.SelectedItem as MusicTrack;
            int selected = queueView.SelectedIndex;
            addToQueue.Enabled = track != null && !SelectedQueue.Contains(track.Id);
            removeImport.Enabled = track != null && track.Imported;
            removeFromQueue.Enabled = selected >= 0;
            moveUp.Enabled = selected > 0;
            moveDown.Enabled = selected >= 0 && selected < SelectedQueue.Count - 1;
            play.Enabled = selected >= 0 && SelectedScene == GameAudio.Scene;
        }

        private void AddToQueue()
        {
            var track = libraryView.SelectedItem as MusicTrack;
            if (track == null || SelectedQueue.Contains(track.Id)) return;
            SelectedQueue.Add(track.Id);
            ShowQueue(SelectedQueue.Count - 1);
        }

        private void RemoveFromQueue()
        {
            int selected = queueView.SelectedIndex;
            if (selected < 0) return;
            SelectedQueue.RemoveAt(selected);
            ShowQueue(selected);
        }

        private void MoveQueueItem(int direction)
        {
            int selected = queueView.SelectedIndex, destination = selected + direction;
            if (selected < 0 || destination < 0 || destination >= SelectedQueue.Count) return;
            string choice = SelectedQueue[selected];
            SelectedQueue.RemoveAt(selected);
            SelectedQueue.Insert(destination, choice);
            ShowQueue(destination);
        }

        private void RemoveImported()
        {
            var track = libraryView.SelectedItem as MusicTrack;
            if (track == null || !track.Imported) return;
            library.Remove(track);
            foreach (var queue in lists) queue.Remove(track.Id);
            ShowLibrary();
            ShowQueue();
        }

        private MusicProfile Draft()
        {
            return new MusicProfile(library.Where(track => track.Imported), lists.Select(list => list.ToArray()).ToArray());
        }

        private void PlaySelected()
        {
            var track = queueView.SelectedItem as MusicTrack;
            if (track == null || SelectedScene != GameAudio.Scene) return;
            GameAudio.SetMusic(Draft());
            GameAudio.ChangeTrack(track.Id);
        }

        private void ChangeTrack(int step)
        {
            GameAudio.SetMusic(Draft());
            GameAudio.ChangeTrack(null, step);
        }

        private void UpdatePlayer()
        {
            var track = GameAudio.PlayingTrack;
            nowPlaying.Text = track == null ? Lang.Get("Музыка не играет") : Lang.Format("Сейчас играет · {0}", track.Name);
            UpdateButtons();
        }

        private void ImportFiles()
        {
            using var picker = new MusicPicker();
            if (picker.ShowDialog(this) == DialogResult.OK) ImportFiles(picker.SelectedFiles);
        }

        internal async void ImportFiles(string[] paths)
        {
            if (importing || paths.Length == 0) return;
            importing = true;
            import.Enabled = done.Enabled = false;
            notice.Text = Lang.Get("Импорт музыки…");
            try
            {
                var tracks = await Task.Run(() => paths.Select(path => TryImport(path)).Where(track => track != null).ToArray());
                Added.AddRange(tracks);
                library.AddRange(tracks);
                if (tracks.Length > 0) ShowLibrary(tracks[0]);
                notice.Text = tracks.Length == paths.Length ? Lang.Get("Выберите трек в медиатеке и добавьте его в очередь.") :
                    Lang.Format("Не удалось импортировать: {0}. Нужен MP3 или WAV до 30 минут.", paths.Length - tracks.Length);
            }
            finally
            {
                importing = false;
                import.Enabled = done.Enabled = true;
            }
        }

        private MusicTrack TryImport(string path)
        {
            try { return MusicTrack.Import(path, folder); }
            catch (Exception error)
            {
                if (error is IOException || error is InvalidDataException || error is UnauthorizedAccessException || error is SecurityException ||
                    error is ExternalException || error is ArgumentException || error is NotSupportedException ||
                    error is DllNotFoundException || error is EntryPointNotFoundException) return null;
                throw;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) playerTimer.Dispose();
            base.Dispose(disposing);
        }
    }
}
