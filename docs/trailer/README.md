# Console Mode — Official Trailer

English motion graphics, 60 seconds at 1920 × 1080 and 60 fps. The illustrated interface uses English labels from Console Mode. The game, profile, battery and hardware readings are illustrative. No live hardware capture or benchmark is included.

## Rebuild on Windows x64

Use Node.js 24 with npm, PowerShell and Windows Segoe UI fonts. Extract to a new directory. Running the script again replaces the previous output files in that directory.

```powershell
npm install
node film.cjs
./render.ps1
```

The preview command generates a contact sheet and a YouTube thumbnail. The script also renders the silent video and original stereo score, then combines them into ConsoleMode-Official-Trailer.mp4. The bundled npm dependency supplies FFmpeg on Windows.

Edit cuts, lines and notes in film.cjs to change timing, copy or compatibility captions. The room uses projected geometry. Controls, launcher tiles and racing graphics are drawn procedurally. Edit score.cjs for the 120 BPM arrangement and cue timing. The logo comes from src/ConsoleMode/Assets/Intro/logo.png in github.com/SENTII1337/consolemode.
