using System;
using System.ComponentModel.DataAnnotations;

namespace DataConcentrator
{
    /// <summary>
    /// Istorija vrednosti tagova - koristi se za dugme "Report" (osnovna funkcionalnost)
    /// i za dodatnu funkcionalnost filtriranja podataka.
    /// </summary>
    public class TagValueHistory
    {
        [Key]
        public int Id { get; set; }

        public string TagName { get; set; }

        public double Value { get; set; }

        public DateTime Time { get; set; }
    }
}
