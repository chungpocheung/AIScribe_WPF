# AIScribe WPF

A Windows desktop client for the AIScribe medical documentation platform. Built with WPF (.NET 8), it connects to the [AIScribe API](https://github.com/chungpocheung/AIScribe) to let doctors record patient encounters, auto-generate clinical notes using AI, and manage their scribe history.

---

## Features

### Scribe Management
- Search scribes by date range and patient name
- Auto-selects the most recent scribe on load and after each search
- Rename or delete scribes inline from the list

### Recording
- Select microphone from available input devices
- Live waveform visualizer during recording (RMS audio levels scrolling in real time)
- Animated status bar through the full pipeline: Recording → Uploading → Transcribing → Generating Notes
- After stopping, automatically transcribes audio and generates clinical notes using the doctor's default prompt

### Scribe Details
- **Notes tab** — view AI-generated clinical notes
- **Transcript tab** — view the raw transcription
- **Uploads tab** — attach supporting files (PDF, Word, Excel, images, text) or free-text notes
  - Drag-and-drop zone with visual highlight
  - Click to browse; multi-file selection supported
  - Per-file preview popup (text, images, PDFs rendered inline; Word/Excel opened in system viewer)
- **Related Scribes tab** — view linked scribe encounters; click patient name to preview their notes; remove links per row

### Refine Notes
- Select a prompt template from the doctor's library
- Provide feedback text to guide note regeneration
- Auto Patient Name flag — let AI extract and update the patient name

### Security
- JWT bearer token authentication
- Automatic redirect to login when the token expires (intercepts any 401 response)

---

## Requirements

- Windows 10/11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8)
- AIScribe API running and accessible (see [AIScribe API repo](https://github.com/chungpocheung/AIScribe))
- A microphone for recording

---

## Getting Started

1. **Clone the repo**
   ```bash
   git clone https://github.com/chungpocheung/AIScribe_WPF.git
   cd AIScribe_WPF
   ```

2. **Set the API base URL**

   Open `Views/ScribeWindow.xaml.cs` and update the constant:
   ```csharp
   private const string BaseUrl = "http://<your-api-host>:5000/";
   ```
   Do the same in `Views/LoginWindow.xaml.cs`.

3. **Restore and run**
   ```bash
   dotnet restore
   dotnet run --project AIScribe_WPF
   ```

---

## Project Structure

```
AIScribe_WPF/
├── DTOs/                        # API response models
│   ├── ScribeListItemDto.cs
│   ├── ScribeNotesResponse.cs
│   ├── ScribeTranscriptResponse.cs
│   ├── ScribeAdditionInfoDto.cs
│   ├── ScribePromptListItemDto.cs
│   ├── RelatedScribeDto.cs
│   └── ...
├── Helpers/
│   ├── AppSession.cs            # Stores JWT token for the session
│   └── UnauthorizedRedirectHandler.cs  # Auto-redirects to login on 401
├── Views/
│   ├── LoginWindow.xaml         # Login screen
│   ├── ScribeWindow.xaml        # Main application window
│   ├── PreviewWindow.xaml       # File/text preview popup
│   └── LinkRelatedScribeWindow.xaml    # Link a previous scribe dialog
└── AIScribe_WPF.csproj
```

---

## Dependencies

| Package | Purpose |
|---|---|
| [NAudio](https://github.com/naudio/NAudio) | Microphone capture and audio level metering |

---

## Related

- **AIScribe API** — https://github.com/chungpocheung/AIScribe
