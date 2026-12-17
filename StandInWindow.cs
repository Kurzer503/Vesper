using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vesper.Services;

namespace Vesper
{
    /// <summary>Shows a picture of the watch, in the same spot, while the new
    /// version is swapped in behind it. See Services/UpdateSwap.cs.</summary>
    public sealed class StandInWindow : Window
    {
        public StandInWindow(UpdateSwap.Plan plan)
        {
            Title = "Vesper";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Width = 300;
            Height = 400;
            Content = LoadPicture();

            SourceInitialized += (_, _) =>
            {
                // Twice: landing on a screen with other scaling can resize it.
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                ScreenPlacement.MoveAndSize(hwnd, plan.X, plan.Y, plan.Width, plan.Height);
                ScreenPlacement.MoveAndSize(hwnd, plan.X, plan.Y, plan.Width, plan.Height);
            };

            ContentRendered += async (_, _) =>
            {
                UpdateSwap.Send(UpdateSwap.PictureUp);
                string? problem = await UpdateSwap.FinishAsync(plan);
                Hide();
                if (problem != null)
                    MessageBox.Show(problem, "Vesper", MessageBoxButton.OK, MessageBoxImage.Error);
                Application.Current.Shutdown();
            };
        }

        private static Image? LoadPicture()
        {
            try
            {
                using var file = File.OpenRead(UpdateSwap.PicturePath);
                var frame = BitmapFrame.Create(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                return new Image { Source = frame, Stretch = Stretch.Fill };
            }
            catch (Exception ex)
            {
                Log.Write("Update: no picture to show. " + ex.Message);
                return null; // the swap still happens, just without the picture
            }
        }
    }
}
