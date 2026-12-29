// I pezzi con cui sono fatti riquadri e finestre: testi, numeri, barre, luci, grafici, tasti.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Semaforo
{
    static class G
    {
        public static Brush P(string h, double a = 1) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(h)) { Opacity = a }; b.Freeze(); return b; }
        public static readonly Brush Bianco = P("#F2F3F5"), Tenue = P("#9A9A9C"), Fondo = P("#FFFFFF", 0.17), Luce = P("#D6DCEB"), Verde = P("#30D158"), Giallo = P("#FFCC00"), Rosso = P("#FF453A"), Arancio = P("#FF9530"), Blu = P("#54A8FF"), Celeste = P("#40BFF2");
        static readonly FontFamily testo = new FontFamily("Segoe UI"), numeri = new FontFamily("Bahnschrift, Arial Narrow, Segoe UI"), simboli = new FontFamily("Segoe MDL2 Assets");

        public static TextBlock T(string s, double d = 12.5, Brush c = null, FontWeight? w = null, bool aCapo = false) => new TextBlock { Text = s, FontFamily = testo, FontSize = d, Foreground = c ?? Bianco, FontWeight = w ?? FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = aCapo ? TextWrapping.Wrap : TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center };
        /// Numeri e valori: sempre in carattere stretto, con le cifre larghe uguali.
        public static TextBlock N(string s, double d = 13, Brush c = null, FontWeight? w = null) { var t = T(s, d, c, w ?? FontWeights.SemiBold); t.FontFamily = numeri; t.FontStretch = FontStretches.Condensed; t.TextTrimming = TextTrimming.None; if (d < 20) t.Padding = new Thickness(0, Math.Round(d * 0.14), 0, 0); /* il carattere stretto sta un filo più in alto dell'altro */ System.Windows.Documents.Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular); return t; }
        public static TextBlock Simbolo(string glifo, double d = 13, Brush c = null) { var t = T(glifo, d, c); t.FontFamily = simboli; t.HorizontalAlignment = HorizontalAlignment.Center; t.TextTrimming = TextTrimming.None; return t; }

        static readonly Dictionary<string, BitmapSource> immagini = new Dictionary<string, BitmapSource>();
        /// Un'icona del Semaforo in uno spazio fisso: tutte grandi uguali e centrate.
        public static FrameworkElement Ic(string nome, double lato = 17, Brush c = null)
        {
            if (!immagini.TryGetValue(nome, out var i)) { i = new BitmapImage(new Uri("pack://application:,,,/Semaforo;component/ic/" + nome + ".png")); i.Freeze(); immagini[nome] = i; }
            if (c == null) return new Image { Source = i, Width = lato, Height = lato, Stretch = Stretch.Uniform };
            return new Rectangle { Width = lato, Height = lato, Fill = c, OpacityMask = new ImageBrush(i) { Stretch = Stretch.Uniform } };
        }

        /// Icona di stato: tutte con lo stesso peso alla vista, al centro di una cella uguale per tutte. Le larghe si abbassano, le strette si alzano.
        public static Size Misura(double w, double a, double h) { double k = Math.Min(h * 0.9 / Math.Sqrt(Math.Max(1, w * a)), Math.Min(h / Math.Max(1, a), h * 1.2 / Math.Max(1, w))); return new Size(w * k, a * k); }
        public static FrameworkElement IcS(string nome, double h = 13)
        {
            var i = (Image)Ic(nome, h); var s = (BitmapSource)i.Source; var m = Misura(s.PixelWidth, s.PixelHeight, h); i.Width = m.Width; i.Height = m.Height; i.HorizontalAlignment = HorizontalAlignment.Center; i.VerticalAlignment = VerticalAlignment.Center;
            RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); return new Grid { Width = Math.Round(h * 1.3), Height = h, Children = { i } };
        }

        public static StackPanel Pila(double spazio, params UIElement[] v) => InFila(Orientation.Vertical, spazio, v);
        public static StackPanel Riga(double spazio, params UIElement[] v) => InFila(Orientation.Horizontal, spazio, v);
        static StackPanel InFila(Orientation o, double spazio, UIElement[] v)
        {
            var p = new StackPanel { Orientation = o }; bool primo = true;
            foreach (var x in v.Where(x => x != null)) { if (!primo && x is FrameworkElement f) { var m = f.Margin; f.Margin = o == Orientation.Vertical ? new Thickness(m.Left, m.Top + spazio, m.Right, m.Bottom) : new Thickness(m.Left + spazio, m.Top, m.Right, m.Bottom); } primo = false; p.Children.Add(x); }
            return p;
        }
        /// A sinistra si accorcia, a destra resta intero.
        public static Grid Estremi(UIElement sx, UIElement dx, double spazio = 8)
        {
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(sx); if (dx != null) { ((FrameworkElement)dx).Margin = new Thickness(spazio, 0, 0, 0); Grid.SetColumn(dx, 1); g.Children.Add(dx); } return g;
        }
        public static FrameworkElement Filo(double sopra = 0, double sotto = 0) => new Rectangle { Height = 1, Fill = Fondo, Margin = new Thickness(0, sopra, 0, sotto) };
        public static T M<T>(this T f, double sx = 0, double su = 0, double dx = 0, double giu = 0) where T : FrameworkElement { f.Margin = new Thickness(sx, su, dx, giu); return f; }

        static readonly Dictionary<string, double> barre = new Dictionary<string, double>();
        /// La barra scorre dal valore di prima a quello nuovo in mezzo secondo, poi sta ferma: da ferma non costa niente.
        public static FrameworkElement Barra(string chiave, double v, Brush c, double largo, double h = 6)
        {
            v = double.IsNaN(v) ? 0 : Math.Max(0, Math.Min(1, v)); double a = v <= 0 ? 0 : Math.Max(h, largo * v);
            var p = new Rectangle { Width = a, Height = h, RadiusX = h / 2, RadiusY = h / 2, Fill = c, HorizontalAlignment = HorizontalAlignment.Left };
            if (chiave != null) { if (barre.TryGetValue(chiave, out var da) && Math.Abs(da - a) > 0.5) p.BeginAnimation(FrameworkElement.WidthProperty, new DoubleAnimation(da, a, TimeSpan.FromSeconds(0.5)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop }); barre[chiave] = a; }
            var g = new Grid { Width = largo, Height = h, HorizontalAlignment = HorizontalAlignment.Left }; g.Children.Add(new Rectangle { Fill = Fondo, RadiusX = h / 2, RadiusY = h / 2 }); g.Children.Add(p); return g;
        }

        public static (Brush colore, int luce) LuceDi(string stato)
        {
            switch (stato) { case "lavorando": return (Luce, 1); case "giallo": case "crediti": return (Giallo, 1); case "rosso": case "errore": return (Rosso, 0); case "finito": return (Verde, 2); case "operazione": return (Blu, 2); case "pausa": return (Luce, 1); default: return (null, -1); }
        }
        public static FrameworkElement Semaforo(string stato, double h = 104, bool steso = false)
        {
            var (c, k) = LuceDi(stato); double w = h * 0.42, d = h * 0.25; var spente = new[] { P("#421A1A"), P("#40350F"), P("#1D3B22") };
            var s = new StackPanel { Orientation = steso ? Orientation.Horizontal : Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            for (int i = 0; i < 3; i++) { var e = new Ellipse { Width = d, Height = d, Fill = i == k ? c : spente[i], Margin = steso ? new Thickness(h * 0.022, 0, h * 0.022, 0) : new Thickness(0, h * 0.022, 0, h * 0.022) }; Gira(e, stato, i, k, c, spente[i]); if (i == k && h > 60 && (!Muovi || stato == "finito" || stato == "operazione" || stato == "errore" || stato == "crediti")) e.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = ((SolidColorBrush)c).Color, BlurRadius = h * 0.12, ShadowDepth = 0, Opacity = 0.7 }; s.Children.Add(e); }
            return new Border { Width = steso ? h : w, Height = steso ? w : h, CornerRadius = new CornerRadius(w * 0.36), Background = P("#0F0F10"), BorderBrush = P("#8A8A8C"), BorderThickness = new Thickness(h * 0.026), Child = s, VerticalAlignment = VerticalAlignment.Center };
        }
        /// Movimento spento se in Windows sono spente le animazioni, o nelle foto.
        public static bool Fermo, Coperto; static bool Muovi => !Fermo && !Coperto && SystemParameters.ClientAreaAnimation;
        /// Le stesse regole del Mac: il bianco sale mentre Claude lavora, giallo e rosso lampeggiano se aspetta te, la pausa lampeggia insieme.
        /// Sono scatti, non sfumature: lo schermo si ridisegna circa due volte al secondo.
        static void Gira(Ellipse e, string stato, int i, int k, Brush c, Brush spenta)
        {
            if (!Muovi) return; double[] v; double passo;
            if (stato == "lavorando") { v = new double[] { 2 - i == 0 ? 1 : 0, 2 - i == 1 ? 1 : 0, 2 - i == 2 ? 1 : 0 }; passo = 0.45; }
            else if (stato == "pausa" || i == k && (stato == "giallo" || stato == "rosso")) { v = new double[] { 1, 0 }; passo = 0.6; }
            else return;
            var a = new ObjectAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(v.Length * passo), RepeatBehavior = RepeatBehavior.Forever, BeginTime = TimeSpan.FromSeconds(-(Nucleo.Ora % (v.Length * passo))) };
            for (int q = 0; q < v.Length; q++) a.KeyFrames.Add(new DiscreteObjectKeyFrame(v[q] > 0 ? c : spenta, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(q * passo))));
            Timeline.SetDesiredFrameRate(a, 10); e.BeginAnimation(Shape.FillProperty, a);
        }
        public static FrameworkElement Grafico(IList<double> v, int posti, double massimo, Brush c, double w, double h, bool pieno = false)
        {
            var g = new Canvas { Width = w, Height = h, ClipToBounds = false }; if (v.Count < 2) return g; massimo = Math.Max(massimo, 1e-9);
            var pt = v.Select((x, i) => new Point(w - (v.Count - 1 - i) * w / (posti - 1), h - 1 - Math.Min(1, x / massimo) * (h - 2))).ToList();
            if (pieno) { var a = new Polygon { Fill = c, Opacity = 0.16 }; foreach (var p in pt) a.Points.Add(p); a.Points.Add(new Point(w, h)); a.Points.Add(new Point(pt[0].X, h)); g.Children.Add(a); }
            var l = new Polyline { Stroke = c, StrokeThickness = 1.5, StrokeLineJoin = PenLineJoin.Round }; foreach (var p in pt) l.Points.Add(p); g.Children.Add(l); return g;
        }
        public static FrameworkElement Tasto(string glifo, string t, Action a, double h = 26, bool forte = false)
        {
            var c = forte ? Brushes.Black : Bianco; Brush f0 = forte ? Giallo : P("#FFFFFF", 0.13), f1 = forte ? P("#FFDD55") : P("#FFFFFF", 0.22); var r = Riga(6, Simbolo(glifo, 11, c), T(t, 11.5, c, FontWeights.SemiBold)); r.HorizontalAlignment = HorizontalAlignment.Center; r.VerticalAlignment = VerticalAlignment.Center;
            var b = new Border { Height = h, CornerRadius = new CornerRadius(7), Background = f0, Child = r, Tag = "tasto", Cursor = Cursors.Hand };
            b.MouseEnter += (s, e) => b.Background = f1; b.MouseLeave += (s, e) => b.Background = f0; Clic(b, a); return b;
        }
        /// Il clic vale solo se il mouse non ha trascinato il riquadro.
        public static void Clic(FrameworkElement f, Action a) { Point? giu = null; f.MouseLeftButtonDown += (s, e) => giu = f.PointToScreen(e.GetPosition(f)); f.MouseLeftButtonUp += (s, e) => { if (giu is Point p && (f.PointToScreen(e.GetPosition(f)) - p).Length < 5) a(); giu = null; }; f.MouseLeave += (s, e) => giu = null; }
        public static Grid Colonne(double spazio, params UIElement[] v)
        {
            var g = new Grid(); for (int i = 0; i < v.Length; i++) { g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); ((FrameworkElement)v[i]).Margin = new Thickness(i == 0 ? 0 : spazio / 2, 0, i == v.Length - 1 ? 0 : spazio / 2, 0); Grid.SetColumn(v[i], i); g.Children.Add(v[i]); }
            return g;
        }
        public static void Foto(FrameworkElement f, string file, double w, double h, Brush fondo = null)
        {
            var q = new Border { Width = w, Height = h, Background = fondo, Child = f }; q.Measure(new Size(w, h)); q.Arrange(new Rect(0, 0, w, h)); q.UpdateLayout();
            var r = new RenderTargetBitmap((int)(w * 2), (int)(h * 2), 192, 192, PixelFormats.Pbgra32); r.Render(q); q.Child = null;
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using (var s = System.IO.File.Create(file)) e.Save(s);
        }
    }
}
