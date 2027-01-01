// Avvio, menu, avvisi e giro di controllo.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;
using WF = System.Windows.Forms;

namespace Semaforo
{
    static class Programma
    {
        public const string Versione = "1.0.1";
        public static string Exe => Assembly.GetExecutingAssembly().Location;
        /// Il posto fisso del programma: lì lo trovano Claude Code e l'avvio automatico.
        public static string Casa = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Semaforo", "Semaforo.exe");

        [STAThread]
        static int Main(string[] a)
        {
            // il ricevitore parte a ogni azione di Claude: qui non si carica niente della grafica
            if (a.Length > 0 && a[0] == "--hook" || a.Length == 0 && Console.IsInputRedirected && Environment.GetEnvironmentVariable("CLAUDE_PROJECT_DIR") != null) return Ricevitore.DaIngresso();
            if (a.Length > 0 && a[0] == "--collega") { Ricevitore.Collega(Exe, true); return 0; }
            if (a.Length > 0 && a[0] == "--scollega") { Ricevitore.Collega(Exe, false); return 0; }
            if (a.Length > 0 && a[0] == "--installa") { Sistema(); return 0; }
            if (a.Length > 1 && a[0] == "--prova") return Prove.Fai(a[1]);
            if (a.Length > 1 && a[0] == "--foto") return Prove.Foto(a[1]);
            if (a.Length == 0 && Aggiorna()) return 0;
            return Avvia(a.Length > 0 && a[0] == "--aggiornato");
        }

        /// Aperto un Semaforo.exe più nuovo di quello installato: chiude il vecchio, prende il suo posto e riparte da lì. Collegamento e preferenze restano.
        static bool Aggiorna()
        {
            try
            {
                if (string.Equals(Path.GetFullPath(Exe), Path.GetFullPath(Casa), StringComparison.OrdinalIgnoreCase) || !File.Exists(Casa) || Numero(Casa) >= Numero(Exe)) return false;
            }
            catch { return false; }
            bool fatto = false;
            try
            {
                foreach (var p in Process.GetProcessesByName("Semaforo")) using (p)
                    // i segnali di Claude durano un attimo: quelli si lasciano finire
                    try { if (string.Equals(p.MainModule.FileName, Casa, StringComparison.OrdinalIgnoreCase) && (DateTime.Now - p.StartTime).TotalSeconds > 2) { p.Kill(); p.WaitForExit(5000); } } catch { }
                for (int i = 0; !fatto; i++) try { File.Copy(Exe, Casa, true); fatto = true; } catch (IOException) when (i < 15) { Thread.Sleep(200); }
            }
            catch (Exception e) { Annota(e); }
            Process.Start(new ProcessStartInfo(Casa, fatto ? "--aggiornato" : "") { UseShellExecute = false });
            return true;
        }
        static Version Numero(string f) { var v = FileVersionInfo.GetVersionInfo(f); return new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart, v.FilePrivatePart); }

        static readonly Dictionary<Tipo, Riquadro> riquadri = new Dictionary<Tipo, Riquadro>(); static Striscia striscia; static WF.NotifyIcon icona; static System.Windows.Application app;
        static DispatcherTimer orologio; static bool inGiro, svelto; static int n; static readonly Dictionary<string, string> prima = new Dictionary<string, string>(); static readonly HashSet<string> detti = new HashSet<string>(); static bool primo = true;

