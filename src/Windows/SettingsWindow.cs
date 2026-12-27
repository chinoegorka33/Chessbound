using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using static ClassicChess.BattleArt;

namespace ClassicChess
{
    internal sealed class SettingsWindow : RoyalDialog
    {
        private readonly bool[] values;
        private DisplayMode display;
        private readonly PixelSlider[] sliders = new PixelSlider[4];
        private bool muted;
        private bool developerMode;
        private GraphicEffects graphics;
        private MusicProfile music;
        private readonly List<MusicTrack> imported = new List<MusicTrack>();

        private readonly string language;

        public SettingsWindow(ViewOptions current, string musicFolder, Size? size = null)
            : base("Настройки", size ?? ReadingSize(null, 1160, 748), DialogArt.Gear)
        {
            display = current.Display;
            values = new[] { current.Coordinates, current.MoveHints };
            graphics = current.Graphics;
            muted = current.Audio.Muted;
            music = current.Music;
            language = current.Language;
            developerMode = current.DeveloperMode;
            Panel[] panels = Enumerable.Range(0, 4).Select(_ => new Panel { Bounds = Content }).ToArray();
            Tabs(["Экран", "Графика", "Звук", "Игра"], 0, index =>
            {
                for (int i = 0; i < panels.Length; i++) panels[i].Visible = i == index;
            });
            Controls.AddRange(panels);
            AddScreen(panels[0]);
            AddGraphics(panels[1]);
            var audio = panels[2];
            AddAudio(audio, current.Audio);
            var playlists = new PixelButton(Lang.Get("Музыкальные плейлисты"), Purple)
            {
                BattleFace = Purple,
                Bounds = new(Content.Width * 55 / 100, Content.Height * 86 / 100 - ActionHeight / 2,
                Content.Width * 43 / 100, ActionHeight)
            };
            playlists.Click += delegate
            {
                using (var window = new MusicWindow(music, musicFolder, Size))
                {
                    if (window.ShowDialog(this) != DialogResult.OK) return;
                    music = window.Result;
                    imported.AddRange(window.Added);
                    GameAudio.SetMusic(music);
                }
            };
            audio.Controls.Add(playlists);
            AddGameOptions(panels[3]);
            Footer(true);
            FormClosed += delegate
            {
                if (DialogResult != DialogResult.OK)
                {
                    GameAudio.SetLevels(current.Audio);
                    GameAudio.SetMusic(current.Music);
                }
                foreach (var track in imported)
                    if (DialogResult != DialogResult.OK || !music.Library.Any(entry => entry.Id == track.Id))
                        MusicTrack.RemoveFile(track.FilePath);
            };
        }

        private PixelButton Row(Panel panel, Rectangle area, string title, int right = 30)
        {
            panel.Paint += (_, e) => Box(e.Graphics, Rectangle.Inflate(area, -1, -1), Royal.Panel, 4, RGB(0x603855));
            var inset = Rectangle.Inflate(area, -Gap, 0);
            int h = Math.Min(ActionHeight, area.Height * 2 / 3);
            var buttonArea = Royal.Part(inset, 100 - right, 0, right, 100);
            var toggle = new PixelButton("", Royal.Tile)
            { Bounds = new(buttonArea.X, area.Y + (area.Height - h) / 2, buttonArea.Width, h) };
            toggle.RoyalPaint = (g, r, over) =>
            {
                bool active = toggle.SelectionAccent.HasValue;
                Royal.TileBox(g, r, active, over);
                int k = Math.Clamp(r.Height / 2, 14, 21);
                if (active) Glyph(g, DialogArt.Check, new(5, 0, k, r.Height), Mint);
                int start = active ? k + 7 : 4;
                Title(g, toggle.Text, new(start, 0, r.Width - start - 5, r.Height), Math.Max(11, TextSize - 1), active ? Mint : Muted);
            };
            var label = new RoyalLabel(title, Royal.Part(inset, 0, 0, 98 - right, 100), Ink, TextSize);
            panel.Controls.AddRange([label, toggle]);
            return toggle;
        }

