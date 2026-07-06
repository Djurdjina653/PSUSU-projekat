using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using DataConcentrator;
using Microsoft.Win32;

namespace ScadaGUI
{
    /// <summary>
    /// Dodatna funkcionalnost: filtriranje podataka - korisnik bira ime taga, vremenski opseg
    /// i vrednosni opseg (sva polja opciona) i generise .txt fajl sa rezultatima.
    /// </summary>
    public partial class FilterWindow : Window
    {
        public FilterWindow()
        {
            InitializeComponent();

            TagNameCombo.ItemsSource = ContextClass.Instance.Tags.Local
                .OfType<AnalogInput>()
                .Select(t => t.Name)
                .ToList();
        }

        private void Generate_Click(object sender, RoutedEventArgs e)
        {
            string tagName = TagNameCombo.SelectedItem?.ToString();

            DateTime? from = DateFromPicker.SelectedDate;
            DateTime? to = DateToPicker.SelectedDate?.AddDays(1).AddSeconds(-1);

            double? valueFrom = null;
            double? valueTo = null;

            if (!string.IsNullOrWhiteSpace(ValueFromTxt.Text))
            {
                if (!double.TryParse(ValueFromTxt.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out double vf))
                {
                    MessageBox.Show("Vrednost 'od' nije validan broj.");
                    return;
                }
                valueFrom = vf;
            }

            if (!string.IsNullOrWhiteSpace(ValueToTxt.Text))
            {
                if (!double.TryParse(ValueToTxt.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out double vt))
                {
                    MessageBox.Show("Vrednost 'do' nije validan broj.");
                    return;
                }
                valueTo = vt;
            }

            var dlg = new SaveFileDialog { Filter = "Text files (*.txt)|*.txt", FileName = "filtered.txt" };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    DataConcentratorManager.GenerateFilteredReport(dlg.FileName, tagName, from, to, valueFrom, valueTo);
                    MessageBox.Show("Fajl je uspesno generisan.");
                    Close();
                }
                catch (Exception ex)
                {
                    Logger.Log(TraceFlags.Error, "Greska pri filtriranju: " + ex.Message);
                    MessageBox.Show("Greska pri filtriranju: " + ex.Message);
                }
            }
        }
    }
}
