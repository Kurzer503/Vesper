using System;
using System.Windows;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace Vesper
{
    /// <summary>The icon by the Windows clock. Same choices as the watch's own
    /// menu, but it doesn't depend on the watch being visible or reachable.</summary>
    internal sealed class TrayIcon : IDisposable
    {
        private readonly Forms.NotifyIcon _icon;
        private readonly Drawing.Icon _image;
        private readonly Forms.ContextMenuStrip _menu;

        public TrayIcon(MainWindow window)
        {
            var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/Vesper.ico"));
            using (var stream = resource.Stream)
                _image = new Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);

            _menu = new Forms.ContextMenuStrip
            {
                Renderer = new Forms.ToolStripProfessionalRenderer(new PaxColors()) { RoundedEdges = false },
                BackColor = PaxColors.Panel,
                ForeColor = PaxColors.Text,
            };

            var pax = new Forms.ToolStripMenuItem("Pax Time") { ForeColor = PaxColors.Text };
            pax.Click += (_, _) => window.SetRealTime(false);
            var real = new Forms.ToolStripMenuItem("Real Time") { ForeColor = PaxColors.Text };
            real.Click += (_, _) => window.SetRealTime(true);
            var pin = new Forms.ToolStripMenuItem("Toggle Pin to Front") { ForeColor = PaxColors.Text };
            pin.Click += (_, _) => window.TogglePin();
            var configure = new Forms.ToolStripMenuItem("CONFIGURE") { ForeColor = PaxColors.Text };
            configure.Click += (_, _) => window.Configure();
            var exit = new Forms.ToolStripMenuItem("Exit") { ForeColor = PaxColors.Text };
            exit.Click += (_, _) => Application.Current.Shutdown();

            _menu.Items.Add(pax);
            _menu.Items.Add(real);
            _menu.Items.Add(new Forms.ToolStripSeparator());
            _menu.Items.Add(pin);
            _menu.Items.Add(configure);
            _menu.Items.Add(exit);
            _menu.Opening += (_, _) =>
            {
                pax.Checked = !window.IsRealTime;
                real.Checked = window.IsRealTime;
                pin.Checked = window.IsPinned;
            };

            _icon = new Forms.NotifyIcon
            {
                Icon = _image,
                Text = "Vesper",
                ContextMenuStrip = _menu,
                Visible = true,
            };
        }

        public void Dispose()
        {
            _icon.Visible = false;
            _icon.Dispose();
            _menu.Dispose();
            _image.Dispose();
        }

        private sealed class PaxColors : Forms.ProfessionalColorTable
        {
            public static readonly Drawing.Color Panel = Drawing.Color.FromArgb(0x2B, 0x24, 0x1A);
            public static readonly Drawing.Color Hover = Drawing.Color.FromArgb(0x4D, 0x40, 0x2C);
            public static readonly Drawing.Color Edge = Drawing.Color.FromArgb(0x75, 0x64, 0x4D);
            public static readonly Drawing.Color Text = Drawing.Color.FromArgb(0xF2, 0xDB, 0xBA);
            public static readonly Drawing.Color Gold = Drawing.Color.FromArgb(0xB8, 0x8F, 0x4E);

            public override Drawing.Color ToolStripDropDownBackground => Panel;
            public override Drawing.Color ImageMarginGradientBegin => Panel;
            public override Drawing.Color ImageMarginGradientMiddle => Panel;
            public override Drawing.Color ImageMarginGradientEnd => Panel;
            public override Drawing.Color SeparatorDark => Edge;
            public override Drawing.Color SeparatorLight => Panel;
            public override Drawing.Color MenuBorder => Edge;
            public override Drawing.Color MenuItemBorder => Edge;
            public override Drawing.Color MenuItemSelected => Hover;
            public override Drawing.Color CheckBackground => Gold;
            public override Drawing.Color CheckSelectedBackground => Gold;
            public override Drawing.Color CheckPressedBackground => Gold;
        }
    }
}
