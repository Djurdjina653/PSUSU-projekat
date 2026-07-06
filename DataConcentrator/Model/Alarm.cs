using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DataConcentrator
{
    /// <summary>
    /// Da li se alarm aktivira kada vrednost velicine prede iznad ili ispod granice.
    /// </summary>
    public enum AlarmDirection
    {
        Above,
        Below
    }

    /// <summary>
    /// Stanje alarma.
    /// </summary>
    public enum AlarmState
    {
        Inactive,
        Active,
        Acknowledged
    }

    /// <summary>
    /// Alarm definisan nad odredjenim analognim ulazom (AI).
    /// </summary>
    public class Alarm
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string AnalogInputName { get; set; }

        [ForeignKey("AnalogInputName")]
        public virtual AnalogInput AnalogInput { get; set; }

        /// <summary>
        /// Vrednost granice velicine.
        /// </summary>
        public double LimitValue { get; set; }

        public AlarmDirection Direction { get; set; }

        public string Message { get; set; }

        public AlarmState State { get; set; } = AlarmState.Inactive;
    }
}