        private void AddScreen(Panel panel)
        {
            var r = panel.ClientRectangle;
            var preview = Royal.Part(r, 63, 0, 37, 100);
            panel.Paint += (_, e) =>
            {
                var g = e.Graphics;
                Royal.Frame(g, preview, TextSize);
                int cell = Math.Min(preview.Width, preview.Height) / 6;
                int left = preview.X + (preview.Width - cell * 5) / 2, top = (preview.Height - 5 * cell) / 2;
                for (int i = 0; i < 5; i++)
                {
                    if (values[0])
                    {
                        Title(g, ((char)('a' + i)).ToString(), new(left + i * cell, top + 5 * cell, cell, cell / 2), TextSize - 3, Muted);
                        Title(g, (5 - i).ToString(), new(left - cell / 2, top + i * cell, cell / 2, cell), TextSize - 3, Muted);
                    }
                    for (int j = 0; j < 5; j++)
                    {
                        var square = new Rectangle(left + i * cell, top + j * cell, cell, cell);
                        Box(g, square, (i + j) % 2 == 0 ? RGB(0xf4d5a5) : RGB(0x78628c));
                        if (i == 2 && j == 2)
                        {
                            Box(g, square, RGB(0xe4ac4f));
                            PixelArt.DrawPiece(g, Rectangle.Inflate(square, -2, -2), (int)Kind.Knight);
                        }
                        if (values[1] && Math.Abs((i - 2) * (j - 2)) == 2)
                            Box(g, Royal.Part(square, 37, 37, 26, 26), RGB(0x166352), cell / 8, Mint);
                    }
                }
            };
            string[] names = [Lang.Get("Режим окна (F11)"), Lang.Get("Координаты доски"), Lang.Get("Подсказки ходов")];
            for (int i = 0; i < names.Length; i++)
            {
                int option = i;
                var area = Royal.Part(r, 0, 5 + i * 31, 61, 28);
                var toggle = Row(panel, area, names[i], i == 0 ? 52 : 32);
                if (i == 0)
                    toggle.RoyalPaint = (g, box, over) =>
                    {
                        Royal.TileBox(g, box, false, over);
                        Title(g, toggle.Text, Royal.Part(box, 4, 0, 81, 100), TextSize - 1, Gold);
                        Title(g, ">", Royal.Part(box, 87, 0, 10, 100), TextSize, Gold);
                    };
                void UpdateMode()
                {
                    if (option == 0)
                    {
                        toggle.Text = Lang.Get(display switch
                        {
                            DisplayMode.Borderless => "Оконный без рамок",
                            DisplayMode.Fullscreen => "Полноэкранный",
                            _ => "Оконный"
                        });
                        toggle.AccessibleName = names[0] + " · " + toggle.Text;
                    }
                    else UpdateToggle(toggle, names[option], values[option - 1]);
                    panel.Invalidate();
                }
                toggle.Click += delegate
                {
                    if (option == 0) display = ViewOptions.NextDisplay(display);
                    else values[option - 1] = !values[option - 1];
                    UpdateMode();
                };
                UpdateMode();
            }
        }

        private void AddGraphics(Panel panel)
        {
            var levels = new[] { Lang.Get("Низкая"), Lang.Get("Средняя"), Lang.Get("Высокая") };
            var presets = new[] { GraphicEffects.None, GraphicsOptions.Balanced, GraphicEffects.All };
            var names = new[] { Lang.Get("Фоны и узоры"), Lang.Get("Анимация фона"), Lang.Get("Движение фигур"),
                Lang.Get("Эффекты боя"), Lang.Get("Плавные переходы"), Lang.Get("Иконки интерфейса") };
            var effects = new[] { GraphicEffects.Background, GraphicEffects.Ambient, GraphicEffects.PieceMotion,
                GraphicEffects.Battle, GraphicEffects.Transitions, GraphicEffects.Icons };
            var r = panel.ClientRectangle;
            var caption = new RoyalLabel("", Royal.Part(r, 0, 0, 100, 10), Gold, TextSize + 1);
            panel.Controls.Add(caption);
            var presetButtons = new PixelButton[levels.Length];
            var toggles = new PixelButton[effects.Length];
            Action update = delegate
            {
                int active = Array.IndexOf(presets, graphics);
                caption.Text = active < 0 ? Lang.Get("Уровень графики · Свой") : Lang.Get("Уровень графики");
                for (int i = 0; i < presetButtons.Length; i++)
                {
                    presetButtons[i].SelectionAccent = i == active ? Mint : null;
                    presetButtons[i].Invalidate();
                }
                for (int i = 0; i < toggles.Length; i++) UpdateToggle(toggles[i], names[i], (graphics & effects[i]) != 0);
            };
            for (int i = 0; i < levels.Length; i++)
            {
                GraphicEffects preset = presets[i];
                var button = new PixelButton(levels[i], Royal.Tile)
                { Bounds = Royal.Part(r, 34 * i, 12, 32, 14) };
                RoyalPage.StyleChoice(button);
                presetButtons[i] = button;
                button.Click += delegate { graphics = preset; update(); };
                panel.Controls.Add(button);
            }
            for (int i = 0; i < names.Length; i++)
            {
                GraphicEffects effect = effects[i];
                var toggle = Row(panel, Royal.Part(r, (i % 2) * 51, 30 + i / 2 * 24, 49, 22), names[i]);
                toggles[i] = toggle;
                toggle.Click += delegate { graphics ^= effect; update(); };
            }
            update();
        }

