# Console Mode | Cinematic trailer V3

60-second English trailer for Windows. The delivery format is 1920 × 1080 at 60 fps, H.264 BT.709 video with stereo AAC at 48 kHz.

## Render locally

Use the complete V3 source ZIP. The shots, plates, fonts and sound folders are included in the ZIP and excluded from Git. Extract to a new directory on a Windows x64 system with Segoe UI, Node 24, npm and PowerShell. From the extracted directory run

```powershell
npm install
./render.ps1 -PreviewOnly
./render.ps1
```

The preview makes the thumbnail and a contact sheet. The full command also synthesizes the score, encodes the master and checks that it decodes. Generated files under out are replaced on each run. The default FFmpeg executable comes from the pinned npm package. Set FFMPEG to override it.

## Edit

The timeline in film.cjs lists each scene by start time in seconds. Edit the corresponding scene function for its framing, typography and footage. The same file draws the thumbnail. Edit score.cjs to change the original 120 BPM arrangement and the UI sound cues.

The timestamped JPEG sequences in shots are captured from the English Windows app at about 20–22 fps. They are sampled at the recorded speed and held between actions. The edit crops and enlarges details, uses a clean Home header from the same recording and masks the stationary cursor over the opening. The PC, living room and two controllers are generated photography-style stills. The TV screen is composited. The power-down and return to the PC are illustrative and do not time a real hardware switch. No live TV, game or network connection is needed to render.

## Credits

The logo, screen recordings, and UI sounds come from Console Mode. The three lifestyle images were created with imagegen. See LICENSE for the application license, fonts/Inter-OFL.txt for the Inter font and sound/NOTICE.txt for sound credits.
