using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.MediaProperties;
using Windows.Storage.Streams;
using Timer = System.Windows.Forms.Timer;

namespace Ultron
{
    internal sealed class CameraWindow : InputWindow
    {
        private readonly PictureBox preview;
        private readonly Timer frames = new Timer { Interval = 60 };
        private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        private MediaCapture capture;
        private MediaFrameReader reader;
        private byte[] pixels;
        private Windows.Storage.Streams.Buffer pixelBuffer;
        private DateTime lastFrameAt;
        private bool starting;

        internal bool IsStreaming { get { return reader != null; } }

        internal CameraWindow() : base("Camera", new Size(524, 435))
        {
            preview = new MirroredPreview
            {
                Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(8, 15, 23),
                AccessibleName = "Live camera preview"
            };
            Content.Controls.Add(preview);
            Status.Text = "Opening the camera…";
            frames.Tick += delegate { DrawLatestFrame(); };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            StartCamera();
        }

        private async void StartCamera()
        {
            MediaCapture pendingCapture = null;
            MediaFrameReader pendingReader = null;
            CancellationToken token = cancellation.Token;
            starting = true;
            try
            {
                pendingCapture = new MediaCapture();
                var initialize = pendingCapture.InitializeAsync(new MediaCaptureInitializationSettings
                {
                    StreamingCaptureMode = StreamingCaptureMode.Video,
                    SharingMode = MediaCaptureSharingMode.SharedReadOnly,
                    MemoryPreference = MediaCaptureMemoryPreference.Cpu
                });
                await WaitForOperation(initialize, done => initialize.Completed = delegate { done(); },
                    delegate { initialize.GetResults(); return true; }, token);
                token.ThrowIfCancellationRequested();
                var source = pendingCapture.FrameSources.Values
                    .Where(item => item.Info.SourceKind == MediaFrameSourceKind.Color)
                    .OrderByDescending(item => item.Info.MediaStreamType == MediaStreamType.VideoPreview)
                    .FirstOrDefault();
                if (source == null)
                {
                    Status.Text = "No color camera is available.";
                    return;
                }

                var format = source.CurrentFormat.VideoFormat;
                double ratio = Math.Min(1, Math.Min(640.0 / format.Width, 480.0 / format.Height));
                var size = new BitmapSize
                {
                    Width = Math.Max(2u, (uint)(format.Width * ratio) & ~1u),
                    Height = Math.Max(2u, (uint)(format.Height * ratio) & ~1u)
                };
                pendingReader = await WaitForOperation(
                    pendingCapture.CreateFrameReaderAsync(source, MediaEncodingSubtypes.Argb32, size), token);
                token.ThrowIfCancellationRequested();
                var result = await WaitForOperation(pendingReader.StartAsync(), token);
                token.ThrowIfCancellationRequested();
                if (result != MediaFrameReaderStartStatus.Success)
                {
                    Status.Text = "The camera could not start. Check that it is connected and available.";
                    return;
                }

                capture = pendingCapture;
                reader = pendingReader;
                pendingCapture = null;
                pendingReader = null;
                lastFrameAt = DateTime.UtcNow;
                Status.Text = "Waiting for a camera frame…";
                frames.Start();
            }
            catch (OperationCanceledException)
            {
                // Closing the preview also cancels startup.
            }
            catch (UnauthorizedAccessException)
            {
                if (!token.IsCancellationRequested)
                    Status.Text = "Camera access is off. Check Windows camera privacy settings.";
            }
            catch (Exception)
            {
                if (!token.IsCancellationRequested)
                    Status.Text = "Camera unavailable. Check the connection and Windows camera permissions.";
            }
            finally
            {
                if (pendingReader != null)
                    pendingReader.Dispose();
                if (pendingCapture != null)
                    pendingCapture.Dispose();
                starting = false;
                if (token.IsCancellationRequested)
                    cancellation.Dispose();
            }
        }

        private static Task<T> WaitForOperation<T>(IAsyncOperation<T> operation, CancellationToken token)
        {
            return WaitForOperation(operation, done => operation.Completed = delegate { done(); },
                operation.GetResults, token);
        }

        private static async Task<T> WaitForOperation<T>(IAsyncInfo operation, Action<Action> onCompleted,
            Func<T> getResults, CancellationToken token)
        {
            var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (token.Register(delegate
            {
                try { operation.Cancel(); }
                catch (Exception) { }
            }))
            {
                onCompleted(delegate
                {
                    try { completion.TrySetResult(getResults()); }
                    catch (Exception error) { completion.TrySetException(error); }
                });
                return await completion.Task;
            }
        }

        private void DrawLatestFrame()
        {
            try
            {
                using (var frame = reader.TryAcquireLatestFrame())
                using (var bitmap = frame == null || frame.VideoMediaFrame == null ? null : frame.VideoMediaFrame.SoftwareBitmap)
                {
                    if (bitmap != null)
                    {
                        lastFrameAt = DateTime.UtcNow;
                        UpdatePreview(bitmap);
                        Status.Text = "Camera on · Live preview";
                        return;
                    }
                }
                if (DateTime.UtcNow - lastFrameAt <= TimeSpan.FromSeconds(8))
                    return;
            }
            catch (Exception)
            {
                // Windows can revoke a camera or unplug it while the preview is running.
            }
            StopCamera();
            Status.Text = "Camera stopped. Close this window and reopen it to try again.";
        }

        private void UpdatePreview(SoftwareBitmap source)
        {
            int width = source.PixelWidth;
            int height = source.PixelHeight;
            if (pixels == null || preview.Image.Width != width || preview.Image.Height != height)
            {
                if (preview.Image != null)
                    preview.Image.Dispose();
                preview.Image = new Bitmap(width, height, PixelFormat.Format32bppRgb);
                pixels = new byte[checked(width * height * 4)];
                pixelBuffer = new Windows.Storage.Streams.Buffer((uint)pixels.Length);
                pixelBuffer.Length = (uint)pixels.Length;
            }
            var target = (Bitmap)preview.Image;
            source.CopyToBuffer(pixelBuffer);
            using (var bytes = DataReader.FromBuffer(pixelBuffer))
                bytes.ReadBytes(pixels);
            var data = target.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            try
            {
                if (data.Stride == width * 4)
                    Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
                else
                    for (int y = 0; y < height; y++)
                        Marshal.Copy(pixels, y * width * 4, IntPtr.Add(data.Scan0, data.Stride * y), width * 4);
            }
            finally
            {
                target.UnlockBits(data);
            }
            preview.Invalidate();
        }

        private void StopCamera()
        {
            frames.Stop();
            if (reader != null)
            {
                reader.Dispose();
                reader = null;
            }
            if (capture != null)
            {
                capture.Dispose();
                capture = null;
            }
            if (preview.Image != null)
            {
                var image = preview.Image;
                preview.Image = null;
                image.Dispose();
            }
            pixels = null;
            pixelBuffer = null;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            cancellation.Cancel();
            if (!starting)
                cancellation.Dispose();
            StopCamera();
            frames.Dispose();
            base.OnFormClosed(e);
        }

        private sealed class MirroredPreview : PictureBox
        {
            protected override void OnPaint(PaintEventArgs e)
            {
                var state = e.Graphics.Save();
                try
                {
                    e.Graphics.TranslateTransform(ClientSize.Width, 0);
                    e.Graphics.ScaleTransform(-1, 1);
                    base.OnPaint(e);
                }
                finally
                {
                    e.Graphics.Restore(state);
                }
            }
        }
    }
}
