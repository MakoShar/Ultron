using System;
using System.Diagnostics;
using System.Drawing;
using System.Media;
using System.Windows.Forms;

namespace Ultron
{
    internal sealed class CompanionForm : Form
    {
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Timer frames = new Timer { Interval = 16 };
        private readonly Robot robot = new Robot();
        private readonly UltronVoice voice = new UltronVoice();
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly ToolStripMenuItem roamItem;
        private readonly ToolStripMenuItem voiceItem;
        private readonly ToolStripMenuItem reminderItem;
        private readonly ToolStripMenuItem cancelReminderItem;
        private readonly int processId;
        private LayeredSurface surface;
        private Point anchor, dragOrigin, dragAnchor;
        private Rectangle ground;
        private IntPtr perch;
        private int perchOffset, direction = -1;
        private float scale = 1;
        private double preciseX, walkSpeed, fallSpeed;
        private bool holding, dragging;
        private double previousFrame, idleUntil;
        private double lastHoverAt = double.NegativeInfinity;
        private bool showInputControls, shortcutsEnabled, microphoneShortcut, cameraShortcut;
        private InputControl pressedControl;
        private MicrophoneWindow microphone;
        private CameraWindow camera;
        private double reactionAt = double.NegativeInfinity;
        private double alarmAt = double.NegativeInfinity;
        private double landingAt = double.NegativeInfinity;
        private DateTime? reminder;

        internal CompanionForm()
        {
            using (var process = Process.GetCurrentProcess())
                processId = process.Id;

            Text = "Ultron";
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            TopMost = true;
            ClientSize = new Size(Robot.Width, Robot.Height);
            PlaceOnGround(Screen.PrimaryScreen.WorkingArea, false);
            Location = FrameLocation();

            roamItem = new ToolStripMenuItem("Roam on the desktop") { Checked = true, CheckOnClick = true };
            menu.Items.Add(roamItem);
            menu.Items.Add("Return to desktop edge", null, delegate
            {
                PlaceOnGround(Screen.FromPoint(anchor).WorkingArea, true);
            });

            var sizing = new ToolStripMenuItem("Size");
            AddSize(sizing, "Small", 0.75f);
            AddSize(sizing, "Medium", 1f);
            AddSize(sizing, "Large", 1.4f);
            menu.Items.Add(sizing);

            menu.Items.Add("Microphone (Alt+M)", null, delegate { ToggleInput(InputControl.Microphone); });
            menu.Items.Add("Camera (Alt+C)", null, delegate { ToggleInput(InputControl.Camera); });
            voiceItem = new ToolStripMenuItem("Voice feedback") { Checked = true, CheckOnClick = true };
            voiceItem.CheckedChanged += delegate
            {
                if (!voiceItem.Checked)
                    voice.Stop();
            };
            menu.Items.Add(voiceItem);

            reminderItem = new ToolStripMenuItem("Set reminder");
            AddReminder("1 minute", 1);
            AddReminder("5 minutes", 5);
            AddReminder("25 minutes", 25);
            reminderItem.DropDownItems.Add(new ToolStripSeparator());
            cancelReminderItem = new ToolStripMenuItem("Cancel reminder", null, delegate
            {
                reminder = null;
                UpdateReminderMenu();
            }) { Enabled = false };
            reminderItem.DropDownItems.Add(cancelReminderItem);
            menu.Items.Add(reminderItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit Ultron", null, delegate { Close(); });
            frames.Tick += delegate { Step(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= Native.Layered | Native.ToolWindow | Native.NoActivate;
                return parameters;
            }
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == Native.MouseActivateMessage)
            {
                message.Result = new IntPtr(Native.MouseActivateNoActivate);
                return;
            }
            if (message.Msg == Native.HotKeyMessage && shortcutsEnabled)
            {
                int shortcut = message.WParam.ToInt32();
                if (PointerHitsCompanion(Cursor.Position))
                {
                    if (shortcut == (int)InputControl.Microphone && microphoneShortcut)
                        ToggleInput(InputControl.Microphone);
                    if (shortcut == (int)InputControl.Camera && cameraShortcut)
                        ToggleInput(InputControl.Camera);
                }
                return;
            }
            base.WndProc(ref message);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            CreateSurface();
            Step();
            frames.Start();
        }

        protected override void OnPaint(PaintEventArgs e) { }
        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
                return;

            pressedControl = showInputControls ? InputControls.HitTest(LocalPoint(Cursor.Position)) : InputControl.None;
            if (pressedControl != InputControl.None)
            {
                Capture = true;
                return;
            }

            holding = true;
            dragging = false;
            dragOrigin = Cursor.Position;
            dragAnchor = anchor;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (holding)
                UpdateDrag(Cursor.Position);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            UpdateShortcuts(false);
            base.OnMouseLeave(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right)
            {
                menu.Show(Cursor.Position);
                return;
            }
            if (e.Button != MouseButtons.Left)
                return;

            if (pressedControl != InputControl.None)
                FinishControlClick();
            else if (holding)
                FinishDragOrClick();
        }

