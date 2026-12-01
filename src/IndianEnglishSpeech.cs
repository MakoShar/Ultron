using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;

namespace Ultron
{
    internal sealed class IndianEnglishSpeech
    {
        internal const int SampleRate = 16000;
        private const uint AudioBufferMode = 0x50000;
        private const uint BufferDone = 1;
        private const uint DefaultInputDevice = uint.MaxValue;
        private const uint SearchDllDirectoryAndSystem = 0x900;

        private static readonly string Root = Path.Combine(Path.GetDirectoryName(typeof(IndianEnglishSpeech).Assembly.Location), "speech");
        private static readonly string LibraryPath = Path.Combine(Root, "vosk-win64-0.3.45", "libvosk.dll");
        private static readonly string ModelPath = Path.Combine(Root, "vosk-model-small-en-in-0.4");
        private static readonly Lazy<IntPtr> Library = new Lazy<IntPtr>(
            () => LoadLibraryEx(LibraryPath, IntPtr.Zero, SearchDllDirectoryAndSystem));
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();

        internal bool IsInstalled
        {
            get { return File.Exists(LibraryPath) && File.Exists(Path.Combine(ModelPath, "am", "final.mdl")); }
        }

        internal void Listen(Action ready, Action<string> recognized, CancellationToken cancellation)
        {
            WithModel(delegate(IntPtr recognizer)
            {
                cancellation.ThrowIfCancellationRequested();
                Capture(recognizer, ready, recognized, cancellation);
            });
        }

        private void WithModel(Action<IntPtr> action)
        {
            if (Library.Value == IntPtr.Zero)
                throw new Win32Exception("The Vosk runtime could not be loaded.");

            // Keep the native DLL loaded because the CLR caches resolved P/Invoke entry points.
            vosk_set_log_level(-1);
            IntPtr model = vosk_model_new(Utf8(ModelPath));
            if (model == IntPtr.Zero)
                throw new IOException("Could not load the Indian English recognition model.");

            try
            {
                IntPtr recognizer = vosk_recognizer_new(model, SampleRate);
                if (recognizer == IntPtr.Zero)
                    throw new IOException("Could not create the Indian English recognizer.");
                try { action(recognizer); }
                finally { vosk_recognizer_free(recognizer); }
            }
            finally { vosk_model_free(model); }
        }

        private void Capture(IntPtr recognizer, Action ready, Action<string> recognized, CancellationToken cancellation)
        {
            using (var arrived = new AutoResetEvent(false))
            {
                var format = new WaveFormat
                {
                    FormatTag = 1, Channels = 1, SamplesPerSecond = SampleRate,
                    BytesPerSecond = SampleRate * 2, BlockAlign = 2, BitsPerSample = 16
                };
                IntPtr device;
                Check(waveInOpen(out device, DefaultInputDevice, ref format, arrived.SafeWaitHandle.DangerousGetHandle(),
                    IntPtr.Zero, AudioBufferMode), "open the default microphone");
                var buffers = new WaveBuffer[4];
                try
                {
                    for (int i = 0; i < buffers.Length; i++)
                        buffers[i] = new WaveBuffer(device);
                    Check(waveInStart(device), "start microphone capture");
                    ready();

                    var events = new WaitHandle[] { cancellation.WaitHandle, arrived };
                    int next = 0;
                    while (WaitHandle.WaitAny(events) == 1 && !cancellation.IsCancellationRequested)
                    {
                        while (!cancellation.IsCancellationRequested)
                        {
                            WaveBuffer buffer = buffers[next];
                            var header = (WaveHeader)Marshal.PtrToStructure(buffer.Header, typeof(WaveHeader));
                            if ((header.Flags & BufferDone) == 0)
                                break;

                            int result = header.RecordedBytes == 0 ? 0 :
                                vosk_recognizer_accept_waveform(recognizer, header.Data, (int)header.RecordedBytes);
                            buffer.Enqueue();
                            next = (next + 1) % buffers.Length;
                            if (result < 0)
                                throw new IOException("The speech model rejected the current audio stream.");
                            if (result == 1)
                            {
                                string words = Transcript(vosk_recognizer_result(recognizer));
                                if (words.Length != 0)
                                    recognized(words);
                            }
                        }
                    }
                }
                finally
                {
                    waveInReset(device);
                    foreach (WaveBuffer buffer in buffers)
                        if (buffer != null)
                            buffer.Dispose();
                    waveInClose(device);
                }
            }
        }

