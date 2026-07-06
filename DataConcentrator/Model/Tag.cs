using System;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DataConcentrator
{
    /// <summary>
    /// Bazna klasa za sve tagove. AnalogInput, AnalogOutput, DigitalInput i DigitalOutput
    /// nasledjuju ovu klasu (EF Code First - Table per Hierarchy, kolona "TagType" je diskriminator).
    /// </summary>
    public abstract class Tag : INotifyPropertyChanged
    {
        private string name;
        private string description;
        private string ioAddress;
        private double currentValue;

        #region Properties

        [Key]
        public string Name
        {
            get { return name; }
            set
            {
                name = value;
                OnPropertyChanged(nameof(Name));
            }
        }

        public string Description
        {
            get { return description; }
            set
            {
                description = value;
                OnPropertyChanged(nameof(Description));
            }
        }

        public string IOAddress
        {
            get { return ioAddress; }
            set
            {
                ioAddress = value;
                OnPropertyChanged(nameof(IOAddress));
            }
        }

        /// <summary>
        /// Trenutna vrednost taga (ne perzistira se u bazu, azurira se skeniranjem/upisom).
        /// </summary>
        [NotMapped]
        public double Value
        {
            get { return currentValue; }
            set
            {
                currentValue = value;
                LastUpdate = DateTime.Now;
                OnPropertyChanged(nameof(Value));
            }
        }

        [NotMapped]
        public DateTime LastUpdate { get; set; }

        /// <summary>
        /// Tip taga - implementiran u svakoj izvedenoj klasi (AI, AO, DI, DO).
        /// </summary>
        [NotMapped]
        public abstract TagType Type { get; }

        #endregion

        #region INotifyPropertyChanged Members

        public event PropertyChangedEventHandler PropertyChanged;

        public void OnPropertyChanged(string property)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }

        #endregion
    }
}
