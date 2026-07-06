using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DataConcentrator
{
    /// <summary>
    /// Zapis o desenom (aktiviranom) alarmu - id alarma, naziv velicine, poruka i vreme alarma.
    /// </summary>
    public class ActivatedAlarm
    {
        [Key]
        public int Id { get; set; }

        public int AlarmId { get; set; }

        [ForeignKey("AlarmId")]
        public virtual Alarm Alarm { get; set; }

        public string TagName { get; set; }

        public string Message { get; set; }

        public DateTime Time { get; set; }
    }
}
