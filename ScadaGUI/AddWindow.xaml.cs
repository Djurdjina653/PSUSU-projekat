using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using DataConcentrator;

namespace ScadaGUI
{
    /// <summary>
    /// Zajednicki prozor za dodavanje taga (AI/AO/DI/DO) ili alarma - izgled prozora
    /// se menja u zavisnosti od odabira u combo box-u na vrhu prozora.
    /// </summary>
    public partial class AddWindow : Window
    {
        public AddWindow()
        {
            InitializeComponent();
            Loaded += (s, e) => UpdatePanels();
        }

        private string SelectedType => (TypeCombo.SelectedItem as ComboBoxItem)?.Content?.ToString();

        private void TypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdatePanels();
        }

        private void UpdatePanels()
        {
            if (CommonPanel == null) return; // prozor jos nije u potpunosti ucitan

            string type = SelectedType;

            bool isAlarm = type == "Alarm";
            bool isInput = type == "AI" || type == "DI";
            bool isOutput = type == "AO" || type == "DO";
            bool isAnalog = type == "AI" || type == "AO";
            bool isAI = type == "AI";

            CommonPanel.Visibility = isAlarm ? Visibility.Collapsed : Visibility.Visible;
            InputPanel.Visibility = isInput ? Visibility.Visible : Visibility.Collapsed;
            AnalogPanel.Visibility = isAnalog ? Visibility.Visible : Visibility.Collapsed;
            AnalogInputPanel.Visibility = isAI ? Visibility.Visible : Visibility.Collapsed;
            OutputPanel.Visibility = isOutput ? Visibility.Visible : Visibility.Collapsed;
            AlarmPanel.Visibility = isAlarm ? Visibility.Visible : Visibility.Collapsed;

            if (!isAlarm && type != null)
            {
                // Nudimo samo adrese koje zaista postoje u PLC simulatoru za odabrani tip
                // taga - korisnik vise ne moze da ukuca nepostojecu/pogresno napisanu adresu.
                IOAddressCombo.ItemsSource = PLC.Instance.GetAddressesForType(type);
                IOAddressCombo.SelectedIndex = 0;
            }

            if (isAlarm)
            {
                AnalogInputCombo.ItemsSource = ContextClass.Instance.Tags.Local
                    .OfType<AnalogInput>()
                    .Select(ai => ai.Name)
                    .ToList();
            }
        }

        private void Confirm_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string type = SelectedType;

                if (type == "Alarm")
                {
                    AddAlarm();
                }
                else
                {
                    AddTag(type);
                }

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Greska pri unosu", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        #region Tag creation + validation

        private void AddTag(string type)
        {
            string name = (NameTxt.Text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name))
                throw new Exception("Ime taga je obavezno.");

            if (ContextClass.Instance.Tags.Local.Any(t => t.Name == name))
                throw new Exception("Tag sa tim imenom vec postoji.");

            string ioAddress = IOAddressCombo.SelectedItem as string;
            if (string.IsNullOrWhiteSpace(ioAddress))
                throw new Exception("Izaberite I/O adresu.");

            if (ContextClass.Instance.Tags.Local.Any(t =>
                    string.Equals(t.IOAddress, ioAddress, StringComparison.OrdinalIgnoreCase)))
                throw new Exception($"Adresa {ioAddress} je vec dodeljena drugom tagu.");

            Tag tag;

            switch (type)
            {
                case "AI":
                    {
                        var ai = new AnalogInput();
                        SetInputProps(ai);
                        SetAnalogProps(ai);
                        ai.Deadband = ParseDouble(DeadbandTxt.Text, "Deadband");
                        ai.Hysteresis = ParseDouble(HysteresisTxt.Text, "Hysteresis");
                        tag = ai;
                        break;
                    }
                case "AO":
                    {
                        var ao = new AnalogOutput();
                        SetAnalogProps(ao);
                        ao.InitialValue = ParseDouble(InitialValueTxt.Text, "Initial value");
                        tag = ao;
                        break;
                    }
                case "DI":
                    {
                        var di = new DigitalInput();
                        SetInputProps(di);
                        tag = di;
                        break;
                    }
                case "DO":
                    {
                        var digitalOutput = new DigitalOutput
                        {
                            InitialValue = ParseDouble(InitialValueTxt.Text, "Initial value")
                        };
                        tag = digitalOutput;
                        break;
                    }
                default:
                    throw new Exception("Nepoznat tip taga.");
            }

            tag.Name = name;
            tag.Description = (DescriptionTxt.Text ?? "").Trim();
            tag.IOAddress = ioAddress;

            DataConcentratorManager.AddTag(tag);
        }

        private void SetInputProps(IInputTag input)
        {
            double scanTime = ParseDouble(ScanTimeTxt.Text, "Scan time");
            if (scanTime <= 0)
                throw new Exception("Scan time mora biti pozitivan broj.");

            input.ScanTime = (int)scanTime;
            input.OnScan = OnScanChk.IsChecked == true;
        }

        private void SetAnalogProps(IAnalogTag analog)
        {
            analog.LowLimit = ParseDouble(LowLimitTxt.Text, "Low limit");
            analog.HighLimit = ParseDouble(HighLimitTxt.Text, "High limit");

            if (analog.HighLimit <= analog.LowLimit)
                throw new Exception("High limit mora biti veci od Low limit.");

            analog.Units = (UnitsTxt.Text ?? "").Trim();
        }

        private double ParseDouble(string text, string fieldName)
        {
            if (!double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out double val))
                throw new Exception($"Polje '{fieldName}' mora biti validan broj.");

            return val;
        }

        #endregion

        #region Alarm creation

        private void AddAlarm()
        {
            if (AnalogInputCombo.SelectedItem == null)
                throw new Exception("Izaberite analogni ulaz nad kojim se dodaje alarm.");

            string aiName = AnalogInputCombo.SelectedItem.ToString();
            double limit = ParseDouble(LimitValueTxt.Text, "Limit value");
            // Granica alarma mora biti unutar opsega [LowLimit, HighLimit] samog AI taga -
            // alarm van fizickog opsega velicine nikad ne bi mogao da se aktivira (ili bi
            // uvek bio aktivan), pa nema smisla dozvoliti takav unos.
            var ai = ContextClass.Instance.Tags.Local
                .OfType<AnalogInput>()
                .FirstOrDefault(t => t.Name == aiName);

            if (ai != null && (limit < ai.LowLimit || limit > ai.HighLimit))
            {
                throw new Exception(
                    $"Granica alarma ({limit}) mora biti u opsegu taga {aiName} " +
                    $"[{ai.LowLimit} - {ai.HighLimit}].");
            }

            string dirText = (DirectionCombo.SelectedItem as ComboBoxItem)?.Content?.ToString();
            AlarmDirection direction = dirText == "Below" ? AlarmDirection.Below : AlarmDirection.Above;

            string message = (MessageTxt.Text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(message))
                throw new Exception("Poruka o alarmu je obavezna.");

            var alarm = new Alarm
            {
                AnalogInputName = aiName,
                LimitValue = limit,
                Direction = direction,
                Message = message,
                State = AlarmState.Inactive
            };

            DataConcentratorManager.AddAlarm(alarm);
        }

        #endregion
    }
}
