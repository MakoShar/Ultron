# Ultron

Ultron is an animated Windows desktop companion and a prototype interface for a future local AI assistant. The robot can roam, sit on windows, listen to speech, show a mirrored camera preview, and speak through Kokoro-82M.

![Ultron's wake-up, idle, walking, perched, greeting, and descent poses](docs/ultron-poses.png)

## Run the Windows build

Ultron targets **64-bit Windows 10 or 11**. The build uses the Windows .NET Framework compiler and the Windows Runtime metadata installed with Windows. A webcam and microphone are needed for their respective features.

From the repository root, run these commands in PowerShell.

```powershell
.\build.ps1
.\setup-indian-english.ps1
.\setup-kokoro.ps1
```

The build prints the path of the executable. A fresh build starts at `bin\Ultron V0.00.01.exe`. Each subsequent build increments the last two digits and moves the previous version to `bin\archive`. Quit any running Ultron instance before launching the new one.

The setup scripts download pinned speech dependencies into `bin\speech` and `bin\kokoro`. They are optional for launching the app. Without the local packages, Ultron uses available Windows speech recognition and voice synthesis. The build directory, older executables, and downloaded models are excluded from Git.

## Controls

| Input | Action |
| --- | --- |
| Hover | Show the microphone and camera buttons |
| **Alt+M** while hovering | Open or close the microphone panel |
| **Alt+C** while hovering | Open or close the mirrored camera preview |
| Click the robot | Trigger a wave and spoken greeting when voice feedback is enabled |
| Drag near a window’s top edge | Perch on that window and follow it as it moves |
| Right-click the robot | Adjust size, toggle roaming or voice feedback, set a reminder, or quit |

The microphone panel shows the active recognition language and produces an editable transcript. It prefers an installed English (India) Windows recognizer. The local [Vosk Indian English model](https://alphacephei.com/vosk/models) covers systems where that recognizer is unavailable. The camera opens a live preview and releases the device when closed. The [Kokoro-82M](https://huggingface.co/hexgrad/Kokoro-82M) Onyx voice reads the greeting and reminders locally.

## Project status

The current prototype exposes speech as text and video as a preview. Conversation, image reasoning, and computer actions are future work. A native macOS build is also a separate milestone.

- [Implemented features, verification, and roadmap](docs/ROADMAP.md)
- [Development chat summary and handoff](docs/CHAT-SUMMARY.md)
- [Release notes](CHANGELOG.md)
