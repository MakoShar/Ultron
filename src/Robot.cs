using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Ultron
{
    internal sealed class Robot
    {
        internal const int Width = 216;
        internal const int Height = 206;
        internal const int Center = Width / 2;
        internal const int Footline = 182;
        internal const double ReactionDuration = 1.6;
        internal const double AlarmDuration = 5;

        private static readonly Color Outline = Color.FromArgb(17, 26, 35);
        private static readonly Color Shadow = Color.FromArgb(34, 49, 63);
        private static readonly Color Steel = Color.FromArgb(109, 137, 152);
        private static readonly Color Alloy = Color.FromArgb(171, 193, 203);
        private static readonly Color Light = Color.FromArgb(222, 235, 237);
        private static readonly Color Ember = Color.FromArgb(255, 91, 55);
        private static readonly Color Hot = Color.FromArgb(255, 201, 129);
        private static readonly Color Ice = Color.FromArgb(112, 236, 241);

        private double stride;
        private float walk, sit, air, drag, lookX, lookY;

        internal void Draw(Graphics canvas, float scale, double seconds, double elapsed, int direction,
            bool walking, bool perched, bool airborne, bool held, double landingAge,
            double reactionAge, double alarmAge, PointF pointer)
        {
            float blend = (float)(1 - Math.Exp(-elapsed * 14));
            walk = Approach(walk, walking ? 1 : 0, blend);
            sit = Approach(sit, perched ? 1 : 0, blend);
            air = Approach(air, airborne ? 1 : 0, blend);
            drag = Approach(drag, held ? 1 : 0, blend);
            lookX = Approach(lookX, held ? 0 : Limit(pointer.X / 125), blend);
            lookY = Approach(lookY, held ? 0 : Limit(pointer.Y / 130), blend);
            stride += elapsed * 10;

            canvas.Clear(Color.Transparent);
            canvas.SmoothingMode = SmoothingMode.AntiAlias;
            canvas.ScaleTransform(scale, scale);
            canvas.TranslateTransform(Center, 0);
            canvas.ScaleTransform(direction, 1);

            float pulse = 0.5f + 0.5f * Wave(seconds * 3.4);
            float greeting = Envelope(reactionAge, ReactionDuration, 0.23, 0.34);
            float alarm = Envelope(alarmAge, AlarmDuration, 0.15, 0.45);
            float impact = Envelope(landingAge, 0.35, 0.06, 0.24);
            float wake = 1 - Ease(seconds / 0.77);
            float gait = Wave(stride);
            float swing = gait * walk;
            float rise = (float)Math.Abs(Wave(stride)) * walk * 4.2f;
            float torsoY = 131 + sit * 32 - air * 7 + impact * 8 + wake * 9 - rise;
            torsoY += Wave(seconds * 3.0) * (1 - walk) * 1.5f;
            float torsoX = swing * 2.5f + walk * 4;
            float headTurn = (lookX * direction * 5) + walk * 3;
            float headTilt = lookX * direction * 5 + greeting * -7 + drag * 8 + wake * -8;

            PointF farFoot = Foot(-1, gait, 0, sit, air, drag);
            PointF nearFoot = Foot(1, -gait, 1, sit, air, drag);
            DrawLeg(canvas, At(torsoX - 12, torsoY + 4), farFoot, -1, sit, true, air, seconds);
            DrawLeg(canvas, At(torsoX + 12, torsoY + 4), nearFoot, 1, sit, false, air, seconds);

            PointF farShoulder = At(torsoX - 22, torsoY - 30);
            PointF nearShoulder = At(torsoX + 22, torsoY - 30);
            var farElbow = At(torsoX - 34 + swing * 9 - drag * 10, torsoY - 8 - drag * 12);
            var farHand = At(farElbow.X + 1 + swing * 8, farElbow.Y + 17 - sit * 12 - drag * 6);
            DrawArm(canvas, farShoulder, farElbow, farHand, true);
            DrawBody(canvas, torsoX, torsoY, pulse, alarm, seconds);

            var nearElbow = At(torsoX + 34 - swing * 10 + drag * 11, torsoY - 7 - greeting * 30 - drag * 10);
            float wave = greeting > 0 ? Wave(reactionAge * 20) : 0;
            var nearHand = At(nearElbow.X - 2 - swing * 8 + greeting * (12 + wave * 9),
                nearElbow.Y + 17 - greeting * 41 - sit * 12 - drag * 8);
            DrawArm(canvas, nearShoulder, nearElbow, nearHand, false);

            float headY = torsoY - 64 + lookY * 3 + wake * 5 - greeting * 3;
            DrawHead(canvas, At(torsoX + headTurn, headY), headTilt, lookX * direction, lookY,
                seconds, greeting, alarm, wake, pulse);
        }

        private PointF Foot(int side, float phase, int offset, float perch, float airborne, float carried)
        {
            float x = side * 16 + phase * walk * 19 + perch * (side * 4 + 16) + airborne * side * 3;
            float lift = Math.Max(0, phase) * walk * 12 + airborne * 15 + carried * (7 + offset * 5);
            return At(x, Footline - lift + perch * (8 + offset * 3));
        }

        private static void DrawLeg(Graphics g, PointF hip, PointF foot, int side, float perched,
            bool far, float airborne, double seconds)
        {
            var ankle = At(foot.X - 2, foot.Y - 8);
            var knee = At((hip.X + ankle.X) / 2 + 3 + perched * 15, (hip.Y + ankle.Y) / 2 - perched * 12);
            Segment(g, hip, knee, 7, far ? Shadow : Steel);
            Segment(g, knee, ankle, 7, far ? Steel : Alloy);
            Joint(g, knee, 5.2f, far ? Steel : Alloy);

            var state = g.Save();
            g.TranslateTransform(foot.X, foot.Y);
            if (airborne > 0.05f)
            {
                float length = airborne * (9 + Wave(seconds * 49 + side) * 4);
                using (var flame = new SolidBrush(Color.FromArgb((int)(airborne * 170), Ice)))
                    g.FillPolygon(flame, new[] { At(-5, -1), At(3, -1), At(0, length) });
                using (var flame = new SolidBrush(Color.FromArgb((int)(airborne * 210), Light)))
                    g.FillPolygon(flame, new[] { At(-2, -1), At(1, -1), At(0, length * 0.6f) });
            }
            Plate(g, far ? Steel : Alloy, Shadow, At(-10, -11), At(3, -11), At(13, -5),
                At(13, -1), At(-12, -1), At(-13, -5));
            Line(g, far ? Steel : Light, 1.1f, At(-5, -7), At(4, -7), At(8, -5));
            g.Restore(state);
        }

        private static void DrawArm(Graphics g, PointF shoulder, PointF elbow, PointF hand, bool far)
        {
            Segment(g, shoulder, elbow, 7, far ? Shadow : Steel);
            Joint(g, elbow, 5.3f, far ? Steel : Alloy);
            Segment(g, elbow, hand, 8, far ? Steel : Alloy);
            Joint(g, hand, 6, far ? Steel : Alloy);
            var angle = (float)(Math.Atan2(hand.Y - elbow.Y, hand.X - elbow.X) * 180 / Math.PI) - 90;
            var state = g.Save();
            g.TranslateTransform(hand.X, hand.Y);
            g.RotateTransform(angle);
            Plate(g, far ? Steel : Alloy, Shadow, At(-5, -3), At(4, -3), At(6, 2),
                At(3, 8), At(-3, 8), At(-6, 3));
            Line(g, Light, 1, At(-2, 2), At(2, 2));
            g.Restore(state);
        }

        private static void DrawBody(Graphics g, float x, float y, float pulse, float alarm, double seconds)
        {
            var state = g.Save();
            g.TranslateTransform(x, y);
            Plate(g, Steel, Shadow, At(-16, -11), At(16, -11), At(18, 4), At(10, 11), At(-10, 11), At(-18, 4));
            Segment(g, At(0, -57), At(0, -35), 12, Steel);
            Line(g, Light, 1.1f, At(-5, -48), At(5, -48));
            Line(g, Steel, 1.1f, At(-5, -44), At(5, -44));

            Plate(g, Alloy, Shadow, At(-29, -34), At(-17, -42), At(17, -42), At(29, -34),
                At(24, -15), At(13, -5), At(-13, -5), At(-25, -15));
            Panel(g, Shadow, At(-20, -34), At(-10, -37), At(11, -37), At(21, -34),
                At(15, -16), At(8, -11), At(-8, -11), At(-15, -16));
            Line(g, Light, 1.35f, At(-26, -31), At(-17, -38), At(-11, -38));
            Line(g, Light, 1.35f, At(26, -31), At(17, -38), At(11, -38));
            Line(g, Steel, 1, At(-23, -22), At(-18, -19), At(-16, -15));
            Line(g, Steel, 1, At(23, -22), At(18, -19), At(16, -15));

            float flash = (0.5f + 0.5f * Wave(seconds * 15)) * alarm;
            Color signal = Mix(Ember, Hot, pulse * 0.23f + flash * 0.65f);
            Joint(g, At(0, -24), 11.7f, Steel);
            Glow(g, At(0, -24), 8.5f, signal, 0.46f + pulse * 0.28f + flash * 0.24f);
            Panel(g, signal, At(0, -31), At(6, -24), At(0, -17), At(-6, -24));
            Panel(g, Light, At(0, -27), At(2.8f, -24), At(0, -21), At(-2.8f, -24));
            g.Restore(state);
        }

        private static void DrawHead(Graphics g, PointF position, float angle, float look, float gazeY,
            double seconds, float greeting, float alarm, float wake, float pulse)
        {
            var state = g.Save();
            g.TranslateTransform(position.X, position.Y);
            g.RotateTransform(angle);

            Plate(g, Steel, Shadow, At(-37, -10), At(-26, -15), At(-24, 12), At(-29, 20), At(-37, 14));
            Plate(g, Alloy, Shadow, At(37, -10), At(26, -15), At(24, 12), At(29, 20), At(37, 14));
            Line(g, Ice, 1.3f, At(34, -3), At(34, 8));
            Line(g, Ember, 1.3f, At(-34, -3), At(-34, 8));

            Plate(g, Light, Shadow, At(-32, -13), At(-28, -26), At(-17, -34), At(17, -34),
                At(29, -26), At(32, -13), At(29, 16), At(18, 29), At(11, 34), At(-11, 34),
                At(-18, 29), At(-29, 16));
            Panel(g, Steel, At(-17, -31), At(-7, -31), At(-11, -18), At(-25, -12), At(-28, -15));
            Panel(g, Shadow, At(18, -30), At(28, -23), At(29, -12), At(16, -17), At(8, -30));
            Line(g, Light, 1.35f, At(-24, -24), At(-16, -30), At(-9, -30));
            Line(g, Alloy, 1.3f, At(16, -29), At(23, -25), At(27, -19));
            Line(g, Shadow, 1.1f, At(-5, -30), At(-7, -20), At(-4, -17));
            Line(g, Steel, 1.1f, At(5, -30), At(7, -20), At(4, -17));
            Line(g, Ice, 1.2f, At(-2, -25), At(2, -25));

            Plate(g, Shadow, Outline, At(-29, -10), At(-18, -15), At(18, -15), At(29, -10),
                At(26, 9), At(16, 14), At(-16, 14), At(-26, 9));
            Panel(g, Color.FromArgb(14, 22, 31), At(-24, -8), At(-16, -12), At(16, -12), At(24, -8),
                At(22, 7), At(15, 11), At(-15, 11), At(-22, 7));

            double blink = seconds % 4.7;
            float close = blink >= 4.52 ? Math.Max(0, 1 - (float)Math.Abs(blink - 4.61) / 0.09f) : 0;
            float eyeHeight = Math.Max(1.2f, (4.5f + alarm * 1.5f) * (1 - close) * (1 - wake * 0.78f));
            float eyeY = gazeY * 1.8f - greeting * 1.5f;
            Color eyes = Mix(Ember, Ice, greeting * 0.84f);
            DrawEye(g, -13.4f + look * 2, eyeY, eyeHeight, -1, eyes, greeting, pulse);
            DrawEye(g, 13.4f + look * 2, eyeY, eyeHeight, 1, eyes, greeting, pulse);
            if (wake > 0.01f)
            {
                float scanY = -9 + (1 - wake) * 18;
                Line(g, Color.FromArgb((int)(wake * 205), Ice), 1.25f, At(-19, scanY), At(19, scanY));
            }

            Panel(g, Shadow, At(-21, 18), At(-13, 20), At(-9, 27), At(-13, 28), At(-20, 22));
            Panel(g, Shadow, At(21, 18), At(13, 20), At(9, 27), At(13, 28), At(20, 22));
            Line(g, Light, 1.1f, At(-7, 29), At(7, 29));
            Line(g, Ember, 1.1f, At(-3, 24), At(3, 24));
            g.Restore(state);
        }

        private static void DrawEye(Graphics g, float x, float y, float height, int side, Color color,
            float greeting, float pulse)
        {
            Glow(g, At(x, y), 9, color, 0.47f + pulse * 0.22f);
            float incline = side * (1 - greeting * 1.9f);
            Panel(g, color, At(x - 6, y - height + incline), At(x + 6, y - height - incline),
                At(x + 5, y + height - incline), At(x - 4, y + height + incline));
            Line(g, Mix(Hot, Light, greeting), 1.1f, At(x - 3.5f, y), At(x + 3.5f, y));
        }

        private static void Plate(Graphics g, Color top, Color bottom, params PointF[] points)
        {
            using (var path = new GraphicsPath())
            using (var border = new Pen(Outline, 2.3f) { LineJoin = LineJoin.Round })
            {
                path.AddPolygon(points);
                using (var fill = new LinearGradientBrush(path.GetBounds(), top, bottom, 105))
                    g.FillPath(fill, path);
                g.DrawPath(border, path);
            }
        }

        private static void Panel(Graphics g, Color color, params PointF[] points)
        {
            using (var fill = new SolidBrush(color))
                g.FillPolygon(fill, points);
        }

        private static void Glow(Graphics g, PointF center, float radius, Color color, float power)
        {
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(center.X - radius, center.Y - radius, radius * 2, radius * 2);
                using (var brush = new PathGradientBrush(path))
                {
                    brush.CenterColor = Color.FromArgb(Math.Min(255, (int)(230 * power)), color);
                    brush.SurroundColors = new[] { Color.FromArgb(0, color) };
                    g.FillPath(brush, path);
                }
            }
        }

        private static void Joint(Graphics g, PointF center, float radius, Color color)
        {
            var bounds = new RectangleF(center.X - radius, center.Y - radius, radius * 2, radius * 2);
            using (var bevel = new LinearGradientBrush(bounds, color, Shadow, 90))
            using (var border = new Pen(Outline, 1.7f))
            {
                g.FillEllipse(bevel, bounds);
                g.DrawEllipse(border, bounds);
            }
        }

        private static void Segment(Graphics g, PointF start, PointF end, float width, Color color)
        {
            Line(g, Outline, width + 3, start, end);
            Line(g, color, width, start, end);
        }

        private static void Line(Graphics g, Color color, float width, params PointF[] points)
        {
            using (var pen = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLines(pen, points);
        }

        private static float Envelope(double age, double duration, double attack, double release)
        {
            if (age < 0 || age >= duration)
                return 0;
            return Ease(age / attack) * Ease((duration - age) / release);
        }

        private static float Ease(double value)
        {
            float t = (float)Math.Max(0, Math.Min(1, value));
            return t * t * (3 - 2 * t);
        }

        private static float Limit(float value) { return Math.Max(-1, Math.Min(1, value)); }
        private static float Wave(double phase) { return (float)Math.Sin(phase); }
        private static PointF At(float x, float y) { return new PointF(x, y); }
        private static float Approach(float value, float target, float amount) { return value + (target - value) * amount; }

        private static Color Mix(Color first, Color second, float amount)
        {
            return Color.FromArgb((int)Approach(first.R, second.R, amount), (int)Approach(first.G, second.G, amount),
                (int)Approach(first.B, second.B, amount));
        }
    }
}