        [MethodImpl(MethodImplOptions.NoInlining)]
        static int Avvia(bool aggiornato)
        {
            using (var solo = new Mutex(true, "Local\\SemaforoClaude-app", out var mio))
            {
                if (!mio) return 0;
                Directory.CreateDirectory(Nucleo.Sessioni); Directory.CreateDirectory(Nucleo.Lavori); Dati.LeggiStorico(); foreach (var f in Dati.Storico) detti.Add("st" + f.Id); Riposo.Carica();
                WF.Application.EnableVisualStyles(); app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
                app.DispatcherUnhandledException += (s, e) => { Annota(e.Exception); e.Handled = true; };
                Contenuto.Fai = Fai; striscia = new Striscia();
                icona = new WF.NotifyIcon { Text = "Semaforo", Icon = Icona("fermo"), Visible = true }; icona.MouseUp += (s, e) => { if (e.Button == WF.MouseButtons.Right) MostraMenu(null); else if (e.Button == WF.MouseButtons.Left) Fai("apri"); };
                orologio = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; orologio.Tick += (s, e) => Giro(); orologio.Start();
                // un segnale di Claude si vede subito, senza aspettare il giro
                using (var g = new FileSystemWatcher(Nucleo.Sessioni, "*.json") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName, EnableRaisingEvents = true })
                {
                    FileSystemEventHandler su = (s, e) => { if (svelto) return; svelto = true; app.Dispatcher.BeginInvoke(new Action(async () => { await Task.Delay(120); svelto = false; Giro(true); })); }; g.Changed += su; g.Created += su; g.Renamed += (s, e) => su(s, e);
                    SystemEvents.DisplaySettingsChanged += (s, e) => app.Dispatcher.BeginInvoke(new Action(Disponi));
                    // dentro il ciclo delle finestre: prima, dopo la lettura si tornerebbe su un filo sbagliato
                    app.Startup += (s, e) => { Giro(); if (!Ricevitore.Collegato(Exe) && !Ricevitore.Collegato(Casa)) ProponiCollegamento(); else if (aggiornato) Avviso.Mostra("Semaforo aggiornato", "Adesso è la versione " + Versione + ".", "link"); }; app.Run();
                }
                icona.Visible = false; icona.Dispose(); return 0;
            }
        }
        public static void Annota(Exception e) { try { File.AppendAllText(Path.Combine(Nucleo.Casa, "errori.txt"), DateTime.Now.ToString("s") + " " + e + "\r\n"); } catch { } }

        /// Le letture stanno su un altro filo; qui si ridisegna solo quello che è cambiato.
        static async void Giro(bool segnale = false)
        {
            if (inGiro) return; inGiro = true;
            try
            {
                n++; bool vivo = Dati.Vive.Count > 0 || Dati.Lavori.Count > 0;
                if (!segnale && !vivo && !primo && n % 2 == 1) return;      // niente in corso: metà delle letture
                bool pc = !segnale && (n % 2 == 0 || primo); await Task.Run(() => { Dati.Tutto(pc); Visto.Controlla(Dati.Ora); });
                if (primo) Disponi(); Avvisa(); Riposo.Controlla(Dati.Ora); foreach (var r in riquadri.Values) r.Aggiorna(); striscia.Aggiorna(); Vassoio(); primo = false;
            }
            catch (Exception e) { Annota(e); }
            finally { inGiro = false; }
        }

        // MARK: avvisi e suoni
        static void Avvisa()
        {
            double ora = Dati.Ora;
            foreach (var s in Dati.Sessioni)
            {
                prima.TryGetValue(s.Id, out var p); prima[s.Id] = s.Stato; if (primo || p == null || p == s.Stato) continue; var id = s.Id;
                switch (s.Stato)
                {
                    case "finito": if (p == "lavorando") Avviso.Mostra("Ho finito", s.Titolo, "stelle", "finito", clic: () => ApriChat(id)); break;
                    case "giallo": Avviso.Mostra("Mi serve una risposta", (s.Titolo + "\n" + s.Motivo).Trim(), "terminale", "giallo", clic: () => ApriChat(id)); break;
                    case "rosso": Avviso.Mostra("Mi serve il PC", (s.Titolo + "\n" + s.Motivo).Trim(), "cursore", "rosso", clic: () => ApriChat(id)); break;
                    case "errore": case "crediti": Avviso.Mostra(s.Stato == "crediti" ? "Crediti finiti" : "Mi sono fermato per un errore", (s.Titolo + "\n" + s.Motivo).Trim(), "terminale", "errore", clic: () => ApriChat(id)); break;
                }
            }
            foreach (var s in Dati.Sessioni.Where(s => s.PuntoFile != "" && s.PuntoChiesto != null))
                try { if (File.Exists(s.PuntoFile) && Nucleo.Secondi(File.GetLastWriteTimeUtc(s.PuntoFile)) >= s.PuntoChiesto && detti.Add("punto" + s.Id + s.PuntoChiesto) && !primo) Avviso.Mostra("Punto salvato", "Il contesto di “" + s.Titolo + "” è quasi finito: Claude ha salvato dov'era arrivato e continua.", "contesto", "punto"); } catch { }
            foreach (var o in Dati.Lavori.Where(o => Dati.Ferma(o, ora))) if (detti.Add("ferma" + o.Id)) { var id = o.Sessione; Avviso.Mostra("Un'operazione sembra ferma", o.T + ": non dà segni da più di 5 minuti.", "eye.fill", "errore", clic: () => ApriChat(id)); }
            foreach (var f in Dati.Storico.Where(f => detti.Add("st" + f.Id))) if (f.Esito == "errore") { var id = f.Sessione; Avviso.Mostra("Finita con un errore", f.Titolo + "\n" + Dati.Spiega(f).cosa, "terminale", "errore", clic: () => ApriChat(id)); }
        }

        // MARK: azioni
        static bool Apri(string u) { try { Process.Start(new ProcessStartInfo(u) { UseShellExecute = true }); return true; } catch { return false; } }
        static bool ConApp { get { try { using (var k = Registry.ClassesRoot.OpenSubKey("claude")) return k != null; } catch { return false; } } }
        static void SenzaApp(string t) => Avviso.Mostra(t, "L'app Claude per Windows non è installata: la chat è nel Terminale dove usi Claude Code.", "terminale");
        public static void ApriChat(string id)
        {
            var s = Dati.Sessioni.FirstOrDefault(x => x.Id == id); if (s != null && (s.Stato == "finito" || s.Stato == "errore")) Visto.Segna(s.Id, s.Ts);
            if (id != null && AppClaude.Chat.TryGetValue(id, out var c) && c.Locale != "") Apri("claude://code/continue?session=" + Uri.EscapeDataString(c.Locale)); else if (ConApp) Apri("claude://"); else SenzaApp("Apri il Terminale"); Giro(true);
        }
        public static void Fai(string cosa)
        {
            if (cosa == "apri" || cosa == "claude") ApriChat(Dati.Corrente?.Id); else if (cosa.StartsWith("chat:")) ApriChat(cosa.Substring(5)); else if (cosa == "storico") FinestraStorico.Apri();
            else if (!ConApp) SenzaApp("Nuova chat"); else Apri("claude://code/new" + (cosa == "skill" ? "?q=" + Uri.EscapeDataString("Voglio creare una skill per un lavoro che ripeto spesso. Chiedimi cosa deve fare, poi scrivila tu. ") : ""));
        }

        // MARK: collegamento e avvio automatico
        static void ProponiCollegamento() => Avviso.Mostra("Collega il Semaforo a Claude Code", "Aggiunge il Semaforo alle impostazioni di Claude Code, così sa quando Claude lavora o ti aspetta. Prima ne salva una copia.", "link", null, ("Collega", Installa), 120);
        /// Si copia nel suo posto fisso, si collega e riparte da lì.
        static bool Sistema()
        {
            var qui = Exe; bool sposta = !string.Equals(Path.GetFullPath(qui), Path.GetFullPath(Casa), StringComparison.OrdinalIgnoreCase);
                if (sposta) { Directory.CreateDirectory(Path.GetDirectoryName(Casa)); File.Copy(qui, Casa, true); if (File.Exists(qui + ".config")) File.Copy(qui + ".config", Casa + ".config", true); }
                Ricevitore.Collega(Casa, true); if (Automatico) Automatico = true;      // se partiva da solo, adesso parte da lì
                if (sposta) Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & start \"\" \"" + Casa + "\"") { CreateNoWindow = true, UseShellExecute = false });
                return sposta;
        }
        static void Installa()
        {
            try { if (Sistema()) Esci(); else Avviso.Mostra("Collegato", "Le chat aperte adesso si vedono dopo averle riavviate; quelle nuove subito.", "link"); }
            catch (Exception e) { Annota(e); Avviso.Mostra("Non riesco a collegarmi", e.Message, "link", "errore"); }
        }
        const string Avvio = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public static bool Automatico
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(Avvio)) return k?.GetValue("Semaforo") != null; }
            set { using (var k = Registry.CurrentUser.CreateSubKey(Avvio)) if (value) k.SetValue("Semaforo", "\"" + (File.Exists(Casa) ? Casa : Exe) + "\""); else k.DeleteValue("Semaforo", false); }
        }
        static void Esci() { icona.Visible = false; app.Shutdown(); }

        // MARK: riquadri
        static readonly Dictionary<Tipo, string> diSerie = new Dictionary<Tipo, string> { [Tipo.claude] = "grande", [Tipo.sessioni] = "no", [Tipo.storico] = "no", [Tipo.risorse] = "media", [Tipo.rete] = "media", [Tipo.batteria] = "piccola" };
        static bool CEra(Tipo t) => t != Tipo.batteria || Dati.Batt.Ce;      // un PC fisso non ha il riquadro della batteria
        static Misura? Scelta(Tipo t) => CEra(t) && Enum.TryParse<Misura>(Pref.S("riquadro." + t, diSerie[t]), out var m) ? m : (Misura?)null;
        /// Crea, toglie e mette al loro posto i riquadri. Quelli mai spostati si impilano dall'alto a destra.
        public static void Disponi()
        {
            var a = System.Windows.SystemParameters.WorkArea; double x = a.Right - 12, y = a.Top + 12, colonna = 0; double vx = System.Windows.SystemParameters.VirtualScreenLeft, vy = System.Windows.SystemParameters.VirtualScreenTop, vw = System.Windows.SystemParameters.VirtualScreenWidth, vh = System.Windows.SystemParameters.VirtualScreenHeight;
            foreach (Tipo t in Enum.GetValues(typeof(Tipo)))
            {
                var m = Scelta(t); if (m == null) { if (riquadri.TryGetValue(t, out var via)) { via.Close(); riquadri.Remove(t); } continue; }
                if (!riquadri.TryGetValue(t, out var r)) riquadri[t] = r = new Riquadro(t, m.Value); else if (r.Misura != m) r.Imposta(m.Value);
                var p = Pref.S("pos." + t).Split(','); double px = 0, py = 0; bool sua = p.Length == 2 && double.TryParse(p[0], out px) && double.TryParse(p[1], out py) && px > vx - r.Width + 40 && px < vx + vw - 40 && py > vy - 20 && py < vy + vh - 40;
                if (!sua) { if (y + r.Height > a.Bottom - 12 && colonna > 0) { x -= colonna + 12; y = a.Top + 12; colonna = 0; } px = x - r.Width; py = y; y += r.Height + 12; colonna = Math.Max(colonna, r.Width); }
                r.Left = px; r.Top = py; if (!r.IsVisible) r.Show(); r.Aggiorna(); r.Basso();
            }
        }

        // MARK: menu
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        static WF.ContextMenuStrip menu;
        static WF.ToolStripMenuItem Voce(WF.ToolStripItemCollection m, string t, Action a, bool? spunta = null, bool viva = true) { var v = new WF.ToolStripMenuItem(t.Replace("&", "&&")) { Checked = spunta == true, Enabled = viva }; if (a != null) v.Click += (s, e) => app.Dispatcher.BeginInvoke(a); m.Add(v); return v; }
        public static void MostraMenu(Tipo? di)
        {
            menu?.Dispose(); menu = CreaMenu(di); menu.Show(WF.Cursor.Position); SetForegroundWindow(menu.Handle);
        }
        public static WF.ContextMenuStrip CreaMenu(Tipo? di)
        {
            var m = new WF.ContextMenuStrip(); var v = m.Items; void Riga() { if (v.Count > 0 && !(v[v.Count - 1] is WF.ToolStripSeparator)) v.Add(new WF.ToolStripSeparator()); }
            void Metti(string k, bool si) { Pref.Metti(k, si); Giro(true); }
            if (di is Tipo t)
            {
                foreach (var (q, nome) in new[] { ("piccola", "Piccola"), ("media", "Media"), ("grande", "Grande") }) Voce(v, nome, () => { Pref.Metti("riquadro." + t, q); Disponi(); }, Scelta(t)?.ToString() == q);
                Voce(v, "Togli questo riquadro", () => { Pref.Metti("riquadro." + t, "no"); Disponi(); }); Riga();
            }
            foreach (var s in Dati.Vive.Take(6)) { var id = s.Id; Voce(v, s.Titolo.Corto(44) + "  ·  " + Contenuto.Frase(s), () => ApriChat(id)); }
            foreach (var o in Dati.Lavori.Take(4)) { var id = o.Sessione; Voce(v, o.Nome.Corto(44) + (o.Conta != "" && o.Monitora == "" ? "  ·  " + o.Conta : o.F != null ? "  ·  " + (int)(o.F * 100) + "%" : ""), () => ApriChat(id)); }
            if (Dati.Vive.Count + Dati.Lavori.Count == 0) Voce(v, "Niente in corso", null, null, false); Riga();
            var scelta = Riposo.Scelta; if (Riposo.Io.Acceso || scelta != null) { Voce(v, "Metti in stop il PC a fine sessione", () => { Riposo.Segna(Riposo.Io.Acceso ? null : scelta?.Id); Giro(true); }, Riposo.Io.Acceso).ToolTipText = "Vale solo per la sessione in corso, poi si spegne da solo. Aspetta anche gli altri lavori e un minuto prima ti avvisa."; Riga(); }
            Voce(v, "Nuova chat", () => Fai("nuova")); Voce(v, "Storico delle operazioni…", FinestraStorico.Apri); Riga();
            var r = Voce(v, "Riquadri", null); foreach (Tipo x in Enum.GetValues(typeof(Tipo))) { if (!CEra(x)) continue; var y = x; Voce(r.DropDownItems, Contenuto.Nomi[x], () => { Pref.Metti("riquadro." + y, Scelta(y) == null ? (diSerie[y] == "no" ? "media" : diSerie[y]) : "no"); Disponi(); }, Scelta(x) != null); }
            r.DropDownItems.Add(new WF.ToolStripSeparator()); Voce(r.DropDownItems, "Blocca la posizione", () => Metti("bloccati", !Pref.B("bloccati")), Pref.B("bloccati")); Voce(r.DropDownItems, "Rimetti in ordine", () => { foreach (Tipo x in Enum.GetValues(typeof(Tipo))) Pref.Metti("pos." + x, ""); Disponi(); });
            var i = Voce(v, "Impostazioni", null).DropDownItems; Voce(i, "Semaforo nella barra delle applicazioni", () => Metti("striscia", !Pref.B("striscia", true)), Pref.B("striscia", true)); Voce(i, "Suoni", () => Metti("suoni", !Pref.B("suoni", true)), Pref.B("suoni", true)); Voce(i, "Avvisi", () => Metti("avvisi", !Pref.B("avvisi", true)), Pref.B("avvisi", true));
            bool punto = !File.Exists(Ricevitore.SenzaPunto); Voce(i, "Salva il punto quando il contesto finisce", () => { if (punto) File.WriteAllText(Ricevitore.SenzaPunto, ""); else File.Delete(Ricevitore.SenzaPunto); }, punto);
            Voce(i, "Apri all'accensione del PC", () => Automatico = !Automatico, Automatico); bool col = Ricevitore.Collegato(Exe) || Ricevitore.Collegato(Casa); Voce(i, "Collegato a Claude Code", () => { if (col) { Ricevitore.Collega(Casa, false); Avviso.Mostra("Scollegato", "Ho tolto il Semaforo dalle impostazioni di Claude Code.", "link"); } else Installa(); }, col);
            Riga(); Voce(v, "Semaforo " + Versione, null, null, false); Voce(v, "Chiudi", Esci); return m;
        }

        // MARK: icona accanto all'orologio
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h); static string statoIcona = "fermo";
        static void Vassoio() { var s = Dati.Corrente; var st = s?.Stato ?? (Dati.Lavori.Count > 0 ? "operazione" : "fermo"); icona.Text = (s == null ? "Semaforo" : Contenuto.Frase(s) + " · " + s.Titolo).Corto(60); if (st == statoIcona) return; statoIcona = st; var v = icona.Icon; icona.Icon = Icona(st); if (v != null) { DestroyIcon(v.Handle); v.Dispose(); } }
        public static Bitmap Disegno(string stato, int L = 32)
        {
            var b = new Bitmap(L, L); var (_, k) = G.LuceDi(stato); float u = L / 32f; var acceso = stato == "lavorando" ? Color.White : k == 0 ? Color.FromArgb(255, 59, 48) : k == 1 ? Color.FromArgb(255, 204, 0) : stato == "operazione" ? Color.FromArgb(36, 115, 255) : Color.FromArgb(51, 214, 89);
            using (var g = Graphics.FromImage(b)) using (var p = new System.Drawing.Drawing2D.GraphicsPath())
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; float x = 8.5f * u, w = 15 * u, r = 8 * u; p.AddArc(x, 0.5f * u, r, r, 180, 90); p.AddArc(x + w - r, 0.5f * u, r, r, 270, 90); p.AddArc(x + w - r, 31.5f * u - r, r, r, 0, 90); p.AddArc(x, 31.5f * u - r, r, r, 90, 90); p.CloseFigure();
                using (var f = new SolidBrush(Color.FromArgb(20, 20, 21))) g.FillPath(f, p); using (var q = new Pen(Color.FromArgb(150, 150, 152), 1.6f * u)) g.DrawPath(q, p);
                for (int i = 0; i < 3; i++) using (var f = new SolidBrush(i == k ? acceso : new[] { Color.FromArgb(90, 36, 36), Color.FromArgb(86, 72, 28), Color.FromArgb(38, 78, 46) }[i])) g.FillEllipse(f, 12 * u, (3.6f + i * 8.7f) * u, 8 * u, 8 * u);
            }
            return b;
        }
        static Icon Icona(string stato) { using (var b = Disegno(stato)) return Icon.FromHandle(b.GetHicon()); }
    }
}
