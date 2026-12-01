# Development chat summary

## Where the project started

The conversation began with Steam’s Desktop Mate and how a desktop character can sit on application windows while clicks around it still reach the underlying apps. The first Windows prototype, **Perch**, used an original teal bird to prove the overlay, dragging, and window tracking.

The project name **Ultron** comes from the longer-term idea of an assistant that lives on the desktop and can eventually interact with applications. Perch became an original animated robot with idle, walking, greeting, perched, and descent poses.

## Decisions made

- Show the microphone and camera controls only on hover. The initial Ctrl shortcuts changed to **Alt+M** and **Alt+C**.
- Mirror the visible camera preview while keeping the source frame available for later work.
- Use **Kokoro-82M Onyx** for Ultron’s speaking voice.
- Treat transcription and speech output as separate systems. When “What is TTS?” was misheard, the microphone gained technical acronym handling and an English (India) recognition path.
- Keep **V0.00.01** as the first versioned Windows release and archive older builds.
- Treat macOS as a native port. A Windows executable runs in a Windows environment, and the planned Mac shortcuts use **Option**.

## Handoff

The prototype has an animated desktop presence, editable speech transcripts, a mirrored camera panel, and local voice output. The speech and camera paths are independent of the self-attention model proof of concept.

The next step is to continue the model work in a separate chat, then return with a tokenizer, model code, or examples of its output. The first integration can take an editable transcript as input and send the model’s reply to Kokoro.
