// I riquadri sulla scrivania: contenuto di ognuno nelle tre misure, e la finestra che li tiene.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Semaforo
{
    enum Tipo { claude, sessioni, storico, risorse, rete, batteria }
    enum Misura { piccola, media, grande }

    static class Contenuto
    {
        public static readonly Dictionary<Tipo, string> Nomi = new Dictionary<Tipo, string> { [Tipo.claude] = "Dashboard di Claude", [Tipo.sessioni] = "Sessioni", [Tipo.storico] = "Storico", [Tipo.risorse] = "Risorse del PC", [Tipo.rete] = "Internet", [Tipo.batteria] = "Batteria" };
        public static Size Grandezza(Tipo t, Misura m) => m == Misura.piccola ? new Size(170, 170) : m == Misura.media ? new Size(364, 170) : new Size(364, t == Tipo.claude ? 558 : 364);
        public static Action<string> Fai = s => { };
        static string Pct(double f) => (int)Math.Round(f * 100) + "%";
        static readonly Dictionary<string, string> parole = new Dictionary<string, string> { ["lavorando"] = "Al lavoro", ["finito"] = "Finita", ["giallo"] = "Ti chiede un permesso", ["rosso"] = "Le serve il PC", ["operazione"] = "Finita, un'operazione continua", ["errore"] = "Ferma per un errore", ["crediti"] = "Crediti finiti" };
        public static readonly Dictionary<string, string> Frasi = new Dictionary<string, string> { ["lavorando"] = "Sto lavorando", ["finito"] = "Ho finito, tocca a te", ["giallo"] = "Mi serve una risposta", ["rosso"] = "Mi serve il PC", ["operazione"] = "Puoi scrivermi", ["errore"] = "Errore", ["crediti"] = "Crediti finiti" };
        public static string Frase(Ses s) => s != null && Frasi.TryGetValue(s.Stato, out var f) ? f : "Inattivo";
        /// Lo step in corso, se c'è.
        public static string Azione(Ses s) => s == null ? "" : s.Passi.FirstOrDefault(p => p.Stato == "in_progress" && s.Lavora)?.T ?? "";
        /// Perché aspetta te o si è fermata.
        static string Motivo(Ses s) => s == null || s.Motivo == "" || !(s.Stato == "giallo" || s.Stato == "rosso" || s.Stato == "errore" || s.Stato == "crediti") ? "" : Maiuscola(s.Motivo);
        static bool Chiama(Ses s) => s != null && (s.Stato == "giallo" || s.Stato == "rosso");
        static string Maiuscola(string s) => s == "" ? s : char.ToUpper(s[0]) + s.Substring(1);
        public const string Battito = "waveform.path.ecg";      // Claude sta monitorando qualcosa
        static readonly Dictionary<string, (string, string)> strumenti = new Dictionary<string, (string, string)> { ["skill"] = ("skill", "Skill in uso"), ["mac"] = ("magnifyingglass", "Cerca nel PC"), ["rete"] = ("globe", "Su Internet"), ["servizio"] = ("link", "Servizio"), ["agisce"] = ("terminale", "Agisce sul PC"), ["guarda"] = ("photo.fill", "Guarda"), ["crea"] = ("stelle", "Crea"), ["controlla"] = (Battito, "Monitora"), ["scarica"] = ("scarica", "Scarica"), ["guardia"] = ("eye.fill", "Guardia"), ["remoto"] = ("telefono", "Remote Control"), ["luna"] = ("luna", "Stop a fine sessione") };
        static FrameworkElement Spazio(double w, double h, UIElement x) { var g = new Grid { Width = w, Height = h }; g.Children.Add(x); return g; }
        static FrameworkElement Testa(FrameworkElement ic, string t, string dx) => G.Estremi(G.Riga(8, Spazio(18, 18, ic), G.T(t, 13, null, FontWeights.SemiBold)), G.N(dx, 12, G.Tenue));
        /// Sopra il contenuto, in fondo i tasti: il fondo non si sposta mai.
        static FrameworkElement Quadro(FrameworkElement su, FrameworkElement giu = null) { var d = new DockPanel { LastChildFill = true }; if (giu != null) { DockPanel.SetDock(giu, Dock.Bottom); d.Children.Add(giu); } su.VerticalAlignment = VerticalAlignment.Top; d.Children.Add(su); return d; }

        public static FrameworkElement Fai_(Tipo t, Misura m)
        {
            switch (t) { case Tipo.claude: return Dash(m); case Tipo.sessioni: return Sessioni(m); case Tipo.storico: return Storico(m); case Tipo.risorse: return Risorse(m); case Tipo.rete: return Rete(m); default: return Batteria(m); }
        }
        public static Border Cornice(Tipo t, Misura m)
        {
            var g = Grandezza(t, m); var f = new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#F22B2B2C"), (Color)ColorConverter.ConvertFromString("#F21D1D1E"), 90);
            return new Border { Width = g.Width, Height = g.Height, CornerRadius = new CornerRadius(24), Background = f, BorderBrush = G.P("#FFFFFF", 0.14), BorderThickness = new Thickness(1), Padding = new Thickness(15), Child = Fai_(t, m), ClipToBounds = true, SnapsToDevicePixels = true };
        }

        static FrameworkElement Voce(Icona i, bool breve)
        {
            var (ic, nome) = strumenti.TryGetValue(i.Dove, out var x) ? x : ("terminale", i.Dove); var cella = Spazio(18, 19, G.IcS(ic));
            return breve ? new DockPanel { Children = { cella, G.N(i.Cosa == "" ? nome : i.Cosa, 11.5).M(8) } } : new DockPanel { Children = { cella, G.T(nome, 11.5, null, FontWeights.Medium).M(8), G.T(i.Cosa, 11, G.Tenue).M(8) } };
        }
        /// Tutte le icone in uno spazio che non cambia mai: più sono, più colonne. Nel riquadro medio, se sono tante, restano solo i disegni.
        static FrameworkElement Strumenti(List<Icona> v, double alto, int righe, bool solo)
        {
            var g = new Grid { Height = alto, VerticalAlignment = VerticalAlignment.Top }; if (v.Count == 0) { if (!solo) g.Children.Add(SuInAlto(G.T("Nessuno strumento in uso", 12, G.Tenue))); return g; }
            bool soli = solo && v.Count > righe * 2; int k = soli ? 9 : v.Count <= righe ? 1 : v.Count <= righe * 2 ? 2 : 3, f = Math.Max(righe, (v.Count + k - 1) / k);
            for (int i = 0; i < k; i++) g.ColumnDefinitions.Add(new ColumnDefinition()); for (int i = 0; i < f; i++) g.RowDefinitions.Add(new RowDefinition());
            for (int i = 0; i < v.Count; i++) { var e = soli ? Spazio(18, 13, G.IcS(strumenti.TryGetValue(v[i].Dove, out var x) ? x.Item1 : "terminale")) : Voce(v[i], k > 1); if (soli) e.HorizontalAlignment = HorizontalAlignment.Left; e.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(e, i % k); Grid.SetRow(e, i / k); g.Children.Add(e); }
            return g;
        }
        static T SuInAlto<T>(T f) where T : FrameworkElement { f.VerticalAlignment = VerticalAlignment.Top; return f; }
        static FrameworkElement Impegno(Ses s)
        {
            var (ic, t) = s == null ? ("", "") : s.Impegno == "low" ? ("leaf.fill", "Impegno basso") : s.Impegno == "medium" ? ("", "Impegno medio") : s.Impegno == "high" ? ("fiamma", "Impegno alto") : s.Impegno == "xhigh" ? ("bolt.fill", "Impegno Extra") : s.Impegno == "max" ? ("bolt.fill", "Impegno Max") : ("", "");
            if (s != null && s.Ultra) { ic = "atomo"; t = t == "" ? "Ultracode" : t + " · Ultracode"; } if (t == "") return null;
            return G.Riga(6, Spazio(16, 14, ic == "" ? G.Simbolo("\uEC4A", 12) : G.IcS(ic, 12)), G.N(t, 12));
        }
        static FrameworkElement Contesto(Ses s, double w)
        {
            var c = s?.Contesto == null ? G.Tenue : s.Contesto <= 20 ? G.Giallo : G.Blu;
            return G.Pila(4, G.Estremi(G.Riga(6, G.Simbolo("\uE8BD", 11, c), G.N("Contesto", 12, G.Tenue)), G.N(s?.Contesto == null ? "–" : Pct(s.Contesto.Value / 100), 13.5, c)), G.Barra("ctx" + w, (s?.Contesto ?? 0) / 100, c, w, 5), G.N("prima del riassunto", 10.5, G.Tenue));
        }
        static FrameworkElement RigaOpera(Opera o, double w) => G.Pila(6, o.Monitora != "" || o.Scarica ? G.Estremi(new DockPanel { Children = { Spazio(18, 17, G.IcS(o.Scarica ? "scarica" : Battito)), G.T(o.Nome, 12.5).M(8) } }, G.N(o.F != null ? Pct(o.F.Value) : "", 12.5)) : G.Estremi(G.T(o.Nota == "" ? o.T : o.T + ": " + o.Nota, 12.5), G.N(o.Conta != "" ? o.Conta : o.F != null ? Pct(o.F.Value) : "", 12.5)), G.Barra("op" + o.Id + w, o.F ?? 0, G.Celeste, w));
        /// Altre sessioni attive: due righe ciascuna se ci stanno, altrimenti una; quelle che non entrano si contano.
        public static (int, bool) Posti(int n, double alto) { if (n * 35 <= alto) return (n, true); int k = (int)(alto / 18); return (n <= k ? n : k - 1, false); }
        static readonly Dictionary<string, string> corte = new Dictionary<string, string> { ["lavorando"] = "Al lavoro", ["giallo"] = "Ti aspetta", ["rosso"] = "Le serve il PC", ["operazione"] = "Operazione in corso", ["errore"] = "Errore", ["crediti"] = "Crediti finiti" };
        static FrameworkElement AltreSessioni(List<Ses> v, double alto, double ora)
        {
            var (k, larga) = Posti(v.Count, alto); var p = new StackPanel();
            foreach (var s in v.Take(k))
            {
                var st = Dati.StepDi(s, ora); var punto = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Fill = G.LuceDi(s.Stato).colore ?? G.Tenue };
                UIElement dx = s.Stato == "lavorando" && st.Count > 0 ? G.Riga(6, G.Barra("al" + s.Id, st.Average(x => x.F), G.Luce, 84, 4), new Grid { Width = 38, Children = { Destra(G.N(Pct(st.Average(x => x.F)), 11.5)) } }) : larga ? (UIElement)new Grid() : G.T(corte.TryGetValue(s.Stato, out var c) ? c : "", 11, G.Tenue);
                var uno = new Grid { Height = 18, Children = { G.Estremi(G.Riga(8, Spazio(12, 12, punto), G.T(s.Titolo, 11.5, null, FontWeights.SemiBold)), dx) } };
                var r = new StackPanel { Height = larga ? 35 : 18, Background = Brushes.Transparent, Cursor = Cursors.Hand, Children = { uno } }; if (larga) r.Children.Add(G.T(Parole(s), 11, G.Tenue).M(20)); var id = s.Id; G.Clic(r, () => Fai("chat:" + id)); p.Children.Add(r);
            }
            if (k < v.Count) p.Children.Add(G.T("e altre " + (v.Count - k) + " in corso…", 11.5, G.Tenue).M(20, 1)); return p;
        }
        static string Parole(Ses s) { var p = parole.TryGetValue(s.Stato, out var x) ? x : "Ferma"; var a = Azione(s); return s.Stato == "lavorando" && a != "" ? p + " · " + a : p; }
        /// Il Mac o il PC va in stop da solo a fine sessione.
        static string Stop(Ses s) => !Riposo.Io.Acceso ? "" : Riposo.Io.Scade != null ? "Stop tra un minuto" : "Stop a fine sessione";
        static FrameworkElement Dash(Misura m)
        {
            double ora = Dati.Ora; var (s, turno, quante) = m == Misura.media ? Dati.ATurno(ora) : (Dati.Corrente, 0, 1); var altre = m == Misura.grande ? Dati.Altre : new List<Ses>(); var st = Dati.StepDi(s, ora); string stato = s?.Stato ?? "fermo", motivo = Motivo(s), resta = Dati.Resta(s, ora), fine = Dati.Fine(s, ora); double tot = st.Count == 0 ? 0 : st.Average(x => x.F); int n = Math.Min(st.Count, st.Count(x => x.F >= 1) + 1);
            string passo = st.Count == 0 ? "" : "Passo " + n + " di " + st.Count + ": " + (st.FirstOrDefault(x => x.InCorso)?.T ?? "");
            string dal = s == null || s.Dal == 0 ? "" : s.Lavora ? "da " + Nucleo.Tempo(ora - s.Dal) : ora - s.Dal < 60 ? "adesso" : Nucleo.Tempo(ora - s.Dal) + " fa";
            if (m == Misura.piccola)
            {
                var r = Dati.Resta(s, ora, true); var a = SuInAlto(G.T(motivo != "" ? motivo : s?.Titolo ?? "", 11, G.Tenue, null, true)); a.MaxHeight = r == "" ? 46 : 31;
                var breve = s == null ? "Inattivo" : stato == "lavorando" ? "Lavoro" : stato == "finito" ? "Finito" : Chiama(s) ? "Tocca a te" : Frase(s);
                return new DockPanel { Children = { G.Semaforo(stato, 138), Quadro(G.Pila(4, G.T(breve, 13.5, null, FontWeights.Bold, true), a, r == "" ? null : G.N(r, 11.5)), st.Count == 0 ? null : G.N(Pct(tot), 20)).M(11) } };
            }
            if (m == Misura.media)
            {
                var su = G.Pila(5, G.Estremi(quante < 2 ? (UIElement)G.T(Frase(s), 15, null, FontWeights.Bold) : G.Riga(9, G.T(Frase(s), 15, null, FontWeights.Bold), G.Riga(3, Enumerable.Range(0, Math.Min(quante, 9)).Select(i => (UIElement)new System.Windows.Shapes.Ellipse { Width = 4.5, Height = 4.5, VerticalAlignment = VerticalAlignment.Center, Fill = G.P("#FFFFFF", i == Math.Min(turno, 8) ? 0.9 : 0.28) }).ToArray())), st.Count == 0 ? null : G.Riga(8, G.N(n + " di " + st.Count, 13, G.Tenue), G.N(Pct(tot), 15))), G.Estremi(G.T(motivo != "" ? motivo : s?.Titolo ?? "", 12, G.Tenue), G.N(Dati.Resta(s, ora, true), 12.5)));
                if (st.Count > 0) { su.Children.Add(G.Barra("dm", tot, G.Luce, 259).M(0, 6)); int k = Math.Max(1, Math.Min(st.Count, 23)); double w = (259.0 - 3 * (k - 1)) / k; su.Children.Add(G.Riga(3, Enumerable.Range(0, k).Select(i => { var g = st.Skip(i * st.Count / k).Take((i + 1) * st.Count / k - i * st.Count / k).ToList(); return (UIElement)G.Barra("dm" + i + "/" + k, g.Average(x => x.F), G.Luce, w, 3.5); }).ToArray()).M(0, 5)); }
                else if (quante > 1) su.Children.Add(new Grid { Height = 20 });
                if (s != null) su.Children.Add(Strumenti(Riposo.Io.Acceso ? s.Icone.Concat(new[] { new Icona { Dove = "luna", Cosa = "" } }).ToList() : s.Icone, 40, 2, true).M(0, 6));
                var giu = G.Estremi(s?.Contesto == null ? (UIElement)new Grid() : G.Riga(5, G.Simbolo("\uE8BD", 11, s.Contesto <= 20 ? G.Giallo : G.Blu), G.N(Pct(s.Contesto.Value / 100), 13, s.Contesto <= 20 ? G.Giallo : G.Blu)), G.N(fine, 12.5));
                return new DockPanel { Children = { G.Semaforo(stato, 138), Quadro(su, giu).M(15) } };
            }
            // testata: le scritte stanno dentro l'altezza del semaforo, prima riga in cima e ultima in fondo
            FrameworkElement testo;
            if (s == null) testo = G.T("Inattivo", 19, null, FontWeights.Bold);
            else
            {
                var mot = motivo == "" ? null : G.T(motivo, 12, G.Tenue, null, true); if (mot != null) mot.MaxHeight = 32; var imp = Impegno(s); if (imp != null) imp.Margin = new Thickness(0, motivo == "" ? 5 : 2, 0, 0);
                FrameworkElement P() => G.N("·", 12, G.Tenue);
                var tempo = G.Riga(5, G.N(dal, 12, G.Tenue), resta == "" ? null : P(), resta == "" ? null : G.N(resta, 12, resta.StartsWith("calcolo") ? G.Tenue : G.Bianco), fine == "" ? null : P(), fine == "" ? null : G.N(fine, 12));
                var luna = Stop(s) == "" ? null : G.Riga(6, Spazio(16, 14, G.IcS("luna", 12)), G.N(Stop(s), 12)); if (luna != null && mot != null) mot.MaxHeight = 16;
                testo = Quadro(G.Pila(1, G.T(Frase(s), 19, null, FontWeights.Bold), G.T(s.Titolo, 13, null, FontWeights.Medium), imp), G.Pila(2, mot, luna, tempo));
            }
            var alto = new DockPanel { Height = 118, Children = { G.Semaforo(stato, 118), testo.M(15) } };
            var lav = Dati.Lavori.Take(st.Count > 0 ? 1 : 2).ToList(); var mezzo = new StackPanel { Height = 146 };
            if (st.Count == 0 && lav.Count == 0 && altre.Count == 0) mezzo.Children.Add(G.T(s != null && s.Lavora ? "Nessuno step per questo lavoro" : "Nessun lavoro in corso", 12, G.Tenue));
            if (st.Count > 0)
            {
                mezzo.Children.Add(G.Estremi(G.T(passo, 12.5), G.N(Pct(tot), 12.5))); mezzo.Children.Add(G.Barra("dash", tot, G.Luce, 332).M(0, 6, 0, 4)); var q = altre.Count > 0 ? new List<Step>() : Dati.Righe(st, lav.Count > 0 ? 4 : 6);
                for (int i = 0; i < q.Count; i++) { var x = q[i]; var c = x.InCorso ? G.Bianco : G.Tenue; mezzo.Children.Add(new Grid { Height = 18, Children = { G.Estremi(G.T(x.T, 11.5, c, x.InCorso ? FontWeights.SemiBold : FontWeights.Normal), G.Riga(6, G.Barra("st" + i, x.F, x.InCorso ? G.Luce : G.P("#D6DCEB", 0.6), 84, 4), new Grid { Width = 38, Children = { Destra(G.N((x.Stima ? "~" : "") + Pct(x.F), 11.5, c)) } })) } }); }
            }
            foreach (var o in lav) mezzo.Children.Add(RigaOpera(o, 332).M(0, mezzo.Children.Count > 0 ? 8 : 0));
            if (altre.Count > 0) mezzo.Children.Add(AltreSessioni(altre, 146 - 37 * ((st.Count > 0 ? 1 : 0) + lav.Count), ora).M(0, mezzo.Children.Count > 0 ? 6 : 0));
            var primo = Chiama(s) ? G.Tasto("\uE97A", "Rispondi", () => Fai("apri"), 26, true) : G.Tasto("\uE8A7", s == null ? "Apri Claude" : "Apri la chat", () => Fai("apri"));
            return Quadro(G.Pila(13, alto, G.Filo(), mezzo, G.Filo(), Strumenti(s == null ? new List<Icona>() : s.Icone.Where(i => (i.Dove != "controlla" || lav.All(l => l.Monitora == "")) && (i.Dove != "scarica" || lav.All(l => !l.Scarica))).ToList(), 78, 4, false), G.Filo(), Contesto(s, 332)), G.Colonne(8, primo, G.Tasto("\uE710", "Nuova chat", () => Fai("nuova")), G.Tasto("\uE945", "Crea skill", () => Fai("skill"))));
        }
        static T Destra<T>(T f) where T : FrameworkElement { f.HorizontalAlignment = HorizontalAlignment.Right; return f; }

        static FrameworkElement RigaSes(Ses s, double h)
        {
            var c = G.LuceDi(s.Stato).colore ?? G.Tenue; bool chiama = s.Stato == "giallo" || s.Stato == "rosso"; var p = parole.TryGetValue(s.Stato, out var x) ? x : "Ferma"; if (s.Stato == "lavorando" && Azione(s) != "") p += " · " + Azione(s);
            return new DockPanel { Height = h, Children = { new Border { Width = 4, Height = 30, CornerRadius = new CornerRadius(2), Background = c, VerticalAlignment = VerticalAlignment.Center }, G.Estremi(G.Pila(1, G.T(s.Titolo, 12.5, null, FontWeights.SemiBold), G.T(p, 11.5, chiama ? G.Giallo : G.Tenue)), G.N(Nucleo.Data(s.Ts).ToString("HH:mm"), 12, G.Tenue)).M(11) } };
        }
        static FrameworkElement Sessioni(Misura m)
        {
            var v = Dati.Vive.OrderBy(s => s.Stato == "giallo" || s.Stato == "rosso" ? 0 : 1).ToList(); int al = v.Count(s => s.Lavora); var ic = G.Ic("ritroso", 16); var tasti = G.Tasto("\uE710", "Nuova chat", () => Fai("nuova"));
            if (m == Misura.piccola) { var a = v.FirstOrDefault(s => s.Stato == "giallo" || s.Stato == "rosso"); return Quadro(G.Pila(8, Testa(ic, "Sessioni", ""), G.Riga(7, G.N(al.ToString(), 30, null, FontWeights.Bold), G.T("al lavoro", 12, G.Tenue).M(0, 10))), a == null ? null : G.Pila(1, G.T("Ti aspetta", 11.5, G.Giallo), G.T(a.Titolo, 11.5, null, FontWeights.SemiBold))); }
            int n = m == Misura.media ? 2 : 5; var p = new StackPanel(); p.Children.Add(Testa(ic, "Sessioni", al > 0 ? al + " al lavoro" : v.Count > n ? "altre " + (v.Count - n) : "").M(0, 0, 0, m == Misura.media ? 2 : 8)); if (v.Count == 0) p.Children.Add(G.T("Nessuna chat attiva", 12.5, G.Tenue).M(0, 14));
            foreach (var s in v.Take(n)) { if (p.Children.Count > 1) p.Children.Add(G.Filo()); p.Children.Add(RigaSes(s, m == Misura.media ? 41 : 48)); } return Quadro(p, tasti);
        }
        static FrameworkElement Storico(Misura m)
        {
            var oggi = Nucleo.Data(Dati.Ora).Date; var ic = G.Simbolo("\uE81C", 15); var giorni = Enumerable.Range(0, 7).Select(i => oggi.AddDays(i - 6)).Select(g => (g, tutte: Dati.Storico.Where(f => Nucleo.Data(f.Fine).Date == g).ToList())).ToList(); int max = Math.Max(1, giorni.Max(g => g.tutte.Count));
            FrameworkElement Colonne(double alto, double spazio, bool breve) => G.Colonne(spazio, giorni.Select(g => { int e = g.tutte.Count(f => f.Esito == "errore"), b = g.tutte.Count - e; var c = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom }; void Pezzo(int k, Brush q) { if (k > 0) c.Children.Add(new Border { Height = Math.Max(3, alto * k / max), Background = q, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 0, 0, 2) }); } Pezzo(e, G.Rosso); Pezzo(b, g.g == oggi ? G.Bianco : G.P("#8A8A8C")); var t = G.N(breve ? g.g.ToString("ddd", Nucleo.It).Substring(0, 1).ToUpper() : g.g == oggi ? "oggi" : g.g.ToString("ddd", Nucleo.It), 11, g.g == oggi ? G.Bianco : G.Tenue); t.HorizontalAlignment = HorizontalAlignment.Center; return (UIElement)G.Pila(2, new Grid { Height = alto + 6, Children = { c } }, t); }).ToArray());
            FrameworkElement Riga(Fatta f, bool durata) => new DockPanel { Height = durata ? 30 : 26, Children = { Spazio(18, 16, G.Simbolo(f.Esito == "errore" ? "\uE711" : f.Esito == "ok" ? "\uE73E" : "\uE738", 11, f.Esito == "errore" ? G.Rosso : G.Bianco)), G.Estremi(G.T(f.Titolo, 12), G.Riga(12, durata ? G.N(Nucleo.Tempo(f.Durata), 12, G.Tenue) : null, G.N(Nucleo.Data(f.Fine).ToString("HH:mm"), 12))).M(8) } };
            int errori = giorni.Sum(g => g.tutte.Count(f => f.Esito == "errore")); var ultime = Enumerable.Reverse(Dati.Storico).Take(4).ToList(); FrameworkElement r;
            if (m == Misura.piccola) r = Quadro(G.Pila(4, Testa(ic, "Storico", ""), G.Riga(6, G.N(giorni.Last().tutte.Count.ToString(), 20, null, FontWeights.Bold), G.T("oggi", 12, G.Tenue).M(0, 4))), Colonne(48, 5, true));
            else if (m == Misura.media) { var l = new StackPanel(); foreach (var f in ultime) l.Children.Add(Riga(f, false)); r = Quadro(G.Pila(6, Testa(ic, "Storico", errori == 0 ? "nessun errore in 7 giorni" : errori == 1 ? "1 errore in 7 giorni" : errori + " errori in 7 giorni"), new DockPanel { Children = { new Grid { Width = 122, Children = { Colonne(76, 5, true) } }, l.M(18) } })); }
            else { var l = new StackPanel(); foreach (var f in ultime) l.Children.Add(Riga(f, true)); return Quadro(G.Pila(9, Testa(ic, "Storico", "ultimi 7 giorni"), Colonne(66, 12, false), G.Filo(), l), G.Tasto("\uE8FD", "Apri lo storico", () => Fai("storico"))); }
            var tutto = new Border { Background = Brushes.Transparent, Child = r, Cursor = Cursors.Hand }; G.Clic(tutto, () => Fai("storico")); return tutto;
        }
        static FrameworkElement Risorse(Misura m)
        {
            var p = Dati.Pc; double ram = p.RamTotale > 0 ? p.RamUsata / p.RamTotale : 0, ssd = p.Totale > 0 ? 1 - p.Liberi / p.Totale : 0; bool stretto = m == Misura.piccola; Brush C(double v, double a, double r) => v >= r ? G.Rosso : v >= a ? G.Arancio : G.Bianco;
            FrameworkElement R(string ic, string n, double v, string t, string d, Brush c) { var g = new Grid { Height = 27.6 }; g.Children.Add(stretto ? new DockPanel { Children = { Spazio(18, 18, G.Ic(ic, 15)), G.Estremi(G.Barra("r" + ic + m, v, c, 48, 5).M(8), G.N(t, 12)) } } : new DockPanel { Children = { Spazio(18, 18, G.Ic(ic, 16)), new Grid { Width = 66, Children = { G.T(n, 12.5) } }.M(10), G.Barra("r" + ic + m, v, c, 134).M(4), Destra(G.Riga(8, new Grid { Width = 54, Children = { Destra(G.N(t, 13)) } }, new Grid { Width = 36, Children = { G.N(d, 12, G.Tenue) } })) } }); return g; }
            var righe = G.Pila(0, R("r-cpu", "CPU", p.Cpu, Pct(p.Cpu), "", C(p.Cpu, .7, .9)), R("r-gpu", "GPU", Math.Max(0, p.Gpu), p.Gpu < 0 ? "–" : Pct(p.Gpu), "", C(p.Gpu, .8, .95)), R("r-ram", "RAM", ram, Nucleo.Peso(p.RamUsata), "di " + (int)Math.Round(p.RamTotale / 1073741824.0), C(ram, .8, .92)), R("r-scambio", "Scambio", p.Scambio / 8e9, Nucleo.Peso(p.Scambio), "", C(p.Scambio / 8e9, .6, .9)), R("r-ssd", "Disco", ssd, Nucleo.Peso(p.Liberi), "liberi", C(ssd, .85, .95)));
            if (m != Misura.grande) return righe; return G.Pila(12, righe, G.Filo(), G.Estremi(G.T("Processore", 12.5, null, FontWeights.SemiBold), G.N("ultimi 2 minuti · massimo " + Pct(Dati.StoriaCpu.DefaultIfEmpty(0).Max()), 12, G.Tenue)), G.Grafico(Dati.StoriaCpu, 120, Math.Max(0.2, Dati.StoriaCpu.DefaultIfEmpty(0).Max()), G.Bianco, 332, 110, true));
        }
        static (string, string) Vel(double b) { var v = Nucleo.Peso(b).Split(' '); return (v[0], v[1] + "/s"); }
        static FrameworkElement Rete(Misura m)
        {
            var r = Dati.Rete; var ic = G.Ic("globe", 16, G.Bianco); var giu = Dati.StoriaRete.Select(x => x.Giu).ToList(); var su = Dati.StoriaRete.Select(x => x.Su).ToList(); double max = Math.Max(2e4, giu.Concat(su).DefaultIfEmpty(0).Max());
            if (!r.Collegato) return G.Pila(12, Testa(ic, "Internet", ""), G.T("Senza connessione", 14, G.Arancio, FontWeights.SemiBold));
            FrameworkElement V(string f, double b, Brush c, double d) { var (n, u) = Vel(b); return G.Riga(5, G.Simbolo(f, d * 0.55, c), G.N(n, d, null, FontWeights.Bold), G.N(u, 12, G.Tenue).M(0, d * 0.35)); }
            Grid Doppio(double w, double h) => new Grid { Width = w, Height = h, Children = { G.Grafico(giu, 120, max, G.Arancio, w, h), G.Grafico(su, 120, max, G.Verde, w, h) } };
            if (m == Misura.piccola) return Quadro(G.Pila(4, Testa(ic, "Internet", ""), V("\uE74B", r.Giu, G.Arancio, 18), V("\uE74A", r.Su, G.Verde, 18)), Doppio(138, 38));
            if (m == Misura.media) return Quadro(G.Pila(8, Testa(ic, "Internet", r.Nome), G.Colonne(8, V("\uE74B", r.Giu, G.Arancio, 26), V("\uE74A", r.Su, G.Verde, 26))), Doppio(332, 52));
            FrameworkElement Meta(string n, string f, double b, Brush c, List<double> v) => G.Pila(6, G.Estremi(V(f, b, c, 26), G.N(n + " · massimo " + string.Join(" ", new[] { Vel(v.DefaultIfEmpty(0).Max()) }.Select(x => x.Item1 + " " + x.Item2)), 12, G.Tenue)), G.Grafico(v, 120, Math.Max(2e4, v.DefaultIfEmpty(0).Max()), c, 332, 84, true));
            return G.Pila(12, Testa(ic, "Internet", r.Nome), Meta("Download", "\uE74B", r.Giu, G.Arancio, giu), G.Filo(), Meta("Upload", "\uE74A", r.Su, G.Verde, su));
        }
        /// Col risparmio energetico è gialla: vale anche in carica e quando è quasi scarica.
        public static Brush Tinta(Batt b) => b.Risparmio ? G.Giallo : b.InCarica ? G.Verde : b.Pct <= 10 ? G.Rosso : b.Pct <= 20 ? G.Arancio : G.Bianco;
        static FrameworkElement Batteria(Misura m)
        {
            var b = Dati.Batt; var c = Tinta(b); string stato = b.InCarica ? "In carica" : b.Attaccata ? "Con l'alimentatore" : "A batteria", resta = !b.Attaccata && b.Minuti > 0 ? "restano " + Nucleo.Tempo(b.Minuti * 60) : "";
            if (!b.Ce) return G.Pila(12, G.T("Batteria", 13, null, FontWeights.SemiBold), G.T("Questo PC non ha la batteria", 12, G.Tenue, null, true));
            double w = m == Misura.piccola ? 138 : 332; var su = G.Pila(8, G.Estremi(G.N(b.Pct + "%", 36, null, FontWeights.Bold), b.Attaccata ? G.Ic("bolt.fill", 18, G.Bianco) : null), G.Barra("batt" + m, b.Pct / 100.0, c, w, m == Misura.piccola ? 16 : 10), G.T(stato, 13, null, FontWeights.SemiBold), G.N(resta, 12, G.Tenue));
            return Quadro(su, b.Watt == 0 ? null : G.N((b.Watt > 0 ? "entrano " : "consuma ") + Math.Abs(b.Watt).ToString("0.#", Nucleo.It) + " W", 12, G.Tenue));
        }
    }

    /// Una finestra senza bordi al livello della scrivania: sta sotto a tutte le altre e resta anche con "Mostra desktop".
    class Riquadro : Window
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string n);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr dopo, int x, int y, int w, int a, uint f);
        [StructLayout(LayoutKind.Sequential)] struct Pos { public IntPtr h, dopo; public int x, y, cx, cy; public uint f; }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        public readonly Tipo Che; public Misura Misura; string firma = ""; Point? giu; public bool Mosso; bool coperto;
        /// Davanti c'è una finestra a tutto schermo o ingrandita sullo stesso monitor: il riquadro non si vede, quindi non si ridisegna e non si anima.
        bool Nascosto() { var h = new WindowInteropHelper(this).Handle; var f = GetForegroundWindow(); return f != IntPtr.Zero && f != h && (IsZoomed(f) || Schermo.TuttoSchermo(f)) && MonitorFromWindow(f, 2) == MonitorFromWindow(h, 2); }
        public Riquadro(Tipo t, Misura m)
        {
            Che = t; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; Title = Contenuto.Nomi[t]; UseLayoutRounding = true; Imposta(m);
            SourceInitialized += (s, e) =>
            {
                var i = new WindowInteropHelper(this); i.Owner = FindWindow("Progman", null); SetWindowLong(i.Handle, -20, GetWindowLong(i.Handle, -20) | 0x80 | 0x08000000);
                HwndSource.FromHwnd(i.Handle).AddHook(Sotto); Basso();
            };
            MouseRightButtonUp += (s, e) => { e.Handled = true; Programma.MostraMenu(Che); };
            PreviewMouseLeftButtonDown += (s, e) => giu = e.GetPosition(this); PreviewMouseLeftButtonUp += (s, e) => giu = null;
            PreviewMouseMove += (s, e) => { if (giu is Point p && e.LeftButton == MouseButtonState.Pressed && !Pref.B("bloccati") && (e.GetPosition(this) - p).Length > 4) { giu = null; Mosso = true; try { DragMove(); } catch { } Pref.Metti("pos." + Che, (int)Left + "," + (int)Top); Mosso = false; Basso(); } };
        }
        static IntPtr Sotto(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool fatto)
        { if (msg == 0x46) { var p = (Pos)Marshal.PtrToStructure(l, typeof(Pos)); if ((p.f & 4) == 0) { p.dopo = new IntPtr(1); Marshal.StructureToPtr(p, l, false); } } return IntPtr.Zero; }
        public void Basso() => SetWindowPos(new WindowInteropHelper(this).Handle, new IntPtr(1), 0, 0, 0, 0, 0x13);
        public void Imposta(Misura m) { Misura = m; var g = Contenuto.Grandezza(Che, m); Width = g.Width; Height = g.Height; firma = ""; }
        /// Si ridisegna solo se è cambiato qualcosa che questo riquadro mostra.
        public void Aggiorna()
        {
            if (Mosso) return; bool n = Nascosto(); if (n && coperto) return;
            var f = n ? "coperto" : Firma(Che); coperto = n; if (f == firma) return; firma = f; G.Coperto = n; try { Content = Contenuto.Cornice(Che, Misura); } finally { G.Coperto = false; }
        }
        public static string Firma(Tipo t)
        {
            double o = Dati.Ora; string S(Ses s) => s.Id + s.Stato + s.Titolo + s.Motivo + s.Ts + (int)((o - s.Dal) / 60);
            switch (t)
            {
                case Tipo.claude: var c = Dati.Corrente; var ex = Riposo.Io.Acceso + "" + (Riposo.Io.Scade != null) + (Dati.Altre.Count == 0 ? "" : Dati.ATurno(o).i + string.Join("|", Dati.Altre.Select(x => S(x) + Contenuto.Azione(x) + string.Join(",", Dati.StepDi(x, o).Select(y => (int)(y.F * 100)))))); return ex + (c == null ? "-" + Dati.Lavori.Count : S(c) + string.Join("|", Dati.StepDi(c, o).Select(x => x.T + (int)(x.F * 100))) + Dati.Resta(c, o) + Dati.Fine(c, o) + c.Impegno + c.Ultra + (int)(c.Contesto ?? -1) + string.Join("|", c.Icone.Select(i => i.Dove + i.Cosa)) + string.Join("|", Dati.Lavori.Select(l => l.T + l.F + l.Nota + l.Conta)));
                case Tipo.sessioni: return "s" + string.Join("|", Dati.Vive.Select(s => s.Id + s.Stato + Contenuto.Azione(s) + s.Titolo + (int)(s.Ts / 60)));
                case Tipo.storico: return "h" + Dati.Storico.Count + Nucleo.Data(o).Date.Ticks;
                case Tipo.risorse: var p = Dati.Pc; return $"{p.Cpu:0.00}|{p.Gpu:0.00}|{p.RamUsata / 1e8:0}|{p.Scambio / 1e8:0}|{p.Liberi / 1e9:0}";
                case Tipo.rete: return Dati.StoriaRete.Any(x => x.Giu + x.Su > 500) ? "r" + o : "r" + Dati.Rete.Collegato + Dati.Rete.Nome;
                default: var b = Dati.Batt; return "b" + b.Ce + b.Pct + b.Attaccata + b.InCarica + b.Risparmio + b.Minuti + (int)b.Watt;
            }
        }
    }
}