        private string Transcript(IntPtr result)
        {
            if (result == IntPtr.Zero)
                return "";
            int length = 0;
            while (Marshal.ReadByte(result, length) != 0)
                length++;
            var bytes = new byte[length];
            Marshal.Copy(result, bytes, 0, length);
            var parsed = json.Deserialize<RecognitionText>(System.Text.Encoding.UTF8.GetString(bytes));
            return SpeechVocabulary.NormalizeSpelledAcronyms(parsed == null ? "" : parsed.text ?? "");
        }

        private static byte[] Utf8(string value)
        {
            return System.Text.Encoding.UTF8.GetBytes(value + "\0");
        }

        private static void Check(uint status, string action)
        {
            if (status != 0)
                throw new IOException("Windows could not " + action + " (" + status + ").");
        }

        private sealed class RecognitionText
        {
            public string text { get; set; }
        }

        private sealed class WaveBuffer : IDisposable
        {
            internal readonly IntPtr Header;
            private readonly IntPtr device, data;
            private readonly uint headerSize = (uint)Marshal.SizeOf(typeof(WaveHeader));
            private bool prepared;

            internal WaveBuffer(IntPtr device)
            {
                this.device = device;
                Header = Marshal.AllocHGlobal((int)headerSize);
                data = Marshal.AllocHGlobal(3200);
                try
                {
                    Marshal.StructureToPtr(new WaveHeader { Data = data, BufferLength = 3200 }, Header, false);
                    Check(waveInPrepareHeader(device, Header, headerSize), "prepare a microphone buffer");
                    prepared = true;
                    Enqueue();
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }

            internal void Enqueue() { Check(waveInAddBuffer(device, Header, headerSize), "queue microphone audio"); }

            public void Dispose()
            {
                if (prepared)
                    waveInUnprepareHeader(device, Header, headerSize);
                Marshal.FreeHGlobal(data);
                Marshal.FreeHGlobal(Header);
            }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 2)]
        private struct WaveFormat
        {
            internal ushort FormatTag, Channels;
            internal uint SamplesPerSecond, BytesPerSecond;
            internal ushort BlockAlign, BitsPerSample, ExtraSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WaveHeader
        {
            internal IntPtr Data;
            internal uint BufferLength, RecordedBytes;
            internal UIntPtr User;
            internal uint Flags, Loops;
            internal IntPtr Next;
            internal UIntPtr Reserved;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryEx(string file, IntPtr reserved, uint flags);
        [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void vosk_set_log_level(int level);
        [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr vosk_model_new(byte[] path);
        [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void vosk_model_free(IntPtr model);
        [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr vosk_recognizer_new(IntPtr model, float sampleRate);
        [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void vosk_recognizer_free(IntPtr recognizer);
        [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int vosk_recognizer_accept_waveform(IntPtr recognizer, IntPtr samples, int length);
        [DllImport("libvosk.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr vosk_recognizer_result(IntPtr recognizer);
        [DllImport("winmm.dll")]
        private static extern uint waveInOpen(out IntPtr device, uint deviceId, ref WaveFormat format,
            IntPtr callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll")]
        private static extern uint waveInPrepareHeader(IntPtr device, IntPtr header, uint size);
        [DllImport("winmm.dll")]
        private static extern uint waveInAddBuffer(IntPtr device, IntPtr header, uint size);
        [DllImport("winmm.dll")]
        private static extern uint waveInStart(IntPtr device);
        [DllImport("winmm.dll")]
        private static extern uint waveInReset(IntPtr device);
        [DllImport("winmm.dll")]
        private static extern uint waveInUnprepareHeader(IntPtr device, IntPtr header, uint size);
        [DllImport("winmm.dll")]
        private static extern uint waveInClose(IntPtr device);
    }
}
