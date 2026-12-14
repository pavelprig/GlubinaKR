using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Text;
using System.Web.Script.Serialization;

namespace Glubina
{
    class Level
    {
        public string Name; public int W, H, Mines, Factor;
        public Level(string n, int w, int h, int m, int f) { Name = n; W = w; H = h; Mines = m; Factor = f; }
        public static readonly Level[] Free = { new Level("Лагуна", 9, 9, 10, 1), new Level("Риф", 16, 16, 40, 2), new Level("Бездна", 30, 16, 99, 3) };
        public static readonly Level[] Dive = { new Level("Отмель", 7, 7, 6, 4), new Level("Кораллы", 10, 10, 15, 4), new Level("Сумерки", 14, 14, 34, 4), new Level("Дно", 24, 16, 80, 4) };
    }

    class Run { public int Bubbles = 1, Sonar = 1, Diver = 2, Seconds, Penalty; }

    class Tile { public bool Mine, Open, Buoy; public int Near; }

    class Sea
    {
        public readonly int W, H, Mines;
        public readonly Tile[,] T;
        public bool Started, Dead;
        public readonly Random Rng = new Random();

        public Sea(Level l)
        {
            W = l.W; H = l.H; Mines = l.Mines; T = new Tile[W, H];
            foreach (var p in All()) T[p.X, p.Y] = new Tile();
        }
        public IEnumerable<System.Drawing.Point> All()
        {
            for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) yield return new System.Drawing.Point(x, y);
        }
        // Шесть соседей шестиугольника: нечётные ряды сдвинуты вправо
        IEnumerable<System.Drawing.Point> Around(int x, int y)
        {
            int a = x + (y % 2) - 1;
            var list = new[] { new System.Drawing.Point(x - 1, y), new System.Drawing.Point(x + 1, y),
                new System.Drawing.Point(a, y - 1), new System.Drawing.Point(a + 1, y - 1),
                new System.Drawing.Point(a, y + 1), new System.Drawing.Point(a + 1, y + 1) };
            return list.Where(p => p.X >= 0 && p.X < W && p.Y >= 0 && p.Y < H);
        }
        public Tile At(System.Drawing.Point p) { return T[p.X, p.Y]; }
        public bool Won { get { return !Dead && All().Count(p => At(p).Open) == W * H - Mines; } }
        public int BuoysLeft { get { return Mines - All().Count(p => At(p).Buoy); } }

        // Первый ход и его соседи всегда без мин
        void Seed(int fx, int fy)
        {
            var free = All().Where(p => (p.X != fx || p.Y != fy) && !Around(fx, fy).Contains(p)).OrderBy(p => Rng.Next()).Take(Mines);
            foreach (var p in free.ToList()) At(p).Mine = true;
            Count();
        }

        void Count()
        {
            foreach (var p in All()) At(p).Near = Around(p.X, p.Y).Count(q => At(q).Mine);
            Started = true;
        }

        public string Pack()
        {
            return new string(All().Select(p => (char)('0' + (At(p).Mine ? 1 : 0) + (At(p).Open ? 2 : 0) + (At(p).Buoy ? 4 : 0))).ToArray());
        }
        public void Unpack(string s)
        {
            if (s.Length != W * H) return;
            int i = 0;
            foreach (var p in All())
            {
                int v = s[i++] - '0';
                At(p).Mine = (v & 1) != 0; At(p).Open = (v & 2) != 0; At(p).Buoy = (v & 4) != 0;
            }
            if (All().Any(p => At(p).Mine)) Count();
        }

        public void Open(int x, int y)
        {
            if (!Started) Seed(x, y);
            var t = T[x, y];
            if (Dead || t.Buoy) return;
            if (t.Open)
            {
                if (t.Near > 0 && Around(x, y).Count(p => At(p).Buoy) == t.Near)
                    foreach (var p in Around(x, y).Where(p => !At(p).Open && !At(p).Buoy).ToList()) Open(p.X, p.Y);
                return;
            }
            t.Open = true;
            if (t.Mine) { Dead = true; return; }
            if (t.Near == 0) foreach (var p in Around(x, y).ToList()) if (!At(p).Open) Open(p.X, p.Y);
        }
    }

    // Сохранённая партия
    class Save
    {
        public bool Dive; public int Index; public Run Run; public string Field;
        static readonly string PathName = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "save.json");
        public static void Write(bool dive, int index, Run r, string field)
        {
            var data = new Save { Dive = dive, Index = index, Run = r, Field = field };
            try { File.WriteAllText(PathName, new JavaScriptSerializer().Serialize(data)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        public static Save Read()
        {
            try
            {
                var s = new JavaScriptSerializer().Deserialize<Save>(File.ReadAllText(PathName));
                if (s == null || s.Run == null || s.Field == null) return null;
                if (s.Index < 0 || s.Index >= (s.Dive ? Level.Dive : Level.Free).Length) return null;
                return s;
            }
            catch (Exception) { return null; }
        }
        public static void Clear()
        {
            try { File.Delete(PathName); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    class Record { public string Name, Level; public int Seconds; }

    // Таблица рекордов по времени
    static class Records
    {
        static readonly string PathName = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "records.json");
        public static List<Record> Top()
        {
            try
            {
                if (!File.Exists(PathName)) return new List<Record>();
                var list = new JavaScriptSerializer().Deserialize<List<Record>>(File.ReadAllText(PathName));
                return (list ?? new List<Record>()).Where(r => r != null && r.Level != null).OrderBy(r => r.Level).ThenBy(r => r.Seconds).ToList();
            }
            catch (Exception) { return new List<Record>(); }
        }
        public static void Add(string name, int sec, string level)
        {
            var list = Top();
            list.Add(new Record { Name = name, Seconds = sec, Level = level });
            var best = list.GroupBy(r => r.Level).SelectMany(g => g.OrderBy(r => r.Seconds).Take(5)).ToList();
            try { File.WriteAllText(PathName, new JavaScriptSerializer().Serialize(best)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    // Все звуки синтезируются кодом, файлы не нужны
    static class Sfx
    {
        const int Rate = 22050;
        static readonly Random R = new Random();
        public static readonly SoundPlayer
            Drop = Make(0.12, t => Math.Sin(6.283 * (400 * t + 2500 * t * t))),
            Buoy = Make(0.18, t => Math.Sin(6.283 * 880 * t) * (t < 0.07 || t > 0.1 ? 1 : 0)),
            Boom = Make(0.9, t => (R.NextDouble() - 0.5) + Math.Sin(6.283 * (90 * t - 30 * t * t))),
            Ping = Make(1.0, t => Math.Sin(6.283 * 1250 * t) * Math.Exp(-3 * t)),
            Bubble = Make(0.6, t => Math.Sin(6.283 * (300 + 2000 * (t % 0.15)) * (t % 0.15))),
            Win = Make(0.9, t => Math.Sin(6.283 * new[] { 392, 494, 587, 784 }[Math.Min(3, (int)(t / 0.18))] * t));

        static SoundPlayer Make(double len, Func<double, double> wave)
        {
            int n = (int)(len * Rate);
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 2);
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n * 2);
            for (int i = 0; i < n; i++)
            {
                double fade = 1 - (double)i / n;
                w.Write((short)(Math.Max(-1, Math.Min(1, wave((double)i / Rate))) * fade * 9000));
            }
            ms.Position = 0;
            return new SoundPlayer(ms);
        }
    }
}
