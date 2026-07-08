using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.IO;
using System.Linq;
using System.Threading;
using PLCSimulator;

namespace DataConcentrator
{
    /// <summary>
    /// Centralna komponenta Data Concentrator-a: drzi sve trenutne vrednosti i informacije
    /// o tagovima i alarmima, skenira ulazne tagove, upisuje u izlazne, proverava alarme
    /// i perzistira sve u bazu.
    ///
    /// Namerno ne zavisi ni od jedne WPF/UI biblioteke - GUI sloj (ScadaGUI) se registruje
    /// na dogadjaje i sam vodi racuna o thread-marshaling-u (Dispatcher) i sinhronizaciji
    /// kolekcija (BindingOperations.EnableCollectionSynchronization) koristeci CollectionLock.
    /// </summary>
    public static class DataConcentratorManager
    {
        /// <summary>
        /// Zajednicki lock koji se koristi i za sinhronizaciju pristupa EF kontekstu (koji nije thread-safe)
        /// i (na GUI strani) kao lock objekat za BindingOperations.EnableCollectionSynchronization.
        /// </summary>
        public static readonly object CollectionLock = new object();

        /// <summary>
        /// Nova vrednost procitana za tag (poziva se sa background thread-a).
        /// </summary>
        public static event Action<Tag, double> TagValueUpdated;

        /// <summary>
        /// Alarm je aktiviran (poziva se sa background thread-a).
        /// </summary>
        public static event Action<Alarm> AlarmActivated;

        /// <summary>
        /// Promenjeno je stanje alarma (AlarmIndicator) za dati AI tag (poziva se sa background thread-a).
        /// </summary>
        public static event Action<Tag> TagAlarmStateChanged;

        public static void Initialize()
        {
            lock (CollectionLock)
            {
                ContextClass.Instance.Tags.Load();
                ContextClass.Instance.Alarms.Load();
                ContextClass.Instance.ActivatedAlarms.Load();
            }

            // Startuje PLC simulator (lazy singleton) cim se aplikacija pokrene.
            var plc = PLC.Instance;

            List<Tag> tagsSnapshot;
            lock (CollectionLock)
            {
                tagsSnapshot = ContextClass.Instance.Tags.Local.ToList();
            }

            foreach (var tag in tagsSnapshot)
            {
                // Izlazni tagovi (AO/DO) ucitani iz baze pri startu aplikacije treba da
                // odmah dobiju svoju Initial Value (i u PLC-u i na ekranu), a ne da ostanu
                // na 0 dok ih neko rucno ne upise preko "Write" dugmeta.
                if (tag is IOutputTag)
                {
                    ApplyInitialValue(tag);
                }

                if (tag is IInputTag input && input.OnScan)
                {
                    StartScan(tag);
                }
            }
        }

        /// <summary>
        /// Upisuje Initial Value izlaznog taga i u PLC simulator i u prikazanu vrednost.
        /// Poziva se pri kreiranju novog izlaznog taga i pri ucitavanju postojecih tagova
        /// iz baze na startu aplikacije.
        /// </summary>
        private static void ApplyInitialValue(Tag tag)
        {
            if (!(tag is IOutputTag output))
            {
                return;
            }

            PLC.Instance.SetAnalogValue(tag.IOAddress, output.InitialValue);
            tag.Value = output.InitialValue;
        }

        public static void Shutdown()
        {
           // namerno se NE koristi Thread.Abort() ovde. Nit koja skenira tag
            // moze u tom trenutku da ceka na GUI thread (Dispatcher.Invoke), a Shutdown()
            // se poziva bas sa GUI thread-a (Window_Closing) - Abort() u toj situaciji
            // moze da "zamrzne" gasenje aplikacije i ostavi proces zakacen u memoriji
            // (sto onda blokira sledeći build u Visual Studiju). Zato se niti zaustavljaju
            // kooperativno (OnScan = false) i pusta ih se da same iskoce iz petlje; kako su
            // sve oznacene kao background thread, runtime ce ih ionako ugasiti kada
            // aplikacija zavrsi sa radom.
            foreach (var kv in PLC.tagThreads.ToList())
            {
                if (kv.Value != null)
                {
                    // Nadji tag po imenu i iskljuci mu skeniranje.
                    var tag = FindTagByName(kv.Key);
                    if (tag is IInputTag input)
                    {
                        input.OnScan = false;
                    }
                }
            }
            PLC.tagThreads.Clear();

            try { PLC.Instance.Abort(); } catch { /* ignorisano - gasenje aplikacije */ }

            lock (CollectionLock)
            {
                try { ContextClass.Instance.SaveChanges(); } catch { }
            }
        }

