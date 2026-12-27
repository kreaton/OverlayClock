using System;
using OverlayClock.Services;
using Velopack;

namespace OverlayClock
{
    /// <summary>Entry point. The order of the steps in Main matters.</summary>
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // Must be the first thing to run: handles Velopack's install/update/uninstall hooks
            // and may exit the process. Don't swallow exceptions here.
            // It installs an update that was downloaded earlier, but not while another copy is open: that would close it.
            VelopackApp.Build()
                .SetAutoApplyOnStartup(!Updater.IsAnotherCopyRunning())
                .Run();

            // Not before Velopack, whose hooks must also run while a clock is open
            if (!SingleInstance.TryClaim()) return;

            // Check GitHub for a newer version in the background; it installs after the app closes.
            Updater.Start(Views.MainWindow.RepoUrl);

            var app = new App();
            app.InitializeComponent();
            app.Run();

            Updater.InstallOnExit();
        }
    }
}
