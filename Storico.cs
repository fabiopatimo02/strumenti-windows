// La finestra dello storico: tutte le operazioni, i filtri e i dettagli.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace Semaforo
{
    class Filtro
    {
        public int Stato, Data, Ora, Durata, Dalle = 9, Alle = 18; public string Sessione = "", Testo = ""; public DateTime Giorno = DateTime.Today;
        static string Piano(string s) => new string(s.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();
        /// Giorno e ora si guardano sull'inizio dell'operazione.
        public bool Passa(Fatta f, DateTime adesso)
        {
            var d = Nucleo.Data(f.Inizio); var oggi = adesso.Date; int h = d.Hour; double s = f.Durata;
            if (Stato > 0 && f.Esito != new[] { "", "ok", "errore", "interrotto", "" }[Stato]) return false;
            if (Data == 1 && d.Date != oggi || Data == 2 && d.Date != oggi.AddDays(-1) || Data == 3 && d < oggi.AddDays(-6) || Data == 4 && d < oggi.AddDays(-29) || Data == 5 && d.Date != Giorno.Date) return false;
            if (Ora == 1 && (h < 6 || h >= 12) || Ora == 2 && (h < 12 || h >= 18) || Ora == 3 && h < 18 || Ora == 4 && h >= 6) return false;
            if (Ora == 5 && !(Dalle < Alle ? h >= Dalle && h < Alle : h >= Dalle || h < Alle)) return false;      // "dalle 22 alle 6" passa la mezzanotte
            if (Durata == 1 && s >= 300 || Durata == 2 && (s < 300 || s > 1800) || Durata == 3 && s <= 1800) return false;
            if (Sessione != "" && f.Sessione != Sessione) return false;
            var t = Piano(f.Titolo + " " + f.Chat + " " + f.Problema + " " + f.Parola); return Piano(Testo).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).All(t.Contains);
        }
    }

    class FinestraStorico : Window
    {
        public class Riga
        {
            public Fatta F; public string Stato => F.Parola; public string Operazione => F.Titolo; public string Sessione => F.Chat == "" ? "–" : F.Chat; public string Giorno => Nucleo.Data(F.Inizio).ToString("ddd d MMM yyyy", Nucleo.It);
            public string Inizio => Nucleo.Data(F.Inizio).ToString("HH:mm"); public string Fine => Nucleo.Data(F.Fine).ToString("HH:mm"); public string Durata => Nucleo.Quanto(F.Durata); public double Quando => F.Inizio; public double Quanto => F.Durata; public double Termine => F.Fine;
        }
        static FinestraStorico aperta;
        public static void Apri() { if (aperta == null) { aperta = new FinestraStorico(); aperta.Closed += (s, e) => aperta = null; aperta.Show(); } if (aperta.WindowState == WindowState.Minimized) aperta.WindowState = WindowState.Normal; aperta.Activate(); }

        readonly TextBox campo = new TextBox { FontSize = 15, Padding = new Thickness(8, 6, 8, 6) }, dettagli = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new Thickness(0), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontSize = 13, Background = Brushes.Transparent };
        readonly ComboBox stato = Scelta("Tutti gli stati", "Riuscite", "Con errori", "Interrotte", "Senza esito"), data = Scelta("Tutte le date", "Oggi", "Ieri", "Ultimi 7 giorni", "Ultimi 30 giorni", "Un giorno preciso…"),
            ora = Scelta("Tutte le ore", "Mattina (6-12)", "Pomeriggio (12-18)", "Sera (18-24)", "Notte (0-6)", "Un orario preciso…"), durata = Scelta("Tutte le durate", "Meno di 5 min", "Da 5 a 30 min", "Più di 30 min"),
            chat = new ComboBox { MinWidth = 180, MaxWidth = 260, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(8, 4, 8, 4), DisplayMemberPath = "Value", SelectedValuePath = "Key" },
            dalle = Scelta(Enumerable.Range(0, 24).Select(h => h + ":00").ToArray()), alle = Scelta(Enumerable.Range(1, 24).Select(h => h + ":00").ToArray());
        readonly DatePicker giorno = new DatePicker { SelectedDate = DateTime.Today, DisplayDateEnd = DateTime.Today, Margin = new Thickness(0, 0, 12, 0), Language = System.Windows.Markup.XmlLanguage.GetLanguage("it-IT") };
        readonly StackPanel precisi = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) }, orari = new StackPanel { Orientation = Orientation.Horizontal };
        readonly TextBlock conto = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.DimGray };
        readonly DataGrid tavola = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, HorizontalGridLinesBrush = G.P("#E6E6E8"), BorderThickness = new Thickness(0), SelectionMode = DataGridSelectionMode.Single, RowHeight = 28, Background = Brushes.White, CanUserResizeRows = false };
        readonly Button azzera = Tasto("Azzera i filtri"), apri = Tasto("Apri la chat"), copia = Tasto("Copia i dettagli"); bool pronta;
        public Func<IEnumerable<Fatta>> Voci = () => Dati.Storico;

        static ComboBox Scelta(params string[] v) { var c = new ComboBox { Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(8, 4, 8, 4) }; foreach (var x in v) c.Items.Add(x); c.SelectedIndex = 0; return c; }
        static Button Tasto(string t) => new Button { Content = t, Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(8, 0, 0, 0) };

        public FinestraStorico()
        {
            Title = "Storico delle operazioni"; Width = 960; Height = 680; MinWidth = 820; MinHeight = 460; WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = new FontFamily("Segoe UI"); FontSize = 13; Background = G.P("#F7F7F8"); UseLayoutRounding = true;
            dalle.SelectedIndex = 9; alle.SelectedIndex = 17;
            void Colonna(string t, string lega, string ordine, double w, bool resto = false) { var c = new DataGridTextColumn { Header = t, Binding = new Binding(lega), SortMemberPath = ordine, Width = resto ? new DataGridLength(1, DataGridLengthUnitType.Star) : new DataGridLength(w) }; var st = new Style(typeof(TextBlock)); st.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center)); st.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis)); st.Setters.Add(new Setter(TextBlock.MarginProperty, new Thickness(6, 0, 6, 0))); c.ElementStyle = st; tavola.Columns.Add(c); }
            Colonna("Stato", "Stato", "Stato", 100); Colonna("Operazione", "Operazione", "Operazione", 0, true); Colonna("Sessione", "Sessione", "Sessione", 180); Colonna("Giorno", "Giorno", "Quando", 125); Colonna("Inizio", "Inizio", "Quando", 60); Colonna("Fine", "Fine", "Termine", 60); Colonna("Durata", "Durata", "Quanto", 90);
            var filtri = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) }; foreach (var c in new[] { stato, data, ora, durata, chat }) filtri.Children.Add(c);
            orari.Children.Add(new TextBlock { Text = "dalle", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) }); orari.Children.Add(dalle); orari.Children.Add(new TextBlock { Text = "alle", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) }); orari.Children.Add(alle);
            precisi.Children.Add(giorno); precisi.Children.Add(orari);
            var riga = new DockPanel { Margin = new Thickness(0, 8, 0, 8) }; DockPanel.SetDock(azzera, Dock.Right); riga.Children.Add(azzera); riga.Children.Add(conto);
            var tasti = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) }; tasti.Children.Add(copia); tasti.Children.Add(apri);
            var g = new Grid { Margin = new Thickness(18) }; foreach (var h in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), new GridLength(150), GridLength.Auto }) g.RowDefinitions.Add(new RowDefinition { Height = h });
            var det = new Border { Background = Brushes.White, BorderBrush = G.P("#E1E1E4"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(10), Margin = new Thickness(0, 10, 0, 0), Child = dettagli };
            int k = 0; foreach (var x in new UIElement[] { campo, filtri, precisi, riga, tavola, det, tasti }) { Grid.SetRow(x, k++); g.Children.Add(x); } Content = g;
            campo.TextChanged += (s, e) => Aggiorna(); foreach (var c in new[] { stato, data, ora, durata, chat, dalle, alle }) c.SelectionChanged += (s, e) => Aggiorna(); giorno.SelectedDateChanged += (s, e) => Aggiorna();
            tavola.SelectionChanged += (s, e) => Dettagli(); tavola.MouseDoubleClick += (s, e) => ApriChat(); apri.Click += (s, e) => ApriChat(); copia.Click += (s, e) => { try { Clipboard.SetText(dettagli.Text); } catch { } };
            azzera.Click += (s, e) => { pronta = false; campo.Text = ""; foreach (var c in new[] { stato, data, ora, durata, chat }) c.SelectedIndex = 0; pronta = true; Aggiorna(); };
            Loaded += (s, e) => { Riempi(); campo.Focus(); };
        }
        public void Riempi()
        {
            pronta = false; var prima = chat.SelectedValue as string ?? ""; var v = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("", "Tutte le sessioni") };
            v.AddRange(Voci().Reverse().Where(f => f.Sessione != "").GroupBy(f => f.Sessione).Select(x => new KeyValuePair<string, string>(x.Key, x.First().Chat == "" ? "Chat senza titolo" : x.First().Chat))); chat.ItemsSource = v; chat.SelectedValue = v.Any(x => x.Key == prima) ? prima : ""; pronta = true; Aggiorna();
        }
        void Aggiorna()
        {
            if (!pronta) return; giorno.Visibility = data.SelectedIndex == 5 ? Visibility.Visible : Visibility.Collapsed; orari.Visibility = ora.SelectedIndex == 5 ? Visibility.Visible : Visibility.Collapsed; precisi.Visibility = data.SelectedIndex == 5 || ora.SelectedIndex == 5 ? Visibility.Visible : Visibility.Collapsed;
            var f = new Filtro { Stato = stato.SelectedIndex, Data = data.SelectedIndex, Ora = ora.SelectedIndex, Durata = durata.SelectedIndex, Dalle = dalle.SelectedIndex, Alle = alle.SelectedIndex + 1, Sessione = chat.SelectedValue as string ?? "", Testo = campo.Text, Giorno = giorno.SelectedDate ?? DateTime.Today };
            var tutte = Voci().ToList(); var v = tutte.Where(x => f.Passa(x, DateTime.Now)).OrderByDescending(x => x.Inizio).Select(x => new Riga { F = x }).ToList(); int e = v.Count(x => x.F.Esito == "errore");
            conto.Text = v.Count == 0 ? (tutte.Count == 0 ? "Qui compariranno le operazioni che durano più di un minuto" : "Nessuna operazione con questi filtri") : (v.Count == 1 ? "1 operazione" : v.Count + " operazioni") + " · durata totale " + Nucleo.Quanto(v.Sum(x => x.F.Durata)) + (e == 0 ? "" : e == 1 ? " · 1 errore" : " · " + e + " errori");
            tavola.ItemsSource = v; if (v.Count > 0) tavola.SelectedIndex = 0; Dettagli();
        }
        void Dettagli() { var f = (tavola.SelectedItem as Riga)?.F; apri.IsEnabled = f != null; copia.IsEnabled = f != null; dettagli.Text = f == null ? "" : Testo(f); }
        public static string Testo(Fatta f)
        {
            var b = new StringBuilder(); b.Append(f.Titolo).Append("\nStato: ").Append(f.Parola).Append("\nSessione: ").Append(f.Chat == "" ? "–" : f.Chat).Append("\nInizio: ").Append(Nucleo.Data(f.Inizio).ToString("dddd d MMMM yyyy, HH:mm:ss", Nucleo.It)).Append("\nFine: ").Append(Nucleo.Data(f.Fine).ToString("HH:mm:ss")).Append("  ·  Durata: ").Append(Nucleo.Quanto(f.Durata));
            if (f.Esito == "errore" || f.Esito == "interrotto") { var (cosa, fare) = Dati.Spiega(f); b.Append("\n\nCosa è successo: ").Append(cosa).Append("\nCosa fare: ").Append(fare); }
            if (f.Problema != "") b.Append("\n\nErrore: ").Append(f.Problema); if (f.Coda != "") b.Append("\n\nUltime righe:\n").Append(f.Coda); return b.ToString();
        }
        void ApriChat() { if (tavola.SelectedItem is Riga r) Programma.ApriChat(r.F.Sessione); }
    }
}
