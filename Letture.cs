// I contatori di Windows: processore, grafica, memoria, disco, rete e batteria. Niente programmi esterni.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace Semaforo
{
    class Mac { public double Cpu, Gpu = -1, RamUsata, RamTotale, Scambio, Liberi, Totale; }
    class Traffico { public double Giu, Su; public string Nome = ""; public bool Collegato; }
    class Batt { public bool Ce, Attaccata, InCarica, Risparmio; public int Pct; public int Minuti = -1; public double Watt; }

    static class Letture
    {
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long libero, out long kernel, out long utente);
        [StructLayout(LayoutKind.Sequential)] class Mem { public uint Lung = 64, Carico; public ulong FisTot, FisLib, PagTot, PagLib, VirTot, VirLib, Ext; }
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GlobalMemoryStatusEx([In, Out] Mem m);
        [StructLayout(LayoutKind.Sequential)] struct Alim { public byte Linea, Stato, Pct, Risparmio; public int Resta, Tutta; }
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Alim a);
        [StructLayout(LayoutKind.Sequential)] struct StatoBatt { public byte Linea, Presente, Carica, Scarica, R0, R1, R2, R3; public uint Massima, Resta; public int Ritmo; public uint Tempo, A1, A2; }
        [DllImport("powrprof.dll")] static extern uint CallNtPowerInformation(int livello, IntPtr dentro, uint ld, out StatoBatt fuori, uint lf);

        static long pLib, pTot; static Dictionary<string, PerformanceCounter> gpu; static DateTime gpuLetta; static bool gpuRotta; static PerformanceCounter scambio; static bool scambioRotto;

        public static Mac Pc()
        {
            var m = new Mac();
            if (GetSystemTimes(out var lib, out var k, out var u))
            { long tot = k + u; if (pTot > 0 && tot > pTot) m.Cpu = Math.Max(0, Math.Min(1, 1 - (double)(lib - pLib) / (tot - pTot))); pLib = lib; pTot = tot; }
            var q = new Mem(); if (GlobalMemoryStatusEx(q)) { m.RamTotale = q.FisTot; m.RamUsata = q.FisTot - q.FisLib; }
            if (!scambioRotto) try { scambio = scambio ?? new PerformanceCounter("Paging File", "% Usage", "_Total", true); m.Scambio = scambio.NextValue() / 100 * Math.Max(0, (double)q.PagTot - q.FisTot); } catch { scambioRotto = true; }
            m.Gpu = Grafica();
            try { var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)); m.Liberi = d.AvailableFreeSpace; m.Totale = d.TotalSize; } catch { }
            return m;
        }
        /// Come Gestione attività: per ogni motore della scheda si sommano i programmi, poi vale il motore più occupato.
        static double Grafica()
        {
            if (gpuRotta) return -1;
            try
            {
                if (gpu == null || DateTime.UtcNow - gpuLetta > TimeSpan.FromSeconds(20))
                {
                    gpuLetta = DateTime.UtcNow; gpu = gpu ?? new Dictionary<string, PerformanceCounter>();
                    var ora = new HashSet<string>(new PerformanceCounterCategory("GPU Engine").GetInstanceNames().Where(x => x.Contains("engtype_3D") || x.Contains("engtype_VideoEncode") || x.Contains("engtype_VideoDecode")));
                    foreach (var x in gpu.Keys.Where(x => !ora.Contains(x)).ToList()) { gpu[x].Dispose(); gpu.Remove(x); }
                    foreach (var x in ora.Where(x => !gpu.ContainsKey(x))) gpu[x] = new PerformanceCounter("GPU Engine", "Utilization Percentage", x, true);
                }
                var somma = new Dictionary<string, double>();
                foreach (var c in gpu) { double v; try { v = c.Value.NextValue(); } catch { continue; } var i = c.Key.IndexOf("luid"); var motore = i < 0 ? c.Key : c.Key.Substring(i); somma[motore] = (somma.TryGetValue(motore, out var s) ? s : 0) + v; }
                return somma.Count == 0 ? (gpu.Count == 0 ? -1 : 0) : Math.Min(1, somma.Values.Max() / 100);
            }
            catch { gpuRotta = true; return -1; }
        }

        static long rGiu = -1, rSu; static string rId = ""; static DateTime rQuando;
        public static Traffico Rete()
        {
            var t = new Traffico();
            try
            {
                var n = NetworkInterface.GetAllNetworkInterfaces().Where(x => x.OperationalStatus == OperationalStatus.Up && x.NetworkInterfaceType != NetworkInterfaceType.Loopback && x.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                    .FirstOrDefault(x => { try { return x.GetIPProperties().GatewayAddresses.Any(g => !g.Address.Equals(System.Net.IPAddress.Any)); } catch { return false; } });
                if (n == null) { rGiu = -1; return t; }
                var s = n.GetIPStatistics(); var ora = DateTime.UtcNow; double dt = (ora - rQuando).TotalSeconds;
                if (rGiu >= 0 && rId == n.Id && dt > 0.2 && dt < 60) { t.Giu = Math.Max(0, (s.BytesReceived - rGiu) / dt); t.Su = Math.Max(0, (s.BytesSent - rSu) / dt); }
                rGiu = s.BytesReceived; rSu = s.BytesSent; rId = n.Id; rQuando = ora; t.Collegato = true;
                t.Nome = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : n.NetworkInterfaceType == NetworkInterfaceType.Wwanpp || n.NetworkInterfaceType == NetworkInterfaceType.Wwanpp2 ? "Rete mobile" : "Cavo";
            }
            catch { }
            return t;
        }

        public static Batt Batteria()
        {
            var b = new Batt();
            if (!GetSystemPowerStatus(out var a) || (a.Stato & 128) != 0 || a.Stato == 255 || a.Pct > 100) return b;
            b.Ce = true; b.Pct = a.Pct; b.Attaccata = a.Linea == 1; b.InCarica = (a.Stato & 8) != 0; b.Risparmio = a.Risparmio == 1; b.Minuti = a.Resta > 0 ? a.Resta / 60 : -1;
            // livello 5 = stato della batteria: il ritmo è in milliwatt, negativo quando si scarica
            if (CallNtPowerInformation(5, IntPtr.Zero, 0, out var s, (uint)Marshal.SizeOf(typeof(StatoBatt))) == 0 && s.Ritmo != int.MinValue) b.Watt = s.Ritmo / 1000.0;
            return b;
        }
    }
}
