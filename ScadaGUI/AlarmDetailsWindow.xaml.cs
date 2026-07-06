using System.Linq;
using System.Windows;
using DataConcentrator;

namespace ScadaGUI
{
    /// <summary>
    /// Prikazuje alarme vezane za odabrani analogni ulaz (otvara se pritiskom na dugme "Details").
    /// Omogucava acknowledge i uklanjanje alarma.
    /// </summary>
    public partial class AlarmDetailsWindow : Window
    {
        private readonly AnalogInput analogInput;

        public AlarmDetailsWindow(AnalogInput analogInput)
        {
            InitializeComponent();
            this.analogInput = analogInput;
            TitleTxt.Text = $"Alarms for {analogInput.Name}";
            RefreshAlarms();
        }

        private void RefreshAlarms()
        {
            AlarmsGrid.ItemsSource = ContextClass.Instance.Alarms.Local
                .Where(a => a.AnalogInputName == analogInput.Name)
                .ToList();
        }

        private void Acknowledge_Click(object sender, RoutedEventArgs e)
        {
            if (AlarmsGrid.SelectedItem is Alarm alarm)
            {
                DataConcentratorManager.AcknowledgeAlarm(alarm);
                analogInput.OnPropertyChanged(nameof(AnalogInput.AlarmIndicator));
                RefreshAlarms();
            }
            else
            {
                MessageBox.Show("Izaberite alarm za acknowledge.");
            }
        }

        private void Remove_Click(object sender, RoutedEventArgs e)
        {
            if (AlarmsGrid.SelectedItem is Alarm alarm)
            {
                DataConcentratorManager.RemoveAlarm(alarm);
                analogInput.OnPropertyChanged(nameof(AnalogInput.AlarmIndicator));
                RefreshAlarms();
            }
            else
            {
                MessageBox.Show("Izaberite alarm koji zelite da uklonite.");
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
