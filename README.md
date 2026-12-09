# Night Pursuit (working title)

A midnight vector-graphics car-combat game for Windows (C#, WPF): first-person driving, a radar map,
spy-style weapons, and missions that end with a boss car.

Status: early. `spikes/ControlsLab` is a throwaway prototype for choosing the controls; see its
`SPIKE-NOTES.md`. Requirements, architecture and tests come next.

## In play

When you beat a boss, its car crashes off the road and blows up before the results: a spin-off, a roll or a flip,
different each time. Enter (or Y on a gamepad) skips straight to the results.

A boss ahead of you never slows below 90 mph to stay in your sights. Hang back below 45 mph and it does something about
it: makes a run for it, shoots back, drops oil or caltrops, or backs into you. Later bosses react sooner and choose
better. If it gets more than 600 m ahead, "BOSS GETTING AWAY" counts down 20 seconds (or it is gone at 1,200 m): the
mission fails and starts again from its briefing, you keep your points and lose a spare car, and with none left the
game is over. Every 25,000 points earns an extra car (up to 5 spare cars).

## The shared renderer

The line-art drawing (the road, cars, radar and HUD) lives in `src/NightPursuit.Render`, a library that does not use WPF.
The Windows game draws through a small WPF adapter and looks exactly as before. The phone-browser version (below) draws
the same scenes with the same code.

## On your phone

A phone-browser version plays the whole game, all six missions, steering by tilting the phone:
<https://johnovanni.github.io/NightPursuit/> (it is live once GitHub Pages is turned on for this repository).

On an iPhone: open the link in Safari, tap Share, then Add to Home Screen, and open it from the home screen. Turn the
phone sideways, tap START GAME, then DRIVE; Safari asks to allow motion at the tap on the hold screen. Hold the phone like a steering wheel in the position
you want to drive in; to take a new straight-ahead later, pause and tap RECENTER. Turn the phone like a steering wheel to
steer; tilt the top edge away from you for gas, toward you for brake. The screen stays on while you race. Locking the
phone or switching apps pauses the game; RESUME then asks you to hold the phone and tap again.

The game is saved in the browser when each mission's result is known, so CONTINUE GAME on the title picks up at the right
briefing with your score and spare cars. High scores and settings are saved there too (Safari and the home-screen app
keep separate copies). SETTINGS has sound, the music and effects volumes, how far you tilt for full steering and for
full gas and brake, lighter steering at speed, and screen shake. Sound is off by default; turn SOUND on in SETTINGS (the
music downloads on the first tap after that). Once the title in the home-screen app itself says READY TO PLAY OFFLINE (close the app fully, by swiping it away, and open it
again once to be sure), the game plays without a
network, and when a new version is out the title offers UPDATE.

To practice one mission, add `?mission=patrol-ground` or `?mission=proving-ground` to the address.
`?stats` (frames per second, drawing times and the motion readings on screen) and `?glow=nohalo` or `?glow=light` (a
lighter neon glow, for a slow phone) go at the end of the address too, typed into Safari's address bar: the home-screen app
has no address bar. To keep one in the home-screen app, add it to the home screen while the address has it.

## Releases

Push a version tag (for example `v0.1.0`) and `.github/workflows/release.yml` tests and publishes the game,
signs `NightPursuit.exe` and its own DLLs as John Apolloni with Azure Artifact Signing, builds
`NightPursuit-Setup.exe` from `packaging/installer/NightPursuit.iss` and signs it too, then attaches the
installer and a portable zip (each with a SHA-256 file) to a GitHub Release.

The installer puts the game in `C:\Program Files\Qapow\NightPursuit` by default, and the player can pick
another folder. Settings and high scores stay in `%AppData%\NightPursuit`, so they survive updates and uninstalls.

Pull requests that touch the code or packaging build the same files unsigned and upload them as a workflow artifact.
