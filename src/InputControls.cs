using System.Drawing;
using System.Drawing.Drawing2D;

namespace Ultron
{
    internal enum InputControl { None, Microphone, Camera }

    internal static class InputControls
    {
        internal static readonly Color Background = Color.FromArgb(19, 28, 39);
        internal static readonly Color Light = Color.FromArgb(227, 240, 243);
        internal static readonly Color Muted = Color.FromArgb(165, 187, 196);
        internal static readonly Color Accent = Color.FromArgb(120, 230, 237);
        private static readonly Color Active = Color.FromArgb(255, 122, 104);
        private static readonly RectangleF Microphone = new RectangleF(168, 50, 32, 32);
        private static readonly RectangleF Camera = new RectangleF(168, 87, 32, 32);

        internal static InputControl HitTest(PointF position)
        {
            if (Microphone.Contains(position))
                return InputControl.Microphone;
            if (Camera.Contains(position))
                return InputControl.Camera;
            return InputControl.None;
        }

        internal static bool InReach(PointF position)
        {
            // Leave a narrow transparent path from the shoulder to the buttons.
            return new RectangleF(144, 43, 62, 83).Contains(position);
        }

        internal static void Draw(Graphics canvas, float scale, InputControl hover, InputControl pressed,
            bool microphoneOpen, bool cameraOpen)
        {
            canvas.ResetTransform();
            canvas.ScaleTransform(scale, scale);
            DrawButton(canvas, Microphone, InputControl.Microphone, hover, pressed, microphoneOpen);
            DrawButton(canvas, Camera, InputControl.Camera, hover, pressed, cameraOpen);
        }

        private static void DrawButton(Graphics canvas, RectangleF bounds, InputControl button,
            InputControl hover, InputControl pressed, bool active)
        {
            var state = canvas.Save();
            canvas.TranslateTransform(bounds.Left, bounds.Top);
            Color ink = active ? Active : hover == button ? Accent : Light;
            using (var shape = new GraphicsPath())
            using (var fill = new SolidBrush(pressed == button ? Color.FromArgb(39, 70, 82) : Background))
            using (var outline = new Pen(hover == button || active ? ink : Color.FromArgb(82, 118, 133), 1.35f))
            using (var glyph = new Pen(ink, 1.65f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                shape.AddArc(1, 1, 15, 15, 180, 90);
                shape.AddArc(16, 1, 15, 15, 270, 90);
                shape.AddArc(16, 16, 15, 15, 0, 90);
                shape.AddArc(1, 16, 15, 15, 90, 90);
                shape.CloseFigure();
                canvas.FillPath(fill, shape);
                canvas.DrawPath(outline, shape);

                if (button == InputControl.Microphone)
                {
                    using (var capsule = new GraphicsPath())
                    {
                        capsule.AddArc(12.5f, 6.5f, 7, 7, 180, 180);
                        capsule.AddArc(12.5f, 12.5f, 7, 7, 0, 180);
                        capsule.CloseFigure();
                        canvas.DrawPath(glyph, capsule);
                    }
                    canvas.DrawArc(glyph, 9, 8.5f, 14, 14, 0, 180);
                    canvas.DrawLine(glyph, 16, 22.5f, 16, 26);
                    canvas.DrawLine(glyph, 12.8f, 26, 19.2f, 26);
                }
                else
                {
                    canvas.DrawPolygon(glyph, new[]
                    {
                        new PointF(7, 11), new PointF(11.5f, 11), new PointF(13, 8.5f),
                        new PointF(19, 8.5f), new PointF(20.5f, 11), new PointF(25, 11),
                        new PointF(25, 23), new PointF(7, 23)
                    });
                    canvas.DrawEllipse(glyph, 12.5f, 13.5f, 7, 7);
                }
            }
            canvas.Restore(state);
        }
    }
}
