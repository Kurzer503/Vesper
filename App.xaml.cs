using System;
using System.IO;
using System.Threading;
using System.Windows;
using Vesper.Services;

namespace Vesper
{
    public partial class App : Application
    {
        private Mutex? _onlyOne;
        private EventWaitHandle? _showSignal;
        private RegisteredWaitHandle? _showWait;
        private TrayIcon? _tray;
        private bool _failed;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
                WriteCrashLog(args.ExceptionObject as Exception);
            DispatcherUnhandledException += (_, args) =>
            {
                args.Handled = true;
                Fail(args.Exception);
            };

            string mode = e.Args.Length > 0 ? e.Args[0] : "";
            string version = e.Args.Length > 1 ? e.Args[1] : "";

            // Started by the old version in the middle of an update: hold its
            // picture on screen and swap the files. See Services/UpdateSwap.cs.
            if (mode == UpdateSwap.FinishArg)
            {
                var plan = UpdateSwap.ReadPlan();
                if (plan == null) Shutdown();
                else new StandInWindow(plan).Show();
                return;
            }

            bool endOfUpdate = mode == UpdateSwap.UpdatedArg || mode == UpdateSwap.FailedArg;

            // An extra start while an update is swapping files would get in the way.
            if (!endOfUpdate && UpdateSwap.IsRunning())
            {
                Shutdown();
                return;
            }

            // Only one Vesper at a time. Starting it again brings the running
            // one to the front, in case it's lost behind another window.
            _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\Vesper.Show");
            _onlyOne = new Mutex(true, "Local\\Vesper.Running", out bool first);
            if (!first && endOfUpdate) first = WaitForOldOne(_onlyOne);
            if (!first)
            {
                _showSignal.Set();
                Shutdown();
                return;
            }

            try
            {
                var window = new MainWindow(mode, version);
                MainWindow = window;

                // Tray first: if the clock itself ever misbehaves, the icon is
                // still there to shut it down.
                _tray = new TrayIcon(window);
                window.Show();

                _showWait = ThreadPool.RegisterWaitForSingleObject(_showSignal,
                    (_, _) => Dispatcher.BeginInvoke(new Action(window.BringForward)),
                    null, Timeout.Infinite, false);
            }
            catch (Exception ex)
            {
                Fail(ex);
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _showWait?.Unregister(null);
            _tray?.Dispose();          // otherwise a dead icon lingers in the tray
            _showSignal?.Dispose();
            _onlyOne?.Dispose();
            base.OnExit(e);
        }

        private static bool WaitForOldOne(Mutex mutex)
        {
            try { return mutex.WaitOne(TimeSpan.FromSeconds(10)); }
            catch (AbandonedMutexException) { return true; } // the old one is gone, so it's ours
        }

        // Say what broke once, then close for real. No half-dead clock left running.
        private void Fail(Exception ex)
        {
            if (_failed) return;
            _failed = true;
            WriteCrashLog(ex);
            MessageBox.Show(
                "Vesper hit a problem and has to close. The details are in crash.log, next to Vesper.exe.\n\n" + ex.Message,
                "Vesper", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }

        private static void WriteCrashLog(Exception? ex)
        {
            try
            {
                File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "crash.log"),
                    DateTime.Now + Environment.NewLine + ex);
            }
            catch
            {
                // Nothing more to do if the log can't be written.
            }
        }
    }
}
