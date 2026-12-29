// Stop a fine sessione, avvisi e suoni.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Semaforo
{
    /// Il PC va in stop appena finisce la sessione scelta. Vale una volta sola: poi si spegne da solo.
    class Riposo
    {
        public enum Fai { niente, avvisa, annulla, dormi, lascia }
        public const double Calma = 8, Conto = 60;
        public static Riposo Io = new Riposo();
        public string Sid = ""; public double? Finita, Scade; public bool Acceso => Sid != "";
        void Azzera() { Sid = ""; Finita = Scade = null; }
        /// finita = la sessione non lavora più e non aspetta te; altro = c'è ancora qualcosa che lo stop interromperebbe.
        public Fai Giro(bool finita, bool altro, double ora)
        {
            if (Sid == "") return Fai.niente;
            if (!finita || altro) { Finita = null; if (Scade != null) { Scade = null; return Fai.annulla; } return Fai.niente; }
            if (Scade is double s)
            {
                if (ora > s + 45) { Azzera(); return Fai.lascia; }      // ha già dormito per conto suo: non si rimanda in stop al risveglio
                if (ora >= s) { Azzera(); return Fai.dormi; }
                return Fai.niente;
            }
            if (Finita == null) Finita = ora;
            if (ora - Finita >= Calma) { Scade = ora + Conto; return Fai.avvisa; }
            return Fai.niente;
        }
        /// Resta segnato se il Semaforo si riavvia, ma non oltre un giorno.
        public static void Carica() { var v = Pref.S("stopDopo").Split('|'); if (v.Length == 2 && double.TryParse(v[1], out var t) && Nucleo.Ora - t < 86400) Io.Sid = v[0]; }
        public static void Segna(string id) { Io = new Riposo { Sid = id ?? "" }; Pref.Metti("stopDopo", string.IsNullOrEmpty(id) ? "" : id + "|" + (long)Nucleo.Ora); if (string.IsNullOrEmpty(id)) Avviso.Togli("Stop tra un minuto"); }
        /// La sessione a cui si può legare lo stop.
        public static Ses Scelta { get { var v = Dati.Vive.Where(s => s.Stato != "finito" && s.Stato != "errore" && s.Stato != "crediti").ToList(); return v.FirstOrDefault(s => s.Id == AppClaude.Corrente) ?? v.FirstOrDefault(s => s.Stato == "lavorando") ?? v.FirstOrDefault(); } }
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f); static bool sveglio;
        /// Da chiamare sempre dallo stesso filo: Windows lega la richiesta al filo che la fa.
        public static void Controlla(double ora)
        {
            bool lavora = Dati.Sessioni.Any(s => s.Stato == "lavorando") || Dati.Lavori.Count > 0, si = lavora && (!Dati.Batt.Ce || Dati.Batt.Attaccata);
            if (si != sveglio) { sveglio = si; SetThreadExecutionState(si ? 0x80000001u : 0x80000000u); }      // finché Claude lavora, con l'alimentatore, il PC non si addormenta
            if (!Io.Acceso) return; var sid = Io.Sid; var mia = Dati.Sessioni.FirstOrDefault(s => s.Id == sid); var st = mia?.Stato ?? "fermo";
            switch (Io.Giro(st == "finito" || st == "errore" || st == "fermo", Dati.Lavori.Count > 0 || Dati.Sessioni.Any(s => s.Id != sid && s.Stato == "lavorando"), ora))
            {
                case Fai.avvisa: Avviso.Mostra("Stop tra un minuto", "Ho finito “" + (mia?.Titolo ?? "la sessione") + "”: metto il PC in stop.", "luna", null, ("Annulla lo stop", () => Segna(null)), 75); break;
                case Fai.annulla: Avviso.Togli("Stop tra un minuto"); break;
                case Fai.lascia: Segna(null); break;
                case Fai.dormi: Segna(null); System.Windows.Forms.Application.SetSuspendState(System.Windows.Forms.PowerState.Suspend, false, false); break;
            }
        }
    }

    static class Suoni
    {
        static readonly Dictionary<string, string[]> file = new Dictionary<string, string[]> {
            ["finito"] = new[] { "Windows Notify Calendar.wav", "chimes.wav" }, ["giallo"] = new[] { "Windows Notify Messaging.wav", "notify.wav" }, ["rosso"] = new[] { "Windows Notify System Generic.wav", "Windows Exclamation.wav" },
            ["errore"] = new[] { "Windows Critical Stop.wav", "chord.wav" }, ["punto"] = new[] { "Speech On.wav", "ding.wav" } };
        public static string Trova(string nome) { var c = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media"); return file.TryGetValue(nome, out var v) ? v.Select(f => Path.Combine(c, f)).FirstOrDefault(File.Exists) : null; }
        public static void Suona(string nome) { if (!Pref.B("suoni", true)) return; var f = Trova(nome); try { if (f != null) new SoundPlayer(f).Play(); else SystemSounds.Asterisk.Play(); } catch { } }
    }

    /// Avviso in basso a destra, uno sopra l'altro. Se non sei al PC resta finché non torni.
    class Avviso : Window
    {
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        static readonly List<Avviso> aperti = new List<Avviso>(); readonly DispatcherTimer t = new DispatcherTimer();
        public static FrameworkElement Disegna(string titolo, string testo, string icona, Action clic, (string t, Action a)? tasto, Action chiudi)
        {
            var x = G.Simbolo("\uE8BB", 9, G.Tenue); var chi = new Border { Width = 22, Height = 22, Background = Brushes.Transparent, Child = x, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Right }; x.VerticalAlignment = VerticalAlignment.Center; G.Clic(chi, chiudi);
            var scritte = G.Pila(3, G.T(titolo, 13, null, FontWeights.SemiBold, true), testo == "" ? null : G.T(testo, 12, G.Tenue, null, true), tasto is var (nome, fai) ? G.Tasto(nome.StartsWith("Annulla") ? "\uE711" : "\uE73E", nome, () => { chiudi(); fai(); }).M(0, 7) : null); scritte.Width = 250;
            var ic = new Grid { Width = 34, Height = 34, VerticalAlignment = VerticalAlignment.Top, Children = { G.IcS(icona, 26) } };
            var b = new Border { Width = 350, CornerRadius = new CornerRadius(14), Background = G.P("#262627"), BorderBrush = G.P("#FFFFFF", 0.14), BorderThickness = new Thickness(1), Padding = new Thickness(14), Child = new Grid { Children = { G.Riga(12, ic, scritte), chi } } };
            if (clic != null) G.Clic(ic, () => { chiudi(); clic(); }); if (clic != null) G.Clic(scritte, () => { chiudi(); clic(); }); return b;
        }
        public static void Mostra(string titolo, string testo, string icona, string suono = null, (string, Action)? tasto = null, double secondi = 9, Action clic = null)
        { if (suono != null) Suoni.Suona(suono); if (tasto == null && !Pref.B("avvisi", true)) return; if (aperti.Count > 3) aperti[0].Close(); new Avviso(titolo, testo, icona, tasto, secondi, clic).Show(); }
        public static void Togli(string titolo) { foreach (var a in aperti.Where(a => a.Title == titolo).ToList()) a.Close(); }
        Avviso(string titolo, string testo, string icona, (string, Action)? tasto, double secondi, Action clic)
        {
            Title = titolo; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; UseLayoutRounding = true;
            Content = Disegna(titolo, testo, icona, clic, tasto, Close); Left = -4000; aperti.Add(this);
            SourceInitialized += (s, e) => { var h = new WindowInteropHelper(this).Handle; SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x80 | 0x08000000); };
            SizeChanged += (s, e) => InFila(); Closed += (s, e) => { t.Stop(); aperti.Remove(this); InFila(); };
            t.Interval = TimeSpan.FromSeconds(secondi); t.Tick += (s, e) => { if (IsMouseOver) t.Interval = TimeSpan.FromSeconds(3); else if (Schermo.Fermo() > secondi + 20 && tasto == null) t.Interval = TimeSpan.FromSeconds(10); else Close(); }; t.Start();
        }
        static void InFila() { var a = SystemParameters.WorkArea; double y = a.Bottom - 12; foreach (var w in aperti) { y -= w.ActualHeight; w.Left = a.Right - w.ActualWidth - 12; w.Top = y; y -= 8; } }
    }
}
