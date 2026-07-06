namespace DataConcentrator
{
    /// <summary>
    /// Zajednicki ugovor za analogne tagove (AI i AO) - imaju granice i jedinicu mere.
    /// </summary>
    public interface IAnalogTag
    {
        double LowLimit { get; set; }

        double HighLimit { get; set; }

        string Units { get; set; }
    }
}