        private static Tag FindTagByName(string name)
        {
            lock (CollectionLock)
            {
                return ContextClass.Instance.Tags.Local.FirstOrDefault(t => t.Name == name);
            }
        }

        #region Tags

        public static void AddTag(Tag tag)
        {
            lock (CollectionLock)
            {
                ContextClass.Instance.Tags.Add(tag);
                ContextClass.Instance.SaveChanges();
            }

            // Izlazni tag (AO/DO) treba odmah da dobije svoju pocetnu (Initial) vrednost -
            // i u PLC simulatoru i u koloni "Value" - umesto da ostane na 0 dok ga korisnik
            // rucno ne upise preko dugmeta "Write".
            ApplyInitialValue(tag);

            Logger.Log(TraceFlags.TagAdd, $"Tag dodat: {tag.Name} ({tag.Type})");

            if (tag is IInputTag input && input.OnScan)
            {
                StartScan(tag);
            }
        }

        /// <summary>
        /// Cuva izmenjene parametre vec postojeceg taga (Description, IOAddress, ScanTime,
        /// LowLimit/HighLimit/Units, Deadband/Hysteresis, InitialValue - u zavisnosti od tipa).
        /// Ime i tip taga se ne mogu menjati nakon kreiranja.
        /// </summary>
        public static void UpdateTag(Tag tag)
        {
            lock (CollectionLock)
            {
                ContextClass.Instance.SaveChanges();
            }

            Logger.Log(TraceFlags.TagUpdate, $"Tag azuriran: {tag.Name}");
        }

        public static void RemoveTag(Tag tag)
        {
            StopScan(tag);

            lock (CollectionLock)
            {
                if (tag is AnalogInput ai)
                {
                    var alarms = ContextClass.Instance.Alarms.Local
                        .Where(a => a.AnalogInputName == ai.Name)
                        .ToList();

                    foreach (var alarm in alarms)
                    {
                        ContextClass.Instance.Alarms.Remove(alarm);
                    }
                }

                ContextClass.Instance.Tags.Remove(tag);
                ContextClass.Instance.SaveChanges();
            }

            Logger.Log(TraceFlags.TagRemove, $"Tag uklonjen: {tag.Name}");
        }

        public static void WriteToTag(Tag tag, double value)
        {
            if (!(tag is IOutputTag))
            {
                return;
            }

            PLC.Instance.SetAnalogValue(tag.IOAddress, value);
            tag.Value = value;

            Logger.Log(TraceFlags.Write, $"Upisana vrednost {value} u tag {tag.Name}");
        }

        public static void ToggleScan(Tag tag, bool on)
        {
            if (!(tag is IInputTag input))
            {
                return;
            }

            input.OnScan = on;

            if (on)
            {
                StartScan(tag);
            }
            else
            {
                StopScan(tag);
            }

            Logger.Log(TraceFlags.ScanToggle, $"Skeniranje za {tag.Name} postavljeno na {on}");
        }

        #endregion

        #region Alarms

        public static void AddAlarm(Alarm alarm)
        {
            lock (CollectionLock)
            {
                ContextClass.Instance.Alarms.Add(alarm);
                ContextClass.Instance.SaveChanges();
            }

            Logger.Log(TraceFlags.AlarmAdd, $"Alarm dodat za {alarm.AnalogInputName}: {alarm.Message}");
        }

