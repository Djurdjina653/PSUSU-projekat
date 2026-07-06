namespace DataConcentrator
{
    public class AnalogOutput : Tag, IOutputTag, IAnalogTag
    {
        public double LowLimit { get; set; }

        public double HighLimit { get; set; }

        public string Units { get; set; }

        public double InitialValue { get; set; }

        public override TagType Type => TagType.AO;
    }
}
