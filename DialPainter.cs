using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vesper.Services;

namespace Vesper
{
    /// <summary>Loads the two painted circles and turns them into one dial.</summary>
    internal static class DialPainter
    {
        private static byte[]? _day, _night;
        private static int _size;

        public static ImageSource Paint(double dayMiddle, double halfDay, double glowWidth)
        {
            _day ??= Load("day.png");
            _night ??= Load("night.png");
            byte[] pixels = DialBlend.Build(_day, _night, _size, dayMiddle, halfDay, glowWidth);
            var picture = BitmapSource.Create(_size, _size, 96, 96, PixelFormats.Bgra32, null, pixels, _size * 4);
            picture.Freeze();
            return picture;
        }

        private static byte[] Load(string name)
        {
            var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/" + name));
            using var stream = resource.Stream;
            var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            var bgra = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
            _size = bgra.PixelWidth;
            var pixels = new byte[_size * _size * 4];
            bgra.CopyPixels(pixels, _size * 4, 0);
            return pixels;
        }
    }
}