        public static void RemoveAlarm(Alarm alarm)
        {
            lock (CollectionLock)
            {
                ContextClass.Instance.Alarms.Remove(alarm);
                ContextClass.Instance.SaveChanges();
            }

            Logger.Log(TraceFlags.AlarmRemove, $"Alarm uklonjen za {alarm.AnalogInputName}: {alarm.Message}");
        }

        public static void AcknowledgeAlarm(Alarm alarm)
        {
            lock (CollectionLock)
            {
                if (alarm.State == AlarmState.Active)
                {
                    alarm.State = AlarmState.Acknowledged;
                    ContextClass.Instance.SaveChanges();
                }
            }

            Logger.Log(TraceFlags.AlarmAck, $"Alarm potvrdjen (acknowledge): {alarm.Message}");
        }

        #endregion

        #region Scanning

        private static void StartScan(Tag tag)
        {
            if (PLC.tagThreads.ContainsKey(tag.Name))
            {
                return;
            }

            var thread = new Thread(() => ScanLoop(tag)) { IsBackground = true };
            PLC.tagThreads[tag.Name] = thread;
            thread.Start();
        }

        private static void StopScan(Tag tag)
        {
            // Kooperativno zaustavljanje: OnScan je vec postavljen na false pre poziva ove
            // metode (vidi ToggleScan), pa ce ScanLoop sam izaci iz petlje kod sledece provere.
            // Namerno se ne poziva Thread.Abort() - vidi napomenu u Shutdown().
            PLC.tagThreads.Remove(tag.Name);
        }

        private static void ScanLoop(Tag tag)
        {
            var input = tag as IInputTag;
            bool firstReading = true;

            try
            {
                while (input != null && input.OnScan)
                {
                    double val = PLC.Instance.GetAnalogValue(tag.IOAddress);

                    // Deadband (samo AI, "na koliku promenu velicine se reaguje"): ako se
                    // vrednost promenila manje od deklarisanog deadband-a u odnosu na
                    // poslednju zabelezenu vrednost, ocitavanje se ignorise - ne upisuje se
                    // u istoriju, ne osvezava se prikaz i ne proveravaju se alarmi. Prvo
                    // ocitavanje posle pokretanja skeniranja se uvek uzima u obzir (nema jos
                    // prethodne vrednosti sa kojom bi se poredilo).
                    bool significantChange = true;

                    if (!firstReading && tag is AnalogInput aiForDeadband && aiForDeadband.Deadband > 0)
                    {
                        significantChange = Math.Abs(val - tag.Value) >= aiForDeadband.Deadband;
                    }

                    firstReading = false;

                    if (significantChange)
                    {
                        lock (CollectionLock)
                        {
                            ContextClass.Instance.TagValueHistory.Add(new TagValueHistory
                            {
                                TagName = tag.Name,
                                Value = val,
                                Time = DateTime.Now
                            });
                            ContextClass.Instance.SaveChanges();
                        }

                        TagValueUpdated?.Invoke(tag, val);

                        if (tag is AnalogInput ai)
                        {
                            CheckAlarms(ai, val);
                        }
                    }

                    Thread.Sleep(Math.Max(50, input.ScanTime));
                }
            }
            catch (ThreadAbortException)
            {
                // ocekivano prilikom zaustavljanja skeniranja
            }
            catch (Exception ex)
            {
                Logger.Log(TraceFlags.Error, $"Greska prilikom skeniranja taga {tag.Name}: {ex.Message}");
            }
        }

