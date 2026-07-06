using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PLCSimulator
{
    /// <summary>
    /// PLC Simulator
    /// 
    /// 4 x ANALOG INPUT : ADDR001 - ADDR004
    /// 4 x ANALOG OUTPUT: ADDR005 - ADDR008
    /// 4 x DIGITAL INPUT: ADDR009, ADDR011-ADDR013
    /// 4 x DIGITAL OUTPUT: ADDR010, ADDR014-ADDR016
    /// </summary>
    public class PLCSimulatorManager
    {
        private Dictionary<string, double> addressValues;
        private object locker = new object();
        private Thread t1;
        private Thread t2;

        // Kooperativno zaustavljanje niti (Thread.Abort je zastareo i moze da izazove
        // "zamrzavanje" pri gasenju aplikacije, narocito ako se nit trenutno nalazi
        // u Dispatcher.Invoke pozivu na GUI strani).
        private volatile bool running = true;

        // Fiksne adrese po kategoriji - koriste se i za popunjavanje recnika i za
        // GetAddressesForType(...) (GUI koristi ovo da ponudi samo validne adrese,
        // umesto da korisnik rucno kuca tekst koji moze da sadrzi tipfeler).
        private static readonly string[] AiAddresses = { "ADDR001", "ADDR002", "ADDR003", "ADDR004" };
        private static readonly string[] AoAddresses = { "ADDR005", "ADDR006", "ADDR007", "ADDR008" };
        private static readonly string[] DiAddresses = { "ADDR009", "ADDR011", "ADDR012", "ADDR013" };
        private static readonly string[] DoAddresses = { "ADDR010", "ADDR014", "ADDR015", "ADDR016" };

        public PLCSimulatorManager()
        {
            // Poredjenje adresa je namerno neosetljivo na velika/mala slova
            // (StringComparer.OrdinalIgnoreCase), da unos "addr001" ili "ADDR001"
            // bude tretiran isto.
            addressValues = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

            foreach (var addr in AiAddresses) addressValues.Add(addr, 0);
            foreach (var addr in AoAddresses) addressValues.Add(addr, 0);
            foreach (var addr in DiAddresses) addressValues.Add(addr, 0);
            foreach (var addr in DoAddresses) addressValues.Add(addr, 0);
        }

        public void StartPLCSimulator()
        {
            t1 = new Thread(GeneratingAnalogInputs) { IsBackground = true };
            t1.Start();

            t2 = new Thread(GeneratingDigitalInputs) { IsBackground = true };
            t2.Start();
        }

        private void GeneratingAnalogInputs()
        {
            while (running)
            {
                
                Thread.Sleep(100);

                lock (locker)
                {
                    addressValues["ADDR001"] = 100 * Math.Sin((double)DateTime.Now.Second / 60 * Math.PI); //SINE
                    addressValues["ADDR002"] = 100 * DateTime.Now.Second / 60; //RAMP
                    addressValues["ADDR003"] = 50 * Math.Cos((double)DateTime.Now.Second / 60 * Math.PI); //COS
                    addressValues["ADDR004"] = RandomNumberBetween(0, 50);  //rand
                }
            }
        }

        private void GeneratingDigitalInputs()
        {
            while (running)
            {
                Thread.Sleep(1000);

                lock (locker)
                {
                    if (addressValues["ADDR009"] == 0)
                    {
                        addressValues["ADDR009"] = 1;
                    }
                    else
                    {
                        addressValues["ADDR009"] = 0;
                    }

                    if (addressValues["ADDR011"] == 0)
                    {
                        addressValues["ADDR011"] = 1;
                    }
                    else
                    {
                        addressValues["ADDR011"] = 0;
                    }

                    if (addressValues["ADDR012"] == 0)
                    {
                        addressValues["ADDR012"] = 1;
                    }
                    else
                    {
                        addressValues["ADDR012"] = 0;
                    }

                    if (addressValues["ADDR013"] == 0)
                    {
                        addressValues["ADDR013"] = 1;
                    }
                    else
                    {
                        addressValues["ADDR013"] = 0;
                    }
                }
            }
        }

        /// <summary>
        /// Citanje vrednosti iz PLC-a - zakljucano da bi se izbegli race condition-i
        /// kada vise thread-ova (po jedan za svaki skenirani tag) cita/pise istovremeno.
        /// </summary>
        public double GetAnalogValue(string address)
        {
            lock (locker)
            {
                if (addressValues.ContainsKey(address))
                {
                    return addressValues[address];
                }
                else
                {
                    return -1;
                }
            }
        }

        public void SetAnalogValue(string address, double value)
        {
            lock (locker)
            {
                if (addressValues.ContainsKey(address))
                {
                    addressValues[address] = value;
                }
            }
        }

        public void SetDigitalValue(string address, double value)
        {
            lock (locker)
            {
                if (addressValues.ContainsKey(address))
                {
                    addressValues[address] = value;
                }
            }
        }

        /// <summary>
        /// Da li zadata adresa postoji u simulatoru (koristi se za validaciju unosa u GUI-ju).
        /// </summary>
        public bool HasAddress(string address)
        {
            lock (locker)
            {
                return address != null && addressValues.ContainsKey(address);
            }
        }

        /// <summary>
        /// Vraca sve validne adrese za dati tip taga ("AI", "AO", "DI", "DO") - GUI ovo
        /// koristi da ponudi combo box sa validnim adresama umesto slobodnog teksta.
        /// </summary>
        public string[] GetAddressesForType(string tagType)
        {
            switch (tagType)
            {
                case "AI": return AiAddresses;
                case "AO": return AoAddresses;
                case "DI": return DiAddresses;
                case "DO": return DoAddresses;
                default: return new string[0];
            }
        }

        private static double RandomNumberBetween(double minValue, double maxValue)
        {
            Random random = new Random();
            var next = random.NextDouble();

            return minValue + (next * (maxValue - minValue));
        }

        /// <summary>
        /// Zaustavlja simulator na kooperativan nacin (postavlja "running" na false umesto
        /// da nasilno prekida niti preko Thread.Abort, sto moze da izazove zamrzavanje
        /// aplikacije prilikom gasenja).
        /// </summary>
        public void Abort()
        {
            running = false;
        }
    }
}
