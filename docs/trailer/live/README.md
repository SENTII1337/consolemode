# Console Mode | Living room cut

The master runs for 60 seconds at 1920 × 1080, 60 fps. The shots folder contains window recordings from the installed English Windows app as timestamped sequences of JPEG frames (approximately 20–22 fps). In film.cjs, clip() reads their original timing and holds the last frame for readability. Navigation is edited for time. Device names identify the example setup. The TV selection is a menu demonstration only. No live TV wake, hardware benchmark or gameplay was recorded.

The two lifestyle stills were generated with imagegen. The opening seen on the TV comes from the actual application preview. score.cjs generates original stereo music and navigation effects. The application logo and UI are from Console Mode.

## Rebuild
Extract the complete source ZIP into an empty folder. Use Windows x64, Segoe UI fonts, Node.js 24 and PowerShell. Run npm install in that directory, then ./render.ps1. Run node film.cjs alone to make Cover.jpg and Review.jpg. The full script overwrites its previous render outputs in place.

## Editing
Change cuts and the frame function in film.cjs to adjust titles, framing and timing. Change the cue lists in score.cjs to align the mix. Keep the shots directory and the two PNG stills beside film.cjs. They ship in the ZIP and are excluded from Git.
