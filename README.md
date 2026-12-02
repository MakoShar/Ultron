# Ultron

**A desktop companion and self-attention proof of concept.**

Ultron brings an animated robot to the Windows desktop while exploring how a small, locally trained Transformer can respond to conversation. The project combines a roaming mascot, speech input and output, a camera preview, and a language model built from scratch in PyTorch.

> **Proof of concept:** Ultron is an experiment, not a production assistant. The model can respond to simple greetings, but its answers to other questions can be inaccurate, unrelated, or incoherent.

## Preview

![Ultron's wake-up, idle, roaming, perched, greeting, and thruster-descent poses](docs/ultron-poses.png)


## What it does

- **Desktop companion:** Roams along the desktop, reacts to clicks, and can perch on application windows.
- **Speech input:** Transcribes microphone audio into an editable panel. Send a transcript or typed message to the model.
- **Speech output:** Speaks replies, greetings, and reminders with Kokoro when installed, with Windows speech synthesis as a fallback.
- **Camera preview:** Displays a mirrored live preview; camera frames are not currently sent to the model.
- **Self-attention model:** Runs a small character-level, decoder-only Transformer with causal multi-head attention, built without pretrained weights or built-in Transformer layers.
<img width="558" height="536" alt="image" src="https://github.com/user-attachments/assets/2c1103a4-c6e4-4cfc-8f9a-ba52dc4583b8" />
<img width="477" height="328" alt="image" src="https://github.com/user-attachments/assets/3a13913a-281e-441a-b863-95dc5e06b834" />
<img width="396" height="247" alt="image" src="https://github.com/user-attachments/assets/bd9edb0e-b2fd-458f-9cb9-29fedaedda71" />


## How it fits together

```text
Microphone → Speech recognition → Editable transcript → Send
                                                     ↓
                                       Local attention model
                                                     ↓
                                    On-screen reply → Voice output
```
<img width="1563" height="908" alt="image" src="https://github.com/user-attachments/assets/da5de21a-21b3-4a4b-aa67-3f1ee18aa965" />

<img width="845" height="493" alt="image" src="https://github.com/user-attachments/assets/6e355917-aa97-4639-b9d0-914f4c3f43f7" />

<img width="1485" height="837" alt="image" src="https://github.com/user-attachments/assets/888815de-d8d5-461f-8cb8-0616c6043035" />

The animated companion is a Windows Forms application. Its microphone panel calls the local Python model; the model and desktop companion remain separate components. The terminal chat and microphone panel maintain separate short conversation histories.

## Getting started

### Requirements

- 64-bit Windows 10 or 11.
- Python with PyTorch for model inference.
- The .NET Framework compiler and Windows Runtime metadata included with Windows for building the companion.
- A microphone or webcam for their respective features.

### Run the local build

If the executable and trained checkpoint are already present in your copy of the project, launch:

```powershell
.\model-poc\Ultron.exe
```

This starts the desktop mascot and a terminal chat. You can also run `bin\Ultron.exe` to start the mascot alone. Open the microphone panel, speak or type a message, and select **Send**. Listening stops during generation; the reply appears in the panel and is spoken if voice feedback is enabled. Start listening again for another message.

The launcher and microphone bridge currently use `model-poc\Ultron-V0.00.03.pth`. Keep `bin` and `model-poc` in their project locations. The launcher also needs Python and PyTorch available on the system. The `bin` directory and model checkpoints are ignored by Git, so a fresh clone does not include those local files.

### Build and set up

From the project root in PowerShell:

```powershell
python -m pip install -r .\model-poc\requirements.txt
.\build.ps1 -OutputName Ultron.exe
```

The build command creates `bin\Ultron.exe`. The named model checkpoint must also be available in `model-poc` for the microphone's Send button and the launcher to use it; building the desktop application does not create or download the checkpoint.

Optional local speech packages can be installed with:

```powershell
.\setup-indian-english.ps1
.\setup-kokoro.ps1
```

These scripts download speech dependencies into `bin`. Without them, Ultron uses available Windows recognition and speech synthesis. If PowerShell blocks local scripts, check your system's execution policy before running them.

## Controls

| Action | Control |
| --- | --- |
| Show microphone and camera controls | Hover over Ultron |
| Open or close microphone | Click its button, or press **Alt+M** while hovering |
| Open or close camera | Click its button, or press **Alt+C** while hovering |
| Send a message to the model | Speak or type in the microphone panel, then select **Send** |
| Greet Ultron | Click the robot |
| Perch on a window | Drag Ultron near the window's top edge |
| Adjust size, roaming, voice, or reminders | Right-click the robot |

## Model and dataset

The current model uses four pre-normalized Transformer blocks, four attention heads, 128-dimensional embeddings, and a 128-character context. It was trained locally from scratch, then trained further on short user–assistant conversation examples. The reply-focused trainer evaluates against a separate held-out split.

The conversation data includes [Blended Skill Talk](https://huggingface.co/datasets/ParlAI/blended_skill_talk) and [Everyday Conversations](https://huggingface.co/datasets/HuggingFaceTB/everyday-conversations-llama3.1-2k). See [dataset notes](model-poc/SMALLTALK-DATA.md) and the [model code](model-poc/ultron.py) for more detail.

## Current limitations

- Greetings have worked in limited tests, but the model is not a reliable general conversational assistant. It can invent facts or give unrelated answers, including about its own identity.
- The context window is short; it does not provide dependable long-term or multi-turn memory.
- Camera input is a preview only. Image understanding and desktop actions are not implemented.
- Voice and microphone behavior depend on local devices, installed speech components, and Windows permissions.
- Windows is the current target; a native macOS version remains future work.

## Project layout

```text
Ultron/
├── src/                  Windows desktop companion
├── model-poc/            Scratch attention model, training, and model bridge
├── docs/                 Character poses and project notes
├── build.ps1             Windows companion build script
└── setup-*.ps1           Optional local speech setup
```

See the [roadmap](docs/ROADMAP.md), [development handoff](docs/CHAT-SUMMARY.md), and [changelog](CHANGELOG.md) for earlier project context. Some historical notes describe earlier stages of the POC.
