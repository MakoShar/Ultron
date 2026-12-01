using System;
using System.Drawing;
using System.Windows.Forms;

namespace Ultron
{
    internal abstract class InputWindow : Form
    {
        protected readonly Label Status;
        protected readonly FlowLayoutPanel Actions;
        protected readonly Panel Content;

        protected InputWindow(string title, Size size)
        {
            Text = "Ultron | " + title;
            BackColor = InputControls.Background;
            ForeColor = InputControls.Light;
            Font = new Font("Segoe UI", 10);
            ClientSize = size;
            MinimumSize = new Size(365, 245);
            StartPosition = FormStartPosition.Manual;
            Padding = new Padding(16);

            Content = new Panel { Dock = DockStyle.Fill };
            Actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom, Height = 50, Padding = new Padding(0, 10, 0, 0),
                FlowDirection = FlowDirection.RightToLeft, WrapContents = false
            };
            Status = new Label
            {
                Dock = DockStyle.Bottom, Height = 44, ForeColor = InputControls.Muted, Padding = new Padding(0, 8, 0, 0)
            };
            var heading = new Label { Text = title, Dock = DockStyle.Top, Height = 37, ForeColor = InputControls.Accent };
            heading.Font = new Font(Font.FontFamily, 15, FontStyle.Bold);
            Controls.Add(Content);
            Controls.Add(Status);
            Controls.Add(Actions);
            Controls.Add(heading);
            AddAction("Close", delegate { Close(); });
        }

        internal void PlaceNear(Point anchor)
        {
            Rectangle work = Screen.FromPoint(anchor).WorkingArea;
            int x = Math.Max(work.Left, Math.Min(work.Right - Width, anchor.X - Width / 2));
            int y = Math.Max(work.Top, Math.Min(work.Bottom - Height, anchor.Y - Height - 150));
            Location = new Point(x, y);
        }

        protected Button AddAction(string caption, EventHandler clicked)
        {
            var button = new Button
            {
                Text = caption, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Height = 32,
                Padding = new Padding(10, 2, 10, 2), FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(31, 47, 61), ForeColor = InputControls.Light
            };
            button.FlatAppearance.BorderColor = Color.FromArgb(72, 103, 118);
            button.Click += clicked;
            Actions.Controls.Add(button);
            return button;
        }
    }
}