        private void AddGameOptions(Panel game)
        {
            var r = game.ClientRectangle;
            string label = Lang.Get("Режим разработчика");
            var toggle = Row(game, Royal.Part(r, 0, 0, 100, 25), label, 25);
            UpdateToggle(toggle, label, developerMode);
            toggle.Click += delegate
            {
                developerMode = !developerMode;
                UpdateToggle(toggle, label, developerMode);
                game.Invalidate();
            };
            var scene = Royal.Part(r, 0, 30, 100, 70);
            game.Paint += (_, e) =>
            {
                var g = e.Graphics;
                Royal.Frame(g, scene, TextSize);
                Royal.Art(g, Royal.Part(scene, 3, 7, 37, 86), Royal.Archive);
                Box(g, Royal.Part(scene, 44, 16, 1, 68) with { Width = 1 }, Royal.Border);
                var color = developerMode ? Mint : Muted;
                Glyph(g, DialogArt.Token, Royal.Part(scene, 49, 17, 7, 25), color);
                Glyph(g, DialogArt.Shield, Royal.Part(scene, 49, 57, 7, 25), color);
            };
            string[] lines = Lang.Get("Бесконечные шашки в Шашечной.\nБесконечные жизни и монеты в рогалике.").Split('\n', 2);
            for (int i = 0; i < lines.Length; i++)
                game.Controls.Add(new RoyalCopy(lines[i], TextSize, Ink) { Bounds = Royal.Part(scene, 59, 10 + 40 * i, 37, 39) });
        }

        private void AddAudio(Panel audio, AudioLevels current)
        {
            string[] labels = { Lang.Get("Общая громкость"), Lang.Get("Музыка"), Lang.Get("Игровые эффекты"), Lang.Get("Кнопки интерфейса") };
            int[] initial = { current.Master, current.Music, current.Effects, current.Buttons };
            for (int i = 0; i < sliders.Length; i++)
            {
                int index = i;
                var area = Royal.Part(audio.ClientRectangle, 0, i * 18, 100, 16);
                audio.Paint += (_, e) => Box(e.Graphics, area, Royal.Panel, 4, RGB(0x603855));
                var slider = new PixelSlider(labels[i], initial[i])
                { Bounds = Royal.Part(area, 36, 12, 51, 76), BackColor = Royal.Panel };
                sliders[i] = slider;
                var label = new RoyalLabel(labels[i], Royal.Part(area, 2, 0, 33, 100), Ink, TextSize);
                var percent = new RoyalLabel(slider.Value + "%", Royal.Part(area, 88, 0, 10, 100), Mint, TextSize, 1);
                slider.ValueChanged += delegate
                {
                    percent.Text = slider.Value + "%";
                    GameAudio.SetLevels(AudioSelection());
                };
                slider.Preview += delegate
                {
                    if (index == 0 || index == 2) GameAudio.Play(AudioCue.Move);
                    else if (index == 3) GameAudio.Play(AudioCue.Button);
                };
                audio.Controls.AddRange(new Control[] { label, slider, percent });
            }
            string muteLabel = Lang.Get("Отключить весь звук");
            var mute = Row(audio, Royal.Part(audio.ClientRectangle, 0, 74, 51, 24), muteLabel);
            UpdateToggle(mute, muteLabel, muted);
            mute.Click += delegate
            {
                muted = !muted;
                UpdateToggle(mute, muteLabel, muted);
                GameAudio.SetLevels(AudioSelection());
            };
            Action<bool> syncMute = delegate (bool value)
            {
                muted = value;
                UpdateToggle(mute, muteLabel, value);
            };
            GameAudio.MuteChanged += syncMute;
            Disposed += delegate { GameAudio.MuteChanged -= syncMute; };
        }

        private AudioLevels AudioSelection()
        {
            return new AudioLevels(sliders[0].Value, sliders[1].Value, sliders[2].Value, sliders[3].Value, muted);
        }

        private static void UpdateToggle(PixelButton button, string label, bool value)
        {
            button.SelectionAccent = value ? Mint : null;
            button.Invalidate();
            button.Text = value ? Lang.Get("Вкл.") : Lang.Get("Выкл.");
            button.AccessibleName = label + ": " + button.Text;
        }

        public ViewOptions Selection()
        {
            return new ViewOptions
            {
                Display = display,
                Graphics = graphics,
                Coordinates = values[0],
                MoveHints = values[1],
                Audio = AudioSelection(),
                Music = music,
                Language = language,
                DeveloperMode = developerMode
            };
        }

    }
}

