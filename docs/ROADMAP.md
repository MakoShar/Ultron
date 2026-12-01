# Ultron roadmap

Ultron is a desktop interface for experimenting with a local assistant. The first release establishes the character, input controls, and voice. The self-attention prototype is the starting point for the separate model track.

## Implemented in V0.00.01

| Area | Current behavior |
| --- | --- |
| Desktop overlay | A Windows Forms window renders the animated robot with per-pixel transparency. Clicks outside the visible character and controls reach the underlying app. |
| Character | Ultron idles, looks toward the pointer, walks, waves, perches on a window, and uses thrusters on descent. |
| Microphone | The hover button and Alt+M toggle an editable transcript panel. English (India) recognition uses a matching Windows recognizer when available or the packaged Vosk model after setup. |
| Camera | The hover button and Alt+C toggle a live preview. Mirroring is applied during painting, so the original frame retains its orientation. |
| Voice | Kokoro-82M with the Onyx voice speaks greetings and reminders. Windows synthesis provides a fallback. |
| Builds | PowerShell builds `Ultron V0.00.xx.exe` and archives previous numbered executables. |

## Verification to date

- Desktop tests checked click-through, launch focus, roaming, drag-to-perch, and following a moved window.
- Input tests checked hover controls, microphone and camera startup, and keyboard routing after the pointer left Ultron. A coloured test image verified horizontal camera mirroring.
- Local Indian English tests checked microphone start, stop, and restart. Synthetic audio verified recognition of “Please open the camera” and “What is TTS.” Recognition of an individual speaker’s accent still needs a real-world trial.
- Kokoro generated playable speech locally and the application routed the greeting to Windows audio playback.
- Isolated builds verified version increments and archiving.

## Future scope

1. **Build and evaluate the language model.** Continue the self-attention proof of concept using a small tokenizer, transformer blocks, next-token training, and a repeatable evaluation sample. Measure loss and look at generated text before connecting it to the app.
2. **Connect Ultron to a local model.** Define a small interface that accepts a transcript or typed message and returns text. Wire one complete flow from the microphone panel through the model to Kokoro speech, with visible state and cancellation.
3. **Improve speech with real examples.** Evaluate everyday speech and technical questions spoken by Indian English speakers. Track errors such as acronyms, short utterances, and background noise before changing models or vocabulary.
4. **Add camera input to the model.** Start with a user-initiated frame and display what was sent to the model. Preserve the unmirrored frame for inference.
5. **Add desktop actions.** Start with a small set of explicit Windows actions and show what Ultron intends to do before changes to files or apps.
6. **Build a native macOS version.** Implement the desktop overlay and device integration with macOS APIs. Use Option+M for the microphone and Option+C for the camera.
