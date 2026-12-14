using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Glubina
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.Run(new MenuForm());
        }
    }

    class Canvas : Panel { public Canvas() { DoubleBuffered = true; ResizeRedraw = true; } }

    class MenuForm : Form
    {
        readonly Canvas sea = new Canvas { Dock = DockStyle.Fill };
        readonly FlowLayoutPanel list = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 300, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(35, 15, 0, 0), BackColor = Art.Deep };
        readonly Timer anim = new Timer { Interval = 40 };
        int tick;

        public MenuForm()
        {
            Text = "Глубина — подводный сапёр";
            ClientSize = new Size(1000, 700); MinimumSize = new Size(900, 700);
            StartPosition = FormStartPosition.CenterScreen;
            Controls.Add(sea); Controls.Add(list);
            list.Controls.Add(new Label { Text = "Глубина", ForeColor = Art.Foam, Font = Art.F(32), AutoSize = true, Margin = new Padding(0, 0, 0, 10) });
            list.Controls.Add(Art.Btn("Продолжить", Art.Teal, Resume));
            foreach (var l in Level.Free)
            {
                var level = l;
                list.Controls.Add(Art.Btn(level.Name + "  " + level.W + "×" + level.H, Art.Sand, () => Play(level)));
            }
            list.Controls.Add(Art.Btn("Погружение", Art.Coral, Dive));
            list.Controls.Add(Art.Btn("Судовой журнал", Art.Foam, Journal));
            list.Controls.Add(Art.Btn("Об игре", Art.Foam, () => Art.Say("Об игре",
                "Открой всё дно и не задень мины.\nЛКМ — нырнуть, ПКМ — буй.\nУ каждой клетки до шести соседей.\nКлик по числу открывает соседей.")));
            list.Controls.Add(Art.Btn("На берег", Art.Foam, Close));
            sea.Paint += (s, e) => Art.Scene(e.Graphics, sea.Size, tick);
            anim.Tick += (s, e) => { tick++; sea.Invalidate(); };
            anim.Start();
        }

        bool Show(Level l, Run run, bool dive, string field)
        {
            using (var g = new GameForm(l, run, dive, field)) return g.ShowDialog(this) == DialogResult.OK;
        }

        void Play(Level l) { Hide(); Show(l, new Run(), false, null); Show(); }

        void Dive() { DiveFrom(0, new Run(), null); }

        void DiveFrom(int start, Run run, string field)
        {
            Hide();
            int i = start;
            while (i < Level.Dive.Length && Show(Level.Dive[i], run, true, i == start ? field : null)) i++;
            if (i == Level.Dive.Length)
            {
                int total = run.Seconds + run.Penalty;
                Records.Add(Art.Say("Дно достигнуто!", "Все глубины пройдены за " + total + " с.\nВпиши своё имя:", true), total, "Погружение");
            }
            Show();
        }

        void Resume()
        {
            var s = Save.Read();
            if (s == null) { Art.Say("Продолжить", "Сохранённой партии нет."); return; }
            if (s.Dive) { DiveFrom(s.Index, s.Run, s.Field); return; }
            Hide(); Show(Level.Free[s.Index], s.Run, false, s.Field); Show();
        }

        void Journal()
        {
            var rows = Records.Top().GroupBy(x => x.Level).Select(g => g.Key + ":\r\n" + string.Join("\r\n", g.Select((x, n) => "  " + (n + 1) + ". " + x.Name + " — " + x.Seconds + " с")));
            var text = string.Join("\r\n\r\n", rows);
            using (var w = new Form { Text = "Судовой журнал: лучшее время", ClientSize = new Size(440, 500), StartPosition = FormStartPosition.CenterParent })
            {
                w.Controls.Add(new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Font = Art.F(12), BackColor = Art.Deep, ForeColor = Art.Foam, TabStop = false,
                    Text = text.Length > 0 ? text : "Журнал пуст." });
                w.ShowDialog(this);
            }
        }
    }

    class GameForm : Form
    {
        readonly Level level; readonly Run run; readonly bool dive;
        Sea sea;
        readonly Canvas view = new Canvas { Dock = DockStyle.Fill, BackColor = Art.Deep };
        readonly Label info = new Label { Width = 230, Height = 130, ForeColor = Art.Foam, Font = Art.F(14) };
        readonly Button bubbles, sonar, diver;
        readonly Timer clock = new Timer { Interval = 1000 }, anim = new Timer { Interval = 30 };
        Point fx; int fxLeft, sonarLeft; Color fxColor; bool over;
        int end;

        public GameForm(Level l, Run r, bool isDive, string field)
        {
            level = l; run = r; dive = isDive;
            Text = "Глубина — " + l.Name;
            WindowState = FormWindowState.Maximized;
            MinimumSize = new Size(900, 620);
            var side = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 270, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(20), BackColor = Color.FromArgb(14, 52, 82) };
            bubbles = Art.Btn("", Art.Foam, UseBubbles);
            sonar = Art.Btn("", Art.Sand, UseSonar);
            diver = Art.Btn("", Art.Coral, UseDiver);
            side.Controls.AddRange(new Control[] { info, bubbles, sonar, diver });
            if (!dive) side.Controls.Add(Art.Btn("Заново", Art.Teal, () => { run.Bubbles = run.Sonar = 1; run.Diver = 2; run.Seconds = run.Penalty = 0; New(); }));
            side.Controls.Add(Art.Btn("Всплыть", Art.Teal, Close));
            Controls.Add(view); Controls.Add(side);
            view.Paint += Draw;
            view.MouseClick += Click_;
            clock.Tick += (s, e) => { run.Seconds++; Hud(); };
            anim.Tick += (s, e) =>
            {
                if (fxLeft == 0 && sonarLeft == 0 && end == 0) return;
                if (fxLeft > 0) fxLeft--;
                if (sonarLeft > 0) sonarLeft--;
                view.Invalidate();
                if (end > 0 && --end == 0) Finish();
            };
            anim.Start();
            FormClosing += (s, e) =>
            {
                if (!over && (sea.Started || dive))
                    Save.Write(dive, Array.IndexOf(dive ? Level.Dive : Level.Free, level), run, sea.Pack());
            };
            FormClosed += (s, e) => { clock.Dispose(); anim.Dispose(); };
            New();
            if (field != null)
            {
                run.Seconds = r.Seconds;
                sea.Unpack(field);
                if (sea.Started) clock.Start();
                Hud();
            }
            else if (!dive) run.Seconds = run.Penalty = 0;
        }

        void New()
        {
            sea = new Sea(level); over = false; fxLeft = sonarLeft = end = 0; clock.Stop();
            Hud();
        }

        void Hud()
        {
            info.Text = level.Name + "\n\nМин без буя: " + sea.BuoysLeft + "\nВремя: " + run.Seconds + " с";
            bubbles.Text = "Пузыри: " + run.Bubbles;
            sonar.Text = "Сонар: " + run.Sonar;
            diver.Text = "Водолаз: " + run.Diver;
            view.Invalidate();
        }

        // Шестиугольное поле: возвращает квадрат, описывающий клетку
        Rectangle Rect(int x, int y)
        {
            double k = Math.Sqrt(3);
            double r = Math.Max(8, Math.Min((view.Width - 30) / (k * (sea.W + .5)), (view.Height - 30) / (1.5 * sea.H + .5)));
            double left = (view.Width - k * r * (sea.W + .5)) / 2, top = (view.Height - r * (1.5 * sea.H + .5)) / 2;
            return new Rectangle((int)(left + k * r * (x + (y % 2) * .5) + k * r / 2 - r), (int)(top + 1.5 * r * y), (int)(2 * r), (int)(2 * r));
        }

        static double Dist(Rectangle c, Point p)
        {
            double dx = c.X + c.Width / 2.0 - p.X, dy = c.Y + c.Height / 2.0 - p.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        void Draw(object o, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (end > 0 && sea.Dead) g.TranslateTransform((float)Math.Sin(end * 2.0) * end / 8, 0);
            foreach (var p in sea.All()) Art.Cell(g, Rect(p.X, p.Y), sea.At(p), sonarLeft > 0 || sea.Dead);
            if (fxLeft > 0) Rings(g, Rect(fx.X, fx.Y), 30 - fxLeft, fxColor);
            if (end == 0) return;
            int t = 60 - end, n = 0;
            if (sea.Dead)
                foreach (var p in sea.All().Where(p => sea.At(p).Mine))
                {
                    int age = t - (n++ % 12) * 3;
                    if (age >= 0 && age < 24) Rings(g, Rect(p.X, p.Y), age, Art.Coral);
                }
            else
                for (int i = 0; i < 90; i++)
                {
                    float x = i * 173 % Math.Max(1, view.Width), y = view.Height - t * (6 + i % 9) - i % 7 * 20 + 100;
                    using (var b = new SolidBrush(i % 2 == 0 ? Art.Sand : i % 3 == 0 ? Art.Coral : Art.Foam))
                        g.FillEllipse(b, x, y, 8 + i % 5 * 3, 8 + i % 5 * 3);
                }
        }

        static void Rings(Graphics g, Rectangle r, int age, Color c)
        {
            for (int i = 0; i < 3; i++)
            {
                int grow = age * (i + 2);
                using (var pen = new Pen(Color.FromArgb(Math.Max(0, 240 - age * 8), c), 4)) g.DrawEllipse(pen, Rectangle.Inflate(r, grow, grow));
            }
        }

        void Ripple(Point p, Color c) { fx = p; fxColor = c; fxLeft = 30; }

        void Click_(object o, MouseEventArgs e)
        {
            if (over) return;
            foreach (var p in sea.All().Where(p => Dist(Rect(p.X, p.Y), e.Location) < Rect(p.X, p.Y).Width * .45))
            {
                var t = sea.At(p);
                if (e.Button == MouseButtons.Right && !t.Open) { t.Buoy = !t.Buoy; Sfx.Buoy.Play(); }
                else if (e.Button == MouseButtons.Left && !t.Buoy)
                {
                    Sfx.Drop.Play();
                    sea.Open(p.X, p.Y);
                    clock.Start();
                    if (sea.Dead) Ripple(p, Art.Coral);
                }
                break;
            }
            Check();
        }

        void Check()
        {
            Hud();
            if (over || !(sea.Dead || sea.Won)) return;
            over = true; clock.Stop(); Save.Clear();
            end = 60; // сначала анимация, затем итог
            if (sea.Dead) Sfx.Boom.Play(); else Sfx.Win.Play();
        }

        void Finish()
        {
            if (sea.Dead)
            {
                Art.Say("Пробоина!", "Мина! Лодка возвращается на базу.\nВремя: " + run.Seconds + " с");
                if (dive) Close();
            }
            else if (dive)
            {
                Art.Say("Глубина пройдена", level.Name + " позади!\nОбщее время: " + run.Seconds + " с");
                DialogResult = DialogResult.OK;
            }
            else
            {
                int total = run.Seconds + run.Penalty;
                var name = Art.Say("Чистое дно!", "Время: " + run.Seconds + " с\nШтраф за помощь: " + run.Penalty + " с\nВпиши своё имя:", true);
                Records.Add(name, total, level.Name);
            }
        }

        bool Ready(int charges) { return !over && sea.Started && charges > 0; }

        // Открывает три безопасные клетки
        void UseBubbles()
        {
            if (!Ready(run.Bubbles)) return;
            var safe = sea.All().Where(p => !sea.At(p).Mine && !sea.At(p).Open).OrderBy(p => sea.Rng.Next()).Take(3).ToList();
            foreach (var p in safe) { sea.At(p).Buoy = false; sea.Open(p.X, p.Y); Ripple(p, Art.Foam); }
            run.Bubbles--; run.Penalty += 10; Sfx.Bubble.Play(); Check();
        }

        // На 1,5 секунды показывает все мины
        void UseSonar()
        {
            if (!Ready(run.Sonar)) return;
            run.Sonar--; run.Penalty += 10; sonarLeft = 50; Sfx.Ping.Play();
            Ripple(new Point(sea.W / 2, sea.H / 2), Art.Sand); Hud();
        }

        // Ставит буй на одну мину
        void UseDiver()
        {
            if (!Ready(run.Diver)) return;
            var mines = sea.All().Where(p => sea.At(p).Mine && !sea.At(p).Buoy).ToList();
            if (mines.Count == 0) return;
            var m = mines[sea.Rng.Next(mines.Count)];
            sea.At(m).Buoy = true; run.Diver--; run.Penalty += 10; Ripple(m, Art.Coral); Sfx.Buoy.Play(); Hud();
        }
    }
}