        private static void CheckAlarms(AnalogInput ai, double value)
        {
            List<Alarm> alarmsSnapshot;
            lock (CollectionLock)
            {
                alarmsSnapshot = ContextClass.Instance.Alarms.Local
                    .Where(a => a.AnalogInputName == ai.Name)
                    .ToList();
            }

            bool indicatorChanged = false;

            foreach (var alarm in alarmsSnapshot)
            {
                bool breached = alarm.Direction == AlarmDirection.Above
                    ? value >= alarm.LimitValue + ai.Hysteresis
                    : value <= alarm.LimitValue - ai.Hysteresis;

                if (breached)
                {
                    // Nova aktivacija se desava SAMO kada alarm prelazi iz Inactive u breach
                    // stanje. Ako je vec Active ILI Acknowledged, ostaje u tom stanju - ovo je
                    // kljucno da pritisak na "Acknowledge" (zuto) ne bi na sledecem skeniranju
                    // odmah bio prebrisan nazad na Active (crveno) dok je vrednost i dalje
                    // van granice.
                    if (alarm.State == AlarmState.Inactive)
                    {
                        lock (CollectionLock)
                        {
                            alarm.State = AlarmState.Active;
                            ContextClass.Instance.ActivatedAlarms.Add(new ActivatedAlarm
                            {
                                AlarmId = alarm.Id,
                                TagName = ai.Name,
                                Message = alarm.Message,
                                Time = DateTime.Now
                            });
                            ContextClass.Instance.SaveChanges();
                        }

                        indicatorChanged = true;
                        Logger.Log(TraceFlags.Alarm, $"Alarm aktiviran: {alarm.Message} ({ai.Name} = {value:F2})");
                        AlarmActivated?.Invoke(alarm);
                    }
                }
                else if (alarm.State != AlarmState.Inactive)
                {
                    // Vrednost se vratila u normalu - i Active i Acknowledged alarmi prelaze
                    // u Inactive (signalizacija se gasi).
                    lock (CollectionLock)
                    {
                        alarm.State = AlarmState.Inactive;
                        ContextClass.Instance.SaveChanges();
                    }

                    indicatorChanged = true;
                }
            }

            if (indicatorChanged)
            {
                TagAlarmStateChanged?.Invoke(ai);
            }
        }

        #endregion

        #region Reports

        /// <summary>
        /// Osnovna funkcionalnost: generise .txt fajl sa podacima o vrednostima analognih ulaza
        /// u trenucima kada su imali vrednost (HighLimit + LowLimit) / 2 ± 5.
        /// </summary>
        public static void GenerateReport(string path)
        {
            var lines = new List<string>();

            lock (CollectionLock)
            {
                foreach (var ai in ContextClass.Instance.Tags.Local.OfType<AnalogInput>())
                {
                    double center = (ai.HighLimit + ai.LowLimit) / 2.0;

                    var matches = ContextClass.Instance.TagValueHistory
                        .Where(h => h.TagName == ai.Name && h.Value >= center - 5 && h.Value <= center + 5)
                        .OrderBy(h => h.Time)
                        .ToList();

                    foreach (var m in matches)
                    {
                        lines.Add($"{m.TagName}\t{m.Time:yyyy-MM-dd HH:mm:ss}\t{m.Value:F2}");
                    }
                }
            }

            File.WriteAllLines(path, lines);
            Logger.Log(TraceFlags.Report, $"Izvestaj generisan: {path}");
        }

        /// <summary>
        /// Dodatna funkcionalnost (filtriranje podataka): generise .txt fajl sa imenima tagova,
        /// vremenskim trenucima i vrednostima koji zadovoljavaju zadate (opcione) uslove.
        /// </summary>
        public static void GenerateFilteredReport(string path, string tagName, DateTime? from, DateTime? to,
            double? valueFrom, double? valueTo)
        {
            List<TagValueHistory> results;

            lock (CollectionLock)
            {
                IQueryable<TagValueHistory> query = ContextClass.Instance.TagValueHistory;

                if (!string.IsNullOrEmpty(tagName))
                    query = query.Where(h => h.TagName == tagName);

                if (from.HasValue)
                    query = query.Where(h => h.Time >= from.Value);

                if (to.HasValue)
                    query = query.Where(h => h.Time <= to.Value);

                if (valueFrom.HasValue)
                    query = query.Where(h => h.Value >= valueFrom.Value);

                if (valueTo.HasValue)
                    query = query.Where(h => h.Value <= valueTo.Value);

                results = query.OrderBy(h => h.Time).ToList();
            }

            var lines = results.Select(r => $"{r.TagName}\t{r.Time:yyyy-MM-dd HH:mm:ss}\t{r.Value:F2}");
            File.WriteAllLines(path, lines);

            Logger.Log(TraceFlags.Filter, $"Filtrirani izvestaj generisan: {path}");
        }

        #endregion
    }
}
