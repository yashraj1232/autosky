# FreefallWin

FreefallWin is a separate, native Windows desktop assistant inspired by the
voice-and-screen workflow of the reference app. It is an independent
implementation; no reference-app source or artwork is included.

## Quick start

1. [Download the Windows ZIP](https://raw.githubusercontent.com/yashraj1232/autosky/main/dist/FreefallWin-0.1.0-win-x64.zip), extract it, then open `FreefallWin.exe`. Windows may warn that this unsigned app is not recognized.
2. Select **Provider settings**. The default URL and model use OpenAI, so enter an OpenAI API key and select **Save settings**. A ChatGPT subscription alone is not an API key. For another compatible service, replace the URL, model, and key with its settings. A local endpoint can be used without a key.
3. Type a task in the large box. For a first test, open a harmless window such as Notepad and ask: “Find a blank spot and type hello.”
4. To let the assistant see and propose computer actions, check **Include one fresh image of my primary screen**. Leave the app you want help with in front, then switch back to FreefallWin. The app briefly hides itself to capture the window behind it. **Without this checkbox, it only answers in text and will not propose any actions.**
5. Select **Review request**. Read the confirmation naming where the request goes; choose **Yes** to send it. Read the result and proposed steps on the right. Nothing runs yet.
6. Select **Approve & run** for one step at a time, or **Skip** to leave that step undone. **Discard remaining steps** cancels the rest. Review the target window before each approval.

**Voice:** select **Start voice input**, speak, then select **Stop & transcribe**. Choose **Yes** in the separate confirmation to send the recording to your configured transcription endpoint. Read and edit the transcription in the task box, then select **Review request** when ready. The assistant does not listen in the background.

**Important:** The default chat model needs a valid API key and vision-capable model for screen tasks. API usage may cost money; provider charges and retention follow that provider. Start with a harmless window because approved actions are sent to the foreground app captured when you submitted the request.

## What this first release does

- Accepts typed requests and push-to-record microphone input.
- Captures one resized image of the **primary display** only when you enable
  screen context for a request.
- Uses a configurable OpenAI-compatible chat-completions endpoint and an
  OpenAI-compatible audio-transcription endpoint.
- Shows proposed clicks, text entry, key presses, and scrolling in an approval
  queue. Every single step requires its own **Approve & run** click.
- Saves the provider key encrypted with Windows DPAPI for the current Windows
  account. Requests and recordings are not written to app history.

## Privacy and safety

Nothing is captured in the background. Microphone recording starts only when
you press **Start voice input** and stops when you submit it or the two-minute
limit is reached. The app asks before sending the recording for transcription.
It asks again before sending each task to the configured endpoint. Screen
context is off by default; when enabled, only one primary-display image is
captured per confirmed request. Close private windows before enabling it.

The model cannot execute commands. The app accepts only bounded click, type,
scroll, and allowlisted key proposals; unsupported, out-of-frame, and
overlong actions are omitted. Nothing is run until you approve it in the
queue. Approval is per step, not per plan.

## Provider setup

Open **Provider settings** and set:

- **Base URL**, for example `https://api.openai.com/v1` or a local compatible
  endpoint such as `http://localhost:11434/v1`.
- **Vision + chat model** capable of reading an image when screen context is
  used.
- **Audio transcription model** supported by the endpoint's
  `/audio/transcriptions` route.
- An API key if the endpoint requires one. The key is protected for the
  current Windows account; it is not included in provider requests except in
  the authorization header.

Remote endpoints must use HTTPS because provider keys use bearer
authorization. Plain HTTP is accepted only for loopback addresses such as
`localhost`, `127.0.0.1`, and `::1`; the settings screen labels those as local
endpoints. A loopback service may still forward requests elsewhere.

The default chat model is `gpt-4o-mini`; it needs an OpenAI API key and is not
included with a ChatGPT subscription. Create or copy an API key from the model
provider, then enter it in **Provider settings**. Local endpoints can omit the
key if their server allows it.

The provider must support `POST {base-url}/chat/completions` with an
OpenAI-compatible messages format and, for voice, `POST
{base-url}/audio/transcriptions`. Voice is optional; if the configured service
does not implement the transcription route, type the request instead.

Task text and optional screen images go to the base URL shown in settings.
Recorded audio goes there only after a separate transcription confirmation.
Provider charges, retention, and processing are controlled by that provider.
For local-only processing, configure a local compatible server.

## Run

Windows 10/11 with .NET Framework 4.8 or later is required. The release ZIP is
unsigned; Windows may show a SmartScreen warning. Extract it and run
`FreefallWin.exe`.

The packaged app does **not** contain an installer. Provider settings live in
`%APPDATA%\FreefallWin\settings.json`; the key in that file is encrypted with
Windows DPAPI and can be decrypted only by the same Windows account.

## Build and tests

The source targets .NET Framework 4.8 and uses Visual Studio MSBuild. No NuGet
packages or .NET SDK installation are required:

```powershell
.\build.ps1
.\test.ps1
.\package.ps1
```

`package.ps1` creates `dist\FreefallWin-0.1.0-win-x64.zip` and a SHA-256 file.

## Current limits

- This is a Windows-only, unsigned first release; the package is a ZIP, not an
  MSI or signed installer.
- Screen context is one image from the primary display, not private app-only
  capture or a continuous stream.
- Voice is push-to-record and requires an OpenAI-compatible transcription
  endpoint. Spoken assistant replies and a global talk shortcut are not
  included.
- Desktop actions are limited to click, type, scroll, and a short key
  allowlist. App launching, shell execution, background control, and
  irreversible actions are intentionally excluded.
- No local model or transcription server is bundled.
