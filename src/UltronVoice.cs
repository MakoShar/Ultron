using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Speech.Synthesis;
using System.Threading;
using System.Threading.Tasks;

namespace Ultron
{
    internal sealed class UltronVoice : IDisposable
    {
        private SpeechSynthesizer speaker;
        private readonly KokoroVoice kokoro = new KokoroVoice();
        private CancellationTokenSource synthesis;
        private SoundPlayer playback;
        private MemoryStream audio;

        internal bool Speak(string text)
        {
            Stop();
            if (!kokoro.IsInstalled)
                return SpeakWithWindows(text);

            synthesis = new CancellationTokenSource();
            SpeakWithKokoro(text, synthesis);
            return true;
        }

        private async void SpeakWithKokoro(string text, CancellationTokenSource request)
        {
            CancellationToken cancellation = request.Token;
            try
            {
                byte[] wave = await Task.Run(() => kokoro.Synthesize(text, cancellation));
                if (cancellation.IsCancellationRequested)
                    return;

                audio = new MemoryStream(wave, false);
                playback = new SoundPlayer(audio);
                playback.Play();
            }
            catch (OperationCanceledException)
            {
                // Another utterance, microphone capture, or app shutdown stopped this request.
            }
            catch (Exception error)
            {
                if (!(error is IOException || error is TimeoutException || error is InvalidOperationException ||
                    error is System.ComponentModel.Win32Exception || error is UnauthorizedAccessException))
                    throw;
                if (!cancellation.IsCancellationRequested)
                {
                    StopPlayback();
                    SpeakWithWindows(text);
                }
            }
            finally
            {
                if (ReferenceEquals(synthesis, request))
                    synthesis = null;
                request.Dispose();
            }
        }

        private bool SpeakWithWindows(string text)
        {
            try
            {
                if (speaker == null)
                {
                    speaker = new SpeechSynthesizer();
                    var current = speaker.Voice;
                    var voice = speaker.GetInstalledVoices(current.Culture)
                        .FirstOrDefault(item => item.Enabled && item.VoiceInfo.Gender == VoiceGender.Male);
                    if (voice != null)
                        speaker.SelectVoice(voice.VoiceInfo.Name);
                    speaker.Rate = -2;
                    speaker.SetOutputToDefaultAudioDevice();
                }
                string culture = CultureInfo.GetCultureInfo(speaker.Voice.Culture.Name).Name;
                var prompt = "<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='" +
                    culture + "'><prosody pitch='-12%'>" + System.Security.SecurityElement.Escape(text) + "</prosody></speak>";
                speaker.SpeakSsmlAsync(prompt);
                return true;
            }
            catch (Exception error)
            {
                if (!(error is InvalidOperationException || error is NotSupportedException ||
                    error is ArgumentException || error is System.Runtime.InteropServices.COMException ||
                    error is FormatException))
                    throw;
                DisposeWindowsVoice();
                return false;
            }
        }

        internal void Stop()
        {
            if (synthesis != null)
            {
                synthesis.Cancel();
                synthesis = null;
            }
            StopPlayback();
            if (speaker != null)
                speaker.SpeakAsyncCancelAll();
        }

        private void StopPlayback()
        {
            if (playback != null)
            {
                playback.Stop();
                playback.Dispose();
                playback = null;
            }
            if (audio != null)
            {
                audio.Dispose();
                audio = null;
            }
        }

        private void DisposeWindowsVoice()
        {
            if (speaker != null)
            {
                speaker.Dispose();
                speaker = null;
            }
        }

        public void Dispose()
        {
            Stop();
            DisposeWindowsVoice();
        }
    }
}