        private void FinishControlClick()
        {
            InputControl button = pressedControl;
            pressedControl = InputControl.None;
            Capture = false;
            Point pointer = Cursor.Position;
            if (InputControls.HitTest(LocalPoint(pointer)) == button && PointerHitsCompanion(pointer))
                ToggleInput(button);
        }

        private void FinishDragOrClick()
        {
            UpdateDrag(Cursor.Position);
            holding = false;
            Capture = false;
            if (dragging)
                LandNear(anchor);
            else
            {
                reactionAt = clock.Elapsed.TotalSeconds;
                Speak("Ready when you are.");
            }
            dragging = false;
            idleUntil = clock.Elapsed.TotalSeconds + 2.0;
        }

        private void UpdateDrag(Point pointer)
        {
            int dx = pointer.X - dragOrigin.X;
            int dy = pointer.Y - dragOrigin.Y;
            var threshold = SystemInformation.DragSize;
            if (!dragging && Math.Abs(dx) < threshold.Width / 2 && Math.Abs(dy) < threshold.Height / 2)
                return;

            dragging = true;
            perch = IntPtr.Zero;
            walkSpeed = 0;
            fallSpeed = 0;
            anchor = new Point(dragAnchor.X + dx, dragAnchor.Y + dy);
        }

        private void LandNear(Point feet)
        {
            var screen = Screen.FromPoint(feet);
            ground = screen.WorkingArea;
            int bestDistance = Math.Max(20, (int)(32 * scale));
            Rectangle bestBounds = Rectangle.Empty;
            perch = IntPtr.Zero;
            Native.EnumWindows(delegate(IntPtr window, IntPtr data)
            {
                Rectangle bounds;
                if (!Native.TryGetWindowBounds(window, processId, out bounds) ||
                    bounds.Top < screen.Bounds.Top || bounds.Top >= ground.Bottom - 12 ||
                    feet.X < bounds.Left || feet.X >= bounds.Right)
                    return true;

                int distance = Math.Abs(feet.Y - bounds.Top);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestBounds = bounds;
                    perch = window;
                }
                return distance != 0;
            }, IntPtr.Zero);

            if (perch != IntPtr.Zero)
            {
                perchOffset = feet.X - bestBounds.Left;
                FollowPerch(bestBounds);
                landingAt = clock.Elapsed.TotalSeconds;
                return;
            }

            ClampToGroundWidth();
            anchor.Y = Math.Min(anchor.Y, ground.Bottom - 1);
        }

        private void FollowPerch(Rectangle bounds)
        {
            int padding = Math.Min((int)(34 * scale), bounds.Width / 2);
            int x = Math.Max(bounds.Left + padding, Math.Min(bounds.Left + perchOffset, bounds.Right - padding));
            anchor = new Point(x, bounds.Top);
        }

        private void PlaceOnGround(Rectangle workArea, bool keepHorizontalPosition)
        {
            perch = IntPtr.Zero;
            ground = workArea;
            walkSpeed = 0;
            fallSpeed = 0;
            if (!keepHorizontalPosition)
                anchor.X = ground.Right - Math.Min(200, ground.Width / 3);
            anchor.Y = ground.Bottom - 1;
            ClampToGroundWidth();
            idleUntil = clock.Elapsed.TotalSeconds + 1.3;
        }

