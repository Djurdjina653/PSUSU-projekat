namespace DataConcentrator
{
    /// <summary>
    /// Zajednicki ugovor za sve ulazne tagove (AI i DI) - imaju scan time i on/off scan.
    /// </summary>
    public interface IInputTag
    {
        int ScanTime { get; set; }

        bool OnScan { get; set; }
    }
}
