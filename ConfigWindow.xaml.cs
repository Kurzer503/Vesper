using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Vesper.Services;

namespace Vesper
{
    /// <summary>The CONFIGURE box. EXIT changes nothing. SAVE &amp; EXIT checks the
    /// zip first, and stays open with a message if something is wrong with it.</summary>
    public partial class ConfigWindow : Window
    {
        private readonly Settings _settings;
        private bool _closed;

        /// <summary>Raised only after something was really saved.</summary>
        public event Action? Saved;

        public ConfigWindow(Settings settings)
        {
            InitializeComponent();
            _settings = settings;

            ZipBox.Text = settings.ZipCode ?? "";
            StatusText.Text = settings.Town ?? "No zip code set.";

            VersionText.Text = "Vesper " + UpdateService.CurrentVersion;

            Loaded += (_, _) =>
            {
                ScreenPlacement.CenterOnMouseMonitor(new WindowInteropHelper(this).Handle);
                Activate();
                ZipBox.Focus();
                ZipBox.SelectAll();
            };
            MouseLeftButtonDown += (_, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed) DragMove();
            };
            Closed += (_, _) => _closed = true;
        }

        private void Exit_Click(object sender, RoutedEventArgs e) => Close();

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            string zip = ZipBox.Text.Trim();

            if (zip == (_settings.ZipCode ?? ""))
            {
                Close(); // nothing changed
                return;
            }

            if (zip == "")
            {
                Store(null, null);
                return;
            }

            if (zip.Length != 5 || !int.TryParse(zip, System.Globalization.NumberStyles.None, null, out _))
            {
                StatusText.Text = "A zip code is 5 numbers.";
                return;
            }

            SaveButton.IsEnabled = false;
            ZipBox.IsEnabled = false;
            StatusText.Text = "Looking it up...";

            var (place, problem) = await ZipLookup.FindAsync(zip);
            if (_closed) return; // they hit EXIT while it was looking

            if (place == null)
            {
                SaveButton.IsEnabled = true;
                ZipBox.IsEnabled = true;
                StatusText.Text = problem ?? "";
                ZipBox.Focus();
                return;
            }
            Store(zip, place);
        }

        private void Store(string? zip, ZipPlace? place)
        {
            _settings.ZipCode = zip;
            _settings.Town = place?.Town;
            _settings.Latitude = place?.Latitude;
            _settings.Longitude = place?.Longitude;
            _settings.Save();
            Saved?.Invoke();
            Close();
        }
    }
}
