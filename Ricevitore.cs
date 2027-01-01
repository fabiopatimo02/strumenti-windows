// Riceve i segnali di Claude Code (gli "hook") e aggiorna lo stato della chat. Parte e finisce in un attimo.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Semaforo
{
    using Mappa = Dictionary<string, object>;

    static class Ricevitore
    {
        public static readonly string[] Eventi = { "UserPromptSubmit", "PreToolUse", "PostToolUse", "PostToolUseFailure", "PermissionRequest", "PermissionDenied",
                                                   "Notification", "Stop", "StopFailure", "Interrupt", "SessionStart", "SessionEnd" };

        public static int DaIngresso()
        {
            try
            {
                using (var r = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false)))
                {
                    var ev = Nucleo.Leggi(r.ReadToEnd()); if (ev != null) Segna(ev, Nucleo.Ora);
                    if (DaDire != "")
                    {
                        var b = new UTF8Encoding(false).GetBytes(Nucleo.Scrivi(new Mappa { ["hookSpecificOutput"] = new Mappa { ["hookEventName"] = ev.S("hook_event_name"), ["additionalContext"] = DaDire } }));
                        using (var u = Console.OpenStandardOutput()) u.Write(b, 0, b.Length);
                    }
                }
            }
            catch { }        // un errore qui non deve mai fermare Claude
            return 0;
        }

        /// Quello che il ricevitore aggiunge al discorso di Claude (salvare il punto, rileggerlo).
        public static string DaDire = "";
        static bool Uno(string e, params string[] v) => v.Contains(e);

        public static void Segna(Mappa ev, double ora)
        {
            string evento = ev.S("hook_event_name"), sid = ev.S("session_id"), strumento = ev.S("tool_name"), id = ev.S("tool_use_id");
            if (!Regex.IsMatch(sid, "^[A-Za-z0-9_-]{1,80}$")) return;
            var input = ev.M("tool_input") ?? new Mappa();
            var file = Path.Combine(Nucleo.Sessioni, sid + ".json");
            using (var lucchetto = new Mutex(false, "Local\\SemaforoClaude-" + sid))
            {
                bool mio = false;
                try { mio = lucchetto.WaitOne(3000); } catch (AbandonedMutexException) { mio = true; }
                try { Applica(ev, evento, sid, strumento, id, input, file, ora); }
                finally { if (mio) lucchetto.ReleaseMutex(); }
            }
        }

        static void Applica(Mappa ev, string evento, string sid, string strumento, string id, Mappa input, string file, double ora)
        {
            if (evento == "SessionEnd") { try { File.Delete(file); } catch { } return; }
            var st = Nucleo.LeggiFile(file) ?? new Mappa();
            bool nuova = st.Count == 0; DaDire = "";
            if (evento == "SessionStart" && ev.S("source") == "compact" && !nuova) { DopoCompattazione(st, sid); st["ts"] = ora; Nucleo.Salva(file, Nucleo.Scrivi(st)); return; }
            var liv = ev.M("effort").S("level"); if (liv == "") liv = ev.S("effort"); if (liv != "") st["impegno"] = liv;
            string bas = st.S("base") == "" ? "fermo" : st.S("base"), attesa = st.S("attesa"), idAttesa = st.S("id_attesa"), motivo = st.S("motivo"), titolo = st.S("titolo"), prima = bas;
            void Metti(string c, string i, string p) { attesa = c; idAttesa = i; motivo = p; }
            void Togli() { attesa = ""; idAttesa = ""; motivo = ""; }

            // Nuovo giro di lavoro, o ripresa dopo molto silenzio: riparte il tempo e si toglie la vecchia lista dei passi.
            if (Uno(evento, "UserPromptSubmit", "PreToolUse", "PostToolUse", "PostToolUseFailure", "PermissionDenied") && (prima != "lavorando" || ora - (st.N("ts") ?? 0) > 900))
            { st["inizio_turno"] = ora; st.Remove("passi"); }
            if (Uno(evento, "UserPromptSubmit", "PreToolUse", "PostToolUse")) st.Remove("stop_crediti");
            if (Uno(evento, "UserPromptSubmit", "Stop", "StopFailure", "Interrupt")) { st.Remove("cerca"); st.Remove("cercato"); }
            else if (strumento != "") Icone(st, evento, strumento, id, input, ora);

            switch (evento)
            {
                case "UserPromptSubmit":
                    bas = "lavorando"; Togli();
                    var p = ev.S("prompt").Trim();
                    // Gli avvisi automatici (<task-notification>…) arrivano come messaggi, ma non li ha scritti la persona.
                    if (!Regex.IsMatch(p, "^<[a-z][a-z_-]*[ >]"))
                    { st["prompt_ts"] = ora; var pulito = Regex.Replace(p, "\\s+", " "); if (pulito != "") titolo = pulito.Primi(60); }
                    break;
                case "PreToolUse":
                    bas = "lavorando";
                    if (strumento.EndsWith("update_plan")) Piano(st, input, ora); else if (strumento == "TodoWrite") Lista(st, input.L("todos"), ora);
                    if (strumento == "Skill" && input.S("skill") != "") st["skill"] = input.S("skill").Split(':').Last();
                    var r = Richiesta(strumento, input);
                    if (r != null) Metti(r.Item1, id == "" ? "strumento" : id, r.Item2); else if (idAttesa == "permesso") Togli();
                    break;
                case "PostToolUse": case "PostToolUseFailure": case "PermissionDenied":
                    bas = "lavorando";
                    if (evento == "PostToolUse") LavoroInBackground(ev, strumento, input, sid, ora);
                    if (idAttesa == "permesso" || idAttesa == "strumento" || id != "" && idAttesa == id) Togli();
                    break;
                case "PermissionRequest": Metti("giallo", id == "" ? "permesso" : id, "chiede il permesso per " + NomeStrumento(strumento)); break;
                case "Notification":
                    string tipo = ev.S("notification_type").ToLowerInvariant(), msg = ev.S("message").ToLowerInvariant();
                    if ((tipo.Contains("permission") || tipo.Contains("elicitation") || tipo == "" && msg.Contains("permission")) && attesa == "") Metti("giallo", "permesso", "aspetta un tuo permesso"); else return;
                    break;
                case "Stop": bas = "finito"; Togli(); break;
                case "StopFailure":
                    bas = "fermo"; Togli(); motivo = "si è fermato per un errore";
                    var t = Nucleo.Scrivi(ev).ToLowerInvariant();
                    if (new[] { "rate_limit", "rate limit", "usage limit", "limit reached", "hit your limit", "out of credits", "quota" }.Any(t.Contains)) { st["stop_crediti"] = true; motivo = "si è fermato: crediti finiti"; }
                    break;
                case "Interrupt": bas = "fermo"; Togli(); motivo = "l'hai interrotto"; break;
                case "SessionStart": if (!nuova) return; bas = "fermo"; Togli(); break;
                default: return;
            }
            if (Uno(evento, "Stop", "StopFailure", "Interrupt")) st.Remove("skill");
            st["base"] = bas; st["attesa"] = attesa; st["id_attesa"] = idAttesa; st["motivo"] = motivo; st["titolo"] = titolo; st["ts"] = ora;
            if (ev.S("cwd") != "") st["cwd"] = ev.S("cwd");
            if (ev.S("transcript_path") != "") st["transcript"] = ev.S("transcript_path");
            if (Uno(evento, "UserPromptSubmit", "PostToolUse") && ev.S("agent_id") == "") ControllaContesto(st, sid, st.S("transcript"), ora);
            Nucleo.Salva(file, Nucleo.Scrivi(st));
        }

        // MARK: contesto quasi finito → Claude salva il punto
        const double SogliaPunto = 12;
        public static string CartellaPunti = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "punti");
        /// Se c'è questo file, il salvataggio automatico è spento (si cambia dal menu).
        public static string SenzaPunto => Path.Combine(Nucleo.Casa, "senza-punto");
        static string FilePunto(string sid) => Path.Combine(CartellaPunti, "punto-" + sid.Primi(8) + ".md");
        /// Token occupati e modello, dall'ultimo messaggio di Claude nella conversazione. 0 se subito prima c'è stato un riassunto.
        public static (double n, string modello) Token(string transcript)
        {
            foreach (var quanta in new[] { 100000, 1500000 })
            {
                var t = transcript == "" ? null : Nucleo.Testo(transcript, quanta); if (t == null) return (0, "");
                foreach (var r in t.Split('\n').Reverse())
                {
                    if (r.Contains("\"subtype\":\"compact_boundary\"") && r.StartsWith("{")) return (0, "");
                    if (!r.Contains("\"type\":\"assistant\"") || !r.Contains("\"usage\"") || r.Contains("\"isSidechain\":true")) continue;
                    var m = Nucleo.Leggi(r).M("message"); var u = m.M("usage"); if (u == null) continue;
                    var n = new[] { "input_tokens", "cache_creation_input_tokens", "cache_read_input_tokens", "output_tokens" }.Sum(k => u.N(k) ?? 0); if (n > 0) return (n, m.S("model"));
                }
                if (t.Length < quanta / 2) break;
            }
            return (0, "");
        }
        static double Finestra(string modello)
        {
            var scelta = Nucleo.LeggiFile(Impostazioni).N("autoCompactWindow"); double massimo = modello.Contains("[1m]") ? 1000000 : 200000;
            try
            {
                var c = Path.Combine(Path.GetDirectoryName(Impostazioni), "cache", "model-catalog");
                if (modello != "" && Directory.Exists(c)) foreach (var f in Directory.GetFiles(c)) foreach (var m in Nucleo.LeggiFile(f).M("catalog").M("config").L("models"))
                            if (m.S("id") != "" && modello.StartsWith(m.S("id")) && m.M("runtime").N("max_input_tokens") is double x && x > 0) massimo = x;
            }
            catch { }
            return scelta is double s && s > 0 ? Math.Min(s, massimo) : massimo;
        }
        static void ControllaContesto(Mappa st, string sid, string transcript, double ora)
        {
            if (transcript == "" || ora - (st.N("ctx_ts") ?? 0) < ((st.N("ctx_resta") ?? 50) < 40 ? 10 : 45)) return;
            st["ctx_ts"] = ora; var (n, modello) = Token(transcript); if (n <= 0) return;
            double limite = Finestra(modello) * 0.92, r = Math.Max(0, (limite - n) / limite * 100); st["ctx_resta"] = Math.Round(r, 1);
            if (r > 40) st.Remove("punto_chiesto");      // compattata: si riparte
            if (r > SogliaPunto || st.N("punto_chiesto") != null || File.Exists(SenzaPunto)) return;
            Directory.CreateDirectory(CartellaPunti); var f = FilePunto(sid); st["punto_chiesto"] = ora; st["punto_file"] = f;
            DaDire = "Il contesto di questa chat è quasi finito (resta circa il " + Math.Round(r) + "%): tra poco Claude Code la compatta da solo. L'utente ha chiesto che in questo caso il punto venga salvato in automatico. "
                + "Adesso, prima di proseguire, scrivi (sostituendolo se c'è già) il file " + f + " in italiano, breve ma completo: richiesta in corso con le parole dell'utente, cosa è già fatto e verificato, cosa manca e il prossimo passo preciso, "
                + "file e percorsi toccati, comandi in background ancora attivi, decisioni e divieti dell'utente da rispettare, errori da non ripetere. Niente password né chiavi. "
                + "Poi continua subito il lavoro che stavi facendo, senza fermarti e senza chiedere niente. Non provare a compattare tu.";
        }
        static void DopoCompattazione(Mappa st, string sid)
        {
            var chiesto = st.N("punto_chiesto"); var f = FilePunto(sid); foreach (var k in new[] { "punto_chiesto", "ctx_resta", "ctx_ts" }) st.Remove(k);
            if (chiesto != null && File.Exists(f) && Nucleo.Secondi(File.GetLastWriteTimeUtc(f)) >= chiesto)
                DaDire = "La chat è stata appena compattata. Prima della compattazione hai salvato il punto in " + f + ": leggilo prima di continuare. Se il riassunto e i messaggi più recenti dicono altro, valgono quelli.";
        }

        // MARK: gli step
        static void Piano(Mappa st, Mappa input, double ora)
        {
            var passi = input.ContainsKey("items") ? DaVoci(st, input.L("items"), "content") : st.L("passi");
            if (input.B("advance"))
            {
                var a = passi.FirstOrDefault(x => x.S("stato") == "in_progress"); if (a != null) a["stato"] = "completed";
                var b = passi.FirstOrDefault(x => x.S("stato") == "pending"); if (b != null) b["stato"] = "in_progress";
            }
            if (input.TryGetValue("done", out var d) && d is object[] v) foreach (var x in v) if (x is int n && n >= 1 && n <= passi.Count) passi[n - 1]["stato"] = "completed";
            if (input.N("start") is double s && s >= 1 && s <= passi.Count) passi[(int)s - 1]["stato"] = "in_progress";
            Orari(st, passi, ora);
        }
        static void Lista(Mappa st, List<Mappa> voci, double ora) => Orari(st, DaVoci(st, voci, "content"), ora);
        static List<Mappa> DaVoci(Mappa st, List<Mappa> voci, string chiave)
        {
            var vecchi = st.L("passi");
            return voci.Select(i =>
            {
                var p = new Mappa { ["testo"] = i.S(chiave), ["stato"] = i.S("status") == "" ? "pending" : i.S("status") };
                var u = vecchi.FirstOrDefault(x => x.S("testo") == i.S(chiave));
                if (u?.N("dal") != null) p["dal"] = u.N("dal"); if (u?.N("fatto") != null) p["fatto"] = u.N("fatto"); return p;
            }).ToList();
        }
        static void Orari(Mappa st, List<Mappa> passi, double ora)
        {
            foreach (var p in passi)
                if (p.S("stato") == "in_progress") { if (p.N("dal") == null) p["dal"] = ora; p.Remove("fatto"); }
                else if (p.S("stato") == "completed") { if (p.N("dal") != null && p.N("fatto") == null) p["fatto"] = ora; }
                else { p.Remove("dal"); p.Remove("fatto"); }
            if (passi.Count > 0) st["passi"] = passi;
        }

        // MARK: cosa aspetta e cosa usa
        static Tuple<string, string> Richiesta(string t, Mappa i)
        {
            var l = t.ToLowerInvariant();
            if (l.Contains("computer") && l.EndsWith("request_full_control")) return Tuple.Create("rosso", "vuole il controllo completo del PC");
            if (l.Contains("computer") && l.EndsWith("request_access")) return Tuple.Create("rosso", "vuole usare un'app del PC");
            if (t == "AskUserQuestion") return Tuple.Create("giallo", "ti fa una domanda");
            if (t == "ExitPlanMode") return Tuple.Create("giallo", "aspetta il tuo ok al piano");
            if (l.EndsWith("__start_session") && i.S("initiation") == "offer") return Tuple.Create("giallo", "ti propone una nuova sessione");
            if (l.Contains("browser") && l.EndsWith("request_access")) return Tuple.Create("giallo", "chiede di usare un sito");
            if (l.EndsWith("__request_directory")) return Tuple.Create("giallo", "chiede di usare una cartella");
            return null;
        }
        static string NomeStrumento(string t)
        {
            switch (t) { case "Bash": case "PowerShell": return "un comando"; case "Edit": case "Write": return "modificare un file"; case "Read": return "leggere un file"; case "WebFetch": case "WebSearch": return "andare su Internet"; case "": return "continuare"; }
            var v = t.Split(new[] { "__" }, StringSplitOptions.None); return v.Length > 2 ? v[1].Replace('_', ' ').Replace('-', ' ') : t;
        }
        static string Nome(string f) { try { return Path.GetFileName(f.TrimEnd('/', '\\')); } catch { return f; } }
        static Tuple<string, string> Uso(string t, Mappa i)
        {
            var l = t.ToLowerInvariant();
            if (t == "Grep" || t == "Glob") return Tuple.Create("mac", i.S("pattern"));
            if (t == "WebSearch") return Tuple.Create("rete", i.S("query"));
            if (t == "WebFetch" || l.Contains("claude_browser") || l.Contains("claude-in-chrome")) { try { return Tuple.Create("rete", i.S("url") == "" ? "browser" : new Uri(i.S("url")).Host); } catch { return Tuple.Create("rete", "browser"); } }
            if (t == "Read" && Regex.IsMatch(i.S("file_path"), "\\.(png|jpe?g|gif|webp|bmp|heic|tiff?)$", RegexOptions.IgnoreCase)) return Tuple.Create("guarda", Nome(i.S("file_path")));
            if (t == "Read") return Tuple.Create("mac", Nome(i.S("file_path")));
            if (l.Contains("computer-use")) return Tuple.Create("agisce", i.S("app") == "" ? "usa lo schermo" : "usa " + i.S("app"));
            if (t == "Edit" || t == "Write" || t == "NotebookEdit") return Tuple.Create("agisce", "scrive " + Nome(i.S("file_path")));
            if (t == "Bash" || t == "PowerShell")
            {
                var c = i.S("command");
                if (Regex.IsMatch(c, @"\b(ffmpeg|magick|convert)\b")) return Tuple.Create("crea", i.S("description"));
                if (Regex.IsMatch(c, @"\b(curl|wget|Invoke-WebRequest|iwr)\b")) return Tuple.Create("rete", i.S("description"));
                if (Regex.IsMatch(c, @"\b(rg|grep|find|Select-String|Get-ChildItem)\b")) return Tuple.Create("mac", i.S("description"));
                if (Regex.IsMatch(c, @"\b(mv|cp|rm|mkdir|robocopy|xcopy|move|copy|del|Copy-Item|Move-Item|Remove-Item|start|Start-Process)\b")) return Tuple.Create("agisce", i.S("description"));
            }
            if (t.StartsWith("mcp__") && t.Split(new[] { "__" }, StringSplitOptions.None) is string[] v && v.Length > 2 && !v[1].StartsWith("ccd_") && !Regex.IsMatch(v[1], "^[0-9a-f-]{30,}$")) return Tuple.Create("servizio", v[1].Replace('_', ' ').Replace('-', ' '));
            return null;
        }
        /// "cerca" = in corso, "cercato" = finito da poco: l'icona resta ancora un attimo.
        static void Icone(Mappa st, string evento, string strumento, string id, Mappa input, double ora)
        {
            var c = st.M("cerca") ?? new Mappa();
            if (evento == "PreToolUse") { var u = Uso(strumento, input); if (u != null) { foreach (var k in c.Where(x => ora - ((x.Value as Mappa).N("ts") ?? 0) > 3600).Select(x => x.Key).ToList()) c.Remove(k); c[id] = new Mappa { ["dove"] = u.Item1, ["cosa"] = u.Item2.Primi(60), ["ts"] = ora }; st["cerca"] = c; } }
            else if (Uno(evento, "PostToolUse", "PostToolUseFailure", "PermissionDenied") && c.TryGetValue(id, out var x) && x is Mappa m)
            { c.Remove(id); st["cerca"] = c; var f = st.M("cercato") ?? new Mappa(); m["ts"] = ora; f[m.S("dove")] = m; st["cercato"] = f; }
        }

        // MARK: operazioni in background
        static void LavoroInBackground(Mappa ev, string strumento, Mappa input, string sid, double ora)
        {
            if (strumento != "Bash" && strumento != "PowerShell") return;
            var id = ev.M("tool_response").S("backgroundTaskId"); if (!Regex.IsMatch(id, "^[A-Za-z0-9_-]{1,64}$")) return;
            var nome = input.S("description").Trim(); if (nome == "") nome = input.S("command") == "" ? "Operazione" : input.S("command").Primi(50);
            var k = input.S("command"); bool controlla = Regex.IsMatch(k, @"\b(sleep|Start-Sleep|timeout)\b", RegexOptions.IgnoreCase) && Regex.IsMatch(k, @"\b(Get-Counter|typeperf|Win32_Battery|BatteryStatus|powercfg|Win32_Processor|Get-Volume|Get-PSDrive)\b", RegexOptions.IgnoreCase);      // legge più volte i contatori del PC
            Nucleo.Salva(Path.Combine(Nucleo.Lavori, id + ".json"), Nucleo.Scrivi(new Mappa { ["controlla"] = controlla ? "si" : "", ["id"] = id, ["titolo"] = nome, ["sessione"] = sid, ["inizio"] = ora, ["uscita"] = Uscita(sid, id), ["transcript"] = ev.S("transcript_path") }));
        }
        /// Il file dove Claude scrive l'uscita del comando: <temporanei>\claude*\<progetto>\<sessione>\tasks\<id>.output
        public static string Uscita(string sid, string id)
        {
            foreach (var tmp in new[] { Path.GetTempPath(), Environment.GetEnvironmentVariable("CLAUDE_CODE_TMPDIR") }.Where(x => !string.IsNullOrEmpty(x)))
                try
                {
                    foreach (var r in Directory.GetDirectories(tmp, "claude*")) foreach (var p in new[] { r }.Concat(Directory.GetDirectories(r)))
                        { var f = Path.Combine(p, sid, "tasks", id + ".output"); if (File.Exists(f)) return f; }
                }
                catch { }
            return "";
        }

        // MARK: collegamento con Claude Code (settings.json)
        public static string Impostazioni = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "settings.json");
        static bool Nostro(Mappa gruppo) => gruppo.L("hooks").Any(h => h.S("command").Contains("Semaforo.exe"));
        public static bool Collegato(string exe) { var h = Nucleo.LeggiFile(Impostazioni).M("hooks"); return Eventi.All(e => h.L(e).Any(g => g.L("hooks").Any(x => x.S("command") == Comando(exe)))); }
        /// Con "args" Claude Code avvia il programma direttamente, senza passare da Git Bash o PowerShell: gli spazi nel percorso non danno problemi.
        public static string Comando(string exe) => exe.Replace('\\', '/');
        /// Aggiunge o toglie solo le nostre righe: tutto il resto del file resta com'è, e prima ne salva una copia.
        public static void Collega(string exe, bool si)
        {
            var testo = File.Exists(Impostazioni) ? File.ReadAllText(Impostazioni) : "{}";
            var o = Nucleo.Leggi(testo.Trim() == "" ? "{}" : testo) ?? throw new InvalidDataException("Il file settings.json di Claude non si legge: non l'ho toccato.");
            if (File.Exists(Impostazioni)) File.Copy(Impostazioni, Impostazioni + ".prima-del-semaforo", true);
            var h = o.M("hooks") ?? new Mappa();
            foreach (var e in Eventi)
            {
                var v = h.L(e).Where(g => !Nostro(g)).ToList();
                if (si) v.Add(new Mappa { ["hooks"] = new object[] { new Mappa { ["type"] = "command", ["command"] = Comando(exe), ["args"] = new object[] { "--hook" }, ["timeout"] = 10 } } });
                if (v.Count > 0) h[e] = v; else h.Remove(e);
            }
            if (h.Count > 0) o["hooks"] = h; else o.Remove("hooks");
            Nucleo.Salva(Impostazioni, Bello(Nucleo.Scrivi(o)));
        }
        /// JSON a capo e rientrato, così resta leggibile.
        public static string Bello(string s)
        {
            var b = new StringBuilder(); int n = 0; bool dentro = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (dentro) { b.Append(c); if (c == '\\')
                    {
                        // il motore scrive ' < > & come codici: si rimettono come si leggono
                        var k = i + 5 < s.Length && s[i + 1] == 'u' ? s.Substring(i + 2, 4).ToLowerInvariant() : "";
                        var x = k == "0027" ? '\'' : k == "003c" ? '<' : k == "003e" ? '>' : k == "0026" ? '&' : '\0';
                        if (x != '\0') { b.Length--; b.Append(x); i += 5; } else b.Append(s[++i]);
                    }
                    else if (c == '"') dentro = false; continue; }
                switch (c)
                {
                    case '"': dentro = true; b.Append(c); break;
                    case '{': case '[': if (i + 1 < s.Length && (s[i + 1] == '}' || s[i + 1] == ']')) { b.Append(c).Append(s[++i]); } else b.Append(c).Append('\n').Append(' ', 2 * ++n); break;
                    case '}': case ']': b.Append('\n').Append(' ', 2 * --n).Append(c); break;
                    case ',': b.Append(c).Append('\n').Append(' ', 2 * n); break;
                    case ':': b.Append(": "); break;
                    default: b.Append(c); break;
                }
            }
            return b.Append('\n').ToString();
        }
    }
}
