namespace DataConcentrator
{
    public class DigitalInput : Tag, IInputTag
    {
        public int ScanTime { get; set; } = 1000;

        public bool OnScan { get; set; }

        public override TagType Type => TagType.DI;
    }
}
