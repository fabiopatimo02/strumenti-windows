// Preferenze, app Claude (titoli, impegno, chat aperta), schermo e "l'hai già visto".
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Semaforo
{
    using Mappa = Dictionary<string, object>;

    static class Pref
    {
        static string F => Path.Combine(Nucleo.Casa, "preferenze.json"); static Mappa m; static readonly object chiave = new object();
        static Mappa Mia { get { lock (chiave) return m ?? (m = Nucleo.LeggiFile(F) ?? new Mappa()); } }
        public static string S(string k, string altrimenti = "") { lock (chiave) return Mia.TryGetValue(k, out var v) && v is string s ? s : altrimenti; }
        public static bool B(string k, bool altrimenti = false) { var s = S(k); return s == "" ? altrimenti : s == "si"; }
        public static void Metti(string k, string v) { lock (chiave) { if (v == null) Mia.Remove(k); else Mia[k] = v; try { Nucleo.Salva(F, Ricevitore.Bello(Nucleo.Scrivi(Mia))); } catch { } } }
        public static void Metti(string k, bool v) => Metti(k, v ? "si" : "no");
    }

    static class Schermo
    {
        [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Rr, B; }
        [StructLayout(LayoutKind.Sequential)] struct Mon { public int Lung; public R Tutto, Lavoro; public uint F; }
        [StructLayout(LayoutKind.Sequential)] struct Ing { public uint Lung, Quando; }
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref Mon i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Ing i);

        public static string Classe(IntPtr h) { var s = new StringBuilder(200); GetClassName(h, s, 200); return s.ToString(); }
        /// Un gioco, un video o una presentazione che copre tutto il monitor. La scrivania copre tutto anche lei, ma non conta.
        public static bool TuttoSchermo(IntPtr h)
        {
            if (h == IntPtr.Zero || new[] { "Progman", "WorkerW", "Shell_TrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow" }.Contains(Classe(h))) return false;
            var m = new Mon { Lung = Marshal.SizeOf(typeof(Mon)) }; if (!GetWindowRect(h, out var r) || !GetMonitorInfo(MonitorFromWindow(h, 2), ref m)) return false;
            return r.L <= m.Tutto.L && r.T <= m.Tutto.T && r.Rr >= m.Tutto.Rr && r.B >= m.Tutto.B;
        }
        public static string Davanti() { try { GetWindowThreadProcessId(GetForegroundWindow(), out var pid); using (var p = Process.GetProcessById((int)pid)) return p.ProcessName.ToLowerInvariant(); } catch { return ""; } }
        /// Secondi dall'ultimo tasto o movimento del mouse.
        public static double Fermo() { var i = new Ing { Lung = (uint)Marshal.SizeOf(typeof(Ing)) }; return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.Quando) / 1000.0 : 0; }
    }

    /// Quello che scrive l'app Claude per Windows sulle sue chat. Se l'app non c'è (Claude Code nel Terminale) resta tutto vuoto.
    static class AppClaude
    {
        public class Voce { public string Locale = "", Titolo = "", Impegno = ""; public bool Ultra, Remoto; public double Vista; }
        public static Dictionary<string, Voce> Chat = new Dictionary<string, Voce>(); public static string Corrente = "";
        public static Func<IEnumerable<string>> Cartelle = () =>
        {
            var v = new List<string> { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Claude") };
            try { v.AddRange(Directory.GetDirectories(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages"), "*Claude*").Select(p => Path.Combine(p, "LocalCache", "Roaming", "Claude"))); } catch { }
            return v.Select(p => Path.Combine(p, "claude-code-sessions")).Where(Directory.Exists);
        };
        static readonly Dictionary<string, (DateTime, string, Voce)> lette = new Dictionary<string, (DateTime, string, Voce)>(); static double ultima;
        public static void Leggi(bool subito = false)
        {
            if (!subito && Nucleo.Ora - ultima < 4) return; ultima = Nucleo.Ora; var tutte = new Dictionary<string, Voce>(); string corrente = ""; double vista = 0;
            try
            {
                foreach (var c in Cartelle()) foreach (var f in Directory.EnumerateFiles(c, "local_*.json", SearchOption.AllDirectories))
                    {
                        var q = File.GetLastWriteTimeUtc(f);
                        if (!lette.TryGetValue(f, out var x) || x.Item1 != q)
                        {
                            var o = Nucleo.LeggiFile(f); if (o == null) continue;
                            lette[f] = x = (q, o.B("isArchived") ? "" : o.S("cliSessionId"), new Voce { Locale = Path.GetFileNameWithoutExtension(f), Titolo = o.S("title"), Impegno = o.S("effort"), Ultra = o.B("ultracode"), Remoto = o.B("remoteControlUserEnabled"), Vista = (o.N("lastFocusedAt") ?? 0) / 1000 });
                        }
                        if (x.Item2 == "") continue; tutte[x.Item2] = x.Item3; if (x.Item3.Vista > vista) { vista = x.Item3.Vista; corrente = x.Item2; }
                    }
            }
            catch { }
            Chat = tutte; Corrente = corrente;
        }
    }

    /// Una chat finita resta verde finché non l'hai guardata: davanti c'è Claude con quella chat (o il Terminale) e hai toccato mouse o tastiera dopo la fine.
    static class Visto
    {
        static string F => Path.Combine(Nucleo.Casa, "visti.json"); static Dictionary<string, double> v;
        static readonly string[] terminali = { "windowsterminal", "cmd", "powershell", "pwsh", "conhost", "mintty", "alacritty", "wezterm-gui", "code", "cursor", "idea64", "pycharm64", "webstorm64" };
        static Dictionary<string, double> Tutti { get { if (v == null) { var n = new Dictionary<string, double>(); foreach (var x in Nucleo.LeggiFile(F) ?? new Mappa()) try { n[x.Key] = Convert.ToDouble(x.Value); } catch { } v = n; } return v; } }
        /// Un millesimo di tolleranza: scrivendo e rileggendo l'orario si perde qualche cifra.
        public static bool Di(string id, double ts) => Tutti.TryGetValue(id, out var t) && t >= ts - 0.001;
        public static void Segna(string id, double ts) { var n = Tutti.Where(x => Nucleo.Ora - x.Value < 7 * 86400).ToDictionary(x => x.Key, x => x.Value); n[id] = ts; v = n; try { Nucleo.Salva(F, Nucleo.Scrivi(n)); } catch { } }
        public static bool Guardata(Ses s, string davanti, double fermo, double ora) => fermo < ora - s.Ts && (s.NellApp ? davanti == "claude" && AppClaude.Corrente == s.Id : terminali.Contains(davanti));
        public static void Controlla(double ora)
        {
            var q = Dati.Sessioni.Where(s => s.Stato == "finito" || s.Stato == "errore").ToList(); if (q.Count == 0) return;
            string d = Schermo.Davanti(); double f = Schermo.Fermo(); foreach (var s in q) if (Guardata(s, d, f, ora)) Segna(s.Id, s.Ts);
        }
    }
}
