using System;
using System.Threading.Tasks;
using System.Windows;

namespace SnowSweep
{
    static class Program
    {
        [STAThread]
        static int Main()
        {
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Write("FATAL: " + e.ExceptionObject);
            TaskScheduler.UnobservedTaskException += (s, e) => { Log.Write("task: " + e.Exception); e.SetObserved(); };

            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            app.DispatcherUnhandledException += (s, e) =>
            {
                Log.Write("UI: " + e.Exception);
                e.Handled = true;
                try { Ui.Toast("A apărut o eroare: " + e.Exception.Message, false); } catch { }
            };
            Settings.Load();
            Th.Install(app);
            try
            {
                var w = new MainWindow();
                return app.Run(w);
            }
            catch (Exception ex)
            {
                Log.Write("startup: " + ex);
                MessageBox.Show("SnowSweep nu a putut porni:\n\n" + ex.Message, "SnowSweep", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }
    }
}
