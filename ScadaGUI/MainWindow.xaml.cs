using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using DataConcentrator;
using Microsoft.Win32;

namespace ScadaGUI
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private bool suppressTraceEvents = true;

        public MainWindow()
        {
            InitializeComponent();

            TagsGrid.ItemsSource = ContextClass.Instance.Tags.Local;
            AlarmsGrid.ItemsSource = ContextClass.Instance.ActivatedAlarms.Local;

            // Vrednost taga i indikator alarma se azuriraju sa pozadinskog thread-a (skeniranje),
            // pa se moraju prebaciti na UI thread pre nego sto se property promeni.
            DataConcentratorManager.TagValueUpdated += (tag, val) =>
            {
                try { Dispatcher.Invoke(() => tag.Value = val); }
                catch { /* prozor/dispatcher se vec gasi - bezbedno ignorisati */ }
            };

            DataConcentratorManager.TagAlarmStateChanged += tag =>
            {
                try { Dispatcher.Invoke(() => tag.OnPropertyChanged(nameof(AnalogInput.AlarmIndicator))); }
                catch { /* prozor/dispatcher se vec gasi - bezbedno ignorisati */ }
            };

            InitTraceCheckboxes();
        }

        #region Tag / Alarm actions

        private void AddButton_Click(object sender, RoutedEventArgs e)
        {
            var w = new AddWindow { Owner = this };
            w.ShowDialog();
            TagsGrid.Items.Refresh();
        }

        private void EditButton_Click(object sender, RoutedEventArgs e)
        {
            if (TagsGrid.SelectedItem is Tag tag)
            {
                var w = new EditTagWindow(tag) { Owner = this };
                w.ShowDialog();
                TagsGrid.Items.Refresh();
            }
            else
            {
                MessageBox.Show("Izaberite tag ciji parametri se menjaju.");
            }
        }

        private void RemoveButton_Click(object sender, RoutedEventArgs e)
        {
            if (TagsGrid.SelectedItem is Tag tag)
            {
                var res = MessageBox.Show(
                    $"Da li ste sigurni da zelite da uklonite tag '{tag.Name}'?",
                    "Potvrda", MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (res == MessageBoxResult.Yes)
                {
                    DataConcentratorManager.RemoveTag(tag);
                }
            }
            else
            {
                MessageBox.Show("Izaberite tag koji zelite da uklonite.");
            }
        }

        private void DetailsButton_Click(object sender, RoutedEventArgs e)
        {
            if (TagsGrid.SelectedItem is AnalogInput ai)
            {
                var w = new AlarmDetailsWindow(ai) { Owner = this };
                w.ShowDialog();
                TagsGrid.Items.Refresh();
            }
            else
            {
                MessageBox.Show("Detalji (alarmi) su dostupni samo za analogne ulaze (AI).");
            }
        }

        private void ScanButton_Click(object sender, RoutedEventArgs e)
        {
            if (TagsGrid.SelectedItem is Tag tag && tag is IInputTag input)
            {
                DataConcentratorManager.ToggleScan(tag, !input.OnScan);
                TagsGrid.Items.Refresh();
            }
            else
            {
                MessageBox.Show("Ukljucivanje/iskljucivanje skeniranja je moguce samo za ulazne tagove (AI/DI).");
            }
        }

        private void WriteButton_Click(object sender, RoutedEventArgs e)
        {
            if (!(TagsGrid.SelectedItem is Tag tag) || !(tag is IOutputTag))
            {
                MessageBox.Show("Izaberite izlazni tag (AO/DO) za upis vrednosti.");
                return;
            }

            if (!double.TryParse(WriteValueTxt.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out double val))
            {
                MessageBox.Show("Unesite ispravnu numericku vrednost.");
                return;
            }

            if (tag is DigitalOutput && val != 0 && val != 1)
            {
                MessageBox.Show("Digitalni izlaz moze imati samo vrednost 0 ili 1.");
                return;
            }

            DataConcentratorManager.WriteToTag(tag, val);
        }

        #endregion

        #region Report / Filter / Import / Export

        private void ReportButton_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog { Filter = "Text files (*.txt)|*.txt", FileName = "report.txt" };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    DataConcentratorManager.GenerateReport(dlg.FileName);
                    MessageBox.Show("Izvestaj je uspesno generisan.");
                }
                catch (Exception ex)
                {
                    Logger.Log(TraceFlags.Error, "Greska pri generisanju izvestaja: " + ex.Message);
                    MessageBox.Show("Greska pri generisanju izvestaja: " + ex.Message);
                }
            }
        }

        private void FilterButton_Click(object sender, RoutedEventArgs e)
        {
            var w = new FilterWindow { Owner = this };
            w.ShowDialog();
        }

        private void ExportButton_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog { Filter = "JSON files (*.json)|*.json", FileName = "config.json" };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    ConfigService.Export(dlg.FileName, ContextClass.Instance.Tags.Local.ToList());
                    MessageBox.Show("Konfiguracija je uspesno eksportovana.");
                }
                catch (Exception ex)
                {
                    Logger.Log(TraceFlags.Error, "Greska pri eksportu konfiguracije: " + ex.Message);
                    MessageBox.Show("Greska pri eksportu konfiguracije: " + ex.Message);
                }
            }
        }

        private void ImportButton_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "JSON files (*.json)|*.json" };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    var tags = ConfigService.Import(dlg.FileName);
                    int added = 0;

                    foreach (var tag in tags)
                    {
                        if (ContextClass.Instance.Tags.Local.Any(t => t.Name == tag.Name))
                            continue; // preskoci duplikate imena

                        DataConcentratorManager.AddTag(tag);
                        added++;
                    }

                    MessageBox.Show($"Konfiguracija je uspesno importovana ({added} novih tagova).");
                }
                catch (Exception ex)
                {
                    Logger.Log(TraceFlags.Error, "Greska pri importu konfiguracije: " + ex.Message);
                    MessageBox.Show("Greska pri importu konfiguracije: " + ex.Message);
                }
            }
        }

        #endregion

        #region Trace bits (dodatna funkcionalnost)

        private void InitTraceCheckboxes()
        {
            var tw = Logger.TraceWord;

            TraceTagChk.IsChecked = tw.HasFlag(TraceFlags.TagAdd);
            TraceAlarmChk.IsChecked = tw.HasFlag(TraceFlags.Alarm);
            TraceWriteChk.IsChecked = tw.HasFlag(TraceFlags.Write);
            TraceScanChk.IsChecked = tw.HasFlag(TraceFlags.ScanToggle);
            TraceReportChk.IsChecked = tw.HasFlag(TraceFlags.Report);
            TraceImportExportChk.IsChecked = tw.HasFlag(TraceFlags.ImportExport);
            TraceErrorChk.IsChecked = tw.HasFlag(TraceFlags.Error);

            suppressTraceEvents = false;
            UpdateTraceWordDisplay();
        }

        private void TraceChk_Changed(object sender, RoutedEventArgs e)
        {
            if (suppressTraceEvents) return;

            var tw = TraceFlags.None;

            if (TraceTagChk.IsChecked == true) tw |= TraceFlags.TagAdd | TraceFlags.TagRemove | TraceFlags.TagUpdate;
            if (TraceAlarmChk.IsChecked == true) tw |= TraceFlags.Alarm | TraceFlags.AlarmAdd | TraceFlags.AlarmRemove | TraceFlags.AlarmAck;
            if (TraceWriteChk.IsChecked == true) tw |= TraceFlags.Write;
            if (TraceScanChk.IsChecked == true) tw |= TraceFlags.ScanToggle;
            if (TraceReportChk.IsChecked == true) tw |= TraceFlags.Report | TraceFlags.Filter;
            if (TraceImportExportChk.IsChecked == true) tw |= TraceFlags.ImportExport;
            if (TraceErrorChk.IsChecked == true) tw |= TraceFlags.Error;

            Logger.TraceWord = tw;
            UpdateTraceWordDisplay();
        }

        private void UpdateTraceWordDisplay()
        {
            TraceWordTxt.Text = $"Traceword: {(int)Logger.TraceWord}";
        }

        #endregion

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            try
            {
                DataConcentratorManager.Shutdown();
            }
            catch
            {
                // ignorisano - aplikacija se u svakom slucaju gasi
            }
        }
    }
}
