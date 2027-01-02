// Quello che i riquadri mostrano: chat, step, operazioni in background, storico e contatori del PC.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Semaforo
{
    using Mappa = Dictionary<string, object>;

    class Passo { public string T = "", Stato = ""; public double? Dal, Fatto; }
    class Step { public string T = ""; public double F; public bool InCorso, Stima; }
    class Icona { public string Dove = "", Cosa = ""; }
    class Ses { public string Id = "", Titolo = "", Stato = "fermo", Motivo = "", Transcript = "", Skill = ""; public string Impegno = "", Locale = "", PuntoFile = ""; public bool Ultra, NellApp; public double? Contesto, PuntoChiesto; public double Dal, Ts; public List<Passo> Passi = new List<Passo>(); public List<Icona> Icone = new List<Icona>(); public bool Lavora => Stato == "lavorando" || Stato == "giallo" || Stato == "rosso"; }
    class Opera { public string Id = "", T = "", Sessione = "", Uscita = "", Transcript = "", Nota = "", Conta = "", Monitora = ""; public double Inizio, Mossa; public double? F;
        /// Nel menu e nei riquadri si legge che cosa sta monitorando.
        public string Nome => Monitora == "" ? T : "Monitora: " + Monitora;
        /// Dal titolo, o da quello che il comando scrive adesso ("AVANZAMENTO 12% · scarico la voce"): sta scaricando da Internet?
        /// Aspettare non conta, e lo scarico di una scheda è una copia.
        public static bool Scaricando(string t) => Regex.IsMatch(t, @"^\W*(sto )?((ri)?scaric(o|a|are|ando|amento|hiamo)|download(ing)?)\b", RegexOptions.IgnoreCase) && !Regex.IsMatch(t, @"\b(sched[ae]|sd|batteria)\b", RegexOptions.IgnoreCase);
        public bool Scarica => Monitora == "" && (Scaricando(T) || Scaricando(Nota));
        /// "Scarico il modello" → "modello": davanti c'è già scritto Scarica.
        public static string CosaScarica(string t) { var r = Regex.Replace(t, @"^\W*(sto )?((ri)?scaric\w+|download\w*)\s+((di|del|dello|della|dei|degli|delle|il|lo|la|i|gli|le|un|uno|una)\s+|(dell|l|un)['’])?", "", RegexOptions.IgnoreCase); return r == "" ? t : r; }
        /// Dal titolo: Claude sta tenendo d'occhio batteria, prestazioni, memoria o dischi? La guardia no: ha già l'occhio.
        public static bool Controlla(string t)
        {
            bool c(string x) => Regex.IsMatch(t, x, RegexOptions.IgnoreCase); const string cose = @"(batteria|cpu|gpu|ram|memoria|temperatur\w+|consum[io]|prestazioni|spazio|disco|dischi|archivi\w*)\b";
            return !c("^guardia") && (c(@"\bmonitor|\bsorvegli|\btengo d.occhio|^(seguo|osservo)\b") || c(@"^(batteria|cpu|gpu|ram|memoria|temperatur\w+|consum[io]|prestazioni)\b") || c("^(controll|misur|seguo)") && c(@"\b" + cose));
        }
        /// "Monitoraggio della CPU" → "CPU": davanti c'è già scritto Monitora.
        public static string Cosa(string t)
        {
            var r = Regex.Replace(t, @"^(monitoraggio|monitoro|monitora|controllo|sorveglio|sorveglianza|seguo|tengo d.occhio)\s+((di|del|dello|della|dei|degli|delle|il|lo|la|i|gli|le)\s+|(dell|l).)?", "", RegexOptions.IgnoreCase);
            return r == "" ? t : r.Length > 1 && char.IsUpper(r[1]) ? r : char.ToLower(r[0]) + r.Substring(1);
        }
    }
    class Fatta
    {
        public string Id = "", Titolo = "", Esito = "", Problema = "", Sessione = "", Chat = "", Coda = ""; public double Inizio, Fine;
        public double Durata => Fine - Inizio;
        public bool Importante => Durata > 60 || Esito == "errore" || Esito == "interrotto";
        public string Parola => Esito == "ok" ? "Riuscita" : Esito == "errore" ? "Errore" : Esito == "interrotto" ? "Interrotta" : "Senza esito";
    }

    static class Dati
    {
        public static List<Ses> Sessioni = new List<Ses>(); public static List<Opera> Lavori = new List<Opera>(); public static List<Fatta> Storico = new List<Fatta>();
        public static Mac Pc = new Mac(); public static Traffico Rete = new Traffico(); public static Batt Batt = new Batt();
        public static List<Traffico> StoriaRete = new List<Traffico>(); public static List<double> StoriaCpu = new List<double>();
        public static double? Adesso; public static double Ora => Adesso ?? Nucleo.Ora;      // Adesso: solo per le prove
        /// Le chat che hanno qualcosa da dire: al lavoro, in attesa, finite e non ancora viste.
        public static List<Ses> Vive => Sessioni.Where(s => s.Stato != "fermo").ToList();
        /// Dopo 10 minuti un'operazione è tenuta d'occhio: avviso se il suo file di uscita resta fermo per altri 5.
        public const double GuardiaDopo = 600, GuardiaFerma = 300;
        public static bool Guardata(Opera o, double ora) => ora - o.Inizio >= GuardiaDopo;
        public static bool Ferma(Opera o, double ora) => Guardata(o, ora) && o.Mossa > 0 && ora - Math.Max(o.Mossa, o.Inizio) >= GuardiaFerma;
        /// Le altre sessioni attive (al lavoro o che aspettano te), oltre a quella mostrata.
        public static List<Ses> Altre { get { var c = Corrente; return Vive.Where(s => s != c && s.Stato != "finito").OrderBy(s => s.Stato == "rosso" ? 0 : s.Stato == "giallo" ? 1 : 2).ThenBy(s => s.Id).ToList(); } }
        /// Nel riquadro medio le sessioni attive si danno il cambio: una ogni 5 secondi, sempre nello stesso ordine.
        public const double Giro = 5;
        public static (Ses s, int i, int n) ATurno(double ora) { var c = Corrente; var a = Altre.OrderBy(s => s.Id).ToList(); if (c == null || a.Count == 0 || c.Stato == "finito") return (c, 0, 1); int i = (int)((long)(ora / Giro) % (a.Count + 1)); return (i == 0 ? c : a[i - 1], i, a.Count + 1); }
        public static Ses Corrente => Vive.OrderBy(s => s.Stato == "giallo" || s.Stato == "rosso" ? 0 : s.Stato == "lavorando" ? 1 : 2).ThenByDescending(s => s.Ts).FirstOrDefault();

        // MARK: chat
        public static Ses LeggiSessione(string id, Mappa o, double ora)
        {
            var s = new Ses { Id = id, Titolo = o.S("titolo") == "" ? "Chat senza titolo" : o.S("titolo"), Motivo = o.S("motivo"), Transcript = o.S("transcript"), Skill = o.S("skill"), Ts = o.N("ts") ?? 0 };
            string bas = o.S("base"), attesa = o.S("attesa");
            s.Stato = attesa != "" ? attesa : bas == "lavorando" ? "lavorando" : o.B("stop_crediti") ? "crediti" : bas == "finito" ? "finito" : s.Motivo.Contains("errore") ? "errore" : "fermo";
            if (s.Stato == "finito" && Lavori.Any(l => l.Sessione == id)) s.Stato = "operazione";
            if (AppClaude.Chat.TryGetValue(id, out var a)) { s.NellApp = true; s.Locale = a.Locale; s.Ultra = a.Ultra; if (a.Titolo != "") s.Titolo = a.Titolo; s.Impegno = a.Impegno; }
            if (s.Impegno == "") s.Impegno = o.S("impegno"); s.Contesto = o.N("ctx_resta"); s.PuntoChiesto = o.N("punto_chiesto"); s.PuntoFile = o.S("punto_file");
            if ((s.Stato == "finito" || s.Stato == "errore") && Visto.Di(id, s.Ts)) s.Stato = "fermo";
            s.Dal = s.Lavora ? o.N("inizio_turno") ?? s.Ts : s.Ts;
            s.Passi = o.L("passi").Select(p => new Passo { T = p.S("testo"), Stato = p.S("stato"), Dal = p.N("dal"), Fatto = p.N("fatto") }).ToList();
            void Metti(Mappa m, bool finita) { foreach (var x in m?.Values.OfType<Mappa>() ?? new Mappa[0]) if ((!finita || ora - (x.N("ts") ?? 0) < 4) && s.Icone.All(i => i.Dove != x.S("dove"))) s.Icone.Add(new Icona { Dove = x.S("dove"), Cosa = x.S("cosa") }); }
            if (s.Skill != "") s.Icone.Add(new Icona { Dove = "skill", Cosa = s.Skill });
            Metti(o.M("cerca"), false); Metti(o.M("cercato"), true);
            var mon = Lavori.FirstOrDefault(l => l.Sessione == id && l.Monitora != ""); if (mon != null) s.Icone.Add(new Icona { Dove = "controlla", Cosa = mon.Monitora });
            var giu = Lavori.FirstOrDefault(l => l.Sessione == id && l.Scarica); if (giu != null) s.Icone.Add(new Icona { Dove = "scarica", Cosa = Opera.CosaScarica(giu.T) + (giu.F == null ? "" : " · " + (int)Math.Round(giu.F.Value * 100) + "%") });
            if (Lavori.Any(l => l.Sessione == id && Guardata(l, ora))) s.Icone.Add(new Icona { Dove = "guardia", Cosa = "" });
            if (a != null && a.Remoto) s.Icone.Add(new Icona { Dove = "remoto", Cosa = "" }); return s;
        }
        static readonly Dictionary<string, (DateTime, Mappa)> lette = new Dictionary<string, (DateTime, Mappa)>();
        public static void LeggiChat()
        {
            var v = new List<Ses>(); double ora = Ora;
            if (Directory.Exists(Nucleo.Sessioni)) foreach (var f in Directory.GetFiles(Nucleo.Sessioni, "*.json"))
                {
                    var m = File.GetLastWriteTimeUtc(f); if (!lette.TryGetValue(f, out var x) || x.Item1 != m) { var o = Nucleo.LeggiFile(f); if (o == null) continue; lette[f] = x = (m, o); }
                    var s = LeggiSessione(Path.GetFileNameWithoutExtension(f), x.Item2, ora); if (ora - s.Ts < 86400) v.Add(s);
                }
            Sessioni = v.OrderByDescending(s => s.Ts).ToList();
        }

        /// Gli step con la percentuale: vera se un'operazione conta davvero, altrimenti stimata sul tempo dei passi già fatti.
        public static List<Step> StepDi(Ses s, double ora)
        {
            var v = s?.Passi; if (v == null || v.Count < 2 || !s.Lavora) return new List<Step>();
            var durate = v.Where(p => p.Dal != null && p.Fatto > p.Dal).Select(p => p.Fatto.Value - p.Dal.Value).ToList(); double? media = durate.Count == 0 ? (double?)null : durate.Average();
            var vera = Lavori.FirstOrDefault(l => l.Sessione == s.Id && l.F != null)?.F;
            return v.Select(p =>
            {
                if (p.Stato == "completed") return new Step { T = p.T, F = 1 }; if (p.Stato != "in_progress") return new Step { T = p.T };
                if (vera != null) return new Step { T = p.T, F = Math.Min(0.99, vera.Value), InCorso = true };
                var t = Math.Max(0, ora - (p.Dal ?? ora)); return new Step { T = p.T, F = Math.Min(0.99, media != null ? t / Math.Max(Math.Max(media.Value, t * 1.3), 1) : t / (t + 90)), InCorso = true, Stima = true };
            }).ToList();
        }
        /// Quanto manca alla fine di tutto il lavoro: media dei passi già fatti per quelli che restano, meno il tempo già passato in quello in corso.
        public static double? Mancano(Ses s, double ora)
        {
            var v = s?.Passi; if (v == null || v.Count < 2 || !s.Lavora) return null;
            var d = v.Where(p => p.Dal != null && p.Fatto > p.Dal).Select(p => p.Fatto.Value - p.Dal.Value).ToList(); if (d.Count == 0) return null;
            var q = v.FirstOrDefault(p => p.Stato == "in_progress"); double media = d.Average(), t = q == null ? 0 : Math.Max(0, ora - (q.Dal ?? ora)), resta = v.Count(p => p.Stato == "pending") * media;
            if (q != null) { var f = StepDi(s, ora).First(x => x.InCorso); resta += f.Stima || f.F < 0.02 ? Math.Max(media - t, t * 0.3) : t / f.F * (1 - f.F); } return resta;
        }
        public static string Resta(Ses s, double ora, bool breve = false)
        {
            if (s == null || s.Stato != "lavorando" || s.Passi.Count < 2) return ""; var m = Mancano(s, ora); if (m == null) return breve ? "" : "calcolo quanto manca";
            if (m < 60) return "manca meno di 1 min"; var t = Nucleo.Tempo(Math.Round(m.Value / 60) * 60);
            return (t == "1 min" || t == "1 h" ? "manca " : "mancano ") + (breve ? "" : "circa ") + t;
        }
        static readonly Dictionary<string, double> ultimaFine = new Dictionary<string, double>();
        /// A che ora finisce tutto. Non balla di un minuto avanti e indietro a ogni aggiornamento.
        public static string Fine(Ses s, double ora)
        {
            if (s == null || s.Stato != "lavorando") return ""; var m = Mancano(s, ora); if (m == null) return ""; double f = ora + m.Value;
            if (!ultimaFine.TryGetValue(s.Id, out var u) || Math.Abs(u - f) > 75) ultimaFine[s.Id] = f;
            return "fine " + Nucleo.Data(ultimaFine[s.Id]).ToString(m >= 86400 ? "ddd HH:mm" : "HH:mm", Nucleo.It);
        }
        /// Con troppi step si vedono quelli attorno a quello in corso, gli altri sono riassunti in cima e in fondo.
        public static List<Step> Righe(List<Step> p, int posti)
        {
            int n = p.Count; if (n <= posti) return p;
            int c = p.FindIndex(x => x.InCorso); if (c < 0) c = Math.Min(n - 1, p.Count(x => x.F >= 1));
            Step Gruppo(IEnumerable<Step> g, string t) => new Step { T = t, F = g.Average(x => x.F) };
            Step Prima(int k) => Gruppo(p.Take(k), k == 1 ? p[0].T : k + " step finiti"); Step Dopo(int k) => Gruppo(p.Skip(n - k), k == 1 ? p[n - 1].T : "e altri " + k + " in corso…");
            if (c < posti - 2) return p.Take(posti - 1).Concat(new[] { Dopo(n - posti + 1) }).ToList();
            if (c >= n - posti + 2) return new[] { Prima(n - posti + 1) }.Concat(p.Skip(n - posti + 1)).ToList();
            int i = Math.Max(1, Math.Min(c - (posti > 4 ? 1 : 0), n - posti + 1));
            return new[] { Prima(i) }.Concat(p.Skip(i).Take(posti - 2)).Concat(new[] { Dopo(n - i - posti + 2) }).ToList();
        }

        // MARK: operazioni in background
        public static void Avanza(Opera o, string testo)
        {
            var righe = Regex.Split(testo ?? "", "[\r\n]+").Select(r => Regex.Replace(r, "\x1b\\[[0-9;]*[A-Za-z]", "").Trim()).Where(r => r != "").ToList();
            double N(string s) => double.Parse(s.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture);
            foreach (var r in Enumerable.Reverse(righe))
            {
                var m = Regex.Match(r, @"^AVANZAMENTO\s+(\d+(?:[.,]\d+)?)\s*/\s*(\d+(?:[.,]\d+)?)\s*(.*)$");
                if (m.Success && N(m.Groups[2].Value) > 0)
                {
                    o.F = Math.Min(1, N(m.Groups[1].Value) / N(m.Groups[2].Value)); var x = m.Groups[3].Value.Split(new[] { '·' }, 2);
                    o.Conta = (m.Groups[1].Value + "/" + m.Groups[2].Value + " " + x[0].Trim()).Trim(); o.Nota = x.Length > 1 ? x[1].Trim() : ""; return;
                }
                m = Regex.Match(r, @"^AVANZAMENTO\s+(\d+(?:[.,]\d+)?)\s*%\s*·?\s*(.*)$"); if (m.Success) { o.F = Math.Min(1, N(m.Groups[1].Value) / 100); o.Nota = m.Groups[2].Value; return; }
            }
            foreach (var r in Enumerable.Reverse(righe).Take(40))
            {
                var m = Regex.Match(r, @"[\[(](\d+)\s*/\s*(\d+)[\])]"); if (m.Success && N(m.Groups[2].Value) > 1 && N(m.Groups[1].Value) <= N(m.Groups[2].Value)) { o.F = N(m.Groups[1].Value) / N(m.Groups[2].Value); o.Conta = m.Groups[1].Value + "/" + m.Groups[2].Value; return; }
                m = Regex.Match(r, @"(?<![\d.,])(\d{1,3}(?:[.,]\d+)?)\s?%"); if (m.Success && N(m.Groups[1].Value) <= 100) { o.F = N(m.Groups[1].Value) / 100; return; }
            }
            if (righe.Count > 0) o.Nota = righe.Last().Primi(80);
        }
        /// L'avviso di fine che Claude scrive nella conversazione. null = sta ancora lavorando.
        public static string Esito(string conversazione, string id, out string coda)
        {
            coda = ""; if (conversazione == null) return null;
            int i = conversazione.LastIndexOf("<task-id>" + id + "</task-id>", StringComparison.Ordinal); if (i < 0) return null;
            var t = conversazione.Substring(i, Math.Min(4000, conversazione.Length - i)); int f = t.IndexOf("</task-notification>", StringComparison.Ordinal); if (f > 0) t = t.Substring(0, f);
            var st = Regex.Match(t, "<status>([a-z_]+)</status>").Groups[1].Value; if (st == "" || st == "running") return null;
            coda = Regex.Match(t, "<summary>(.*?)</summary>", RegexOptions.Singleline).Groups[1].Value.Replace("\\\"", "\"").Replace("\\n", "\n");
            var c = Regex.Match(t, @"exit(?:ed with)? code (\d+)"); if (c.Success && new[] { "130", "137", "143" }.Contains(c.Groups[1].Value)) return "interrotto";
            return st == "completed" && (!c.Success || c.Groups[1].Value == "0") ? "ok" : st == "killed" || st == "stopped" ? "interrotto" : "errore";
        }
        static readonly Dictionary<string, DateTime> viste = new Dictionary<string, DateTime>();
        public static void LeggiLavori()
        {
            var v = new List<Opera>(); if (!Directory.Exists(Nucleo.Lavori)) { Lavori = v; return; }
            foreach (var f in Directory.GetFiles(Nucleo.Lavori, "*.json"))
            {
                var m = Nucleo.LeggiFile(f); if (m == null) continue;
                var o = new Opera { Id = m.S("id"), T = m.S("titolo"), Sessione = m.S("sessione"), Uscita = m.S("uscita"), Transcript = m.S("transcript"), Inizio = m.N("inizio") ?? 0 }; if (m.S("controlla") != "" || Opera.Controlla(o.T)) o.Monitora = Opera.Cosa(o.T);
                if (o.Uscita == "") o.Uscita = Ricevitore.Uscita(o.Sessione, o.Id);
                string esito = null, coda = "";
                try { var q = File.GetLastWriteTimeUtc(o.Transcript); if (!viste.TryGetValue(o.Id, out var p) || p != q) { viste[o.Id] = q; esito = Esito(Nucleo.Testo(o.Transcript, 600000), o.Id, out coda); } } catch { }
                if (esito == null && Ora - o.Inizio > 86400) esito = "";
                if (esito != null) { Finita(o, esito, coda); try { File.Delete(f); } catch { } continue; }
                if (o.Uscita != "") { Avanza(o, Nucleo.Testo(o.Uscita, 16000)); try { o.Mossa = Nucleo.Secondi(File.GetLastWriteTimeUtc(o.Uscita)); } catch { } } v.Add(o);
            }
            Lavori = v.OrderBy(x => x.Inizio).ToList();
        }

        // MARK: storico
        static string FileStorico => Path.Combine(Nucleo.Casa, "storico.json");
        public static void Finita(Opera o, string esito, string coda)
        {
            var ultime = o.Uscita == "" ? "" : Nucleo.Testo(o.Uscita, 1500) ?? "";
            var x = new Fatta { Id = o.Id, Titolo = o.T, Esito = esito, Sessione = o.Sessione, Chat = Sessioni.FirstOrDefault(s => s.Id == o.Sessione)?.Titolo ?? "", Inizio = o.Inizio, Fine = Ora, Coda = esito == "ok" ? "" : (ultime + "\n" + coda).Trim() };
            if (esito == "errore") x.Problema = x.Coda.Split('\n').LastOrDefault(r => Regex.IsMatch(r, "error|errore|failed|denied|not found", RegexOptions.IgnoreCase))?.Trim().Primi(200) ?? "";
            if (!x.Importante || Storico.Any(y => y.Id == x.Id)) return;
            Storico = Storico.Concat(new[] { x }).OrderBy(y => y.Fine).ToList(); if (Storico.Count > 500) Storico = Storico.Skip(Storico.Count - 500).ToList();
            Nucleo.Salva(FileStorico, Nucleo.Scrivi(Storico.Select(y => new Mappa { ["id"] = y.Id, ["titolo"] = y.Titolo, ["esito"] = y.Esito, ["problema"] = y.Problema, ["sessione"] = y.Sessione, ["chat"] = y.Chat, ["coda"] = y.Coda, ["inizio"] = y.Inizio, ["fine"] = y.Fine }).ToList()));
        }
        public static void LeggiStorico() => Storico = (Nucleo.LeggiLista(Nucleo.Testo(FileStorico) ?? "[]") ?? new object[0]).OfType<Mappa>().Select(m => new Fatta { Id = m.S("id"), Titolo = m.S("titolo"), Esito = m.S("esito"), Problema = m.S("problema"), Sessione = m.S("sessione"), Chat = m.S("chat"), Coda = m.S("coda"), Inizio = m.N("inizio") ?? 0, Fine = m.N("fine") ?? 0 }).ToList();

        public static (string cosa, string fare) Spiega(Fatta f)
        {
            var t = (f.Problema + "\n" + f.Coda).ToLowerInvariant(); bool C(params string[] p) => p.Any(t.Contains);
            if (f.Esito == "interrotto") return ("L'operazione è stata fermata prima della fine: da te, da Claude, o perché la chat si è chiusa.", "Se ti serve ancora, chiedi a Claude di riprenderla.");
            if (C("errno 28]", "no space left", "not enough space", "disk full", "spazio insufficiente", "spazio su disco")) return ("Il disco di destinazione si è riempito.", "Libera spazio o scegli un altro disco, poi fai ripartire l'operazione.");
            if (C("errno 5]", "input/output error", "i/o device error", "device is not ready", "dispositivo non è pronto")) return ("Un disco ha smesso di rispondere mentre Claude leggeva o scriveva un file.", "Controlla cavo e alimentazione del disco, poi chiedi a Claude di riprovare.");
            if (C("being used by another process", "winerror 32", "utilizzato da un altro processo")) return ("Il file era aperto in un altro programma.", "Chiudi il programma che lo usa e chiedi a Claude di riprovare.");
            if (C("permission denied", "access is denied", "accesso negato", "winerror 5]", "errno 13]", "operation not permitted")) return ("Windows non ha dato il permesso di aprire o modificare un file.", "Chiedi a Claude quale permesso manca.");
            if (C("no such file or directory", "cannot find the", "impossibile trovare", "filenotfounderror", "errno 2]")) return ("Claude cercava un file o una cartella che non c'era.", "Controlla che il disco sia collegato, poi chiedi a Claude di riprovare.");
            if (C("could not resolve host", "network is unreachable", "connection refused", "connection reset", "timed out", "timeout")) return ("Internet o il sito non erano raggiungibili.", "Quando la connessione va, chiedi a Claude di riprovare.");
            if (C("out of memory", "memoryerror", "cannot allocate memory")) return ("Il PC non aveva abbastanza memoria per finire.", "Chiudi i programmi pesanti e fai ripartire l'operazione.");
            if (C("modulenotfounderror", "command not found", "is not recognized", "syntaxerror", "nameerror", "typeerror", "keyerror", "valueerror")) return ("C'era un errore nel comando scritto da Claude, non nei tuoi file.", "Chiedi a Claude di correggerlo e rilanciarlo.");
            return ("L'operazione si è fermata con un errore che non so riconoscere.", "Apri la chat e chiedi a Claude cosa è successo.");
        }

        public static void LeggiPc()
        {
            Pc = Letture.Pc(); Rete = Letture.Rete(); Batt = Letture.Batteria();
            // liste nuove a ogni giro: chi disegna non trova mai una lista a metà
            StoriaRete = StoriaRete.Skip(Math.Max(0, StoriaRete.Count - 119)).Concat(new[] { Rete }).ToList(); StoriaCpu = StoriaCpu.Skip(Math.Max(0, StoriaCpu.Count - 119)).Concat(new[] { Pc.Cpu }).ToList();
        }
        public static void Tutto(bool pc = true) { AppClaude.Leggi(); LeggiLavori(); LeggiChat(); if (pc) LeggiPc(); }
    }
}