        private void ClampToGroundWidth()
        {
            int margin = Math.Min((int)(Robot.Width * scale / 2), ground.Width / 2);
            anchor.X = Math.Max(ground.Left + margin, Math.Min(anchor.X, ground.Right - margin));
            preciseX = anchor.X;
        }

        private bool AdvancePosition(double now, double elapsed)
        {
            if (holding || menu.Visible)
                return false;

            if (perch != IntPtr.Zero)
            {
                Rectangle bounds;
                if (Native.TryGetWindowBounds(perch, processId, out bounds) &&
                    Screen.FromRectangle(bounds).Bounds.IntersectsWith(bounds))
                {
                    FollowPerch(bounds);
                    return false;
                }

                perch = IntPtr.Zero;
                ground = Screen.FromPoint(anchor).WorkingArea;
                ClampToGroundWidth();
            }

            int floor = ground.Bottom - 1;
            if (anchor.Y != floor)
            {
                fallSpeed = Math.Min(520, fallSpeed + elapsed * 1200);
                double brakingSpeed = Math.Sqrt(Math.Max(0, floor - anchor.Y) * 1250);
                int step = Math.Max(1, (int)(elapsed * Math.Min(fallSpeed, brakingSpeed)));
                anchor.Y = Math.Min(floor, anchor.Y + step);
                if (anchor.Y == floor)
                {
                    landingAt = now;
                    fallSpeed = 0;
                }
                return false;
            }
            if (!roamItem.Checked || showInputControls || now < idleUntil ||
                now - reactionAt < Robot.ReactionDuration || now - alarmAt < Robot.AlarmDuration)
            {
                walkSpeed = 0;
                return false;
            }

            int margin = Math.Min((int)(Robot.Width * scale / 2), ground.Width / 2);
            walkSpeed = Math.Min(66 * scale, walkSpeed + 170 * scale * elapsed);
            preciseX += direction * walkSpeed * elapsed;
            int left = ground.Left + margin;
            int right = ground.Right - margin;
            if (preciseX <= left || preciseX >= right)
            {
                direction = preciseX <= left ? 1 : -1;
                anchor.X = preciseX <= left ? left : right;
                preciseX = anchor.X;
                walkSpeed = 0;
                idleUntil = now + 2.6;
                return false;
            }

            anchor.X = (int)Math.Round(preciseX);
            return true;
        }

        private Point FrameLocation()
        {
            return new Point(anchor.X - (int)Math.Round(Robot.Center * scale),
                anchor.Y - (int)Math.Round(Robot.Footline * scale));
        }

        private PointF LocalPoint(Point screenPoint)
        {
            Point origin = FrameLocation();
            return new PointF((screenPoint.X - origin.X) / scale, (screenPoint.Y - origin.Y) / scale);
        }

        private bool PointerHitsCompanion(Point point)
        {
            return Native.WindowFromPoint(new Native.Position(point.X, point.Y)) == Handle;
        }

        private void UpdateInputControls(double now, Point cursor)
        {
            bool canHover = !holding && !menu.Visible;
            bool hit = canHover && PointerHitsCompanion(cursor);
            if (hit || (canHover && showInputControls && InputControls.InReach(LocalPoint(cursor))))
                lastHoverAt = now;
            showInputControls = canHover && now - lastHoverAt < 0.25;
            UpdateShortcuts(hit && pressedControl == InputControl.None);
        }

        private void UpdateShortcuts(bool enabled)
        {
            if (shortcutsEnabled == enabled)
                return;
            shortcutsEnabled = enabled;
            if (enabled)
            {
                microphoneShortcut = Native.RegisterHotKey(Handle, (int)InputControl.Microphone,
                    Native.AltNoRepeat, (uint)Keys.M);
                cameraShortcut = Native.RegisterHotKey(Handle, (int)InputControl.Camera,
                    Native.AltNoRepeat, (uint)Keys.C);
            }
            else
            {
                if (microphoneShortcut)
                    Native.UnregisterHotKey(Handle, (int)InputControl.Microphone);
                if (cameraShortcut)
                    Native.UnregisterHotKey(Handle, (int)InputControl.Camera);
                microphoneShortcut = false;
                cameraShortcut = false;
            }
        }

