namespace DataConcentrator
{
    /// <summary>
    /// Zajednicki ugovor za sve izlazne tagove (AO i DO) - imaju pocetnu (initial) vrednost.
    /// </summary>
    public interface IOutputTag
    {
        double InitialValue { get; set; }
    }
}
