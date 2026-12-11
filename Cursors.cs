// Cursors: estilos de cursor para Windows dibujados por código y configurables.
// Compilar con build.ps1 (usa el csc.exe de .NET Framework, C# 5).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Cursors")]
[assembly: AssemblyProduct("Cursors")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace CursorsApp
{
    // ------------------------------------------------------------- opciones

    static class Opt
    {
        public static Color Rgb(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }

        public static readonly string[] Shapes = { "cruz", "cruz-hueco", "aspa", "mira", "punto", "anillo", "mota", "flecha" };
        public static readonly string[] ShapeNames = { "Cruz", "Cruz con hueco", "Aspa", "Mira", "Punto y anillo", "Anillo", "Mota", "Flecha" };

        // Color.Empty en la última posición = color personalizado.
        public static readonly Color[] Fills = { Color.White, Rgb(0x9CA3AF), Rgb(0x111111), Rgb(0xFFD23F), Rgb(0xC6F432), Color.Empty };
        public static readonly string[] FillNames = { "Blanco", "Gris", "Negro", "Amarillo", "Lima", "Personalizado" };
        public const int FillCustom = 5;

        public static readonly Color[] Accents = { Color.Empty, Rgb(0xFF2E88), Rgb(0xFF5A1F), Rgb(0xC6F432), Rgb(0x2563EB), Rgb(0xFFD23F), Color.Empty };
        public static readonly string[] AccentNames = { "Sin color", "Rosa", "Naranja", "Lima", "Azul", "Amarillo", "Personalizado" };
        public const int AccentCustom = 6;

        public static readonly float[] Weights = { 1f, 2f, 3f };
        public static readonly string[] WeightNames = { "Fino", "Normal", "Grueso" };

        // Borde: sin borde, negro, blanco o personalizado.
        public static readonly Color[] Outlines = { Color.Empty, Rgb(0x111111), Color.White, Color.Empty };
        public static readonly string[] OutlineNames = { "Sin borde", "Negro", "Blanco", "Personalizado" };
        public const int OutlineCustom = 3;

        public static readonly float[] Arms = { 6f, 8f, 10f };
        public static readonly string[] SizeNames = { "Pequeño", "Normal", "Grande" };

        public static readonly float[] LinkFactors = { 1.4f, 0.6f, 1f };
        public static readonly string[] LinkNames = { "Crece", "Encoge", "Se rellena" };
        public const int LinkFill = 2;

        // Las formas macizas no se pueden rellenar: su tercer modo es vaciarse.
        public static string LinkName(int shape, int link)
        {
            if (link == LinkFill && (Shapes[shape] == "mota" || Shapes[shape] == "flecha")) return "Se vacía";
            return LinkNames[link];
        }

        public static int ShapeIndex(string s) { int i = Array.IndexOf(Shapes, s); return i < 0 ? 0 : i; }
    }

    class Settings
    {
        public int Shape, Fill, Accent, Weight = 1, Outline = 1, Size = 1, Link;
        // Colores personalizados (ARGB). Se guardan aunque no estén elegidos.
        public int FillRgb = unchecked((int)0xFF7C3AED), AccentRgb = unchecked((int)0xFF7C3AED), OutlineRgb = unchecked((int)0xFF7C3AED);

        public Color FillColor { get { return Fill == Opt.FillCustom ? Color.FromArgb(FillRgb) : Opt.Fills[Fill]; } }
        public Color AccentColorOf(int i) { return i == Opt.AccentCustom ? Color.FromArgb(AccentRgb) : Opt.Accents[i]; }
        public Color OutlineColorOf(int i) { return i == Opt.OutlineCustom ? Color.FromArgb(OutlineRgb) : Opt.Outlines[i]; }

        public Settings(int shape, int fill, int accent, int weight, int outline, int size, int link)
        {
            Shape = shape; Fill = fill; Accent = accent; Weight = weight; Outline = outline; Size = size; Link = link;
        }
        public Settings Clone() { return (Settings)MemberwiseClone(); }

        public string Serialize()
        {
            return string.Join(";", new string[] {
                Opt.Shapes[Shape], Fill.ToString(), Accent.ToString(), Weight.ToString(),
                Outline.ToString(), Size.ToString(), Link.ToString(), "c",
                FillRgb.ToString("X8"), AccentRgb.ToString("X8"), OutlineRgb.ToString("X8") });
        }

        public static Settings Parse(string s, Settings fallback)
        {
            try
            {
                string[] p = s.Split(';');
                Settings r = new Settings(Opt.ShapeIndex(p[0]), int.Parse(p[1]), int.Parse(p[2]),
                    int.Parse(p[3]), int.Parse(p[4]), int.Parse(p[5]), int.Parse(p[6]));
                // Formato 1.1 (sin marca "b"): el contorno era "con" y su color salía del relleno.
                if (p.Length == 7 && r.Outline == 1 && r.Fill < Opt.Fills.Length)
                    r.Outline = Style.Contrast(Opt.Fills[r.Fill]) == Color.White ? 2 : 1;
                if (p.Length >= 11)
                {
                    r.FillRgb = Convert.ToInt32(p[8], 16);
                    r.AccentRgb = Convert.ToInt32(p[9], 16);
                    r.OutlineRgb = Convert.ToInt32(p[10], 16);
                    // Formato "b" con colores: tenía la opción adaptativa (color 5, borde 3), ya retirada.
                    if (p[7] == "b")
                    {
                        if (r.Fill == 5) r.Fill = 0; else if (r.Fill == 6) r.Fill = Opt.FillCustom;
                        if (r.Outline == 3) r.Outline = Style.Contrast(r.FillColor).ToArgb() == Color.White.ToArgb() ? 2 : 1;
                        else if (r.Outline == 4) r.Outline = Opt.OutlineCustom;
                    }
                }
                r.Normalize();
                if (r.Fill >= Opt.Fills.Length || r.Accent >= Opt.Accents.Length || r.Weight >= Opt.Weights.Length ||
                    r.Outline >= Opt.Outlines.Length || r.Size >= Opt.Arms.Length || r.Link >= Opt.LinkNames.Length)
                    return fallback.Clone();
                return r;
            }
            catch (Exception) { return fallback.Clone(); }
        }

        public bool Same(Settings o) { return Serialize() == o.Serialize(); }

        // Un detalle o un borde del mismo color que el cursor no se ve: no se permiten.
        public bool AccentClashes(int accent)
        {
            return accent > 0 && AccentColorOf(accent).ToArgb() == FillColor.ToArgb();
        }
        public bool OutlineClashes(int outline)
        {
            return outline > 0 && OutlineColorOf(outline).ToArgb() == FillColor.ToArgb();
        }

        // Un modo de enlace que deja el cursor igual que el normal no sirve: se compara
        // el dibujo real de los dos a 32 px.
        public bool LinkWorks(int link)
        {
            Settings t = Clone();
            t.Link = link;
            Style st = Style.From(t);
            using (Bitmap a = Painter.Render(st, "Arrow", 32, 0))
            using (Bitmap b = Painter.Render(st, "Hand", 32, 0))
            {
                // Distinto de verdad: al menos 4 píxeles y un 12 % de lo que ocupa el dibujo.
                int diff = Painter.DiffPixels(a, b), area = Math.Max(Painter.InkPixels(a), Painter.InkPixels(b));
                return diff >= 4 && diff >= area * 0.12;
            }
        }

        public Settings Normalize()
        {
            if (!LinkWorks(Link))
                for (int i = 0; i < Opt.LinkNames.Length; i++)
                    if (LinkWorks(i)) { Link = i; break; }
            if (AccentClashes(Accent)) Accent = 0;
            if (OutlineClashes(Outline))
                Outline = Style.Contrast(FillColor).ToArgb() == Color.White.ToArgb() ? 2 : 1;
            return this;
        }
    }

    class Preset
    {
        public string Id, Name;
        public Settings Defaults;
        public Preset(string id, string name, Settings d) { Id = id; Name = name; Defaults = d; }
    }

    // Ajustes ya traducidos a colores y medidas.
    class Style
    {
        public string Shape;
        public Color Fill, Line, Accent;
        public bool HasAccent;
        public float W, O, A;
        public int Link;

        public static Style From(Settings s)
        {
            Style st = new Style();
            st.Shape = Opt.Shapes[s.Shape];
            st.Fill = Opaque(s.FillColor);
            st.Line = s.Outline == 0 ? Contrast(st.Fill) : Opaque(s.OutlineColorOf(s.Outline));
            st.HasAccent = s.Accent > 0;
            st.Accent = st.HasAccent ? Opaque(s.AccentColorOf(s.Accent)) : st.Fill;
            st.W = Opt.Weights[s.Weight];
            st.O = s.Outline > 0 ? 1f : 0f;
            st.A = Opt.Arms[s.Size];
            st.Link = s.Link;
            return st;
        }

        static Color Opaque(Color c) { return Color.FromArgb(255, c.R, c.G, c.B); }

        public static Color Contrast(Color c)
        {
            double lum = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
            return lum > 0.55 ? Opt.Rgb(0x111111) : Color.White;
        }
    }

    class State
    {
        public string Reg, File;
        public float Hx, Hy;
        public bool Animated, Pointer;
        public State(string reg, string file, float hx, float hy, bool animated, bool pointer)
        {
            Reg = reg; File = file; Hx = hx; Hy = hy; Animated = animated; Pointer = pointer;
        }
        public string FileName { get { return File + (Animated ? ".ani" : ".cur"); } }
    }

    static class Data
    {
        // Forma, color, detalle, grosor, contorno, tamaño, enlace (índices de Opt).
        public static readonly Preset[] Presets = {
            new Preset("pulso",      "Pulso",      new Settings(0, 0, 0, 1, 1, 1, 0)),
            new Preset("hilo",       "Hilo",       new Settings(0, 2, 0, 0, 2, 1, 0)),
            new Preset("aspa",       "Aspa",       new Settings(2, 0, 0, 1, 1, 1, 0)),
            new Preset("anillo",     "Anillo",     new Settings(5, 2, 0, 0, 2, 1, 2)),
            new Preset("mota",       "Mota",       new Settings(6, 2, 0, 1, 2, 0, 0)),
            new Preset("flecha",     "Flecha",     new Settings(7, 0, 0, 1, 1, 1, 0)),
            new Preset("cruz",       "Cruz",       new Settings(1, 0, 1, 1, 1, 1, 2)),
            new Preset("cruz-negra", "Cruz negra", new Settings(1, 2, 3, 1, 2, 1, 2)),
            new Preset("mira",       "Mira",       new Settings(3, 0, 2, 1, 1, 1, 2)),
            new Preset("punto",      "Punto",      new Settings(4, 3, 4, 1, 1, 1, 2)),
        };

        // Mismo orden que la lista de esquemas de Windows (Control Panel\Cursors\Schemes).
        public static readonly State[] States = {
            new State("Arrow",       "normal",        0,  0, false, true),
            new State("Help",        "ayuda",         0,  0, false, true),
            new State("AppStarting", "segundo-plano", 0,  0, true,  true),
            new State("Wait",        "ocupado",       16, 16, true,  false),
            new State("Crosshair",   "precision",     16, 16, false, false),
            new State("IBeam",       "texto",         16, 16, false, false),
            new State("NWPen",       "escritura",      6, 26, false, false),
            new State("No",          "no-disponible", 16, 16, false, false),
            new State("SizeNS",      "vertical",      16, 16, false, false),
            new State("SizeWE",      "horizontal",    16, 16, false, false),
            new State("SizeNWSE",    "diagonal-1",    16, 16, false, false),
            new State("SizeNESW",    "diagonal-2",    16, 16, false, false),
            new State("SizeAll",     "mover",         16, 16, false, false),
            new State("UpArrow",     "alternativo",   16,  5, false, false),
            new State("Hand",        "vinculo",       0,  0, false, true),
            new State("Pin",         "ubicacion",     0,  0, false, true),
            new State("Person",      "persona",       0,  0, false, true),
        };

        public static Preset PresetById(string id)
        {
            foreach (Preset p in Presets) if (p.Id == id) return p;
            return null;
        }
    }

    // ---------------------------------------------------------------- dibujo

    class El
    {
        public GraphicsPath Path;
        public bool Fill;
        public float W;
        public Color C;
        public bool Outline = true;
    }

    // Todo se dibuja sobre una rejilla de 32x32 y se escala a cada tamaño.
    // Cada grupo pinta primero su contorno y luego el color, así los trazos
    // de un mismo grupo se funden y los grupos posteriores quedan encima.
    static class Painter
    {
        public const int Frames = 12;
        public const int FrameJiffies = 5; // 1/60 s por unidad: 12 x 5 = una vuelta por segundo
        public static readonly int[] Sizes = { 32, 48, 64, 96, 128 };
        // Windows rechaza fotogramas .ani de más de 128 KB: los animados van sin el de 96.
        public static readonly int[] AniSizes = { 32, 48, 64, 128 };

        static readonly PointF P = new PointF(15, 15);   // centro del puntero
        static readonly PointF T = new PointF(6, 4);     // punta de la flecha
        static readonly PointF B = new PointF(25, 25);   // centro de la insignia
        static readonly PointF M = new PointF(16, 16);   // centro de los cursores centrados

        static GraphicsPath Line(float x1, float y1, float x2, float y2)
        {
            GraphicsPath p = new GraphicsPath(); p.AddLine(x1, y1, x2, y2); return p;
        }
        static GraphicsPath Lines(params PointF[] pts)
        {
            GraphicsPath p = new GraphicsPath(); p.AddLines(pts); return p;
        }
        static GraphicsPath Circle(PointF c, float r)
        {
            GraphicsPath p = new GraphicsPath(); p.AddEllipse(c.X - r, c.Y - r, 2 * r, 2 * r); return p;
        }
        static GraphicsPath Arc(PointF c, float r, float start, float sweep)
        {
            GraphicsPath p = new GraphicsPath(); p.AddArc(c.X - r, c.Y - r, 2 * r, 2 * r, start, sweep); return p;
        }
        static GraphicsPath Polygon(params PointF[] pts)
        {
            GraphicsPath p = new GraphicsPath(); p.AddPolygon(pts); return p;
        }
        static El S(GraphicsPath p, float w, Color c) { El e = new El(); e.Path = p; e.W = w; e.C = c; return e; }
        static El F(GraphicsPath p, Color c) { El e = new El(); e.Path = p; e.Fill = true; e.C = c; return e; }
        static El Bare(El e) { e.Outline = false; return e; }
        static PointF Pt(float x, float y) { return new PointF(x, y); }

        static void Cross(List<El> g, PointF c, float gap, float arm, float w, Color col)
        {
            g.Add(S(Line(c.X - arm, c.Y, c.X - gap, c.Y), w, col));
            g.Add(S(Line(c.X + gap, c.Y, c.X + arm, c.Y), w, col));
            g.Add(S(Line(c.X, c.Y - arm, c.X, c.Y - gap), w, col));
            g.Add(S(Line(c.X, c.Y + gap, c.X, c.Y + arm), w, col));
        }

        // Cuánto se aleja cada forma del centro, en múltiplos de su medida "a".
        static float Extent(string shape)
        {
            switch (shape)
            {
                case "aspa": return 0.75f;
                case "mira": return 1.1f;
                case "punto": return 0.85f;
                case "anillo": return 0.55f;
                case "mota": return 0.4f;
                default: return 1f;
            }
        }

        // El puntero. En los enlaces crece, encoge (mismo grosor) o cambia de relleno:
        // las formas huecas se rellenan y las macizas (mota, flecha) se vacían.
        // Reglas para todas las combinaciones: nada se sale del lienzo de 32 px y
        // ningún hueco se cierra por grosor o por encoger.
        static List<El> Pointer(Style st, bool link)
        {
            bool toggle = link && st.Link == Opt.LinkFill;
            float k = link && !toggle ? Opt.LinkFactors[st.Link] : 1f;
            float a0 = st.A, w = st.W, o = st.O, edge = w / 2 + o;
            float limit = P.X - edge - 0.5f;                       // espacio hasta el borde del lienzo
            float gapMin = 1f;                                     // al menos 1 px entre rellenos (el borde puede ocuparlo)
            Color f = st.Fill, c = st.HasAccent ? st.Accent : st.Fill;
            float dot = Math.Max(2.5f, w + 1.5f);
            List<El> g = new List<El>();
            // Primero las medidas del cursor normal (con sus mínimos); el enlace las multiplica
            // por k y solo vuelve a aplicar los mínimos de los huecos y el límite del lienzo.
            switch (st.Shape)
            {
                case "cruz":
                {
                    float arm = Math.Min(a0 * k, limit);
                    g.Add(S(Line(P.X - arm, P.Y, P.X + arm, P.Y), w, f));
                    g.Add(S(Line(P.X, P.Y - arm, P.X, P.Y + arm), w, f));
                    if (toggle) g.Add(F(Circle(P, dot), c));
                    break;
                }
                case "cruz-hueco":
                {
                    float center = toggle ? dot : w * 0.75f;
                    float minGap = center + gapMin + w / 2;
                    float gap0 = Math.Max(a0 * (toggle ? 0.55f : 0.35f), minGap);
                    float arm0 = Math.Max(a0, gap0 + w + 1.5f);
                    float gap = Math.Max(gap0 * k, minGap);
                    float arm = Math.Min(Math.Max(arm0 * k, gap + 2f), limit);   // al encoger quedan brazos cortos
                    Cross(g, P, gap, arm, w, f);
                    g.Add(F(Circle(P, center), toggle ? c : f));
                    break;
                }
                case "aspa":
                {
                    float d = Math.Min(a0 * 0.75f * k, limit);
                    g.Add(S(Line(P.X - d, P.Y - d, P.X + d, P.Y + d), w, f));
                    g.Add(S(Line(P.X - d, P.Y + d, P.X + d, P.Y - d), w, f));
                    if (toggle) g.Add(F(Circle(P, dot), c));
                    break;
                }
                case "mira":
                {
                    float small = w * 0.6f;
                    float minR = w / 2 + small + gapMin;
                    float r0 = Math.Max(a0 * 0.65f, minR);
                    float out0 = Math.Max(a0 * 1.1f, r0 + w / 2 + 2.5f);
                    float r = Math.Max(r0 * k, minR);
                    float outer = Math.Min(Math.Max(out0 * k, r + w / 2 + 1.5f), limit);
                    r = Math.Min(r, outer - w / 2 - 1.5f);
                    Cross(g, P, r, outer, w, f);
                    if (toggle) g.Add(F(Circle(P, r + w / 2), c));   // se rellena el círculo entero
                    else
                    {
                        g.Add(S(Circle(P, r), w, f));
                        g.Add(F(Circle(P, small), f));
                    }
                    break;
                }
                case "punto":
                {
                    float disc0 = Math.Max(1.5f, a0 * 0.42f);
                    float ring0 = Math.Max(a0 * 0.85f, disc0 + w / 2 + gapMin + o);
                    float disc = Math.Max(1.2f, disc0 * k);
                    float ring = Math.Min(Math.Max(ring0 * k, disc + w / 2 + gapMin + o), limit);
                    if (toggle) g.Add(F(Circle(P, ring + w / 2), c));   // se rellena entero
                    else
                    {
                        g.Add(S(Circle(P, ring), w, f));
                        g.Add(F(Circle(P, disc), f));
                    }
                    break;
                }
                case "anillo":
                {
                    float minR = w / 2 + gapMin + o * 0.5f;
                    float ra = Math.Min(Math.Max(Math.Max(a0 * 0.55f, minR) * k, minR), limit);
                    g.Add(toggle ? F(Circle(P, ra + w / 2), c) : S(Circle(P, ra), w, f));
                    break;
                }
                case "mota":
                {
                    float r = Math.Min(Math.Max(1.2f, a0 * 0.4f * k), limit);
                    // Maciza: en vez de rellenarse, se vacía (anillo del mismo tamaño o algo mayor).
                    if (toggle) g.Add(S(Circle(P, Math.Max(r, edge + 1.5f)), w, c));
                    else g.Add(F(Circle(P, r), f));
                    break;
                }
                case "flecha":
                {
                    float sc = Math.Min(a0 * k / 8f, (32 - T.Y - edge - 1f) / 15f);
                    GraphicsPath arrow = Polygon(T, Pt(T.X, T.Y + 15 * sc), Pt(T.X + 4 * sc, T.Y + 11.2f * sc), Pt(T.X + 10.6f * sc, T.Y + 11 * sc));
                    if (!toggle) g.Add(F(arrow, f));
                    g.Add(S((GraphicsPath)arrow.Clone(), w, toggle ? c : f));   // vacía: solo el trazo
                    break;
                }
            }
            return g;
        }

        public static PointF Hotspot(Style st, State s)
        {
            if (s.Pointer) return st.Shape == "flecha" ? T : P;
            float sc = st.A / 8f;
            return Pt(M.X + (s.Hx - M.X) * sc, M.Y + (s.Hy - M.Y) * sc);
        }

        static List<List<El>> Spinner(Style st, PointF c, float r, float w, int frame)
        {
            List<El> track = new List<El>();
            track.Add(S(Circle(c, r), w, st.Fill));
            List<El> arc = new List<El>();
            arc.Add(Bare(S(Arc(c, r, -90 + frame * (360f / Frames), 110), w, st.HasAccent ? st.Accent : Style.Contrast(st.Fill))));
            return new List<List<El>> { track, arc };
        }

        static List<El> DoubleArrow(Style st, float angle, float len, float head)
        {
            double a = angle * Math.PI / 180;
            float dx = (float)Math.Cos(a), dy = (float)Math.Sin(a);
            PointF t1 = Pt(M.X + dx * len, M.Y + dy * len);
            PointF t2 = Pt(M.X - dx * len, M.Y - dy * len);
            List<El> g = new List<El>();
            g.Add(S(Line(t1.X, t1.Y, t2.X, t2.Y), st.W, st.Fill));
            g.Add(S(Head(t1, dx, dy, head), st.W, st.Fill));
            g.Add(S(Head(t2, -dx, -dy, head), st.W, st.Fill));
            return g;
        }

        // Punta de flecha en "tip" apuntando en la dirección (dx, dy).
        static GraphicsPath Head(PointF tip, float dx, float dy, float size)
        {
            double c = Math.Cos(Math.PI / 4), s = Math.Sin(Math.PI / 4);
            float ax = (float)(-dx * c + dy * s), ay = (float)(-dx * s - dy * c);
            float bx = (float)(-dx * c - dy * s), by = (float)(dx * s - dy * c);
            return Lines(Pt(tip.X + ax * size, tip.Y + ay * size), tip, Pt(tip.X + bx * size, tip.Y + by * size));
        }

        public static List<List<El>> Drawing(Style st, string reg, int frame)
        {
            List<List<El>> d = new List<List<El>>();
            List<El> g = new List<El>();
            Color f = st.Fill;
            float w = st.W;
            switch (reg)
            {
                case "Arrow": d.Add(Pointer(st, false)); return d;
                case "Hand": d.Add(Pointer(st, true)); return d;
                case "Help":
                    d.Add(Pointer(st, false));
                    g.Add(F(Circle(B, 5.5f), st.Accent));
                    d.Add(g);
                    List<El> q = new List<El>();
                    q.Add(Bare(F(Glyph("?", B, 9.5f), Style.Contrast(st.Accent))));
                    d.Add(q);
                    return d;
                case "AppStarting":
                    d.Add(Pointer(st, false));
                    d.AddRange(Spinner(st, B, 4.5f, Math.Max(2f, w), frame));
                    return d;
                case "Pin":
                    d.Add(Pointer(st, false));
                    g.Add(F(PinShape(Pt(25, 22), 4.3f, Pt(25, 30.5f)), st.Accent));
                    d.Add(g);
                    List<El> hole = new List<El>();
                    hole.Add(Bare(F(Circle(Pt(25, 22), 1.6f), Style.Contrast(st.Accent))));
                    d.Add(hole);
                    return d;
                case "Person":
                    d.Add(Pointer(st, false));
                    g.Add(F(Circle(Pt(25, 21), 2.6f), st.Accent));
                    GraphicsPath body = new GraphicsPath();
                    body.AddArc(25 - 5f, 30 - 5f, 10, 10, 180, 180);
                    body.CloseFigure();
                    g.Add(F(body, st.Accent));
                    d.Add(g);
                    return d;
            }

            // Cursores centrados: se dibujan a tamaño normal y se escalan con el ajuste de tamaño.
            switch (reg)
            {
                case "Wait":
                    d.AddRange(Spinner(st, M, 8f, w + 1, frame));
                    break;
                case "Crosshair":
                    Cross(g, M, 3f, 13f, w, f);
                    d.Add(g);
                    break;
                case "IBeam":
                    g.Add(S(Line(16, 7, 16, 25), w, f));
                    g.Add(S(Line(12.5f, 6, 19.5f, 6), w, f));
                    g.Add(S(Line(12.5f, 26, 19.5f, 26), w, f));
                    d.Add(g);
                    break;
                case "NWPen":
                    g.Add(S(Line(11.5f, 20.5f, 24, 8), w + 3, f));
                    d.Add(g);
                    List<El> nib = new List<El>();
                    nib.Add(F(Polygon(Pt(6, 26), Pt(8.2f, 20.2f), Pt(11.8f, 23.8f)), st.Accent));
                    d.Add(nib);
                    break;
                case "No":
                    g.Add(S(Circle(M, 8.5f), w + 1, st.Accent));
                    g.Add(S(Line(10, 10, 22, 22), w + 1, st.Accent));
                    d.Add(g);
                    break;
                case "SizeNS": d.Add(DoubleArrow(st, 90, 11, 4.5f)); break;
                case "SizeWE": d.Add(DoubleArrow(st, 0, 11, 4.5f)); break;
                case "SizeNWSE": d.Add(DoubleArrow(st, 45, 10, 4.5f)); break;
                case "SizeNESW": d.Add(DoubleArrow(st, 135, 10, 4.5f)); break;
                case "SizeAll":
                    g.AddRange(DoubleArrow(st, 0, 12, 4f));
                    g.AddRange(DoubleArrow(st, 90, 12, 4f));
                    d.Add(g);
                    break;
                case "UpArrow":
                    g.Add(S(Line(16, 27, 16, 5), w, f));
                    g.Add(S(Lines(Pt(10.5f, 10.5f), Pt(16, 5), Pt(21.5f, 10.5f)), w, f));
                    d.Add(g);
                    break;
            }
            float sc = st.A / 8f;
            using (Matrix m = new Matrix())
            {
                m.Translate(M.X, M.Y);
                m.Scale(sc, sc);
                m.Translate(-M.X, -M.Y);
                foreach (List<El> grp in d) foreach (El e in grp) e.Path.Transform(m);
            }
            return d;
        }

        static GraphicsPath PinShape(PointF c, float r, PointF tip)
        {
            double dist = Math.Sqrt((tip.X - c.X) * (tip.X - c.X) + (tip.Y - c.Y) * (tip.Y - c.Y));
            float theta = (float)(Math.Acos(r / dist) * 180 / Math.PI);
            GraphicsPath p = new GraphicsPath();
            p.AddArc(c.X - r, c.Y - r, 2 * r, 2 * r, 90 + theta, 360 - 2 * theta);
            p.AddLine(p.GetLastPoint(), tip);
            p.CloseFigure();
            return p;
        }

        static GraphicsPath Glyph(string s, PointF c, float em)
        {
            GraphicsPath p = new GraphicsPath();
            using (FontFamily ff = new FontFamily("Segoe UI"))
            using (StringFormat sf = new StringFormat())
                p.AddString(s, ff, (int)FontStyle.Bold, em, new PointF(0, 0), sf);
            RectangleF b = p.GetBounds();
            using (Matrix m = new Matrix())
            {
                m.Translate(c.X - (b.X + b.Width / 2), c.Y - (b.Y + b.Height / 2));
                p.Transform(m);
            }
            return p;
        }

        static Pen MakePen(Color c, float w)
        {
            Pen pen = new Pen(c, w);
            pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
            return pen;
        }

        public static void Paint(Graphics g, Style st, string reg, int frame)
        {
            foreach (List<El> group in Drawing(st, reg, frame))
            {
                if (st.O > 0)
                    foreach (El e in group)
                    {
                        if (!e.Outline) continue;
                        if (e.Fill)
                        {
                            using (Brush b = new SolidBrush(st.Line)) g.FillPath(b, e.Path);
                            using (Pen p = MakePen(st.Line, st.O * 2)) g.DrawPath(p, e.Path);
                        }
                        else using (Pen p = MakePen(st.Line, e.W + st.O * 2)) g.DrawPath(p, e.Path);
                    }
                foreach (El e in group)
                {
                    if (e.Fill) using (Brush b = new SolidBrush(e.C)) g.FillPath(b, e.Path);
                    else using (Pen p = MakePen(e.C, e.W)) g.DrawPath(p, e.Path);
                }
            }
        }

        public static int InkPixels(Bitmap a)
        {
            int n = 0;
            for (int y = 0; y < a.Height; y++)
                for (int x = 0; x < a.Width; x++)
                    if (a.GetPixel(x, y).A > 96) n++;
            return n;
        }

        public static int DiffPixels(Bitmap a, Bitmap b)
        {
            int n = 0;
            for (int y = 0; y < a.Height; y++)
                for (int x = 0; x < a.Width; x++)
                {
                    Color p = a.GetPixel(x, y), q = b.GetPixel(x, y);
                    if (Math.Abs(p.A - q.A) + Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B) > 96) n++;
                }
            return n;
        }

        public static Bitmap Render(Style st, string reg, int size, int frame)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.ScaleTransform(size / 32f, size / 32f);
                // Trazos de anchura impar: medio píxel de desplazamiento para que salgan nítidos a 32 px.
                if (((int)Math.Round(st.W + st.O * 2)) % 2 == 1) g.TranslateTransform(0.5f, 0.5f);
                Paint(g, st, reg, frame);
            }
            return bmp;
        }

        // ----- formatos .cur / .ico / .ani

        static byte[] Dib(Bitmap b)
        {
            int w = b.Width, h = b.Height, maskStride = ((w + 31) / 32) * 4;
            BitmapData data = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            byte[] px = new byte[data.Stride * h];
            Marshal.Copy(data.Scan0, px, 0, px.Length);
            int stride = data.Stride;
            b.UnlockBits(data);

            MemoryStream ms = new MemoryStream();
            BinaryWriter bw = new BinaryWriter(ms);
            bw.Write(40); bw.Write(w); bw.Write(h * 2); bw.Write((short)1); bw.Write((short)32);
            bw.Write(0); bw.Write(w * h * 4 + maskStride * h); bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);
            for (int y = h - 1; y >= 0; y--) bw.Write(px, y * stride, w * 4);
            for (int y = h - 1; y >= 0; y--)
            {
                byte[] row = new byte[maskStride];
                for (int x = 0; x < w; x++)
                    if (px[y * stride + x * 4 + 3] == 0) row[x / 8] |= (byte)(0x80 >> (x % 8));
                bw.Write(row);
            }
            bw.Flush();
            return ms.ToArray();
        }

        public static byte[] IconFile(IList<Bitmap> imgs, bool cursor, PointF hot)
        {
            List<byte[]> dibs = new List<byte[]>();
            foreach (Bitmap b in imgs) dibs.Add(Dib(b));
            MemoryStream ms = new MemoryStream();
            BinaryWriter bw = new BinaryWriter(ms);
            bw.Write((short)0); bw.Write((short)(cursor ? 2 : 1)); bw.Write((short)imgs.Count);
            int offset = 6 + 16 * imgs.Count;
            for (int i = 0; i < imgs.Count; i++)
            {
                int s = imgs[i].Width;
                bw.Write((byte)(s >= 256 ? 0 : s)); bw.Write((byte)(s >= 256 ? 0 : s));
                bw.Write((byte)0); bw.Write((byte)0);
                if (cursor)
                {
                    bw.Write((ushort)Math.Round(hot.X * s / 32f)); bw.Write((ushort)Math.Round(hot.Y * s / 32f));
                }
                else { bw.Write((ushort)1); bw.Write((ushort)32); }
                bw.Write(dibs[i].Length); bw.Write(offset);
                offset += dibs[i].Length;
            }
            foreach (byte[] d in dibs) bw.Write(d);
            bw.Flush();
            return ms.ToArray();
        }

        static void FourCC(BinaryWriter bw, string s) { bw.Write(Encoding.ASCII.GetBytes(s)); }

        public static byte[] AniFile(IList<byte[]> frames, int jiffies)
        {
            MemoryStream ms = new MemoryStream();
            BinaryWriter bw = new BinaryWriter(ms);
            FourCC(bw, "RIFF"); bw.Write(0); FourCC(bw, "ACON");
            FourCC(bw, "anih"); bw.Write(36);
            bw.Write(36); bw.Write(frames.Count); bw.Write(frames.Count);
            bw.Write(0); bw.Write(0); bw.Write(32); bw.Write(1); // ancho, alto, bits, planos
            bw.Write(jiffies); bw.Write(1); // AF_ICON
            FourCC(bw, "LIST");
            long listSizePos = ms.Position; bw.Write(0);
            FourCC(bw, "fram");
            foreach (byte[] f in frames)
            {
                FourCC(bw, "icon"); bw.Write(f.Length); bw.Write(f);
                if (f.Length % 2 == 1) bw.Write((byte)0);
            }
            bw.Flush();
            long end = ms.Position;
            ms.Position = listSizePos; bw.Write((int)(end - listSizePos - 4));
            ms.Position = 4; bw.Write((int)(end - 8));
            bw.Flush();
            return ms.ToArray();
        }

        // still = true: los animados salen como un único fotograma (para la vista previa).
        public static byte[] CursorBytes(Style st, State s, bool still)
        {
            bool animated = s.Animated && !still;
            int frames = animated ? Frames : 1;
            PointF hot = Hotspot(st, s);
            List<byte[]> curs = new List<byte[]>();
            for (int f = 0; f < frames; f++)
            {
                List<Bitmap> imgs = new List<Bitmap>();
                foreach (int size in (animated ? AniSizes : Sizes)) imgs.Add(Render(st, s.Reg, size, still ? 2 : f));
                curs.Add(IconFile(imgs, true, hot));
                foreach (Bitmap b in imgs) b.Dispose();
            }
            return animated ? AniFile(curs, FrameJiffies) : curs[0];
        }

        // Escribe los 17 cursores y devuelve sus rutas en el orden de Data.States.
        public static string[] Export(Style st, string dir)
        {
            Directory.CreateDirectory(dir);
            string[] paths = new string[Data.States.Length];
            for (int i = 0; i < Data.States.Length; i++)
            {
                State s = Data.States[i];
                paths[i] = Path.Combine(dir, s.FileName);
                File.WriteAllBytes(paths[i], CursorBytes(st, s, false));
            }
            return paths;
        }

        // Logo: el estilo Flecha (contorno negro, relleno blanco), recortado y centrado en el icono.
        public static byte[] AppIcon()
        {
            Style st = Style.From(Data.PresetById("flecha").Defaults);
            List<Bitmap> imgs = new List<Bitmap>();
            using (Bitmap big = Render(st, "Arrow", 512, 0))
            {
                Rectangle r = InkBounds(big);
                foreach (int size in new int[] { 16, 20, 24, 32, 40, 48, 64, 256 })
                {
                    Bitmap b = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(b))
                    {
                        g.Clear(Color.Transparent);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        float box = size * 0.88f, k = box / Math.Max(r.Width, r.Height);
                        float w = r.Width * k, h = r.Height * k;
                        g.DrawImage(big, new RectangleF((size - w) / 2, (size - h) / 2, w, h), r, GraphicsUnit.Pixel);
                    }
                    imgs.Add(b);
                }
            }
            return IconFile(imgs, false, PointF.Empty);
        }

        static Rectangle InkBounds(Bitmap b)
        {
            int x0 = b.Width, y0 = b.Height, x1 = -1, y1 = -1;
            for (int y = 0; y < b.Height; y++)
                for (int x = 0; x < b.Width; x++)
                    if (b.GetPixel(x, y).A > 8) { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
            return x1 < 0 ? new Rectangle(0, 0, b.Width, b.Height) : Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
        }
    }

    // ------------------------------------------------------- Windows / registro

    static class App
    {
        // 0 = compilación local. GitHub Actions lo cambia por el número de la versión que publica.
        public static readonly int Build = 0;
        public const string Repo = "josepferreer/cursors";
        public static string VersionText { get { return Build == 0 ? "desarrollo" : "1." + Build; } }
    }

    static class Sys
    {
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool SystemParametersInfo(uint action, uint param, IntPtr vparam, uint winIni);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr LoadCursorFromFile(string path);
        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")]
        static extern IntPtr LoadCursor(IntPtr instance, int name);

        // El cursor de enlace de Windows (IDC_HAND). Cursors.Hand de .NET es una mano propia
        // que trae el programa y no cambia con los estilos.
        static Cursor link;
        public static Cursor Link
        {
            get
            {
                if (link == null) link = new Cursor(LoadCursor(IntPtr.Zero, 32649));
                return link;
            }
        }

        static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        public static string AppDir { get { return Path.Combine(Local, "Programs", "Cursors"); } }
        public static string ExePath { get { return Path.Combine(AppDir, "Cursors.exe"); } }
        // Instalación con el nombre anterior («Cursores»): se retira al instalar.
        static string OldAppDir { get { return Path.Combine(Local, "Programs", "Cursors"); } }
        public static string DataDir { get { return Path.Combine(Local, "Cursores"); } }
        static string ShortcutPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Cursors.lnk"); }
        }

        const string CursorsKey = @"Control Panel\Cursors";
        const string SchemesKey = @"Control Panel\Cursors\Schemes";
        const string AppKey = @"Software\Cursores";
        const string StylesKey = @"Software\Cursores\Estilos";
        const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Cursores";
        const string SchemePrefix = "Cursors - ";
        const string OldSchemePrefix = "Cursors - ";

        static IEnumerable<string> BackedUpNames()
        {
            foreach (State s in Data.States) yield return s.Reg;
            yield return "";
            yield return "Scheme Source";
        }

        static string AppValue(string name)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(AppKey))
                return k == null ? "" : (k.GetValue(name, "") as string ?? "");
        }
        static void SetAppValue(string name, string value)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(AppKey)) k.SetValue(name, value);
        }

        public static string Applied { get { return AppValue("Applied"); } }
        public static string AppliedSettings { get { return AppValue("AppliedSettings"); } }
        static string AppliedDir
        {
            get
            {
                string d = AppValue("AppliedDir");
                // La 1.0 guardaba cada tema en una carpeta con su id.
                if (d == "" && Applied != "") d = Path.Combine(DataDir, Applied);
                return d;
            }
        }

        public static Settings LoadSettings(Preset p)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(StylesKey))
            {
                string s = k == null ? null : k.GetValue(p.Id) as string;
                return (s == null ? p.Defaults.Clone() : Settings.Parse(s, p.Defaults)).Normalize();
            }
        }

        public static void SaveSettings(Preset p, Settings s)
        {
            if (s.Same(p.Defaults))
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(StylesKey, true))
                    if (k != null) k.DeleteValue(p.Id, false);
                return;
            }
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(StylesKey)) k.SetValue(p.Id, s.Serialize());
        }

        static void Reload() { SystemParametersInfo(0x0057, 0, IntPtr.Zero, 0x01 | 0x02); } // SPI_SETCURSORS

        static void Backup(RegistryKey cursors)
        {
            using (RegistryKey app = Registry.CurrentUser.CreateSubKey(AppKey))
            {
                if (app.GetValue("BackupDone") != null) return;
                string arrow = cursors.GetValue("Arrow", "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? "";
                // Si ya apuntaba a nuestros cursores (reinstalación), lo original es lo de Windows.
                if (!arrow.ToLowerInvariant().Contains(DataDir.ToLowerInvariant()))
                {
                    using (RegistryKey b = app.CreateSubKey("Backup"))
                        foreach (string n in BackedUpNames())
                        {
                            object v = cursors.GetValue(n, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                            if (v != null) b.SetValue("v_" + n, v, cursors.GetValueKind(n));
                        }
                }
                app.SetValue("BackupDone", 1, RegistryValueKind.DWord);
            }
        }

        static void RemoveOurSchemes(string except)
        {
            using (RegistryKey sk = Registry.CurrentUser.OpenSubKey(SchemesKey, true))
                if (sk != null)
                    foreach (string n in sk.GetValueNames())
                        if ((n.StartsWith(SchemePrefix) || n.StartsWith(OldSchemePrefix)) && n != except) sk.DeleteValue(n, false);
        }

        static void CleanData(string keepDir)
        {
            if (!Directory.Exists(DataDir)) return;
            foreach (string d in Directory.GetDirectories(DataDir))
                if (keepDir == null || !string.Equals(Path.GetFullPath(d).TrimEnd('\\'), Path.GetFullPath(keepDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    TryDelete(d);
            if (keepDir == null) TryDelete(DataDir);
        }

        public static void Apply(Preset p, Settings s)
        {
            // Carpeta nueva en cada aplicación: Windows recarga seguro y no pisa archivos en uso.
            string dir = Path.Combine(DataDir, p.Id + "-" + DateTime.Now.Ticks);
            string scheme = SchemePrefix + p.Name;
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(CursorsKey))
            {
                Backup(k);
                string[] paths = Painter.Export(Style.From(s), dir);
                for (int i = 0; i < Data.States.Length; i++)
                    k.SetValue(Data.States[i].Reg, paths[i], RegistryValueKind.ExpandString);
                k.SetValue("", scheme);
                k.SetValue("Scheme Source", 1, RegistryValueKind.DWord);
                RemoveOurSchemes(null);
                using (RegistryKey sk = Registry.CurrentUser.CreateSubKey(SchemesKey))
                    sk.SetValue(scheme, string.Join(",", paths), RegistryValueKind.ExpandString);
            }
            SetAppValue("Applied", p.Id);
            SetAppValue("AppliedSettings", s.Serialize());
            SetAppValue("AppliedDir", dir);
            Reload();
            CleanData(dir);
        }

        public static void RestoreOriginal()
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(CursorsKey))
            using (RegistryKey b = Registry.CurrentUser.OpenSubKey(AppKey + @"\Backup"))
            {
                if (b != null)
                {
                    foreach (string n in BackedUpNames())
                    {
                        object v = b.GetValue("v_" + n, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                        if (v != null) k.SetValue(n, v, b.GetValueKind("v_" + n));
                        else k.DeleteValue(n, false);
                    }
                }
                else WindowsDefault(k);
            }
            SetAppValue("Applied", "");
            SetAppValue("AppliedSettings", "");
            SetAppValue("AppliedDir", "");
            Reload();
            RemoveOurSchemes(null);
            CleanData(null);
        }

        static void WindowsDefault(RegistryKey k)
        {
            string[] files = {
                "aero_arrow.cur", "aero_helpsel.cur", "aero_working.ani", "aero_busy.ani", "", "",
                "aero_pen.cur", "aero_unavail.cur", "aero_ns.cur", "aero_ew.cur", "aero_nwse.cur",
                "aero_nesw.cur", "aero_move.cur", "aero_up.cur", "aero_link.cur", "aero_pin.cur", "aero_person.cur",
            };
            for (int i = 0; i < Data.States.Length; i++)
                k.SetValue(Data.States[i].Reg, files[i] == "" ? "" : @"%SystemRoot%\cursors\" + files[i], RegistryValueKind.ExpandString);
            k.SetValue("", "Windows Default");
            k.SetValue("Scheme Source", 2, RegistryValueKind.DWord);
        }

        public static bool RunningInstalled
        {
            get { return string.Equals(Path.GetFullPath(Application.ExecutablePath), Path.GetFullPath(ExePath), StringComparison.OrdinalIgnoreCase); }
        }
        public static bool IsInstalled { get { return File.Exists(ExePath); } }

        // Lo que hace el asistente: cierra la copia instalada si está abierta, la sustituye y la registra.
        public static void Install()
        {
            Directory.CreateDirectory(AppDir);
            int me = Process.GetCurrentProcess().Id;
            string oldExe = Path.Combine(OldAppDir, "Cursors.exe");
            List<Process> running = new List<Process>(Process.GetProcessesByName("Cursors"));
            running.AddRange(Process.GetProcessesByName("Cursors"));
            foreach (Process p in running)
            {
                try
                {
                    string f = p.MainModule.FileName;
                    if (p.Id == me || !(string.Equals(f, ExePath, StringComparison.OrdinalIgnoreCase) ||
                                        string.Equals(f, oldExe, StringComparison.OrdinalIgnoreCase))) continue;
                    p.CloseMainWindow();
                    if (!p.WaitForExit(3000)) p.Kill();
                    p.WaitForExit(3000);
                }
                catch (Exception) { }
            }
            Updater.Replace(File.ReadAllBytes(Application.ExecutablePath), ExePath);
            TryDelete(OldAppDir);
            try
            {
                string oldLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Cursors.lnk");
                if (File.Exists(oldLnk)) File.Delete(oldLnk);
            }
            catch (Exception) { }
            EnsureInstalled();
        }

        // Datos de «Aplicaciones instaladas» y acceso directo del menú Inicio.
        public static void EnsureInstalled()
        {
            using (RegistryKey u = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                u.SetValue("DisplayName", "Cursors");
                u.SetValue("DisplayIcon", ExePath);
                u.SetValue("DisplayVersion", App.VersionText);
                u.SetValue("Publisher", "josepferreer");
                u.SetValue("InstallLocation", AppDir);
                u.SetValue("UninstallString", "\"" + ExePath + "\" /uninstall");
                u.SetValue("NoModify", 1, RegistryValueKind.DWord);
                u.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                if (File.Exists(ExePath))
                    u.SetValue("EstimatedSize", (int)(new FileInfo(ExePath).Length / 1024), RegistryValueKind.DWord);
            }
            try { CreateShortcut(); } catch (Exception) { }
        }

        static void CreateShortcut()
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(shellType);
            object lnk = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { ShortcutPath });
            Type lt = lnk.GetType();
            lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { ExePath });
            lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { AppDir });
            lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
        }

        // keep = true: los cursores aplicados se quedan funcionando tras desinstalar.
        public static void Uninstall(bool keep)
        {
            bool keepCursors = keep && Applied != "";
            if (keepCursors)
            {
                Preset p = Data.PresetById(Applied);
                RemoveOurSchemes(p == null ? null : SchemePrefix + p.Name);
                CleanData(AppliedDir);
            }
            else if (Applied != "") RestoreOriginal();
            else { RemoveOurSchemes(null); CleanData(null); }

            try { if (File.Exists(ShortcutPath)) File.Delete(ShortcutPath); } catch (Exception) { }
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
            Registry.CurrentUser.DeleteSubKeyTree(AppKey, false);

            // El .exe está en uso: lo borra un cmd oculto cuando la app ya se ha cerrado.
            ProcessStartInfo psi = new ProcessStartInfo("cmd.exe",
                "/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"" + AppDir + "\"");
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            Process.Start(psi);
        }

        static void TryDelete(string dir)
        {
            try { Directory.Delete(dir, true); } catch (Exception) { }
        }

        // Cursor real para la vista previa (el archivo temporal se borra al cargarlo).
        public static Cursor LoadPreviewCursor(byte[] bytes)
        {
            try
            {
                string tmp = Path.Combine(Path.GetTempPath(), "cursores-" + Guid.NewGuid().ToString("N") + ".cur");
                File.WriteAllBytes(tmp, bytes);
                IntPtr h = LoadCursorFromFile(tmp);
                try { File.Delete(tmp); } catch (Exception) { }
                return h == IntPtr.Zero ? null : new Cursor(h);
            }
            catch (Exception) { return null; }
        }
    }

    // --------------------------------------------------------------- interfaz

    static class Ui
    {
        public static readonly Color Ink = Color.FromArgb(17, 17, 17);
        public static readonly Color Muted = Color.FromArgb(113, 113, 122);
        public static readonly Color Border = Color.FromArgb(228, 228, 231);
        public static readonly Color Soft = Color.FromArgb(244, 244, 245);
        public static readonly Color Strip = Color.FromArgb(212, 212, 216);
        public static readonly Color Dark = Color.FromArgb(39, 39, 42);
        public static readonly Color Page = Color.FromArgb(250, 250, 250);
        public static readonly Color Tile = Color.FromArgb(236, 236, 239);
        public static float Scale = 1f;
        public static int S(float v) { return (int)Math.Round(v * Scale); }

        public static Button MakeButton(string text, bool primary)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.Font = new Font("Segoe UI Semibold", 10f);
            b.Size = new Size(S(170), S(40));
            b.Cursor = Sys.Link;
            if (primary)
            {
                b.BackColor = Ink; b.ForeColor = Color.White; b.FlatAppearance.BorderSize = 0;
            }
            else
            {
                b.BackColor = Color.White; b.ForeColor = Ink;
                b.FlatAppearance.BorderColor = Strip;
            }
            return b;
        }

        public static GraphicsPath Rounded(RectangleF r, float radius)
        {
            float d = radius * 2;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }
    }

    // Dibuja una imagen centrada por su contenido visible (no por su lienzo).
    static class Center
    {
        public static Rectangle Bounds(Bitmap b)
        {
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            byte[] px = new byte[d.Stride * b.Height];
            Marshal.Copy(d.Scan0, px, 0, px.Length);
            int stride = d.Stride;
            b.UnlockBits(d);
            int x0 = b.Width, y0 = b.Height, x1 = -1, y1 = -1;
            for (int y = 0; y < b.Height; y++)
                for (int x = 0; x < b.Width; x++)
                    if (px[y * stride + x * 4 + 3] > 8)
                    {
                        if (x < x0) x0 = x; if (x > x1) x1 = x;
                        if (y < y0) y0 = y; if (y > y1) y1 = y;
                    }
            return x1 < 0 ? new Rectangle(0, 0, b.Width, b.Height) : Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
        }

        public static void Draw(Graphics g, Bitmap b, RectangleF area)
        {
            Rectangle r = Bounds(b);
            float x = area.X + (area.Width - r.Width) / 2f - r.X;
            float y = area.Y + (area.Height - r.Height) / 2f - r.Y;
            g.DrawImage(b, (float)Math.Round(x), (float)Math.Round(y), b.Width, b.Height);
        }
    }

    // LinkLabel que usa la mano de Windows en vez de la de .NET.
    class SysLinkLabel : LinkLabel
    {
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (OverrideCursor != null && OverrideCursor != Cursors.Default) OverrideCursor = Sys.Link;
        }
    }

    // Ficha de la rejilla de estilos.
    class StyleCard : Control
    {
        public readonly Preset Preset;
        public bool Selected, InUse;
        bool hover;
        Bitmap image;
        readonly ToolTip tip = new ToolTip();

        public StyleCard(Preset p)
        {
            Preset = p;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public void SetSettings(Settings s)
        {
            if (image != null) image.Dispose();
            Style st = Style.From(s);
            image = Painter.Render(st, "Arrow", Ui.S(48), 0);
            Cursor c = Sys.LoadPreviewCursor(Painter.CursorBytes(st, Data.States[0], true));
            Cursor = c ?? Sys.Link;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            g.Clear(Ui.Page);
            tip.SetToolTip(this, InUse ? "En uso" : "");

            RectangleF r = new RectangleF(1, 1, Width - 3, Height - 3);
            using (GraphicsPath p = Ui.Rounded(r, Ui.S(10)))
            {
                using (Brush b = new SolidBrush(Ui.Tile)) g.FillPath(b, p);
                if (Selected) using (Pen pen = new Pen(Ui.Ink, Ui.S(2))) g.DrawPath(pen, p);
                else if (hover) using (Pen pen = new Pen(Ui.Strip, Ui.S(1.5f))) g.DrawPath(pen, p);
            }

            if (image != null) Center.Draw(g, image, new RectangleF(0, Ui.S(6), Width, Height - Ui.S(36)));

            using (Font f = new Font("Segoe UI Semibold", 9.5f))
            using (Brush b = new SolidBrush(Ui.Ink))
                g.DrawString(Preset.Name, f, b, Ui.S(10), Height - Ui.S(28));

            if (InUse)
            {
                // Marca de "en uso": un check suelto en la esquina.
                float s = Ui.S(1);
                PointF o = new PointF(Width - Ui.S(24), Ui.S(12));
                using (Pen pen = new Pen(Ui.Ink, Ui.S(2)))
                {
                    pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, new PointF[] {
                        new PointF(o.X, o.Y + 5 * s), new PointF(o.X + 4 * s, o.Y + 9 * s), new PointF(o.X + 12 * s, o.Y) });
                }
            }
        }
    }

    // Vista grande: normal y enlace, sobre claro y oscuro. Al pasar el ratón se usa el cursor real.
    class HeroPreview : Control
    {
        Style style;
        Bitmap normalL, linkL, normalD, linkD;
        Cursor normalCursor, linkCursor;

        public HeroPreview()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public void SetStyle(Style st)
        {
            style = st;
            foreach (Bitmap old in new Bitmap[] { normalL, linkL, normalD, linkD }) if (old != null) old.Dispose();
            normalL = Painter.Render(st, "Arrow", Ui.S(64), 0);
            linkL = Painter.Render(st, "Hand", Ui.S(64), 0);
            normalD = Painter.Render(st, "Arrow", Ui.S(64), 0);
            linkD = Painter.Render(st, "Hand", Ui.S(64), 0);
            normalCursor = null; linkCursor = null;
            Invalidate();
        }

        // Cuatro huecos: normal y enlace en la mitad clara, y lo mismo en la oscura.
        RectangleF Slot(int i)
        {
            float w = Width / 4f;
            return new RectangleF(w * i, 0, w, Height);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (style == null) return;
            bool isLink = ((int)(e.X / (Width / 4f))) % 2 == 1;
            if (isLink)
            {
                if (linkCursor == null) linkCursor = Sys.LoadPreviewCursor(Painter.CursorBytes(style, Data.States[14], true));
                Cursor = linkCursor ?? Sys.Link;
            }
            else
            {
                if (normalCursor == null) normalCursor = Sys.LoadPreviewCursor(Painter.CursorBytes(style, Data.States[0], true));
                Cursor = normalCursor ?? Cursors.Default;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            g.Clear(Ui.Page);
            using (GraphicsPath clip = Ui.Rounded(new RectangleF(0, 0, Width - 1, Height - 1), Ui.S(12)))
            {
                g.SetClip(clip);
                using (Brush light = new SolidBrush(Ui.Soft)) g.FillRectangle(light, 0, 0, Width / 2f, Height);
                using (Brush dark = new SolidBrush(Ui.Dark)) g.FillRectangle(dark, Width / 2f, 0, Width / 2f, Height);
                g.ResetClip();
            }
            if (normalL == null) return;
            Bitmap[] imgs = { normalL, linkL, normalD, linkD };
            using (Font f = new Font("Segoe UI", 8.5f))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                for (int i = 0; i < 4; i++)
                {
                    RectangleF s = Slot(i);
                    Center.Draw(g, imgs[i], new RectangleF(s.X, Ui.S(8), s.Width, s.Height - Ui.S(38)));
                    using (Brush b = new SolidBrush(i < 2 ? Ui.Muted : Color.FromArgb(161, 161, 170)))
                        g.DrawString(i % 2 == 0 ? "Normal" : "Enlace", f, b, new RectangleF(s.X, s.Bottom - Ui.S(28), s.Width, Ui.S(20)), sf);
                }
            }
        }
    }

    // Los 17 estados sobre fondo claro y oscuro; al pasar el ratón se usa el cursor de verdad.
    class PreviewStrip : Control
    {
        Style style;
        readonly Bitmap[] images = new Bitmap[Data.States.Length];
        readonly Bitmap[] imagesDark = new Bitmap[Data.States.Length];
        readonly Cursor[] cursors = new Cursor[Data.States.Length];
        int hover = -1;

        public PreviewStrip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public void SetStyle(Style st)
        {
            style = st;
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] != null) images[i].Dispose();
                if (imagesDark[i] != null) imagesDark[i].Dispose();
                images[i] = Painter.Render(st, Data.States[i].Reg, Ui.S(32), 2);
                imagesDark[i] = Painter.Render(st, Data.States[i].Reg, Ui.S(32), 2);
                cursors[i] = null;
            }
            hover = -1;
            Invalidate();
        }

        float ColW { get { return (float)Width / Data.States.Length; } }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = Math.Max(0, Math.Min(Data.States.Length - 1, (int)(e.X / ColW)));
            if (i == hover || style == null) return;
            hover = i;
            if (cursors[i] == null) cursors[i] = Sys.LoadPreviewCursor(Painter.CursorBytes(style, Data.States[i], true));
            Cursor = cursors[i] ?? Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e) { hover = -1; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            g.Clear(Ui.Page);
            float half = Height / 2f;
            using (GraphicsPath clip = Ui.Rounded(new RectangleF(0, 0, Width - 1, Height - 1), Ui.S(10)))
            {
                g.SetClip(clip);
                using (Brush light = new SolidBrush(Ui.Soft)) g.FillRectangle(light, 0, 0, Width, half);
                using (Brush dark = new SolidBrush(Ui.Dark)) g.FillRectangle(dark, 0, half, Width, Height - half);
                g.ResetClip();
            }
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] == null) continue;
                float x = ColW * i + (ColW - images[i].Width) / 2;
                g.DrawImage(images[i], x, (half - images[i].Height) / 2, images[i].Width, images[i].Height);
                g.DrawImage(imagesDark[i], x, half + (half - images[i].Height) / 2, images[i].Width, images[i].Height);
            }
        }
    }

    // Fila de opciones: texto (segmentado), muestras de color o iconos.
    class ChoiceRow : Control
    {
        public enum Kind { Text, Swatch, Icon }
        readonly Kind kind;
        readonly string[] names;
        readonly Color[] colors;
        readonly Bitmap[] icons;
        readonly int itemW;
        readonly ToolTip tip = new ToolTip();
        int sel, hover = -1;
        public event EventHandler Changed;
        // Muestra especial: personalizado (aro de colores con el color elegido dentro).
        public int CustomIndex = -1;
        public Color CustomColor = Color.White;
        public event EventHandler CustomClicked;

        public ChoiceRow(Kind kind, string[] names, Color[] colors, Bitmap[] icons, int itemW)
        {
            this.kind = kind; this.names = (string[])names.Clone(); this.colors = colors; this.icons = icons; this.itemW = itemW;
            disabled = new bool[names.Length];
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Size = new Size(itemW * names.Length, Ui.S(kind == Kind.Text ? 34 : 38));
            Cursor = Sys.Link;
        }

        public int Selected
        {
            get { return sel; }
            set { sel = value; Invalidate(); }
        }

        readonly bool[] disabled;

        // Opción que no tiene sentido con el resto de ajustes: se ve apagada y no se puede elegir.
        public void SetDisabled(int i, bool value) { if (disabled[i] != value) { disabled[i] = value; hover = -1; Invalidate(); } }
        public void SetName(int i, string name) { if (names[i] != name) { names[i] = name; Invalidate(); } }

        // En las filas de colores, un color que no se puede usar no se muestra: los demás se recolocan.
        bool Hidden(int i) { return kind == Kind.Swatch && disabled[i]; }
        int SlotOf(int i) { int n = 0; for (int j = 0; j < i; j++) if (!Hidden(j)) n++; return n; }

        int IndexAt(int x)
        {
            if (x < 0) return -1;
            int slot = x / itemW;
            for (int i = 0; i < names.Length; i++)
                if (!Hidden(i) && SlotOf(i) == slot) return disabled[i] ? -1 : i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = IndexAt(e.X);
            if (i == hover) return;
            hover = i;
            if (kind != Kind.Text) tip.SetToolTip(this, i >= 0 ? names[i] : "");
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            int i = IndexAt(e.X);
            if (i >= 0 && i == CustomIndex && CustomClicked != null) { CustomClicked(this, EventArgs.Empty); return; }
            if (i < 0 || i == sel) return;
            sel = i;
            Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            g.Clear(Ui.Page);
            if (kind == Kind.Text) PaintText(g);
            else
                for (int i = 0; i < names.Length; i++)
                {
                    if (Hidden(i)) continue;
                    RectangleF cell = new RectangleF(SlotOf(i) * itemW, 0, itemW, Height);
                    if (kind == Kind.Swatch) PaintSwatch(g, cell, i);
                    else PaintIcon(g, cell, i);
                }
        }

        void PaintText(Graphics g)
        {
            RectangleF all = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (GraphicsPath p = Ui.Rounded(all, Ui.S(8)))
            {
                using (Brush b = new SolidBrush(Color.White)) g.FillPath(b, p);
                using (Pen pen = new Pen(Ui.Border)) g.DrawPath(pen, p);
            }
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center; sf.LineAlignment = StringAlignment.Center;
                for (int i = 0; i < names.Length; i++)
                {
                    RectangleF cell = new RectangleF(i * itemW + Ui.S(3), Ui.S(3), itemW - Ui.S(6), Height - Ui.S(6));
                    Color fg = disabled[i] ? Color.FromArgb(190, 190, 196) : Ui.Ink;
                    if (i == sel || i == hover)
                        using (GraphicsPath p = Ui.Rounded(cell, Ui.S(6)))
                        using (Brush b = new SolidBrush(i == sel ? Ui.Ink : Ui.Soft)) g.FillPath(b, p);
                    if (i == sel) fg = Color.White;
                    using (Brush b = new SolidBrush(fg))
                        g.DrawString(names[i], Font, b, cell, sf);
                }
            }
        }

        void PaintSwatch(Graphics g, RectangleF cell, int i)
        {
            float r = Ui.S(12);
            PointF c = new PointF(cell.X + cell.Width / 2, cell.Y + cell.Height / 2);
            RectangleF circle = new RectangleF(c.X - r, c.Y - r, 2 * r, 2 * r);
            if (i == sel || i == hover)
                using (Pen ring = new Pen(i == sel ? Ui.Ink : Ui.Strip, Ui.S(2)))
                    g.DrawEllipse(ring, c.X - r - Ui.S(4), c.Y - r - Ui.S(4), 2 * r + Ui.S(8), 2 * r + Ui.S(8));
            Color col = colors[i];
            int alpha = disabled[i] ? 70 : 255;
            if (i == CustomIndex)
            {
                // Aro con el círculo cromático y, dentro, el color elegido.
                float ringW = Ui.S(4);
                RectangleF ring = RectangleF.Inflate(circle, -ringW / 2, -ringW / 2);
                for (int h = 0; h < 12; h++)
                    using (Pen p = new Pen(Color.FromArgb(alpha, Hue(h * 30)), ringW))
                        g.DrawArc(p, ring, h * 30 - 90, 31);
                RectangleF inner = RectangleF.Inflate(circle, -ringW - Ui.S(1), -ringW - Ui.S(1));
                using (Brush b = new SolidBrush(Color.FromArgb(alpha, CustomColor))) g.FillEllipse(b, inner);
                return;
            }
            Color fillCol = col.IsEmpty ? Color.White : col;
            if (disabled[i]) fillCol = Color.FromArgb(70, fillCol);
            using (Brush b = new SolidBrush(fillCol)) g.FillEllipse(b, circle);
            using (Pen p = new Pen(disabled[i] ? Ui.Border : Ui.Strip)) g.DrawEllipse(p, circle);
            if (col.IsEmpty)
                using (Pen slash = new Pen(Ui.Muted, Ui.S(1.5f)))
                    g.DrawLine(slash, c.X - r * 0.6f, c.Y + r * 0.6f, c.X + r * 0.6f, c.Y - r * 0.6f);
        }

        static Color Hue(float deg)
        {
            float h = deg / 60f, x = 1 - Math.Abs(h % 2 - 1);
            float r = 0, g = 0, b = 0;
            if (h < 1) { r = 1; g = x; } else if (h < 2) { r = x; g = 1; } else if (h < 3) { g = 1; b = x; }
            else if (h < 4) { g = x; b = 1; } else if (h < 5) { r = x; b = 1; } else { r = 1; b = x; }
            return Color.FromArgb(255, (int)(r * 255), (int)(g * 255), (int)(b * 255));
        }

        void PaintIcon(Graphics g, RectangleF cell, int i)
        {
            RectangleF box = new RectangleF(cell.X + Ui.S(2), cell.Y + 1, cell.Width - Ui.S(4), cell.Height - 2);
            if (i == sel || i == hover)
                using (GraphicsPath p = Ui.Rounded(box, Ui.S(7)))
                {
                    using (Brush b = new SolidBrush(i == sel ? Color.White : Ui.Soft)) g.FillPath(b, p);
                    if (i == sel) using (Pen pen = new Pen(Ui.Ink, Ui.S(1.5f))) g.DrawPath(pen, p);
                }
            Bitmap img = icons[i];
            g.DrawImage(img, cell.X + (cell.Width - img.Width) / 2, cell.Y + (cell.Height - img.Height) / 2);
        }
    }

    class MainForm : Form
    {
        readonly List<StyleCard> cards = new List<StyleCard>();
        readonly PreviewStrip preview;
        readonly HeroPreview hero;
        readonly ChoiceRow shapeRow, fillRow, accentRow, weightRow, outlineRow, sizeRow, linkRow;
        readonly Button applyBtn, restoreBtn;
        readonly LinkLabel undo;
        Preset preset;
        Settings settings;
        bool loading;

        public MainForm()
        {
            Text = "Cursors";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Ui.Page;
            Font = new Font("Segoe UI", 9.5f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            int pad = Ui.S(24), tileW = Ui.S(128), tileH = Ui.S(100), tileGap = Ui.S(10);
            int listW = tileW * 2 + tileGap, rightX = pad + listW + Ui.S(28), rightW = Ui.S(17 * 36);

            // Izquierda: rejilla de estilos (2 columnas, sin scroll).
            for (int i = 0; i < Data.Presets.Length; i++)
            {
                StyleCard c = new StyleCard(Data.Presets[i]);
                c.Location = new Point(pad + (i % 2) * (tileW + tileGap), pad + (i / 2) * (tileH + tileGap));
                c.Size = new Size(tileW, tileH);
                c.SetSettings(Sys.LoadSettings(c.Preset));
                c.Click += delegate { Choose(c.Preset); };
                c.DoubleClick += delegate { Choose(c.Preset); DoApply(); };
                Controls.Add(c);
                cards.Add(c);
            }
            int listBottom = cards[cards.Count - 1].Bottom;

            // Derecha: vista grande, los 17 estados y los ajustes.
            hero = new HeroPreview();
            hero.Location = new Point(rightX, pad);
            hero.Size = new Size(rightW, Ui.S(128));
            Controls.Add(hero);

            preview = new PreviewStrip();
            preview.Location = new Point(rightX, hero.Bottom + Ui.S(10));
            preview.Size = new Size(rightW, Ui.S(84));
            Controls.Add(preview);

            int y = preview.Bottom + Ui.S(24);
            Bitmap[] shapeIcons = new Bitmap[Opt.Shapes.Length];
            for (int i = 0; i < shapeIcons.Length; i++)
            {
                Style st = Style.From(new Settings(i, 2, 0, 1, 0, 1, 0));
                Bitmap raw = Painter.Render(st, "Arrow", Ui.S(32), 0);
                shapeIcons[i] = new Bitmap(raw.Width, raw.Height, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(shapeIcons[i])) Center.Draw(g, raw, new RectangleF(0, 0, raw.Width, raw.Height));
                raw.Dispose();
            }
            int formaY = y;
            shapeRow = AddRow("Forma", new ChoiceRow(ChoiceRow.Kind.Icon, Opt.ShapeNames, null, shapeIcons, Ui.S(42)), rightX, ref y);
            fillRow = AddRow("Color", new ChoiceRow(ChoiceRow.Kind.Swatch, Opt.FillNames, Opt.Fills, null, Ui.S(42)), rightX, ref y);
            accentRow = AddRow("Detalle", new ChoiceRow(ChoiceRow.Kind.Swatch, Opt.AccentNames, Opt.Accents, null, Ui.S(42)), rightX, ref y);
            outlineRow = AddRow("Borde", new ChoiceRow(ChoiceRow.Kind.Swatch, Opt.OutlineNames, Opt.Outlines, null, Ui.S(42)), rightX, ref y);
            fillRow.CustomIndex = Opt.FillCustom;
            accentRow.CustomIndex = Opt.AccentCustom;
            outlineRow.CustomIndex = Opt.OutlineCustom;
            fillRow.CustomClicked += delegate { PickColor(0); };
            accentRow.CustomClicked += delegate { PickColor(1); };
            outlineRow.CustomClicked += delegate { PickColor(2); };
            weightRow = AddRow("Grosor", new ChoiceRow(ChoiceRow.Kind.Text, Opt.WeightNames, null, null, Ui.S(92)), rightX, ref y);
            sizeRow = AddRow("Tamaño", new ChoiceRow(ChoiceRow.Kind.Text, Opt.SizeNames, null, null, Ui.S(92)), rightX, ref y);
            linkRow = AddRow("En enlaces", new ChoiceRow(ChoiceRow.Kind.Text, Opt.LinkNames, null, null, Ui.S(92)), rightX, ref y);

            undo = new SysLinkLabel();
            undo.Text = "Deshacer cambios";
            undo.AutoSize = true;
            undo.LinkColor = Ui.Muted;
            undo.ActiveLinkColor = Ui.Ink;
            undo.LinkBehavior = LinkBehavior.HoverUnderline;
            undo.LinkClicked += delegate { settings = preset.Defaults.Clone(); Changed(); };
            Controls.Add(undo);
            undo.Location = new Point(rightX + rightW - undo.PreferredWidth, formaY + Ui.S(10));

            // Barra inferior separada por una línea.
            int barY = Math.Max(y, listBottom) + Ui.S(14);
            Panel line = new Panel();
            line.BackColor = Ui.Border;
            line.Location = new Point(0, barY);
            line.Size = new Size(rightX + rightW + pad, 1);
            Controls.Add(line);
            y = barY + Ui.S(18);

            applyBtn = Ui.MakeButton("Aplicar", true);
            applyBtn.Location = new Point(rightX + rightW - applyBtn.Width, y);
            applyBtn.Click += delegate { DoApply(); };
            Controls.Add(applyBtn);

            restoreBtn = Ui.MakeButton("Restaurar original", false);
            restoreBtn.Location = new Point(applyBtn.Left - Ui.S(10) - restoreBtn.Width, y);
            restoreBtn.Click += delegate { Busy(Sys.RestoreOriginal); Refresh2(); };
            Controls.Add(restoreBtn);

            LinkLabel uninstall = new SysLinkLabel();
            uninstall.Text = "Desinstalar";
            uninstall.AutoSize = true;
            uninstall.LinkColor = Ui.Muted;
            uninstall.ActiveLinkColor = Ui.Ink;
            uninstall.LinkBehavior = LinkBehavior.HoverUnderline;
            uninstall.Location = new Point(pad, y + Ui.S(10));
            uninstall.LinkClicked += delegate { if (Program.UninstallFlow(this)) Close(); };
            Controls.Add(uninstall);

            ClientSize = new Size(rightX + rightW + pad, y + applyBtn.Height + Ui.S(18));

            Preset current = Data.PresetById(Sys.Applied);
            Choose(current ?? Data.Presets[0]);
            AcceptButton = applyBtn;
        }

        ChoiceRow AddRow(string label, ChoiceRow row, int x, ref int y)
        {
            Label l = new Label();
            l.Text = label;
            l.ForeColor = Ui.Muted;
            l.AutoSize = true;
            l.Location = new Point(x, y + (row.Height - Ui.S(18)) / 2);
            Controls.Add(l);
            row.Location = new Point(x + Ui.S(110), y);
            row.Font = Font;
            row.Changed += delegate { if (!loading) { ReadRows(); Changed(); } };
            Controls.Add(row);
            y += row.Height + Ui.S(10);
            return row;
        }

        void ReadRows()
        {
            Settings n = settings.Clone();   // conserva los colores personalizados
            n.Shape = shapeRow.Selected; n.Fill = fillRow.Selected; n.Accent = accentRow.Selected;
            n.Weight = weightRow.Selected; n.Outline = outlineRow.Selected; n.Size = sizeRow.Selected; n.Link = linkRow.Selected;
            settings = n.Normalize();
        }

        // which: 0 color, 1 detalle, 2 borde.
        void PickColor(int which)
        {
            using (ColorDialog dlg = new ColorDialog())
            {
                dlg.FullOpen = true;
                dlg.Color = Color.FromArgb(which == 0 ? settings.FillRgb : which == 1 ? settings.AccentRgb : settings.OutlineRgb);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                int argb = Color.FromArgb(255, dlg.Color).ToArgb();
                Settings n = settings.Clone();
                if (which == 0) { n.FillRgb = argb; n.Fill = Opt.FillCustom; }
                else if (which == 1) { n.AccentRgb = argb; n.Accent = Opt.AccentCustom; }
                else { n.OutlineRgb = argb; n.Outline = Opt.OutlineCustom; }
                settings = n.Normalize();
                Changed();
            }
        }

        public void ChooseById(string id) { Preset p = Data.PresetById(id); if (p != null) Choose(p); }

        void Choose(Preset p)
        {
            preset = p;
            settings = Sys.LoadSettings(p);
            ShowSettings();
        }

        void Changed()
        {
            Sys.SaveSettings(preset, settings);
            foreach (StyleCard c in cards) if (c.Preset == preset) c.SetSettings(settings);
            ShowSettings();
        }

        void ShowSettings()
        {
            loading = true;
            shapeRow.Selected = settings.Shape;
            fillRow.Selected = settings.Fill;
            accentRow.Selected = settings.Accent;
            weightRow.Selected = settings.Weight;
            outlineRow.Selected = settings.Outline;
            sizeRow.Selected = settings.Size;
            linkRow.Selected = settings.Link;
            linkRow.SetName(Opt.LinkFill, Opt.LinkName(settings.Shape, Opt.LinkFill));
            for (int i = 0; i < Opt.LinkNames.Length; i++) linkRow.SetDisabled(i, !settings.LinkWorks(i));
            for (int i = 0; i < Opt.Accents.Length; i++) accentRow.SetDisabled(i, settings.AccentClashes(i));
            for (int i = 0; i < Opt.Outlines.Length; i++) outlineRow.SetDisabled(i, settings.OutlineClashes(i));
            fillRow.CustomColor = Color.FromArgb(settings.FillRgb);
            accentRow.CustomColor = Color.FromArgb(settings.AccentRgb);
            outlineRow.CustomColor = Color.FromArgb(settings.OutlineRgb);
            fillRow.Invalidate(); accentRow.Invalidate(); outlineRow.Invalidate();
            loading = false;
            Style current = Style.From(settings);
            preview.SetStyle(current);
            hero.SetStyle(current);
            undo.Visible = !settings.Same(preset.Defaults);
            Refresh2();
        }

        void Refresh2()
        {
            string applied = Sys.Applied;
            foreach (StyleCard c in cards)
            {
                c.Selected = c.Preset == preset;
                c.InUse = c.Preset.Id == applied;
                c.Invalidate();
            }
            bool isApplied = preset.Id == applied && settings.Serialize() == Sys.AppliedSettings;
            applyBtn.Enabled = !isApplied;
            applyBtn.BackColor = applyBtn.Enabled ? Ui.Ink : Color.FromArgb(161, 161, 170);
            restoreBtn.Enabled = applied != "";
        }

        void DoApply()
        {
            if (!applyBtn.Enabled) return;
            Preset p = preset;
            Settings s = settings.Clone();
            Busy(delegate { Sys.Apply(p, s); });
            Refresh2();
        }

        void Busy(Action a)
        {
            UseWaitCursor = true;
            Application.DoEvents();
            try { a(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Cursors", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally { UseWaitCursor = false; }
        }
    }

    // Actualizaciones: cada versión publicada en GitHub deja Cursors.exe y version.txt en su release.
    static class Updater
    {
        static string Url(string file) { return "https://github.com/" + App.Repo + "/releases/latest/download/" + file; }

        static HttpWebRequest Request(string url, int timeout)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;   // TLS 1.2
            HttpWebRequest r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "Cursors";
            r.Timeout = timeout; r.ReadWriteTimeout = timeout;
            return r;
        }

        // Número de la última versión publicada; 0 si no hay red o no se puede leer.
        public static int Latest()
        {
            try
            {
                using (WebResponse resp = Request(Url("version.txt"), 4000).GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream()))
                {
                    int n;
                    return int.TryParse(sr.ReadToEnd().Trim(), out n) ? n : 0;
                }
            }
            catch (Exception) { return 0; }
        }

        public static byte[] Download()
        {
            using (WebResponse resp = Request(Url("Cursors.exe"), 30000).GetResponse())
            using (Stream st = resp.GetResponseStream())
            using (MemoryStream ms = new MemoryStream())
            {
                st.CopyTo(ms);
                byte[] b = ms.ToArray();
                if (b.Length < 50000 || b[0] != 'M' || b[1] != 'Z') throw new IOException("La descarga no es un programa válido.");
                return b;
            }
        }

        // Windows deja renombrar un .exe abierto: el viejo pasa a .old y se borra en el siguiente arranque.
        public static void Replace(byte[] exe, string target)
        {
            string tmp = target + ".new", old = target + ".old";
            File.WriteAllBytes(tmp, exe);
            if (File.Exists(old)) File.Delete(old);
            if (File.Exists(target)) File.Move(target, old);
            File.Move(tmp, target);
        }

        public static void CleanOld()
        {
            try { string old = Sys.ExePath + ".old"; if (File.Exists(old)) File.Delete(old); } catch (Exception) { }
        }

        // Al abrir la copia instalada: si hay versión nueva se instala antes de mostrar la ventana.
        // Devuelve true si ya se ha lanzado la versión nueva.
        public static bool Run()
        {
            int latest = Latest();
            if (latest <= App.Build) return false;
            using (UpdateForm f = new UpdateForm(latest))
            {
                f.ShowDialog();
                return f.Done;
            }
        }
    }

    class UpdateForm : Form
    {
        public bool Done;

        public UpdateForm(int latest)
        {
            Text = "Cursors";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 10f);
            ControlBox = false;

            int pad = Ui.S(24);
            Label t = new Label();
            t.Text = "Actualizando a la versión 1." + latest;
            t.Font = new Font("Segoe UI Semibold", 12f);
            t.ForeColor = Ui.Ink;
            t.AutoSize = true;
            t.Location = new Point(pad - Ui.S(3), pad - Ui.S(2));
            Controls.Add(t);

            ProgressBar bar = new ProgressBar();
            bar.Style = ProgressBarStyle.Marquee;
            bar.Bounds = new Rectangle(pad, pad + Ui.S(40), Ui.S(320), Ui.S(6));
            Controls.Add(bar);
            ClientSize = new Size(bar.Right + pad, bar.Bottom + pad);

            Shown += delegate
            {
                Thread th = new Thread(delegate ()
                {
                    bool ok = false;
                    try
                    {
                        Updater.Replace(Updater.Download(), Sys.ExePath);
                        Process.Start(Sys.ExePath);
                        ok = true;
                    }
                    catch (Exception) { }   // sin red o sin permiso: se abre la versión actual
                    BeginInvoke((Action)delegate { Done = ok; Close(); });
                });
                th.IsBackground = true;
                th.Start();
            };
        }
    }

    // Asistente de instalación: aparece al abrir el .exe descargado (no la copia instalada).
    class SetupWizard : Form
    {
        readonly Panel welcome = new Panel(), done = new Panel();

        public SetupWizard()
        {
            bool update = Sys.IsInstalled;
            Text = update ? "Actualizar Cursors" : "Instalar Cursors";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 10f);
            try { Icon = new Icon(new MemoryStream(Painter.AppIcon())); } catch (Exception) { }

            int pad = Ui.S(28), w = Ui.S(420), h = Ui.S(230);
            ClientSize = new Size(w, h);
            foreach (Panel p in new[] { welcome, done }) { p.Bounds = new Rectangle(0, 0, w, h); Controls.Add(p); }
            done.Visible = false;

            // Página 1: icono, nombre, versión y botón.
            PictureBox logo = new PictureBox();
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            logo.Bounds = new Rectangle(pad, pad, Ui.S(56), Ui.S(56));
            try { using (Icon ic = new Icon(new MemoryStream(Painter.AppIcon()), 64, 64)) logo.Image = ic.ToBitmap(); } catch (Exception) { }
            welcome.Controls.Add(logo);

            Label name = Title("Cursors", logo.Right + Ui.S(14), pad + Ui.S(4));
            welcome.Controls.Add(name);
            Label ver = new Label();
            ver.Text = "Versión " + App.VersionText;
            ver.ForeColor = Ui.Muted;
            ver.AutoSize = true;
            ver.Location = new Point(name.Left + Ui.S(2), name.Bottom + Ui.S(2));
            welcome.Controls.Add(ver);

            Button install = Ui.MakeButton(update ? "Actualizar" : "Instalar", true);
            Button cancel = Ui.MakeButton("Cancelar", false);
            install.Location = new Point(w - pad - install.Width, h - pad - install.Height);
            cancel.Location = new Point(install.Left - Ui.S(10) - cancel.Width, install.Top);
            cancel.Click += delegate { Close(); };
            install.Click += delegate
            {
                install.Enabled = cancel.Enabled = false;
                UseWaitCursor = true;
                Application.DoEvents();
                try
                {
                    Sys.Install();
                    welcome.Visible = false; done.Visible = true;
                    AcceptButton = (Button)done.Tag;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "No se ha podido instalar: " + ex.Message, "Cursors", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    install.Enabled = cancel.Enabled = true;
                }
                finally { UseWaitCursor = false; }
            };
            welcome.Controls.Add(install);
            welcome.Controls.Add(cancel);
            AcceptButton = install;
            CancelButton = cancel;

            // Página 2: listo.
            Label ok = Title(update ? "Actualizado" : "Instalado", pad - Ui.S(3), pad);
            done.Controls.Add(ok);
            Label where = new Label();
            where.Text = "Está en el menú Inicio.";
            where.ForeColor = Ui.Muted;
            where.AutoSize = true;
            where.Location = new Point(pad - Ui.S(1), ok.Bottom + Ui.S(4));
            done.Controls.Add(where);

            CheckBox open = new CheckBox();
            open.Text = "Abrir Cursors";
            open.Checked = true;
            open.AutoSize = true;
            open.Cursor = Sys.Link;
            open.Location = new Point(pad, h - pad - Ui.S(34));
            done.Controls.Add(open);

            Button finish = Ui.MakeButton("Finalizar", true);
            finish.Location = new Point(w - pad - finish.Width, h - pad - finish.Height);
            finish.Click += delegate
            {
                if (open.Checked) try { Process.Start(Sys.ExePath); } catch (Exception) { }
                Close();
            };
            done.Controls.Add(finish);
            done.Tag = finish;
        }

        static Label Title(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = new Font("Segoe UI Semibold", 16f);
            l.ForeColor = Ui.Ink;
            l.AutoSize = true;
            l.Location = new Point(x, y);
            return l;
        }
    }

    class UninstallDialog : Form
    {
        public bool? Keep; // null = cancelado

        public UninstallDialog()
        {
            Text = "Desinstalar Cursors";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 10f);

            int pad = Ui.S(24);
            Label q = new Label();
            q.Text = "¿Qué hacemos con los cursores?";
            q.Font = new Font("Segoe UI Semibold", 12f);
            q.ForeColor = Ui.Ink;
            q.AutoSize = true;
            q.Location = new Point(pad - Ui.S(3), pad - Ui.S(2));
            Controls.Add(q);

            int y = pad + Ui.S(44);
            Button keep = Ui.MakeButton("Mantenerlos", true);
            Button restore = Ui.MakeButton("Volver a los originales", false);
            restore.Width = Ui.S(200);
            keep.Location = new Point(pad, y);
            restore.Location = new Point(keep.Right + Ui.S(10), y);
            keep.Click += delegate { Keep = true; Close(); };
            restore.Click += delegate { Keep = false; Close(); };
            Controls.Add(keep);
            Controls.Add(restore);

            Button cancel = new Button();
            cancel.Size = new Size(0, 0);
            cancel.Click += delegate { Close(); };
            Controls.Add(cancel);
            CancelButton = cancel;

            ClientSize = new Size(restore.Right + pad, y + keep.Height + pad);
        }
    }

    static class Program
    {
        public static bool UninstallFlow(IWin32Window owner)
        {
            bool keep;
            if (Sys.Applied != "")
            {
                using (UninstallDialog d = new UninstallDialog())
                {
                    if (owner != null) d.StartPosition = FormStartPosition.CenterParent;
                    d.ShowDialog(owner);
                    bool? choice = d.Keep;
                    if (choice == null) return false;
                    keep = choice.Value;
                }
            }
            else
            {
                if (MessageBox.Show(owner, "¿Desinstalar Cursors?", "Cursors",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
                keep = false;
            }
            Sys.Uninstall(keep);
            MessageBox.Show(owner, "Cursors se ha desinstalado.", "Cursors", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }

        // /export <carpeta>: escribe todos los estilos, una lámina de muestra y el icono. Sin tocar el registro.
        static void Export(string dir)
        {
            Directory.CreateDirectory(dir);
            StringBuilder log = new StringBuilder();
            foreach (Preset p in Data.Presets)
            {
                string[] paths = Painter.Export(Style.From(p.Defaults), Path.Combine(dir, p.Id));
                foreach (string path in paths)
                {
                    IntPtr h = Sys.LoadCursorFromFile(path);
                    log.AppendLine((h == IntPtr.Zero ? "FALLA " : "ok    ") + path + "  " + new FileInfo(path).Length + " B");
                }
            }
            File.WriteAllText(Path.Combine(dir, "comprobacion.txt"), log.ToString());
            File.WriteAllBytes(Path.Combine(dir, "cursores.ico"), Painter.AppIcon());

            int tile = 56, cols = Data.States.Length, labelW = 110;
            using (Bitmap sheet = new Bitmap(labelW + cols * tile, Data.Presets.Length * tile * 2, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(sheet))
            using (Font f = new Font("Segoe UI Semibold", 10f))
            {
                g.Clear(Color.White);
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                for (int pi = 0; pi < Data.Presets.Length; pi++)
                {
                    Style st = Style.From(Data.Presets[pi].Defaults);
                    for (int row = 0; row < 2; row++)
                    {
                        int y = (pi * 2 + row) * tile;
                        using (Brush bg = new SolidBrush(row == 0 ? Ui.Soft : Ui.Dark))
                            g.FillRectangle(bg, labelW, y, cols * tile, tile);
                        if (row == 0) g.DrawString(Data.Presets[pi].Name, f, Brushes.Black, 8, y + tile - 10);
                        for (int si = 0; si < cols; si++)
                            using (Bitmap b = Painter.Render(st, Data.States[si].Reg, 48, 2))
                                g.DrawImage(b, labelW + si * tile + 4, y + 4, 48, 48);
                    }
                }
                sheet.Save(Path.Combine(dir, "muestra.png"), ImageFormat.Png);
            }

            // Lámina del enlace: normal y enlace de cada forma con las tres opciones.
            using (Bitmap sheet = new Bitmap(labelW + 4 * tile, Opt.Shapes.Length * tile, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(sheet))
            using (Font f = new Font("Segoe UI", 9f))
            {
                g.Clear(Ui.Soft);
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                for (int si = 0; si < Opt.Shapes.Length; si++)
                {
                    g.DrawString(Opt.ShapeNames[si], f, Brushes.Black, 6, si * tile + 20);
                    for (int li = 0; li < 4; li++)
                    {
                        Style st = Style.From(new Settings(si, 0, 0, 1, 1, 1, Math.Max(0, li - 1)));
                        using (Bitmap b = Painter.Render(st, li == 0 ? "Arrow" : "Hand", 48, 0))
                            g.DrawImage(b, labelW + li * tile + 4, si * tile + 4, 48, 48);
                    }
                }
                sheet.Save(Path.Combine(dir, "enlaces.png"), ImageFormat.Png);
            }
        }

        // /auditoria <carpeta>: cada forma con cada tamaño, grosor y modo de enlace, a doble
        // tamaño y con el lienzo de 32 px marcado, para ver qué opción no cambia nada o se corta.
        static void Audit(string dir)
        {
            Directory.CreateDirectory(dir);
            int tile = 76, labelW = 150, cols = 5;
            string[] heads = { "Normal", "Crece", "Encoge", "Rellena", "Ocupado" };
            // Qué modos de enlace quedan desactivados en cada combinación.
            StringBuilder off = new StringBuilder();
            for (int si = 0; si < Opt.Shapes.Length; si++)
                for (int size = 0; size < 3; size++)
                    for (int wi = 0; wi < 3; wi++)
                        for (int oi = 0; oi < 2; oi++)
                        {
                            Settings t = new Settings(si, 0, 0, wi, oi, size, 0);
                            for (int li = 0; li < 3; li++)
                                if (!t.LinkWorks(li))
                                    off.AppendLine(Opt.ShapeNames[si] + " · " + Opt.SizeNames[size] + " · " + Opt.WeightNames[wi] +
                                        " · borde " + oi + " → sin «" + Opt.LinkName(si, li) + "»");
                        }
            File.WriteAllText(Path.Combine(dir, "desactivados.txt"), off.ToString());

            for (int part = 0; part < 2; part++)
            {
                int rows = 4 * 3 * 2;
                using (Bitmap sheet = new Bitmap(labelW + cols * tile, 24 + rows * tile, PixelFormat.Format32bppArgb))
                using (Graphics g = Graphics.FromImage(sheet))
                using (Font f = new Font("Segoe UI", 9f))
                using (Font fb = new Font("Segoe UI Semibold", 9f))
                using (Pen frame = new Pen(Color.FromArgb(200, 200, 205)))
                {
                    g.Clear(Color.White);
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    for (int c = 0; c < cols; c++) g.DrawString(heads[c], fb, Brushes.Black, labelW + c * tile + 6, 4);
                    int row = 0;
                    for (int si = part * 4; si < part * 4 + 4; si++)
                        for (int size = 0; size < 3; size++)
                            for (int wi = 0; wi < 3; wi += 2)
                            {
                                int y = 24 + row * tile;
                                g.DrawString(Opt.ShapeNames[si] + " · " + Opt.SizeNames[size] + " · " + Opt.WeightNames[wi], f, Brushes.Black, 4, y + 28);
                                for (int c = 0; c < cols; c++)
                                {
                                    int link = c == 0 ? 0 : Math.Min(c - 1, 2);
                                    Style st = Style.From(new Settings(si, 0, 0, wi, 1, size, link));
                                    string reg = c == 0 ? "Arrow" : c == 4 ? "Wait" : "Hand";
                                    int x = labelW + c * tile + 6;
                                    using (Bitmap b = Painter.Render(st, reg, 32, 0))
                                    {
                                        g.FillRectangle(Brushes.Gainsboro, x, y + 6, 64, 64);
                                        g.DrawImage(b, x, y + 6, 64, 64);
                                        g.DrawRectangle(frame, x, y + 6, 63, 63);
                                    }
                                }
                                row++;
                            }
                    sheet.Save(Path.Combine(dir, "auditoria-" + (part + 1) + ".png"), ImageFormat.Png);
                }
            }
        }

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length >= 2 && args[0] == "/auditoria") { Audit(args[1]); return 0; }
            if (args.Length >= 2 && args[0] == "/export") { Export(args[1]); return 0; }

            Sys.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Ui.Scale = g.DpiX / 96f;

            // /captura <png>: guarda la ventana como imagen, sin instalar nada.
            if (args.Length >= 2 && args[0] == "/captura")
            {
                if (args.Length >= 3 && args[2] == "asistente")
                {
                    using (SetupWizard w = new SetupWizard())
                    {
                        w.StartPosition = FormStartPosition.Manual;
                        w.Location = new Point(-5000, -5000);
                        w.Show();
                        Application.DoEvents();
                        using (Bitmap b = new Bitmap(w.Width, w.Height))
                        {
                            w.DrawToBitmap(b, new Rectangle(0, 0, w.Width, w.Height));
                            b.Save(args[1], ImageFormat.Png);
                        }
                    }
                    return 0;
                }
                using (MainForm f = new MainForm())
                {
                    f.StartPosition = FormStartPosition.Manual;
                    f.Location = new Point(-5000, -5000);
                    f.Show();
                    if (args.Length >= 3) f.ChooseById(args[2]);
                    Application.DoEvents();
                    using (Bitmap b = new Bitmap(f.Width, f.Height))
                    {
                        f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height));
                        b.Save(args[1], ImageFormat.Png);
                    }
                }
                return 0;
            }

            if (args.Length >= 1 && args[0].ToLowerInvariant() == "/uninstall")
            {
                UninstallFlow(null);
                return 0;
            }

            // El .exe descargado (o el de dist) abre el asistente; la copia instalada abre la app.
            if (!Sys.RunningInstalled)
            {
                Application.Run(new SetupWizard());
                return 0;
            }
            Updater.CleanOld();
            if (App.Build > 0 && Updater.Run()) return 0;
            try { Sys.EnsureInstalled(); } catch (Exception) { }
            Application.Run(new MainForm());
            return 0;
        }
    }
}