        private void ToggleInput(InputControl input)
        {
            InputWindow window;
            if (input == InputControl.Microphone)
            {
                if (microphone != null)
                {
                    microphone.Close();
                    return;
                }
                voice.Stop();
                var next = new MicrophoneWindow(voice.Stop, text => Speak(text));
                next.FormClosed += delegate { microphone = null; };
                microphone = next;
                window = next;
            }
            else
            {
                if (camera != null)
                {
                    camera.Close();
                    return;
                }
                var next = new CameraWindow();
                next.FormClosed += delegate { camera = null; };
                camera = next;
                window = next;
            }
            window.PlaceNear(anchor);
            window.Show(this);
        }

        private bool Speak(string text)
        {
            return voiceItem.Checked && (microphone == null || !microphone.IsListening) && voice.Speak(text);
        }

        private void Step()
        {
            double now = clock.Elapsed.TotalSeconds;
            double elapsed = Math.Min(now - previousFrame, 0.1);
            previousFrame = now;
            if (holding)
            {
                if (Native.PrimaryButtonDown())
                    UpdateDrag(Cursor.Position);
                else
                    FinishDragOrClick();
            }
            if (pressedControl != InputControl.None && !Native.PrimaryButtonDown())
                FinishControlClick();

            Point cursor = Cursor.Position;
            UpdateInputControls(now, cursor);

            if (reminder.HasValue && DateTime.UtcNow >= reminder.Value)
            {
                reminder = null;
                UpdateReminderMenu();
                alarmAt = now;
                if (!Speak("Your reminder is due."))
                    SystemSounds.Exclamation.Play();
            }

            bool walking = AdvancePosition(now, elapsed);
            bool airborne = perch == IntPtr.Zero && anchor.Y < ground.Bottom - 1 && !holding;
            var pointer = new PointF((cursor.X - anchor.X) / scale,
                (cursor.Y - anchor.Y) / scale + Robot.Footline - 68);
            using (Graphics canvas = surface.BeginFrame())
            {
                robot.Draw(canvas, scale, now, elapsed, direction, walking, perch != IntPtr.Zero, airborne,
                    dragging, now - landingAt, now - reactionAt, now - alarmAt, pointer);
                if (showInputControls)
                {
                    InputControls.Draw(canvas, scale, InputControls.HitTest(LocalPoint(cursor)), pressedControl,
                        microphone != null && microphone.IsListening, camera != null && camera.IsStreaming);
                }
            }
            surface.Present(Handle, FrameLocation());
        }

        private void AddSize(ToolStripMenuItem parent, string label, float value)
        {
            var item = new ToolStripMenuItem(label) { Checked = scale == value };
            item.Click += delegate
            {
                if (scale == value)
                    return;

                foreach (ToolStripMenuItem option in parent.DropDownItems)
                    option.Checked = option == item;
                scale = value;
                if (perch == IntPtr.Zero)
                    ClampToGroundWidth();
                CreateSurface();
                Step();
            };
            parent.DropDownItems.Add(item);
        }

        private void CreateSurface()
        {
            var replacement = new LayeredSurface((int)Math.Ceiling(Robot.Width * scale),
                (int)Math.Ceiling(Robot.Height * scale));
            if (surface != null)
                surface.Dispose();
            surface = replacement;
        }

        private void AddReminder(string label, int minutes)
        {
            reminderItem.DropDownItems.Add(label, null, delegate
            {
                reminder = DateTime.UtcNow.AddMinutes(minutes);
                UpdateReminderMenu();
            });
        }

        private void UpdateReminderMenu()
        {
            reminderItem.Text = reminder.HasValue
                ? "Reminder at " + reminder.Value.ToLocalTime().ToString("t")
                : "Set reminder";
            cancelReminderItem.Enabled = reminder.HasValue;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (IsHandleCreated)
                    UpdateShortcuts(false);
                if (microphone != null)
                    microphone.Close();
                if (camera != null)
                    camera.Close();
                voice.Dispose();
                frames.Dispose();
                menu.Dispose();
                if (surface != null)
                    surface.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
