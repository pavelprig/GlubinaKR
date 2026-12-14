using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Glubina
{
    static class Art
    {
        public static readonly Color Deep = Color.FromArgb(8, 32, 58), Teal = Color.FromArgb(27, 127, 140),
            Sand = Color.FromArgb(232, 213, 163), Coral = Color.FromArgb(255, 107, 94), Foam = Color.FromArgb(223, 246, 240);

        // Шрифты кешируются, чтобы не накапливать объекты GDI
        static readonly System.Collections.Generic.Dictionary<int, Font> fonts = new System.Collections.Generic.Dictionary<int, Font>();
        public static Font F(float size)
        {
            int key = Math.Max(6, (int)size);
            if (!fonts.ContainsKey(key)) fonts[key] = new Font("Trebuchet MS", key, FontStyle.Bold);
            return fonts[key];
        }

        static void Oval(Graphics g, Color c, float x, float y, float w, float h)
        {
            using (var b = new SolidBrush(c)) g.FillEllipse(b, x, y, w, h);
        }

        public static void Cell(Graphics g, Rectangle r, Tile t, bool showMine)
        {
            float s = r.Width * .9f, cx = r.X + s / 2, cy = r.Y + s / 2;
            var hex = new PointF[6];
            for (int i = 0; i < 6; i++)
            {
                double k = Math.PI / 3 * i - Math.PI / 2;
                hex[i] = new PointF(cx + (float)Math.Cos(k) * (r.Height / 2f - 1), cy + (float)Math.Sin(k) * (r.Height / 2f - 1));
            }
            bool open = t.Open || showMine && t.Mine;
            using (var b = new LinearGradientBrush(r, open ? Sand : Teal, open ? Color.FromArgb(205, 180, 130) : Color.FromArgb(14, 70, 105), 90f))
                g.FillPolygon(b, hex);
            if (!open)
                using (var p = new Pen(Color.FromArgb(90, Foam), 2))
                    g.DrawArc(p, r.X + s * .2f, r.Y + s * .2f, s * .6f, s * .4f, 200, 140);
            if (open && t.Mine)
            {
                using (var p = new Pen(Deep, Math.Max(2, s / 12)))
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4;
                        g.DrawLine(p, cx, cy, cx + (float)Math.Cos(a) * s * .42f, cy + (float)Math.Sin(a) * s * .42f);
                    }
                Oval(g, Deep, cx - s * .27f, cy - s * .27f, s * .54f, s * .54f);
                Oval(g, Coral, cx - s * .14f, cy - s * .14f, s * .14f, s * .14f);
            }
            else if (open && t.Near > 0)
            {
                Color[] c = { Teal, Color.FromArgb(46, 139, 87), Coral, Color.FromArgb(106, 76, 147), Color.FromArgb(178, 58, 72), Color.FromArgb(0, 96, 160), Deep, Color.DimGray };
                Oval(g, c[t.Near - 1], cx - s * .34f, cy - s * .34f, s * .68f, s * .68f);
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(t.Near.ToString(), F(s * .32f), Brushes.White, r, sf);
            }
            else if (t.Buoy)
            {
                using (var red = new Pen(Coral, s * .18f))
                using (var white = new Pen(Color.White, s * .18f))
                    for (int i = 0; i < 4; i++)
                        g.DrawArc(i % 2 == 0 ? red : white, cx - s * .26f, cy - s * .26f, s * .52f, s * .52f, i * 90, 90);
            }
        }

        // Фон меню: толща воды, водоросли, подлодка и пузыри
        public static void Scene(Graphics g, Size sz, int tick)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = Math.Max(1, sz.Width), h = Math.Max(1, sz.Height);
            using (var b = new LinearGradientBrush(new Rectangle(0, 0, w, h), Teal, Deep, 90f)) g.FillRectangle(b, 0, 0, w, h);
            using (var p = new Pen(Color.FromArgb(46, 120, 90), 10) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                for (int x = 30; x < w; x += 110)
                {
                    float sway = (float)Math.Sin(tick * .05 + x) * 18;
                    g.DrawBezier(p, x, h, x - 20, h - 50, x + 30, h - 90, x + sway, h - 130 - x % 70);
                }
            float sx = w * .68f, sy = h * .42f + (float)Math.Sin(tick * .06) * 10;
            var yellow = Color.FromArgb(247, 194, 66);
            using (var b = new SolidBrush(yellow)) g.FillRectangle(b, sx - 20, sy - 75, 60, 50);
            Oval(g, yellow, sx - 130, sy - 45, 260, 100);
            for (int i = 0; i < 3; i++)
            {
                Oval(g, Deep, sx - 80 + i * 60, sy - 16, 40, 40);
                Oval(g, Foam, sx - 74 + i * 60, sy - 10, 28, 28);
            }
            for (int i = 0; i < 30; i++)
            {
                float d = 6 + i % 5 * 4, y = h - (tick * (1 + i % 3) + i * 97) % (h + 40);
                using (var p = new Pen(Color.FromArgb(110, Foam), 2)) g.DrawEllipse(p, i * 137 % w, y, d, d);
            }
        }

        public static Button Btn(string text, Color back, Action click)
        {
            var b = new Button { Text = text, Size = new Size(230, 46), BackColor = back, ForeColor = Deep, FlatStyle = FlatStyle.Flat, Font = F(12), Margin = new Padding(0, 0, 0, 10), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0;
            b.Click += (s, e) => click();
            return b;
        }

        // Своё окно сообщений вместо системного
        public static string Say(string title, string text, bool askName = false)
        {
            using (var f = new Form { Text = title, ClientSize = new Size(420, 300), BackColor = Deep, ForeColor = Foam, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterScreen, MaximizeBox = false, MinimizeBox = false })
            {
                var lbl = new Label { Text = text, Bounds = new Rectangle(20, 20, 380, 160), Font = F(12), TextAlign = ContentAlignment.MiddleCenter };
                var box = new TextBox { Bounds = new Rectangle(95, 190, 230, 30), Font = F(12), MaxLength = 20, Visible = askName };
                var ok = Btn("Понятно", Sand, () => f.Close());
                ok.Location = new Point(95, 235);
                f.Controls.AddRange(new Control[] { lbl, box, ok });
                f.AcceptButton = ok;
                f.ShowDialog();
                return box.Text.Trim().Length > 0 ? box.Text.Trim() : "Безымянный матрос";
            }
        }
    }
}
