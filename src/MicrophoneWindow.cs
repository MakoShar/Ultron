using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Speech.Recognition;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Ultron
{
    internal sealed class MicrophoneWindow : InputWindow
    {
        private readonly TextBox transcript;
        private readonly Button listenButton;
        private readonly Action stopVoice;
        private SpeechRecognitionEngine engine;
        private CancellationTokenSource indianSession;

        internal MicrophoneWindow(Action stopVoice) : base("Microphone", new Size(450, 280))
        {
            this.stopVoice = stopVoice;
            transcript = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true,
                AccessibleName = "Speech transcript", BackColor = Color.FromArgb(12, 20, 29),
                ForeColor = InputControls.Light
            };
            Content.Controls.Add(transcript);
            Status.Text = "Opening the microphone…";
            listenButton = AddAction("Stop listening", delegate
            {
                if (!IsListening)
                    StartListening();
                else
                    StopListening("Microphone off. You can edit or copy the transcript.");
            });
            AddAction("Clear", delegate { transcript.Clear(); });
        }

        internal bool IsListening { get { return engine != null || indianSession != null; } }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            BeginInvoke(new Action(StartListening));
        }

        private void StartListening()
        {
            if (IsDisposed || IsListening)
                return;

            stopVoice();
            try
            {
                var recognizers = SpeechRecognitionEngine.InstalledRecognizers();
                var recognizer = recognizers.FirstOrDefault(item => item.Culture.Name == "en-IN");
                var indianSpeech = new IndianEnglishSpeech();
                if (recognizer == null && indianSpeech.IsInstalled)
                {
                    ListenInIndianEnglish(indianSpeech);
                    return;
                }

                var language = CultureInfo.CurrentUICulture;
                recognizer = recognizer ?? recognizers.FirstOrDefault(item => item.Culture.Equals(language))
                    ?? recognizers.FirstOrDefault(item => item.Culture.TwoLetterISOLanguageName == language.TwoLetterISOLanguageName)
                    ?? recognizers.FirstOrDefault();
                if (recognizer == null)
                {
                    StopListening("Install a Windows speech recognition language, then try again.");
                    return;
                }

                engine = new SpeechRecognitionEngine(recognizer);
                SpeechVocabulary.Load(engine);
                engine.SetInputToDefaultAudioDevice();
                engine.SpeechRecognized += Recognized;
                engine.RecognizeCompleted += RecognitionEnded;
                engine.RecognizeAsync(RecognizeMode.Multiple);
                Status.Text = "Listening in " + recognizer.Culture.DisplayName + ".";
                listenButton.Text = "Stop listening";
            }
            catch (Exception error)
            {
                if (!(error is InvalidOperationException || error is ArgumentException ||
                    error is UnauthorizedAccessException || error is NotSupportedException ||
                    error is System.Runtime.InteropServices.COMException))
                    throw;
                StopListening("Microphone unavailable. Check the default input and Windows microphone access.");
            }
        }

        private async void ListenInIndianEnglish(IndianEnglishSpeech speech)
        {
            var session = new CancellationTokenSource();
            indianSession = session;
            Status.Text = "Loading English (India)…";
            listenButton.Text = "Stop listening";
            string failure = null;
            try
            {
                await Task.Run(() => speech.Listen(
                    () => QueueUpdate(delegate
                    {
                        if (ReferenceEquals(indianSession, session))
                            Status.Text = "Listening in English (India) · Local recognition";
                    }),
                    words => QueueUpdate(delegate
                    {
                        if (ReferenceEquals(indianSession, session))
                            AppendTranscript(words);
                    }),
                    session.Token));
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                if (!(error is System.IO.IOException || error is System.ComponentModel.Win32Exception ||
                    error is DllNotFoundException || error is BadImageFormatException || error is EntryPointNotFoundException ||
                    error is InvalidOperationException || error is ArgumentException))
                    throw;
                failure = "English (India) could not start. Check your microphone and try again.";
            }
            finally
            {
                if (ReferenceEquals(indianSession, session))
                    StopListening(failure ?? "Microphone off.");
                session.Dispose();
            }
        }

        private void Recognized(object sender, SpeechRecognizedEventArgs e)
        {
            string words = SpeechVocabulary.Transcript(e.Result);
            if (!string.IsNullOrWhiteSpace(words))
                OnWindowThread(sender, () => AppendTranscript(words));
        }

        private void AppendTranscript(string words)
        {
            if (transcript.TextLength > 0 && !char.IsWhiteSpace(transcript.Text[transcript.TextLength - 1]))
                transcript.AppendText(" ");
            transcript.AppendText(words);
        }

        private void RecognitionEnded(object sender, RecognizeCompletedEventArgs e)
        {
            OnWindowThread(sender, delegate
            {
                StopListening(e.Error == null ? "Microphone off." : "Listening stopped. Check your microphone and try again.");
            });
        }

        private void OnWindowThread(object sender, Action action)
        {
            QueueUpdate(delegate
            {
                if (ReferenceEquals(sender, engine))
                    action();
            });
        }

        private void QueueUpdate(Action action)
        {
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (!IsDisposed)
                        action();
                }));
            }
            catch (InvalidOperationException)
            {
                // The window was closed before the recognition callback could be queued.
            }
        }

        private void StopListening(string message)
        {
            if (indianSession != null)
            {
                indianSession.Cancel();
                indianSession = null;
            }
            var previous = engine;
            engine = null;
            if (previous != null)
            {
                previous.SpeechRecognized -= Recognized;
                previous.RecognizeCompleted -= RecognitionEnded;
                previous.Dispose();
            }
            if (message != null)
            {
                Status.Text = message;
                listenButton.Text = "Start listening";
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            StopListening(null);
            base.OnFormClosed(e);
        }
    }
}
