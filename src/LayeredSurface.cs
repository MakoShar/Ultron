using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Ultron
{
    internal sealed class LayeredSurface : IDisposable
    {
        private readonly int width, height;
        private IntPtr device, dib, previous;
        private Bitmap bitmap;

        internal LayeredSurface(int width, int height)
        {
            this.width = width;
            this.height = height;

            try
            {
                device = Native.CreateCompatibleDC(IntPtr.Zero);
                if (device == IntPtr.Zero)
                    throw new InvalidOperationException("Could not create the rendering device.");

                var info = new Native.BitmapInfo
                {
                    HeaderSize = (uint)Marshal.SizeOf(typeof(Native.BitmapInfo)),
                    Width = width,
                    Height = -height,
                    Planes = 1,
                    BitsPerPixel = 32
                };
                IntPtr pixels;
                dib = Native.CreateDIBSection(device, ref info, 0, out pixels, IntPtr.Zero, 0);
                if (dib == IntPtr.Zero)
                    throw new InvalidOperationException("Could not allocate the transparent bitmap.");

                previous = Native.SelectObject(device, dib);
                if (previous == IntPtr.Zero || previous == new IntPtr(-1))
                    throw new InvalidOperationException("Could not select the transparent bitmap.");

                bitmap = new Bitmap(width, height, width * 4, PixelFormat.Format32bppPArgb, pixels);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal Graphics BeginFrame()
        {
            return Graphics.FromImage(bitmap);
        }

        internal void Present(IntPtr window, Point location)
        {
            var destination = new Native.Position(location.X, location.Y);
            var size = new Native.Size(width, height);
            var source = new Native.Position(0, 0);
            var blend = new Native.Blend { Opacity = 255, AlphaFormat = 1 };
            if (!Native.UpdateLayeredWindow(window, IntPtr.Zero, ref destination, ref size,
                device, ref source, 0, ref blend, 2))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        public void Dispose()
        {
            if (bitmap != null)
                bitmap.Dispose();
            if (previous != IntPtr.Zero && previous != new IntPtr(-1))
                Native.SelectObject(device, previous);
            if (dib != IntPtr.Zero)
                Native.DeleteObject(dib);
            if (device != IntPtr.Zero)
                Native.DeleteDC(device);
        }
    }
}
