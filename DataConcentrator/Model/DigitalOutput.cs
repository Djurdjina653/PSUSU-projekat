namespace DataConcentrator
{
    public class DigitalOutput : Tag, IOutputTag
    {
        public double InitialValue { get; set; }

        public override TagType Type => TagType.DO;
    }
}
