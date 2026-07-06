using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;

namespace DataConcentrator
{
    public class AnalogInput : Tag, IInputTag, IAnalogTag
    {
        public int ScanTime { get; set; } = 1000;

        public bool OnScan { get; set; }

        public double LowLimit { get; set; }

        public double HighLimit { get; set; }

        public string Units { get; set; }

        /// <summary>
        /// Na koliku promenu velicine se reaguje (samo AI).
        /// </summary>
        public double Deadband { get; set; }

        /// <summary>
        /// Histerezis za paljenje alarma (samo AI).
        /// </summary>
        public double Hysteresis { get; set; }

        public override TagType Type => TagType.AI;

        /// <summary>
        /// Alarmi vezani za ovaj analogni ulaz (navigation property, EF ce automatski povezati preko Alarm.AnalogInputName).
        /// </summary>
        public virtual List<Alarm> Alarms { get; set; } = new List<Alarm>();

        /// <summary>
        /// Racuna trenutno stanje signalizacije za ovaj AI na osnovu stanja svih njegovih alarma:
        /// Active (crveno) ima prioritet nad Acknowledged (zuto), a ako nema aktivnih/potvrdjenih alarma - Inactive.
        /// </summary>
        [NotMapped]
        public AlarmState AlarmIndicator
        {
            get
            {
                if (Alarms == null || Alarms.Count == 0)
                    return AlarmState.Inactive;

                if (Alarms.Any(a => a.State == AlarmState.Active))
                    return AlarmState.Active;

                if (Alarms.Any(a => a.State == AlarmState.Acknowledged))
                    return AlarmState.Acknowledged;

                return AlarmState.Inactive;
            }
        }
    }
}
