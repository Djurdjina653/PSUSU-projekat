using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using DataConcentrator;

namespace ScadaGUI
{
    /// <summary>
    /// Prozor za izmenu parametara vec postojeceg taga. Ime i tip taga se ne mogu
    /// menjati (tip odredjuje koje kolone tag ima u bazi - TPH diskriminator),
    /// ali sve ostale osobine (opis, I/O adresa, granice, scan time, initial value, itd.)
    /// mogu da se azuriraju u letu, cak i dok skeniranje aktivno radi.
    /// </summary>
    public partial class EditTagWindow : Window
    {
        private readonly Tag tag;

        public EditTagWindow(Tag tag)
        {
            InitializeComponent();
            this.tag = tag;

            HeaderTxt.Text = $"Edit {tag.Type} tag";
            NameTxt.Text = tag.Name;
            DescriptionTxt.Text = tag.Description;

            // Nudimo samo validne adrese za tip ovog taga; ako je taj sacuvana adresa
            // ranije bila neispravno unesena (npr. u starijoj verziji bez ove provere),
            // dodajemo je na listu da je korisnik odmah vidi i zameni.
            var addresses = PLC.Instance.GetAddressesForType(tag.Type.ToString()).ToList();
            if (!string.IsNullOrEmpty(tag.IOAddress) && !addresses.Contains(tag.IOAddress))
                addresses.Insert(0, tag.IOAddress);

            IOAddressCombo.ItemsSource = addresses;
            IOAddressCombo.SelectedItem = tag.IOAddress;

            bool isInput = tag is IInputTag;
            bool isAnalog = tag is IAnalogTag;
            bool isAI = tag is AnalogInput;
            bool isOutput = tag is IOutputTag;

            InputPanel.Visibility = isInput ? Visibility.Visible : Visibility.Collapsed;
            AnalogPanel.Visibility = isAnalog ? Visibility.Visible : Visibility.Collapsed;
            AnalogInputPanel.Visibility = isAI ? Visibility.Visible : Visibility.Collapsed;
            OutputPanel.Visibility = isOutput ? Visibility.Visible : Visibility.Collapsed;

            if (tag is IInputTag input)
            {
                ScanTimeTxt.Text = input.ScanTime.ToString(CultureInfo.InvariantCulture);
                OnScanChk.IsChecked = input.OnScan;
            }

            if (tag is IAnalogTag analog)
            {
                LowLimitTxt.Text = analog.LowLimit.ToString(CultureInfo.InvariantCulture);
                HighLimitTxt.Text = analog.HighLimit.ToString(CultureInfo.InvariantCulture);
                UnitsTxt.Text = analog.Units;
            }

            if (tag is AnalogInput ai)
            {
                DeadbandTxt.Text = ai.Deadband.ToString(CultureInfo.InvariantCulture);
                HysteresisTxt.Text = ai.Hysteresis.ToString(CultureInfo.InvariantCulture);
            }

            if (tag is IOutputTag output)
            {
                InitialValueTxt.Text = output.InitialValue.ToString(CultureInfo.InvariantCulture);
            }
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string ioAddress = IOAddressCombo.SelectedItem as string;
                if (string.IsNullOrWhiteSpace(ioAddress))
                    throw new Exception("Izaberite I/O adresu.");

                if (ContextClass.Instance.Tags.Local.Any(t =>
                        t != tag && string.Equals(t.IOAddress, ioAddress, StringComparison.OrdinalIgnoreCase)))
                    throw new Exception($"Adresa {ioAddress} je vec dodeljena drugom tagu.");

                tag.Description = (DescriptionTxt.Text ?? "").Trim();
                tag.IOAddress = ioAddress;

                bool? previousOnScan = null;

                if (tag is IInputTag input)
                {
                    double scanTime = ParseDouble(ScanTimeTxt.Text, "Scan time");
                    if (scanTime <= 0)
                        throw new Exception("Scan time mora biti pozitivan broj.");

                    input.ScanTime = (int)scanTime;
                    previousOnScan = input.OnScan;
                    input.OnScan = OnScanChk.IsChecked == true;
                }

                if (tag is IAnalogTag analog)
                {
                    double low = ParseDouble(LowLimitTxt.Text, "Low limit");
                    double high = ParseDouble(HighLimitTxt.Text, "High limit");

                    if (high <= low)
                        throw new Exception("High limit mora biti veci od Low limit.");

                    // Ako se menjaju granice AI taga, provera da nijedan vec postojeci alarm
                    // ne ispadne van novog opsega (isti razlog kao i pri kreiranju alarma -
                    // alarm van fizickog opsega velicine nema smisla).
                    if (tag is AnalogInput aiForLimitCheck)
                    {
                        var outOfRange = ContextClass.Instance.Alarms.Local
                            .Where(a => a.AnalogInputName == aiForLimitCheck.Name)
                            .Where(a => a.LimitValue < low || a.LimitValue > high)
                            .ToList();

                        if (outOfRange.Count > 0)
                        {
                            var opisi = string.Join(", ", outOfRange.Select(a => $"'{a.Message}' ({a.LimitValue})"));
                            throw new Exception(
                                $"Nove granice [{low} - {high}] bi ostavile van opsega postojece alarme: {opisi}. " +
                                "Prvo izmenite/obrisite te alarme (dugme Details), pa tek onda granice taga.");
                        }
                    }

                    analog.LowLimit = low;
                    analog.HighLimit = high;
                    analog.Units = (UnitsTxt.Text ?? "").Trim();
                }

                if (tag is AnalogInput ai)
                {
                    ai.Deadband = ParseDouble(DeadbandTxt.Text, "Deadband");
                    ai.Hysteresis = ParseDouble(HysteresisTxt.Text, "Hysteresis");
                }

                if (tag is IOutputTag output)
                {
                    output.InitialValue = ParseDouble(InitialValueTxt.Text, "Initial value");
                }

                DataConcentratorManager.UpdateTag(tag);

                // Ako je korisnik promenio On scan checkbox, pokreni/zaustavi skeniranje
                // (UpdateTag samo snima parametre, ToggleScan upravlja pozadinskom niti).
                if (previousOnScan.HasValue && tag is IInputTag inputAfter
                    && previousOnScan.Value != inputAfter.OnScan)
                {
                    DataConcentratorManager.ToggleScan(tag, inputAfter.OnScan);
                }

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Greska pri izmeni", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private double ParseDouble(string text, string fieldName)
        {
            if (!double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out double val))
                throw new Exception($"Polje '{fieldName}' mora biti validan broj.");

            return val;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
