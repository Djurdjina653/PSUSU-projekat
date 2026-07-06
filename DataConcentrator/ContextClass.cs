using System.Data.Entity;

namespace DataConcentrator
{
    public class ContextClass : DbContext
    {
        //singleton pattern
        private static ContextClass instance;

        public static ContextClass Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = new ContextClass();
                }
                return instance;
            }
        }

        public ContextClass() : base("name=ScadaContext")
        {
        }

        public DbSet<Tag> Tags { get; set; }

        public DbSet<Alarm> Alarms { get; set; }

        public DbSet<ActivatedAlarm> ActivatedAlarms { get; set; }

        public DbSet<TagValueHistory> TagValueHistory { get; set; }

        protected override void OnModelCreating(DbModelBuilder modelBuilder)
        {
            // Table-per-Hierarchy (TPH) mapiranje: sve vrste tagova idu u jednu tabelu "Tags",
            // razlikuju se preko diskriminator kolone "TagType".
            modelBuilder.Entity<Tag>()
                .Map<AnalogInput>(m => m.Requires("TagType").HasValue("AI"))
                .Map<AnalogOutput>(m => m.Requires("TagType").HasValue("AO"))
                .Map<DigitalInput>(m => m.Requires("TagType").HasValue("DI"))
                .Map<DigitalOutput>(m => m.Requires("TagType").HasValue("DO"));
        }
    }
}
