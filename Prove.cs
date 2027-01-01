// Prove automatiche e foto dei riquadri. Girano sui PC di GitHub, con dati inventati e una cartella a parte.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace Semaforo
{
    using Mappa = Dictionary<string, object>;

    static class Prove
    {
        static readonly StringBuilder b = new StringBuilder(); static int male;
        static void Ok(string n, bool si, string dett = "") { b.AppendLine((si ? "OK   " : "ERR  ") + n + (si ? "" : "  → " + dett)); if (!si) male++; }
        static void Gruppo(string n, Action a) { try { a(); } catch (Exception e) { Ok(n + ": errore", false, e.ToString()); } }

        public static int Fai(string file)
        {
            var c = Path.Combine(Path.GetTempPath(), "semaforo-prova-" + Guid.NewGuid().ToString("N").Substring(0, 6)); Directory.CreateDirectory(c); Nucleo.Casa = Path.Combine(c, "semaforo"); Ricevitore.CartellaPunti = Path.Combine(c, "punti"); Ricevitore.Impostazioni = Path.Combine(c, "settings.json"); AppClaude.Cartelle = () => new[] { Path.Combine(c, "app") }.Where(Directory.Exists);
            Gruppo("ricevitore", Segnali); Gruppo("step", StepETempi); Gruppo("sessioni", Turni); Gruppo("operazioni", () => Operazioni(c)); Gruppo("collegamento", Collegamento); Gruppo("contesto", () => Contesto(c)); Gruppo("app", () => ChatApp(c)); Gruppo("storico", Filtri); Gruppo("stop", Stop); Gruppo("letture", Letture_);
            try { Directory.Delete(c, true); } catch { }
            b.AppendLine(male == 0 ? "TUTTO OK" : male + " ERRORI"); File.WriteAllText(file, b.ToString(), new UTF8Encoding(false)); return male == 0 ? 0 : 1;
        }

        static Mappa Ev(string e, string sid, params (string, object)[] v) { var m = new Mappa { ["hook_event_name"] = e, ["session_id"] = sid }; foreach (var (k, x) in v) m[k] = x; return m; }
        static Mappa Stato(string sid) => Nucleo.LeggiFile(Path.Combine(Nucleo.Sessioni, sid + ".json"));
        static Ses Leggi(string sid, double ora) => Dati.LeggiSessione(sid, Stato(sid), ora);

        static void Segnali()
        {
            double t = Nucleo.Ora; Ricevitore.Segna(Ev("UserPromptSubmit", "a1", ("prompt", "Monta il reel è l'ora")), t); var s = Leggi("a1", t);
            Ok("messaggio: al lavoro", s.Stato == "lavorando", s.Stato); Ok("titolo dal messaggio, con gli accenti", s.Titolo == "Monta il reel è l'ora", s.Titolo);
            Ricevitore.Segna(Ev("PermissionRequest", "a1", ("tool_name", "Bash"), ("tool_use_id", "u1")), t + 1); Ok("permesso: giallo", Leggi("a1", t + 1).Stato == "giallo", Leggi("a1", t + 1).Stato);
            Ricevitore.Segna(Ev("PostToolUse", "a1", ("tool_name", "Bash"), ("tool_use_id", "u1"), ("effort", new Mappa { ["level"] = "high" })), t + 2); s = Leggi("a1", t + 2); Ok("dopo il permesso: di nuovo al lavoro", s.Stato == "lavorando", s.Stato); Ok("impegno dalla chat", s.Impegno == "high", s.Impegno);
            Ricevitore.Segna(Ev("Stop", "a1"), t + 3); Ok("fine: verde", Leggi("a1", t + 3).Stato == "finito", Leggi("a1", t + 3).Stato);
            Visto.Segna("a1", t + 3); Ok("vista: si spegne", Leggi("a1", t + 4).Stato == "fermo", Leggi("a1", t + 4).Stato);
            bool tutte = true; for (int i = 0; i < 300; i++) { double x = t + i * 0.0137713; Visto.Segna("v", Nucleo.Leggi(Nucleo.Scrivi(new Mappa { ["x"] = x })).N("x") ?? 0); tutte &= Visto.Di("v", x) && !Visto.Di("v", x + 1); } Ok("vista: vale anche dopo aver riletto l'orario", tutte);
            Ricevitore.Segna(Ev("UserPromptSubmit", "a1", ("prompt", "Ancora")), t + 5); Ok("nuovo messaggio: si riaccende", Leggi("a1", t + 5).Stato == "lavorando");
            Ricevitore.Segna(Ev("StopFailure", "a1", ("error", "rate_limit")), t + 6); Ok("crediti finiti", Leggi("a1", t + 6).Stato == "crediti", Leggi("a1", t + 6).Stato);
            Ricevitore.Segna(Ev("SessionEnd", "a1"), t + 7); Ok("chat chiusa: sparisce", Stato("a1") == null); Ricevitore.Segna(Ev("Stop", "../../fuori"), t); Ok("nome di chat strano: ignorato", !Directory.GetFiles(Path.GetDirectoryName(Nucleo.Casa), "*fuori*", SearchOption.AllDirectories).Any());
        }
        static void StepETempi()
        {
            double t = Nucleo.Ora; object[] P(params string[] st) => st.Select((x, i) => (object)new Mappa { ["content"] = "Passo " + i, ["status"] = x }).ToArray();
            Ricevitore.Segna(Ev("UserPromptSubmit", "b", ("prompt", "x")), t); Ricevitore.Segna(Ev("PreToolUse", "b", ("tool_name", "TodoWrite"), ("tool_input", new Mappa { ["todos"] = P("in_progress", "pending", "pending", "pending") })), t); var s = Leggi("b", t + 1); Ok("quattro step", Dati.StepDi(s, t + 1).Count == 4, Dati.StepDi(s, t + 1).Count.ToString());
            Ricevitore.Segna(Ev("PreToolUse", "b", ("tool_name", "TodoWrite"), ("tool_input", new Mappa { ["todos"] = P("completed", "in_progress", "pending", "pending") })), t + 600); s = Leggi("b", t + 600); var st = Dati.StepDi(s, t + 600);
            Ok("primo finito, secondo in corso", st[0].F == 1 && st[1].InCorso, st[0].F + ""); var r = Dati.Resta(s, t + 600); Ok("quanto manca in totale", r.StartsWith("mancano circa") && r.EndsWith("min"), r); var f = Dati.Fine(s, t + 600); Ok("ora di fine", f.StartsWith("fine ") && f.Contains(":"), f); Ok("l'ora di fine non balla", Dati.Fine(s, t + 602) == f);
            Ricevitore.Segna(Ev("PreToolUse", "c", ("tool_name", "mcp__ccd_turn__update_plan"), ("tool_input", new Mappa { ["items"] = P("in_progress", "pending") })), t); Ricevitore.Segna(Ev("PreToolUse", "c", ("tool_name", "mcp__ccd_turn__update_plan"), ("tool_input", new Mappa { ["advance"] = true })), t + 5); st = Dati.StepDi(Leggi("c", t + 5), t + 5); Ok("lista dell'app Claude: avanti di uno", st.Count == 2 && st[0].F == 1 && st[1].InCorso, st.Count + "");
            var tanti = Enumerable.Range(0, 14).Select(i => new Step { T = "S" + i, F = i < 5 ? 1 : 0, InCorso = i == 5 }).ToList(); var q = Dati.Righe(tanti, 6); Ok("quattordici step in sei righe", q.Count == 6 && q[0].T.EndsWith("finiti") && q.Any(x => x.InCorso) && q[5].T.StartsWith("e altri ") && q[5].T.EndsWith(" in corso…"), string.Join("/", q.Select(x => x.T)));
        }
        static void Turni()
        {
            Ses S(string id, string st) => new Ses { Id = id, Titolo = id, Stato = st, Ts = Nucleo.Ora }; Dati.Sessioni = new List<Ses> { S("a", "lavorando"), S("b", "lavorando"), S("c", "lavorando"), S("d", "finito"), S("e", "fermo") };
            Ok("altre attive: senza finite e ferme", Dati.Altre.Count == 2, Dati.Altre.Count + ""); var v = Enumerable.Range(0, 3).Select(i => Dati.ATurno(i * Dati.Giro).s.Id).ToList(); Ok("media: si danno il cambio", v.Distinct().Count() == 3, string.Join(",", v)); Ok("media: ferma per 5 secondi", Dati.ATurno(5).s == Dati.ATurno(9.9).s);
            Dati.Sessioni = Dati.Sessioni.Take(1).ToList(); Ok("una sola: niente giro", Dati.ATurno(12).n == 1); Ok("tre altre: due righe ciascuna", Contenuto.Posti(3, 109) == (3, true)); Ok("dieci altre: cinque e il conto", Contenuto.Posti(10, 109) == (5, false)); Dati.Sessioni = new List<Ses>();
        }
        static void Operazioni(string c)
        {
            Opera A(string t) { var o = new Opera(); Dati.Avanza(o, t); return o; } var a = A("inizio\nAVANZAMENTO 34/79 clip · A014.mov\n"); Ok("avanzamento con conto", Math.Abs(a.F.Value - 34 / 79.0) < 1e-6 && a.Conta == "34/79 clip" && a.Nota == "A014.mov", a.Conta + "|" + a.Nota); Ok("avanzamento in percentuale", A("AVANZAMENTO 45%").F == 0.45); Ok("conteggio tra parentesi", A("[3/12] file").F == 0.25); Ok("percentuale di un programma", A("download 62.5%\r").F == 0.625);
            string N(string st, string so) => "x<task-notification><task-id>k1</task-id><status>" + st + "</status><summary>" + so + "</summary></task-notification>"; Ok("fine giusta", Dati.Esito(N("completed", "completed (exit code 0)"), "k1", out _) == "ok"); Ok("fine con errore", Dati.Esito(N("failed", "failed with exit code 1"), "k1", out _) == "errore"); Ok("fermata a mano", Dati.Esito(N("killed", ""), "k1", out _) == "interrotto"); Ok("ancora in corso", Dati.Esito("niente", "k1", out _) == null);
            double t = Nucleo.Ora; var tr = Path.Combine(c, "chat.jsonl"); File.WriteAllText(tr, "{}\n"); Ricevitore.Segna(Ev("PostToolUse", "op", ("tool_name", "Bash"), ("transcript_path", tr), ("tool_input", new Mappa { ["description"] = "Export clip" }), ("tool_response", new Mappa { ["backgroundTaskId"] = "k9" })), t - 300);
            Dati.LeggiLavori(); Ok("operazione in background vista", Dati.Lavori.Count == 1 && Dati.Lavori[0].T == "Export clip", Dati.Lavori.Count + ""); File.WriteAllText(tr, N("completed", "exit code 0").Replace("k1", "k9")); File.SetLastWriteTimeUtc(tr, DateTime.UtcNow.AddSeconds(5)); Dati.LeggiLavori(); Ok("finita: va nello storico", Dati.Lavori.Count == 0 && Dati.Storico.Count == 1 && Dati.Storico[0].Esito == "ok", Dati.Lavori.Count + "/" + Dati.Storico.Count); Dati.Storico = new List<Fatta>(); Dati.LeggiStorico(); Ok("lo storico resta dopo il riavvio", Dati.Storico.Count == 1);
            Ok("monitoraggio: titoli giusti", new[] { "Batteria che scende all'80%", "Monitoraggio CPU", "Controllo della memoria", "Tengo d'occhio il disco" }.All(Opera.Controlla) && !new[] { "Guardia batteria", "Controllo dell'audio", "Trascrizione CAM 1", "Export 79 clip", "Copia sul disco" }.Any(Opera.Controlla));
            Ok("monitoraggio: che cosa", Opera.Cosa("Monitoraggio della CPU") == "CPU" && Opera.Cosa("Controllo della memoria") == "memoria" && Opera.Cosa("Batteria che scende all'80%") == "batteria che scende all'80%", Opera.Cosa("Monitoraggio della CPU"));
            Ricevitore.Segna(Ev("PostToolUse", "mo", ("tool_name", "PowerShell"), ("transcript_path", tr), ("tool_input", new Mappa { ["description"] = "Contatori del PC", ["command"] = "while (1) { Get-Counter; Start-Sleep 60 }" }), ("tool_response", new Mappa { ["backgroundTaskId"] = "m1" })), t); Ricevitore.Segna(Ev("Stop", "mo"), t + 1); Dati.LeggiLavori(); var mo = Leggi("mo", t + 2);
            Ok("monitoraggio: icona e nome dal comando", mo.Icone.Any(i => i.Dove == "controlla" && i.Cosa == "contatori del PC") && Dati.Lavori.Any(l => l.Nome == "Monitora: contatori del PC"), string.Join(",", mo.Icone.Select(i => i.Dove + "=" + i.Cosa))); File.Delete(Path.Combine(Nucleo.Lavori, "m1.json")); Dati.LeggiLavori();
            var g = new Opera { Inizio = t - 1200, Mossa = t - 400 }; Ok("guardia: ferma da 6 minuti", Dati.Ferma(g, t)); g.Mossa = t - 60; Ok("guardia: si muove", !Dati.Ferma(g, t) && Dati.Guardata(g, t)); Ok("errore spiegato", Dati.Spiega(new Fatta { Esito = "errore", Coda = "OSError: [Errno 28] No space left on device" }).cosa.Contains("riempito"));
        }
        static void Collegamento()
        {
            var f = Ricevitore.Impostazioni; var suo = "{\"model\":\"opus\",\"hooks\":{\"Stop\":[{\"hooks\":[{\"type\":\"command\",\"command\":\"echo 'ciao' && dir > x\"}]}]},\"n\":[1,2.5,true,null]}"; File.WriteAllText(f, suo); var exe = @"C:\Users\Prova Uno\Semaforo.exe";
            Ricevitore.Collega(exe, true); var t = File.ReadAllText(f); Ok("collegato", Ricevitore.Collegato(exe)); Ok("quello che c'era resta uguale", t.Contains("echo 'ciao' && dir > x") && t.Contains("\"model\": \"opus\"") && t.Contains("2.5"), t.Primi(300)); Ok("senza passare dalla shell", t.Contains("\"--hook\"") && t.Contains("C:/Users/Prova Uno/Semaforo.exe")); Ricevitore.Collega(exe, true); Ok("due volte: niente doppioni", Nucleo.LeggiFile(f).M("hooks").L("Stop").Count == 2);
            Ricevitore.Collega(exe, false); Ok("scollegato: com'era prima", Nucleo.Scrivi(Nucleo.LeggiFile(f)) == Nucleo.Scrivi(Nucleo.Leggi(suo)), File.ReadAllText(f)); Ok("copia di sicurezza", File.Exists(f + ".prima-del-semaforo")); File.WriteAllText(f, "{rotto"); bool errore = false; try { Ricevitore.Collega(exe, true); } catch { errore = true; } Ok("file rotto: non lo tocca", errore && File.ReadAllText(f) == "{rotto"); File.Delete(f);
        }
        static void Contesto(string c)
        {
            var tr = Path.Combine(c, "ctx.jsonl"); string R(int n) => "{\"type\":\"assistant\",\"message\":{\"model\":\"claude-x\",\"usage\":{\"input_tokens\":" + n + ",\"output_tokens\":0}}}\n"; double t = Nucleo.Ora; File.WriteAllText(tr, R(50000)); Ricevitore.Segna(Ev("UserPromptSubmit", "k", ("prompt", "x"), ("transcript_path", tr)), t); var s = Leggi("k", t); Ok("contesto che resta", s.Contesto > 70 && s.Contesto < 76, s.Contesto + ""); Ok("ancora spazio: non chiede niente", Ricevitore.DaDire == "");
            File.WriteAllText(tr, R(170000)); Ricevitore.Segna(Ev("PostToolUse", "k", ("tool_name", "Read"), ("transcript_path", tr)), t + 60); Ok("quasi finito: chiede di salvare il punto", Ricevitore.DaDire.Contains("punto-k.md"), Ricevitore.DaDire.Primi(80)); Ricevitore.Segna(Ev("PostToolUse", "k", ("tool_name", "Read"), ("transcript_path", tr)), t + 120); Ok("lo chiede una volta sola", Ricevitore.DaDire == "");
            Directory.CreateDirectory(Ricevitore.CartellaPunti); File.WriteAllText(Path.Combine(Ricevitore.CartellaPunti, "punto-k.md"), "x"); File.SetLastWriteTimeUtc(Path.Combine(Ricevitore.CartellaPunti, "punto-k.md"), DateTime.UtcNow.AddMinutes(5)); Ricevitore.Segna(Ev("SessionStart", "k", ("source", "compact")), t + 130); Ok("dopo il riassunto: lo fa rileggere", Ricevitore.DaDire.Contains("leggilo prima di continuare"));
        }
        static void ChatApp(string c)
        {
            var d = Path.Combine(c, "app", "x"); Directory.CreateDirectory(d); File.WriteAllText(Path.Combine(d, "local_1.json"), "{\"cliSessionId\":\"z\",\"title\":\"Reel di Natale\",\"effort\":\"max\",\"ultracode\":true,\"lastFocusedAt\":1000}"); File.WriteAllText(Path.Combine(d, "local_2.json"), "{\"cliSessionId\":\"y\",\"title\":\"Vecchia\",\"isArchived\":true}"); AppClaude.Leggi(true); Ok("app Claude: titolo e impegno", AppClaude.Chat.Count == 1 && AppClaude.Chat["z"].Titolo == "Reel di Natale" && AppClaude.Chat["z"].Ultra && AppClaude.Chat["z"].Locale == "local_1", AppClaude.Chat.Count + ""); Ok("app Claude: chat aperta", AppClaude.Corrente == "z");
            var s = new Ses { Id = "z", NellApp = true, Ts = 100 }; Ok("vista: Claude davanti e mouse mosso", Visto.Guardata(s, "claude", 1, 110)); Ok("non vista: altro programma", !Visto.Guardata(s, "chrome", 1, 110)); Ok("non vista: mouse fermo da prima", !Visto.Guardata(s, "claude", 60, 110)); AppClaude.Chat = new Dictionary<string, AppClaude.Voce>();
        }
        static void Filtri()
        {
            var ora = new DateTime(2026, 12, 30, 12, 0, 0); Fatta F(DateTime d, double min, string e = "ok") => new Fatta { Titolo = "Export è pronto", Chat = "Reel", Sessione = "s", Esito = e, Inizio = Nucleo.Secondi(d), Fine = Nucleo.Secondi(d) + min * 60 }; var oggi = F(ora.AddHours(-3), 10); var notte = F(ora.Date.AddDays(-1).AddHours(23), 40, "errore"); bool P(Filtro f, Fatta x) => f.Passa(x, ora);
            Ok("filtro stato", P(new Filtro { Stato = 1 }, oggi) && !P(new Filtro { Stato = 1 }, notte) && P(new Filtro { Stato = 2 }, notte)); Ok("filtro data", P(new Filtro { Data = 1 }, oggi) && !P(new Filtro { Data = 1 }, notte) && P(new Filtro { Data = 2 }, notte)); Ok("filtro ora", P(new Filtro { Ora = 1 }, oggi) && P(new Filtro { Ora = 3 }, notte)); Ok("orario che passa la mezzanotte", P(new Filtro { Ora = 5, Dalle = 22, Alle = 6 }, notte) && !P(new Filtro { Ora = 5, Dalle = 22, Alle = 6 }, oggi)); Ok("filtro durata", P(new Filtro { Durata = 2 }, oggi) && P(new Filtro { Durata = 3 }, notte)); Ok("testo senza accenti", P(new Filtro { Testo = "reel e pronto" }, oggi) && !P(new Filtro { Testo = "matrimonio" }, oggi));
        }
        static void Stop()
        {
            (List<Riposo.Fai>, Riposo) C(Func<double, bool> fin, Func<double, bool> altro, string sid = "a") { var r = new Riposo { Sid = sid }; var v = new List<Riposo.Fai>(); for (double t = 0; t <= 100; t += 1) { var f = r.Giro(fin(t), altro(t), t); if (f != Riposo.Fai.niente) v.Add(f); } return (v, r); } bool U(List<Riposo.Fai> v, params Riposo.Fai[] w) => v.SequenceEqual(w);
            Ok("stop spento: niente", U(C(t => true, t => false, "").Item1)); Ok("lavora: aspetta", U(C(t => false, t => false).Item1)); var x = C(t => true, t => false); Ok("finita: avvisa e poi dorme una volta", U(x.Item1, Riposo.Fai.avvisa, Riposo.Fai.dormi) && !x.Item2.Acceso); Ok("altri lavori: aspetta", U(C(t => true, t => true).Item1)); Ok("riprende: annulla e resta acceso", U(C(t => t < 30, t => false).Item1, Riposo.Fai.avvisa, Riposo.Fai.annulla) && C(t => t < 30, t => false).Item2.Acceso);
            var r2 = new Riposo { Sid = "a" }; r2.Giro(true, false, 0); r2.Giro(true, false, 10); Ok("risveglio: niente stop", r2.Giro(true, false, 5000) == Riposo.Fai.lascia);
        }
        static void Letture_() { Dati.LeggiPc(); System.Threading.Thread.Sleep(1100); Dati.LeggiPc(); var p = Dati.Pc; Ok("memoria e disco veri", p.RamTotale > 1e9 && p.RamUsata > 1e8 && p.Totale > 1e9 && p.Liberi > 0, p.RamTotale + " " + p.Totale); Ok("GB come Esplora file", Nucleo.Peso(16.0 * 1073741824).StartsWith("16"), Nucleo.Peso(16.0 * 1073741824)); Ok("processore tra 0 e 1", p.Cpu >= 0 && p.Cpu <= 1, p.Cpu + ""); Ok("batteria gialla col risparmio", Contenuto.Tinta(new Batt { Pct = 76, Risparmio = true }) == G.Giallo && Contenuto.Tinta(new Batt { Pct = 5, Risparmio = true, InCarica = true }) == G.Giallo && Contenuto.Tinta(new Batt { Pct = 76 }) == G.Bianco && Contenuto.Tinta(new Batt { Pct = 5 }) == G.Rosso); Ok("rete collegata", Dati.Rete.Collegato, Dati.Rete.Nome); b.AppendLine($"     cpu {p.Cpu:0.00} ram {Nucleo.Peso(p.RamUsata)} di {Nucleo.Peso(p.RamTotale)} disco {Nucleo.Peso(p.Liberi)} liberi, rete {Dati.Rete.Nome}, batteria {Dati.Batt.Ce}"); foreach (var s in new[] { "finito", "giallo", "rosso", "errore", "punto" }) b.AppendLine("     suono " + s + ": " + (Path.GetFileName(Suoni.Trova(s) ?? "di sistema"))); }

        // MARK: foto
        static void Finti(bool una)
        {
            double t = Nucleo.Ora; Dati.Adesso = t; var nomi = new[] { "Leggere il copione", "Sincronizzare le camere", "Preparare l'anteprima", "Mettere i titoli", "Esportare", "Caricare sul Drive" };
            Ses S(string id, string n, string st, int fatti = -1, int tot = 0) => new Ses { Id = id, Titolo = n, Stato = st, Ts = t - 1100, Dal = t - 1100, Impegno = "high", Contesto = 85, Passi = Enumerable.Range(0, tot).Select(i => new Passo { T = nomi[i % 6], Stato = i < fatti ? "completed" : i == fatti ? "in_progress" : "pending", Dal = i <= fatti ? t - 1100 + i * 400 : (double?)null, Fatto = i < fatti ? t - 700 + i * 400 : (double?)null }).ToList() };
            var a = S("a", "Montaggio del reel", "lavorando", 2, 6); foreach (var (d, c) in new[] { ("skill", "montaggio"), ("mac", "A014 nel girato"), ("agisce", "copia i file"), ("guardia", ""), ("remoto", "") }) a.Icone.Add(new Icona { Dove = d, Cosa = c });
            Dati.Sessioni = una ? new List<Ses> { a } : new List<Ses> { a, S("b", "Sito nuovo", "giallo"), S("c", "Sottotitoli intervista", "lavorando", 1, 5), S("d", "Archivio foto", "operazione") }; Dati.Lavori = una ? new List<Opera> { new Opera { Id = "o", T = "Export 79 clip", Conta = "34/79 clip", Nota = "A014.mov", F = 0.43, Inizio = t - 900, Sessione = "a" } } : new List<Opera>();
            Dati.Storico = Enumerable.Range(0, 30).Select(i => new Fatta { Id = "f" + i, Titolo = new[] { "Export 79 clip", "Trascrizione intervista", "Copia sul disco" }[i % 3], Chat = "Montaggio del reel", Sessione = "a", Esito = i % 9 == 4 ? "errore" : i % 11 == 7 ? "interrotto" : "ok", Coda = i % 9 == 4 ? "OSError: [Errno 28] No space left on device" : "", Inizio = t - i * 21000 - 1500, Fine = t - i * 21000 - 200 }).OrderBy(f => f.Fine).ToList();
            Dati.Pc = new Mac { Cpu = .32, Gpu = .18, RamUsata = 9.8 * 1073741824, RamTotale = 16.0 * 1073741824, Scambio = 1.2 * 1073741824, Liberi = 212.0 * 1073741824, Totale = 476.0 * 1073741824 }; Dati.Rete = new Traffico { Giu = 4.2e6, Su = 6e5, Nome = "Wi-Fi", Collegato = true }; Dati.Batt = new Batt { Ce = true, Pct = 76, Minuti = 214, Watt = -11 };
            Dati.StoriaRete = Enumerable.Range(0, 120).Select(i => new Traffico { Giu = 4e6 * (1 + Math.Sin(i / 7.0)), Su = 8e5 * (1 + Math.Cos(i / 5.0)), Collegato = true }).ToList(); Dati.StoriaCpu = Enumerable.Range(0, 120).Select(i => .3 + .2 * Math.Sin(i / 9.0)).ToList();
        }
        public static int Foto(string c)
        {
            try
            {
                Directory.CreateDirectory(c); Nucleo.Casa = Path.Combine(c, "dati"); new Application(); G.Fermo = true; var fondo = new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#1F2E4A"), (Color)ColorConverter.ConvertFromString("#6B4550"), 35);
                FrameworkElement Tutti(params (Tipo, Misura)[][] col) { var r = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(20, 20, 0, 0) }; foreach (var q in col) { var p = new System.Windows.Controls.StackPanel { Margin = new Thickness(0, 0, 14, 0) }; foreach (var (t, m) in q) { var e = Contenuto.Cornice(t, m); e.Margin = new Thickness(0, 0, 0, 14); e.HorizontalAlignment = HorizontalAlignment.Left; p.Children.Add(e); } r.Children.Add(p); } return r; }
                Finti(true); G.Foto(Tutti(new[] { (Tipo.claude, Misura.grande) }, new[] { (Tipo.claude, Misura.media), (Tipo.risorse, Misura.media), (Tipo.rete, Misura.media) }, new[] { (Tipo.claude, Misura.piccola), (Tipo.batteria, Misura.piccola), (Tipo.risorse, Misura.piccola) }), Path.Combine(c, "1-dashboard.png"), 990, 600, fondo);
                G.Foto(Tutti(new[] { (Tipo.sessioni, Misura.grande), (Tipo.sessioni, Misura.media) }, new[] { (Tipo.storico, Misura.grande), (Tipo.storico, Misura.media) }, new[] { (Tipo.risorse, Misura.grande), (Tipo.batteria, Misura.media) }, new[] { (Tipo.rete, Misura.grande), (Tipo.rete, Misura.piccola) }), Path.Combine(c, "2-altri.png"), 1560, 590, fondo);
                Finti(false); Riposo.Io = new Riposo { Sid = "a" }; double t0 = Math.Floor(Nucleo.Ora / 20) * 20; var turni = new System.Windows.Controls.StackPanel { Margin = new Thickness(6, 20, 0, 0) }; for (int k = 0; k < 3; k++) { Dati.Adesso = t0 + k * 5; var e = Contenuto.Cornice(Tipo.claude, Misura.media); e.Margin = new Thickness(0, 0, 0, 14); turni.Children.Add(e); }
                Dati.Adesso = Nucleo.Ora; G.Foto(new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Children = { Tutti(new[] { (Tipo.claude, Misura.grande) }), turni } }, Path.Combine(c, "3-sessioni.png"), 800, 600, fondo);
                Finti(true); Riposo.Io = new Riposo(); Dati.Sessioni[0].Stato = "giallo"; Dati.Sessioni[0].Motivo = "chiede il permesso per usare il Terminale"; var g = Tutti(new[] { (Tipo.claude, Misura.grande) }); var gm = Tutti(new[] { (Tipo.claude, Misura.media), (Tipo.claude, Misura.piccola) }); Dati.Sessioni[0].Stato = "finito"; Dati.Lavori.Clear(); var v = Tutti(new[] { (Tipo.claude, Misura.grande) }); Dati.Sessioni.Clear(); var z = Tutti(new[] { (Tipo.claude, Misura.media), (Tipo.sessioni, Misura.media) });
                G.Foto(new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Children = { g, gm, v, z } }, Path.Combine(c, "4-stati.png"), 1620, 600, fondo);
                Finti(true); var s1 = Striscia.Disegna(48); s1.HorizontalAlignment = HorizontalAlignment.Left; var av = Avviso.Disegna("Stop tra un minuto", "Ho finito “Montaggio del reel”: metto il PC in stop.", "luna", null, ("Annulla lo stop", () => { }), () => { }); var av2 = Avviso.Disegna("Punto salvato", "Il contesto è quasi finito: Claude ha salvato dov'era arrivato e continua.", "contesto", null, null, () => { }); G.Foto(G.Pila(14, s1, av, av2).M(20, 20), Path.Combine(c, "5-striscia-avvisi.png"), 400, 330, fondo);
                void Monitora(bool tante) { Finti(true); var a = Dati.Sessioni[0]; a.Stato = "operazione"; a.Passi.Clear(); a.Icone.Clear(); foreach (var (d, q) in tante ? new[] { ("mac", "una foto"), ("guarda", "schermata"), ("controlla", "batteria che scende all'80%"), ("crea", "grafica"), ("guardia", "") } : new[] { ("controlla", "batteria che scende all'80%") }) a.Icone.Add(new Icona { Dove = d, Cosa = q }); Dati.Lavori = new List<Opera> { new Opera { Id = "m", T = "Batteria che scende all'80%", Monitora = "batteria che scende all'80%", Conta = "4/11 punti", F = .36, Inizio = Nucleo.Ora - 900, Sessione = "a" } }; }
                FrameworkElement Mon(bool tante) { Monitora(tante); var q = Striscia.Disegna(48); q.HorizontalAlignment = HorizontalAlignment.Left; return G.Riga(0, Tutti(new[] { (Tipo.claude, Misura.grande) }), SuSinistra(G.Pila(14, Contenuto.Cornice(Tipo.claude, Misura.media), q).M(0, 20))); } FrameworkElement SuSinistra(FrameworkElement x) { x.VerticalAlignment = VerticalAlignment.Top; return x; }
                G.Foto(G.Riga(20, Mon(true), Mon(false)), Path.Combine(c, "11-monitora.png"), 1620, 600, fondo);
                FrameworkElement Pile(bool risp) { Dati.Batt = new Batt { Ce = true, Pct = 76, Minuti = 214, Watt = -11, Risparmio = risp }; return Tutti(new[] { (Tipo.batteria, Misura.grande) }, new[] { (Tipo.batteria, Misura.media), (Tipo.batteria, Misura.piccola) }); }
                G.Foto(new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Children = { Pile(false), Pile(true) } }, Path.Combine(c, "10-batteria.png"), 1620, 420, fondo);
                foreach (var st in new[] { "lavorando", "giallo", "rosso", "finito", "operazione", "fermo" }) using (var q = Programma.Disegno(st, 64)) q.Save(Path.Combine(c, "icona-" + st + ".png"));
                Finti(true); var w = new FinestraStorico { ShowInTaskbar = false }; w.Show(); w.UpdateLayout(); w.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle); var cont = (FrameworkElement)w.Content; var rt = new System.Windows.Media.Imaging.RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, PixelFormats.Pbgra32); var dv = new DrawingVisual(); using (var dc = dv.RenderOpen()) dc.DrawRectangle(Brushes.WhiteSmoke, null, new Rect(0, 0, w.ActualWidth, w.ActualHeight)); rt.Render(dv); rt.Render(cont); var enc = new System.Windows.Media.Imaging.PngBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rt)); using (var fs = File.Create(Path.Combine(c, "6-storico.png"))) enc.Save(fs); w.Close();
                System.Windows.Forms.Application.EnableVisualStyles(); Finti(false); Riposo.Io = new Riposo { Sid = "a" };
                void Menu(System.Windows.Forms.ToolStripDropDown m, string n) { m.Show(new System.Drawing.Point(10, 10)); System.Windows.Forms.Application.DoEvents(); using (var q = new System.Drawing.Bitmap(m.Width, m.Height)) { m.DrawToBitmap(q, new System.Drawing.Rectangle(0, 0, m.Width, m.Height)); q.Save(Path.Combine(c, n)); } }
                var me = Programma.CreaMenu(Tipo.claude); Menu(me, "9-menu.png"); int k9 = 0; foreach (var v9 in me.Items.OfType<System.Windows.Forms.ToolStripMenuItem>().Where(x => x.HasDropDownItems).ToList()) { v9.ShowDropDown(); System.Windows.Forms.Application.DoEvents(); var dd = v9.DropDown; using (var q = new System.Drawing.Bitmap(dd.Width, dd.Height)) { dd.DrawToBitmap(q, new System.Drawing.Rectangle(0, 0, dd.Width, dd.Height)); q.Save(Path.Combine(c, "9-menu-" + ++k9 + ".png")); } } me.Close();
                return 0;
            }
            catch (Exception e) { File.WriteAllText(Path.Combine(c, "errore.txt"), e.ToString()); return 1; }
        }
    }
}
