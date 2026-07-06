using System;
using System.IO;

namespace DataConcentrator
{
    /// <summary>
    /// Bit-flegovi za odabir sta se belezi u system.log (dodatna funkcionalnost - trace bitovi za logove).
    /// Svaki checkbox u GUI-ju predstavlja jedan bit, a njihova kombinacija (traceword) se cuva kao broj.
    /// </summary>
    [Flags]
    public enum TraceFlags
    {
        None = 0,
        Login = 1,
        TagAdd = 2,
        TagRemove = 4,
        TagUpdate = 8,
        AlarmAdd = 16,
        AlarmRemove = 32,
        AlarmAck = 64,
        Alarm = 128,
        Write = 256,
        ScanToggle = 512,
        Report = 1024,
        Filter = 2048,
        ImportExport = 4096,
        Error = 8192,
        All = Login | TagAdd | TagRemove | TagUpdate | AlarmAdd | AlarmRemove | AlarmAck | Alarm
              | Write | ScanToggle | Report | Filter | ImportExport | Error
    }

    /// <summary>
    /// Beleze se sve akcije korisnika (login, acknowledge alarma, dodavanje/update taga,
    /// import/export, exception/error stanja...) u system.log fajl sa vremenskim trenutkom.
    /// </summary>
    public static class Logger
    {
        private static readonly object fileLock = new object();

        private static readonly string logPath =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "system.log");

        /// <summary>
        /// Trenutno podeseni traceword (koji se bitovi/kategorije beleze u log).
        /// Podrazumevano se beleze sve kategorije.
        /// </summary>
        public static TraceFlags TraceWord { get; set; } = TraceFlags.All;

        public static void Log(TraceFlags category, string message)
        {
            if (category != TraceFlags.None && (TraceWord & category) == 0)
                return;

            lock (fileLock)
            {
                try
                {
                    File.AppendAllText(
                        logPath,
                        $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{category}] {message}{Environment.NewLine}");
                }
                catch
                {
                    // logovanje ne sme da obori aplikaciju
                }
            }
        }
    }
}
