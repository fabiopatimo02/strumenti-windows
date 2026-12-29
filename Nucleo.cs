// Cartelle, JSON e piccoli aiuti usati da tutto il programma.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Semaforo
{
    using Mappa = Dictionary<string, object>;

    static class Nucleo
    {
        /// Cambia solo nelle prove, per non toccare i dati veri.
        public static string Casa = Environment.GetEnvironmentVariable("SEMAFORO_CASA") is string c && c != "" ? c : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "semaforo");
        public static string Sessioni => Path.Combine(Casa, "sessioni");
        public static string Lavori => Path.Combine(Casa, "lavori");
        public static readonly CultureInfo It = new CultureInfo("it-IT");
        static readonly DateTime Epoca = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public static double Ora => (DateTime.UtcNow - Epoca).TotalSeconds;
        public static DateTime Data(double t) => Epoca.AddSeconds(t).ToLocalTime();
        public static double Secondi(DateTime d) => (d.ToUniversalTime() - Epoca).TotalSeconds;

        static JavaScriptSerializer Js() => new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 200 };
        public static Mappa Leggi(string testo) { try { return Js().DeserializeObject(testo) as Mappa; } catch { return null; } }
        public static object[] LeggiLista(string testo) { try { return Js().DeserializeObject(testo) as object[]; } catch { return null; } }
        public static string Scrivi(object o) => Js().Serialize(o);

        /// Lettura che non disturba chi sta scrivendo lo stesso file.
        public static string Testo(string f, int ultimi = 0)
        {
            try
            {
                using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (ultimi > 0 && s.Length > ultimi) s.Seek(-ultimi, SeekOrigin.End);
                    using (var r = new StreamReader(s, new UTF8Encoding(false))) return r.ReadToEnd();
                }
            }
            catch { return null; }
        }
        public static Mappa LeggiFile(string f) { var t = Testo(f); return t == null ? null : Leggi(t); }

        /// Scrittura intera o niente: chi legge non trova mai un file a metà.
        public static void Salva(string f, string testo)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            var tmp = f + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
            File.WriteAllText(tmp, testo, new UTF8Encoding(false));
            for (int k = 0; ; k++)
            {
                try { if (File.Exists(f)) File.Replace(tmp, f, null); else File.Move(tmp, f); return; }
                catch (IOException) when (k < 20) { System.Threading.Thread.Sleep(15); }
                catch (UnauthorizedAccessException) when (k < 20) { System.Threading.Thread.Sleep(15); }
                catch { try { File.Delete(tmp); } catch { } throw; }
            }
        }

        public static string S(this Mappa m, string k) => m != null && m.TryGetValue(k, out var v) ? v as string ?? "" : "";
        public static double? N(this Mappa m, string k)
        {
            if (m == null || !m.TryGetValue(k, out var v) || v == null || v is string || v is bool) return null;
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return null; }
        }
        public static bool B(this Mappa m, string k) => m != null && m.TryGetValue(k, out var v) && v is bool b && b;
        public static Mappa M(this Mappa m, string k) => m != null && m.TryGetValue(k, out var v) ? v as Mappa : null;
        public static List<Mappa> L(this Mappa m, string k)
        {
            if (m == null || !m.TryGetValue(k, out var v) || !(v is System.Collections.IEnumerable e) || v is string) return new List<Mappa>();
            return e.Cast<object>().OfType<Mappa>().ToList();
        }
        public static string Primi(this string s, int n) => s.Length <= n ? s : s.Substring(0, n);
        public static string Corto(this string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1).TrimEnd() + "…";

        // MARK: numeri in parole
        public static string Quanto(double s)
        {
            int n = (int)Math.Max(1, Math.Round(s));
            return n < 60 ? n + " s" : n < 3600 ? n / 60 + " min" + (n % 60 == 0 ? "" : " " + n % 60 + " s") : n / 3600 + " h" + (n % 3600 / 60 == 0 ? "" : " " + n % 3600 / 60 + " min");
        }
        public static string Tempo(double s) { int n = (int)Math.Max(1, s / 60); return n < 60 ? n + " min" : n / 60 + " h" + (n % 60 == 0 ? "" : " " + n % 60 + " min"); }
        /// Come Esplora file di Windows: 1 GB = 1024 MB.
        public static string Peso(double b)
        {
            foreach (var (soglia, u) in new[] { (1099511627776.0, "TB"), (1073741824.0, "GB"), (1048576.0, "MB"), (1024.0, "KB") })
                if (b >= soglia) { var x = b / soglia; return x.ToString(x >= 100 || u == "KB" ? "0" : "0.#", It) + " " + u; }
            return "0 KB";
        }
    }
}
