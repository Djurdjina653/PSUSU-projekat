using System;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;
using DataConcentrator;

namespace ScadaGUI
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            DispatcherUnhandledException += App_DispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

            try
            {
                // Kolekcije se moraju "sinhronizovati" PRE nego sto pozadinski thread-ovi
                // (skeniranje ulaza) pocnu da ih menjaju - zato se ovo radi pre Initialize().
                BindingOperations.EnableCollectionSynchronization(
                    ContextClass.Instance.Tags.Local, DataConcentratorManager.CollectionLock);
                BindingOperations.EnableCollectionSynchronization(
                    ContextClass.Instance.Alarms.Local, DataConcentratorManager.CollectionLock);
                BindingOperations.EnableCollectionSynchronization(
                    ContextClass.Instance.ActivatedAlarms.Local, DataConcentratorManager.CollectionLock);

                DataConcentratorManager.Initialize();
            }
            catch (Exception ex)
            {
                Logger.Log(TraceFlags.Error, "Greska prilikom pokretanja aplikacije: " + ex.Message);
                MessageBox.Show(
                    "Doslo je do greske prilikom pokretanja aplikacije (proverite konekciju ka bazi u App.config):\n" + ex.Message,
                    "Greska pri pokretanju", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            Logger.Log(TraceFlags.Error, "Neobradjen izuzetak: " + e.Exception.Message);
            MessageBox.Show("Doslo je do neocekivane greske:\n" + e.Exception.Message,
                "Greska", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        }

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            Logger.Log(TraceFlags.Error, "Fatalna greska: " + (e.ExceptionObject as Exception)?.Message);
        }
    }
}
