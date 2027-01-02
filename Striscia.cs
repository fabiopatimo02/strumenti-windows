// Il semaforo nella barra delle applicazioni, accanto all'orologio.
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Semaforo
{
    class Striscia : Window
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr padre, IntPtr dopo, string c, string n);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr dopo, int x, int y, int w, int a, uint f);
        string firma = "";
        public Striscia()
        {
            Title = "Semaforo"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; UseLayoutRounding = true; Left = -4000; Top = -4000;
            SourceInitialized += (s, e) => { var h = new WindowInteropHelper(this).Handle; SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x80 | 0x08000000); };
            MouseRightButtonUp += (s, e) => { e.Handled = true; Programma.MostraMenu(null); }; MouseLeftButtonUp += (s, e) => Contenuto.Fai("apri"); Cursor = Cursors.Hand; SizeChanged += (s, e) => Posa();
        }
        /// Una pastiglia scura, così si legge con la barra chiara e con quella scura.
        public static FrameworkElement Disegna(double alto)
        {
            double ora = Dati.Ora; var (s, turno, n) = Dati.ATurno(ora); var st = Dati.StepDi(s, ora); var op = Dati.Lavori.FirstOrDefault(l => l.F != null) ?? Dati.Lavori.FirstOrDefault(); double h = Math.Min(30, alto - 10);
            string su = "", giu = ""; double? f = null; Brush c = G.Luce;
            if (s != null && s.Stato == "lavorando" && st.Count > 0) { f = st.Average(x => x.F); su = Math.Min(st.Count, st.Count(x => x.F >= 1) + 1) + " di " + st.Count; giu = Dati.Resta(s, ora, true); }
            else if (op != null) { f = op.F; c = G.Celeste; su = (op.Monitora == "" ? op.T : op.Monitora).Corto(18); }
            else su = s == null ? "" : s.Stato == "lavorando" ? "Lavoro" : s.Stato == "finito" ? "Finito" : s.Stato == "giallo" || s.Stato == "rosso" ? "Tocca a te" : Contenuto.Frase(s);
            var testo = G.Pila(3, G.Riga(6, G.N(su, 11.5), f == null ? null : G.N((int)Math.Round(f.Value * 100) + "%", 11.5), giu == "" || h < 26 ? null : G.N(giu, 11.5, G.Tenue)), f == null ? null : G.Barra("striscia", f.Value, c, 84, 4)); testo.VerticalAlignment = VerticalAlignment.Center;
            return new Border { Height = h + 6, CornerRadius = new CornerRadius(8), Background = G.P("#1D1D1E"), BorderBrush = G.P("#FFFFFF", 0.16), BorderThickness = new Thickness(1), Padding = new Thickness(7, 0, 9, 0), Child = G.Riga(8, G.Semaforo(s?.Stato ?? "operazione", h - 2), Dati.Lavori.Any(l => l.Monitora != "") ? G.IcS(Contenuto.Battito, 14) : null, Dati.Lavori.Any(l => l.Scarica) ? G.IcS("scarica", 14) : null, testo) };
        }
        Schermo.R barra, vassoio;
        bool Trova() { var b = FindWindow("Shell_TrayWnd", null); if (b == IntPtr.Zero || !Schermo.GetWindowRect(b, out barra)) return false; var v = FindWindowEx(b, IntPtr.Zero, "TrayNotifyWnd", null); if (v == IntPtr.Zero || !Schermo.GetWindowRect(v, out vassoio)) { vassoio = barra; vassoio.L = barra.Rr - 260; } return barra.Rr - barra.L > barra.B - barra.T; }
        double Scala() => PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M22 ?? 1;
        void Posa()
        {
            var h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero || ActualWidth < 5 || !Trova()) return; double k = Scala(); int w = (int)Math.Ceiling(ActualWidth * k), a = (int)Math.Ceiling(ActualHeight * k);
            SetWindowPos(h, new IntPtr(-1), vassoio.L - w - (int)(8 * k), barra.T + (barra.B - barra.T - a) / 2, 0, 0, 0x11);
        }
        /// Si vede solo se c'è qualcosa in corso, e mai sopra un gioco o un video a tutto schermo.
        public void Aggiorna()
        {
            bool si = Pref.B("striscia", true) && (Dati.Vive.Count > 0 || Dati.Lavori.Count > 0) && !Schermo.TuttoSchermo(Schermo.GetForegroundWindow()) && Trova();
            if (!si) { if (IsVisible) Hide(); firma = ""; return; }
            var f = Riquadro.Firma(Tipo.claude) + (barra.B - barra.T); if (f != firma) { firma = f; Content = Disegna((barra.B - barra.T) / Scala()); }
            if (!IsVisible) Show(); Posa();
        }
    }
}
