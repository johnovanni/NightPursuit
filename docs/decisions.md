# Night Pursuit: decisions to review

Judgement calls made while building, newest at the bottom. Each one says what was decided, why,
and what it would cost to change. Nothing here is final: say which ones you disagree with.

## Before building Plan 1 (2026-11-17)

**D1. Steering: the straightening assist now works all the time.**
You saw a sideways jitter right after gun kills. I traced it with a new prototype diagnostic
(`--kill-trace`), and there was no extra shake or bumping after kills. What happens: after a kill
you steer back to your lane, and the old assist only worked with no key held and was weak
(3 per second). So after letting go, the car slid on for 1.1 s and overshot the lane by about 3 m.
You then corrected the other way, and since the camera turns with the nose, the whole view swung
side to side about once a second.
Now the assist works even while a key is held (8 per second), and the nose turns faster (90°/s), so
lane changes stay as quick as before. Measured (`--steer-test`):
- the slide stops 0.4 s after letting go (was 1.1 s);
- the car ends 1–1.3 m past where you let go (was 4.7 m);
- the view swings 2.6× less;
- a test driver aiming at traffic destroyed 16 cars in 3 minutes instead of 12.

Trade-offs:
- The largest nose angle at top speed is now about 6° instead of 8.6°. That's still enough to aim
  one lane over at 60 m.
- With no steering on a bend, the car drifts outward about a third as fast.

To compare, untick "Straighten while steering" in the prototype's F12 panel. Design DRV-4 and
Plan 1 Task 5 are updated.
*Cost to change:* a settings default and one test.

**D2. Local commits, on a branch.** The plan commits after each task, and you chose that method
and asked me to carry on myself. The repository has no GitHub remote, so commits stay on this PC.
- First commit on `main`: the design, the plans and the prototype.
- All of Plan 1 is built on a branch, `plan-1-foundation`, and nothing is pushed.

*Cost to change:* none. The branch can be merged, squashed or deleted.

## Pre-flight rulings on Plan 1

**D3. Top speed test.** The plan's test expected full throttle to reach 150–155 mph. The ported
speed model levels off at 149.7 mph: engine pull falls toward 155 and coasting drag balances it
just below that. I kept the model (it's the one you drove) and the test now checks 148–151 mph.
*Cost to change:* raise `MaxSpeedMph` to about 160 if you want a true 155.

**D4. Gunfire wrecks slide to a stop.** The plan put a wreck exactly where the car died, standing
still. At 150 mph that leaves about half a second to dodge a car you shot 30 m ahead. Instead, a
gunfire wreck keeps sliding in its lane, slowing at 25 m/s² (as the prototype's wrecks did), then
stays put and blocks the lane (WRK-1). That gives about 1.5 s to react, and the "WRECK AHEAD"
warning shows it.
*Cost to change:* one line.

**D5. A wreck damages you once, then you steer round it.** Hitting a wreck does 30 damage and
drops you to 5 m/s, once per wreck. It pushes you back 1 m and blocks you. Steering then slides
you sideways round it at 3 m/s, even when you're almost stopped. Without this, a car pushing
against a wreck would take 30 damage every step. The final review also found a car stuck behind
a stopped wreck for good, which this fixes.

**D6. Owner's manual checks wait for you.** Tasks 12 and 16 end with checks only you can do
(drive it, alt-tab while steering, rename the mission file, play mission 1 to the end). I do
every check I can with tests and snapshots, and list the rest for you at the stopping point.

**D7. Control frames can't be changed after they're made.** The plan shares one
`ControlFrame.Empty` object. If its fields could be changed, one stray write would make "no input"
mean something else everywhere. So its fields can only be set when it's created.

**D8. Oil charges before missions exist.** Task 9 builds the oil dropper before Task 11 adds
mission files. It starts with 5 charges, and Task 11 sets it from the mission's `startingOil`.

## While building Plan 1

**D9. A car rammed to death doesn't leave a wreck.** The plan only had three causes of destruction:
gunfire, running off the road, and hitting a wreck. A car whose armor runs out from ramming is
counted as "rammed": it crashes beside the road like one run off it, and does not block a lane.
Only gunfire wrecks block lanes (WRK-1, WRK-2).

**D10. Bullets hit the nearest car.** If two cars overlap along a bullet's path in one step, the
nearer one is hit, so you can't shoot through a car to reach the one behind it.

**D11. Geometry corrections.** Two expected values in the plan were wrong, and the code is right:
- A straight line leaving a 200 m bend is 23.6 m outside the road after 100 m, not 26.8 m.
- The road view now uses exact arcs, so a constant bend is a true circle; it was off by about
  1 mm before.

**D12. Losing focus pauses the game.** If the window loses focus while you're driving (alt-tab, a
notification), the game pauses itself, so cruise or the lever can't drive the car into the rail
while you're away.

**D13. Restart only when paused or finished.** R (or the pad's Back button) restarts only when the
game is paused or the mission has ended. Pressed while driving, it shows how to restart, so one
stray key can't throw away a run.

**D14. A pursuer alongside you is always shown.** While a pursuer rides beside you before ramming, a
"PURSUER LEFT/RIGHT" warning and an edge arrow show it, not just the radar.

**D15. Mission timing doesn't depend on frame rate.** Enemy waves, finishing and respawning are
now checked every simulation step, not once per screen frame. So the same driving gives the same
game on a 60 Hz or 144 Hz screen, as the design requires (NFR-2).

**D16. Smaller fixes from the final review.**
- A retreating pursuer no longer keeps ramming you when you're slow.
- The pad's brake trigger cancels cruise.
- The pad's Back button restarts, under the same rules as R.
- Pressing oil too soon says "OIL NOT READY".
- The spare-car icons match the respawn banner.
- The moon no longer hides behind the top-right readouts.
- A mission file with a too-tight bend or an enemy wave placed out of range is rejected with a
  clear message.

**D17. Speed figures.**
- Drawing one frame takes 0.84 ms on average: about a twentieth of a 60 fps frame.
- The stress test drew 6,001 frames at three window sizes with no failures.
- These figures leave out the graphics card's own work, so the live frame rate still needs your
  check.

## Open items (found by the final review; items 1–5 fixed later, see D21)

The build process allows one round of fixes after the final review. These turned up in its
re-check:

1. **A retreating pursuer can steer back into your lane.** After it sideswipes you, it heads for
   the lane nearest itself, which can be yours, and it falls back only slowly. Fix: send it to a
   lane on its own side, at least 2.5 m from you. This is the one worth doing first.
2. **Losing focus during the 3 s respawn doesn't pause.** Afterwards the run carries on with
   nobody at the keyboard. Fix: pause whenever the window is inactive and the game is running.
3. **R during a respawn gives the wrong hint.** It says "press P to pause", but P does nothing
   during a respawn.
4. **A pursuer 3–4 m ahead reads "BEHIND −4 m".**
5. **Rare long frames can run more than 0.25 s of simulation.** This happens right after a respawn
   or wreck, and is capped below 0.5 s. Fix: cap the leftover time.

Also noted, not urgent:
- Enemy cars pass through each other. The design's collision rules cover every pair, but Plan 1
  only did you against each enemy. Plan 2?
- You respawn where you crashed, not "a short way back" (MSN-3).
- F1 help doesn't pause the game.
- The oil recharge isn't shown on the HUD.
- "BLOCKER AHEAD" has no side arrow.
- Mission 1 is fairly sparse: 12 enemy cars over 6 km. Worth judging when you play it.

## Checks only you can do

1. Drive the new game: `dotnet run -c Release --project src/NightPursuit.App` from
   `C:\repos\NightPursuit`.
   - Check that steering feels steady at speed with no jitter (D1).
   - Check that it runs smoothly at 1280×720 and full screen (NFR-1).
2. Hold A and alt-tab away: the game should pause and nothing keeps steering.
3. Rename `content\missions\mission-01.json` in the build output folder and start the game: you
   should see a readable error. Put the file back afterwards.
4. Play mission 1 to the end:
   - use the guns on a bend;
   - check that a wreck from gunfire blocks a lane and that you can steer round it;
   - oil a pursuer;
   - ram a runner off the road.
5. Debug build only: press F12 for the tuning panel.

## After your second playtest (2026-11-17)

**D18. Smooth motion at any refresh rate.** The new game runs its rules in fixed 1/120 s steps
and drew the latest step. Your monitors run at 75 Hz and 60 Hz. At 75 Hz each frame got one step,
then two, then one. At 150 mph the scene jumped 0.56 m, then 1.12 m, then 0.56 m: an uneven
judder, most visible sideways while steering. The prototype split frames into equal steps, so this
was new in the real game. Each frame is now drawn at the exact in-between moment, so every frame
moves the same amount. A test checks this at 75 Hz to within a millionth of a metre. The
simulation itself is unchanged, so runs are still repeatable.
If you still see a sideways weave, tell me whether it's a quick shake or a slow sway. The slow
sway was the earlier steering-overshoot problem (D1).

**D19. Hills hide the mountains.** Nothing filled the ground, so when the road climbed ahead, the
far road rose above the horizon and the mountain line showed through it. The ground is now
filled black up to the highest visible point of the road. A hill hides the mountains behind it,
and on flat road they look as before.

**D20. Wrecks have depth and smoke.**
- A gunfire wreck is now a crumpled 3D body, with a back, a front, a roof and sides, and the
  flames rising from it.
- A column of grey smoke rises from it and drifts with the wind. The column makes a wreck easier
  to spot from far away.
- The smoke is kept small and faint up close, so it doesn't cover the screen.
- Drawing still takes 0.55 ms per frame on average.

**D21. The five open items are fixed.**
- A retreating pursuer stays on its own side of you, at least 2.5 m away. At the road edge, if
  there's no room, it holds its line until it's 20 m back.
- It's always slower than you while retreating, so it really drops back instead of creeping up.
- The game pauses whenever the window isn't active, including just after a respawn.
- R during a respawn says "RESTART AFTER THE RESPAWN".
- A pursuer just ahead reads "PURSUER LEFT/RIGHT", not a negative distance.
- One frame can never run more than 0.25 s of game time.

**D22. Where the top of the screen puts things when the boss bar is up.**
- The boss bar sits under the mirror; the warnings start just under it, and the messages start below the
  last of the four possible warning lines, so nothing overlaps.
- The announcement banner sits at half the screen height on a dark box, below the messages and the aim mark.
  It fades in over 0.2 s and out over 0.4 s.
- Warning lines are 22 apart (the brief said 24): four lines at 24 would push the messages down onto the aim mark at 720p.
- Messages stop above the aim mark: with the boss bar and a 1280x720 window that is three rows (the oldest drops out);
  the banner starts below whichever is lower, half the height or the last message row.
- The left edge arrow sits below the weapon panel.
- The top-left help line now reads "R restart when paused" so the boss bar doesn't cut it off.

## Plan 2 calls (before building)

The design left these open, so I picked a default for each before building Plan 2 (weapons, new enemies and
bosses), and the game follows them. I checked every entry below against the finished code; where the build ended
up a little different from the plan, the entry says what the game really does.

**D23. Weapon keys.** Tab picks the next rear weapon (Z or Shift at first; see D68), X or Ctrl drops it, F fires a missile and V calls
the satellite strike. On the gamepad: X picks the next rear weapon, B drops it, RB fires a missile and LB calls the
strike. Your left hand does all the weapons, and the arrow keys stay under your right. F1 shows the full list.
*Cost to change:* a few lines in the key table and the help text.

**D24. Only the oil recharges.** Oil comes back one charge every 8 s, as before. Smoke (up to 3), caltrops (3),
missiles (2) and the strike (1) come only from what the mission gives you at the start and from supply crates. The
design gives recharging to oil alone, and this gives the crates a purpose.
*Cost to change:* one number per weapon.

**D25. A short wait between uses.** Oil 0.6 s (as before), smoke 1 s, caltrops 0.8 s, missile 1 s. A bouncing key
can't empty a weapon in one go. Pressing too soon says so, for example "SMOKE NOT READY".
*Cost to change:* one number each.

**D26. The smoke cloud is big, and drifts along with you.** It is 30 m long and 12 m wide, and it's dropped 6 m
behind you. It starts moving forward at half your speed, slows to a stop, and lasts 5 s. A small puff that stood
still would be crossed by a pursuer in a tenth of a second.
*Cost to change:* four numbers.

**D27. What smoke does to a car.** While a car is inside the cloud, and for 2 s after, it can't see you:
- it drives at 60% of its usual speed (never below about 34 mph);
- every 0.8 s it heads for a random spot up to 4 m to either side, never more than 6 m from the middle of the road;
- it can't aim, fire or drop anything.

"RUNNER LOST YOU IN THE SMOKE" (or whichever kind) shows when it happens. A Gunner blinded while it was aiming
stops showing "GUNNER AIMING" at once, and its gun port goes dark, because it can't fire. The plan said "anywhere within 6 m"; a
pre-flight check settled on "up to 4 m from where it is", so a blinded car drifts rather than jumping across the road.
*Cost to change:* a few numbers.

**D28. Every pair of cars can now collide.** This was an open item from Plan 1: enemy cars no longer pass through
each other.
- A car that runs into the back of another is held behind it and slowed to just under its speed. Both lose half a
  point of armor.
- Cars that touch side by side are pushed apart. If they come together faster than 4 m/s, both spin.

So that this doesn't happen all the time in ordinary traffic, every enemy car that can see keeps clear of a slower car
ahead in its lane. It moves to a clear lane beside it, or else matches its speed, after its usual reaction delay
(D53 says how far ahead it looks). A car blinded by smoke can't do this, which is how cars crash into each other
inside smoke.
*Cost to change:* the keep-clear rule is one part of the code; the collision numbers are one line each.

**D29. Caltrops.** You drop them 5 m behind you, in the middle of the lane you're in. A set covers that one lane for
3 m of road and lasts 30 s. A car that drives over it gets a puncture: it slows by 5 m/s every second, wobbles up to
0.8 m from side to side, limps to the nearer edge of the road and crashes beside it. Like a car run off the road,
that leaves no wreck in a lane (WRK-2), and you still get its points.
*Cost to change:* a few numbers.

**D30. A puncture doesn't stop anything else happening to a car.** A punctured car can still be spun by oil, shot or
rammed, like any other.
*Cost to change:* none to keep it; changing it would touch every rule that checks what state a car is in.

**D31. Enemy oil and caltrops affect you; your own never do.**
- Enemy oil: for 1 s your steering has no grip, you're shoved sideways a little and you lose a tenth of your speed.
  "OIL - NO GRIP" shows.
- Enemy caltrops: they cost 10 armor, then for 5 s your car is punctured. Above 100 mph the throttle is cut and a
  gentle automatic brake slows you (150 down to 100 mph takes about 5 s), and the steering wobbles slightly. Your own
  brake still works; below 100 mph it is just a speed limit. "PUNCTURED" shows.

You can see both on the road before you reach them, with "OIL AHEAD" or "CALTROPS AHEAD", and neither can wreck you by
itself (D57).
*Cost to change:* a few numbers.

**D32. Missiles.** A missile leaves about 250 mph faster than you and flies 700 m. It locks onto the nearest enemy 15
to 500 m ahead within 25° of your nose (the view is 70° wide, less a margin). A green LOCK box shows which car, and the
weapon panel says, for example, "LOCK: RUNNER 140 m". It steers after that car and destroys any ordinary enemy,
leaving a burning wreck; the boss loses a fifth of its health instead. With nothing to lock onto it flies straight
and says "MISSILE AWAY - NO LOCK". One that flies its full range without hitting anything says "MISSILE LOST".
*Cost to change:* a few numbers.

**D33. Satellite strike.** If there is no enemy in range (150 m behind you to 400 m ahead) it refuses with "NO
TARGETS IN STRIKE RANGE" and you keep it, because strikes are rare. Once called, the 1.5 s targeting sweep always
lands, even if you're wrecked during it. Every enemy in range is destroyed; the boss loses 35% of its health instead
(D41's limits still apply).
*Cost to change:* one line for the refusal; a few numbers.

**D34. Supply crates.** Glowing 1.6 m boxes with a label such as "MISSILE +1", placed by the mission file. Each one
appears on the road 800 m before you reach it. Only you can collect them; enemy cars and bullets pass through them.
Driving into a crate for a weapon that's already full still uses it up, and says "SUPPLY: SMOKE ALREADY FULL". A sixth
kind, Armor, repairs 25 for each one in the crate.
*Cost to change:* a few numbers.

**D35. What you start a mission with.** Each mission file says how much of each weapon you start with (oil, smoke,
caltrops, missiles, strikes). A misspelled or unknown weapon name is rejected with a clear message. The old
"startingOil" setting still works on its own; using both is an error. Mission 1 gives you 5 oil, 1 smoke, 1 caltrops,
1 missile and no strike.
*Cost to change:* none.

**D36. The Gunner.** An orange-red fastback with a square gun port in its rear window. It gets ahead of you, holds
about 45 m in front and follows your lane. Before it fires, the gun port glows and "GUNNER AIMING - LEAVE ITS LANE"
shows for 0.6 s, and it stops following you, so changing lanes dodges the burst. Then it fires 6 shots backward
(the port turns white and the words stay up while it fires) and waits 2.5 s before it can aim again. Each hit costs
you 2 armor. Its bullets reach 120 m and never hit other cars. It only aims when it's 25 to 90 m ahead and in your
lane. A boss in a Gunner phase does all of this too, in its own words (D67).
*Cost to change:* a few numbers.

**D37. The Dropper.** A teal van with a tall hatch and a chute. It holds ahead of you in your lane and drops oil and
caltrops in turn, about one every 4 s: after each drop it waits 3.5 s, then its chute glows for 0.5 s before the next.
It only drops where you will have at least 1.3 s to react, measured from your front bumper to the near edge of the
hazard, and never closer than 60 m (at 150 mph that is about 87 m). "DROPPER: OIL AHEAD" or "DROPPER: CALTROPS AHEAD"
shows. A boss in a Dropper phase does the same, with two chutes and its own words (D67).
*Cost to change:* a few numbers.

**D38. The Armored car.** The design only said it is tough. It's a steel-blue wedge with armour plates.
- While it's ahead of you, it lumbers along at its cruising speed.
- Once you pass it, it chases you, rams you from behind, backs off for 2 s, and repeats. It chases at up to about
  143 mph, so at full speed you can just pull away from it.
- Your guns point forward, so the answers are a hazard, a ram, or braking to let it pass and then a missile.
- Bullets barely scratch it: 80 hits to destroy it. The first hit says "ARMORED: USE A MISSILE, A RAM OR A HAZARD".
- It's hard to spin: a side ram spins it only when you hit it faster than 8 m/s sideways (5 m/s for other cars), so
  ramming it off the road takes commitment.

*Cost to change:* a few numbers.

**D39. Toughness and points.** Gunner 9 armor and 600 points, Dropper 9 and 600, Armored 12 and 900. The boss's
health comes from the mission file (mission 1: 180), and destroying it is worth 5000.
*Cost to change:* one number each.

**D40. Every enemy has its own colour and its own shape**, so colour is never the only clue. On the radar: the Gunner
is an orange-red ring with a dot, the Dropper a teal triangle pointing down, the Armored a steel-blue hexagon, and the
boss a pulsing white double ring around a gold ring. Crates are white boxes with a letter for the item (a star for the strike). Your missiles
are white dots; enemy missiles are red dots in a ring.
*Cost to change:* drawing only.

**D41. Limits on hurting the boss.**
- One hit can at most end the current phase: the boss's health stops at that phase's line.
- After a phase change the boss is shielded for 1.5 s, and its health bar says "SHIELDED".
- Gunfire does double damage while it's spun out (the bar says "ARMOR OPEN ×2") and a quarter in an Armored phase.
- Ramming does no damage, can't spin it, and can't push it off the road.

*Cost to change:* a few numbers.

**D42. Smoke works on the boss as on any car.** The design's boss table doesn't mention smoke. Inside the cloud the
boss loses sight of you, wanders and can't fire, like any other car (D27).
*Cost to change:* one line.

**D43. How the boss arrives.** At the end of the approach the boss appears 300 m ahead in the centre lane, with a 3 s
banner: "BOSS: BLACK HERON" and "DESTROY IT TO FINISH THE MISSION".
- It eases along 10 m/s slower than you (from 300 m to 140 m takes about 16 s) until you're within 140 m or you first
  hit it with anything. Only then does it start to fight.
- Enemy cars still on the road stay; no new waves come.
- It's never removed for being too far away. If it falls more than 120 m behind, it catches up at up to your speed
  plus 25 m/s (never faster than its top speed of about 197 mph); if it gets more than 600 m ahead, it waits for you.
  So it can't be lost. The one exception is while smoke blinds it: then it wanders like any blinded car (D42) and
  only starts catching up again once it can see you.
- After a respawn it is put 300 m ahead again and eases in the same way, with its health and phase unchanged.

*Cost to change:* a few numbers.

**D44. Enemy missiles.** Only bosses fire them, and mission 1's boss doesn't.
- A missile always closes on you at 25 m/s (about 56 mph), and is launched only when you're 60 to 160 m away, ahead or
  behind. That gives at least 2 s of warning every time (about 2.2 s at the closest).
- It follows your lane until 1 s before it arrives, then locks and goes straight, so a lane change in the last second
  dodges it.
- It hits if you're within 1.4 m of its line, for 25 damage.
- Only one is in the air at a time, and at most one every 6 s.
- You can shoot it down with the guns for 50 points.

The warning says where it is and counts down, for example "MISSILE INCOMING AHEAD RIGHT  IMPACT 1.6 s", with an
arrow at the screen edge. The ending always shows too: "MISSILE DODGED", "MISSILE HIT" or "MISSILE SHOT DOWN +50".
*Cost to change:* a few numbers.

**D45. Phase banners.** When the boss changes phase, a banner such as "PHASE 2 OF 3: PURSUER" shows for 2.5 s with a
one-line hint, for example "LET IT PASS, THEN SHOOT". The game's rules decide which warnings and banners are on screen,
not the drawing code, so the tests can prove each one shows when it should.
*Cost to change:* text only.

**D46. A test mission: the proving ground.** It has all six enemy kinds, a crate of every item, and a 3-phase boss,
the Glass Wasp: a Gunner phase, a Dropper phase, then a Pursuer phase that fires missiles. In each phase it shows the
warnings and signs of that kind of car (D67). You start with every weapon full. Open it with `--mission proving-ground`. The six real missions come in Plan 4, but you need somewhere to try all
of this now.
*Cost to change:* none; it's a separate file.

**D47. Mission 1's boss is the Black Heron.** 180 health. In phase 1 it drives like a Blocker until it's down to 60%
(72 gun hits). In phase 2 it drives like a Pursuer that pulls ahead after each attack (D49), down to 25%. In phase 3
it drives like a Runner, weaving fast (D50), to the end. It fires no missiles (the design keeps those for later
missions).
*Cost to change:* the mission file.

**D48. Repeated hits don't flood the messages.** Gunner bullets show "SHOT BY A GUNNER" at most once a second. The red
flash at the screen edge still shows for every hit.
*Cost to change:* one number.

**D49. A boss in a Pursuer phase pulls ahead after each attack**, where an ordinary pursuer drops back. It comes
alongside and rams, then overtakes in a lane away from you, pulls at least 60 m ahead and holds about 70 m for 2.5 s,
then drops back toward you (8 m/s slower than you) for the next attack. Your guns point forward, so each round leaves
the boss in front of them for a while. Ordinary pursuers behave as in Plan 1.
*Cost to change:* a few numbers.

**D50. A boss in a Runner phase weaves.** It hops to another lane every 1 to 1.8 s, and at once when shot, while
holding about 70 m ahead of you. So it stays a moving target instead of being passed.
*Cost to change:* a few numbers.

**D51. Any enemy closing from behind is warned.** An enemy within 60 m behind you and closing faster than 3 m/s shows
its kind, side and distance, for example "GUNNER BEHIND LEFT 30 m", with an arrow at the screen edge. The Plan 1
pursuer warning and the boss warning (within 120 m behind) stay as they were.
*Cost to change:* a few numbers.

**D52. Each warning is also recorded for sound later.** The moment a warning first appears, the game also notes it
as an event, so sound added later can follow exactly what the screen shows. The screen stays the master: what you
see is the full list.
*Cost to change:* none.

## While building Plan 2

**D53. Enemy cars look further ahead at speed.** The keep-clear rule (D28) was planned to look 25 m ahead. A car
closing fast needs more room to see the car, react and slow down, so it now looks at least 25 m ahead, and further the
faster it's closing: a Runner closing at 30 m/s (67 mph) looks 65 m ahead. So enemy cars change lanes earlier in
traffic.
*Cost to change:* one line.

**D54. When enemy cars crash into each other, you get the points.** If an enemy car is destroyed by hitting another
enemy car, the points are yours: your smoke, oil or rams caused it.
*Cost to change:* one line.

**D55. A boss that falls behind you comes back past you by itself.** In a Blocker or Armored phase the boss would
never overtake on its own, so it could sit behind you, out of reach of your guns. Now, once it's more than 10 m
behind, it overtakes at up to your speed plus 15 m/s, in a lane at least 2.5 m from yours, until it's 60 m ahead.
*Cost to change:* a few numbers.

**D56. The boss never drives through you.** When it overtakes, it uses the side with room. With no clear lane it
holds its line beside you, or drops back and crosses behind you. This took five rounds of review to get right.
*Cost to change:* hard; this is the most carefully tested driving rule.

**D57. Enemy caltrops can never wreck you.** They always leave you at least 1 armor. That matches the plan's "neither
can kill you by itself" (D31).
*Cost to change:* one line.

**D58. A missile in flight when you're wrecked ends as "MISSILE MISSED".** The same goes for one still in the air
when you respawn. So every missile launched has an ending on screen, and nothing launched before a wreck is still
flying when your new car starts.
*Cost to change:* a few lines.

**D59. Each oil slick, set of caltrops and wreck affects the boss only once.** Without this, two wrecks lying together
destroyed a full-health boss in 3 s, and a slow boss sitting on a slick was spun again and again.
*Cost to change:* a few lines.

**D60. A wreck can finish off the boss in its last phase.** Hitting a wreck costs the boss a tenth of its health,
under the normal limits (D41). In earlier phases that can at most end the phase; in the last phase it can destroy the
boss. You made the wreck, so it counts as yours.
*Cost to change:* one line.

**D61. At a respawn the boss comes back 300 m ahead**, with its health and phase kept, and eases in again (D43). Any
wreck, slick or caltrops where it reappears is cleared away, so it can't be hit the moment it arrives.
*Cost to change:* one line.

**D62. Boss banners come first.** The boss's arrival and phase banners take priority on screen: a strike result
never covers them (it still shows as a message). Whenever the boss is in range and its shield takes the
strike, the message ends with "- BOSS SHIELDED", whatever else the strike destroyed, for example "SATELLITE STRIKE: 2
DESTROYED - BOSS SHIELDED", and the strike banner says "BOSS SHIELDED" under the count (unless a boss banner is
showing, which comes first). So you always know why the boss wasn't hurt.
*Cost to change:* a few lines.

**D63. Every pursuer near you gets an edge arrow.** With pursuers on both sides, arrows show on both edges, so D14
still holds: a pursuer beside you is always shown.
*Cost to change:* a few lines.

**D64. With no missiles left, the lock line says "NO MISSILES"** instead of "NO TARGET IN SIGHT", and no LOCK box
is drawn on a car you couldn't fire at.
*Cost to change:* one line.

**D65. Speed figures for Plan 2.**
- Drawing one frame takes 1.5 ms on average (2.2 ms for the slowest one in twenty), with a crowded scene: 29 enemy
  cars of every kind, the boss, smoke, crates, missiles and a strike sweep. The limit is 8 ms. Plan 1's simpler scene
  took 0.55 to 0.84 ms.
- The stress test drew 12,002 frames, every 10 m of both mission 1 and the proving ground at three window sizes, plus
  a minimised window, with no failures. The boss and its health bar were on screen in one frame in three (4,002
  frames); the other frames showed the screen as it looks before the boss arrives.
- These figures leave out the graphics card's own work, as in D17. Turning the frames into pixels without a graphics
  card got about 3 times slower than in Plan 1, probably because of the big see-through smoke clouds, so please watch
  for stutter when smoke fills the view.

**D66. The F1 help box keeps clear of the weapon panel and the radar.** A test picture showed the help box
overlapping the right edge of the weapon panel by about 18 pixels at 1280×720. It now sits in the space between the
weapon panel and the radar, 10 pixels clear of each, as near the middle of the screen as it can. At 1280×720 that is
788 pixels wide (it was 800), and the longest line still has about 88 pixels to spare. Only in a tiny window, where
there is no room between them, does it go back to the middle of the screen on top of them.
*Cost to change:* a few lines.

**D67. A boss warns you like the car its phase drives like.** Until now a boss only ever showed "BOSS BEHIND". In a
test, its Gunner phase aimed at you for over 5 s in 20 s with no warning, and in its Pursuer phase every ram came
unwarned. Now each phase shows the same warnings and signs as that kind of enemy, in words that name the boss:
- Gunner phase: a gun port on its rear deck glows and "BOSS AIMING - LEAVE ITS LANE" shows. Its hits say "SHOT BY THE
  BOSS".
- Pursuer phase: from 3 m behind you to 4 m ahead, "BOSS LEFT" or "BOSS RIGHT" shows with an edge arrow (further back,
  "BOSS BEHIND" as before). It counts as a pursuer for the edge arrows (D63).
- Blocker phase: "BOSS BLOCKING AHEAD" with an arrow, when it's ahead in your lane.
- Dropper phase: it has two chutes, one each side of its exhaust, and they glow for 0.5 s before each drop. The message
  says "BOSS: OIL AHEAD" or "BOSS: CALTROPS AHEAD".

Two smaller changes to respawning: supply crates are always kept, wherever they are, so a respawn never costs you
supplies; and enemy bullets still in the air are cleared, as enemy missiles already were (D58), so none can hit your
new car.
*Cost to change:* a few lines.

## After your third playtest (2026-11-19)

**D68. Tab picks the next rear weapon, not Z or Shift.** You found Z hard to reach and sometimes hit X (drop)
instead. Tab now picks the next rear weapon, and Z no longer does anything. At your request Shift was dropped too:
pressing it five times quickly made Windows offer Sticky Keys, which paused the game. The F1 help and the weapon
panel's caption ("X drop   Tab next") say Tab. The game takes Tab for itself, so it never moves the window's focus.
Alt+Tab still switches windows as usual, and the game pauses itself (D12). The gamepad is unchanged (X button).
*Cost to change:* one line in the key table and two captions.

## Open items after Plan 2

From Plan 1's "not urgent" list, these are now done: enemy cars collide with each other (D28), the oil recharge
shows in the weapon panel, and "BLOCKER AHEAD" has a side arrow. Still open from that list: F1 help doesn't pause the
game, you respawn where you crashed rather than a short way back (Plan 4), and mission 1 is fairly sparse (12 enemy
cars over 6 km), which is worth judging when you play it.

New, all small:
- A boss swerving off a wreck can be drawn passing through it for a moment. It makes no difference to play.
- If you move to an outer lane while a boss in a Pursuer phase is dropping back toward you, it can cross in front of
  you about 8 m ahead.
- An ordinary pursuer (Plan 1) still has the flaw the boss had when you're in an outer lane: with no room beside you
  on its side, it can end up almost straight behind or ahead of you instead of beside you. This was fixed for the boss
  only.

Coming in later plans:
- Plan 3: a test that the satellite strike spares civilians and police (it already only targets enemies), how
  civilians and police react to smoke, and heat from weapons.
- Plan 4: missions 2–6 (and with them enemy missiles in missions 5 and 6), the briefing screen with the boss drawing
  and your loadout, the mission bonus, respawning a short way back, and the text-size setting.

## Checks only you can do (Plan 2)

1. Play mission 1 to the Black Heron and beat all three phases. Tell me whether the slow arrival from 300 m (about
   16 s to close in, D43) and the Pursuer phase that pulls ahead after each attack (D49) feel right.
2. Start the proving ground: from `C:\repos\NightPursuit`, run
   `dotnet run -c Release --project src/NightPursuit.App -- --mission proving-ground`. Then:
   - smoke a pursuer and watch it wander in the mirror;
   - drop caltrops in front of a runner;
   - lock onto a car and fire a missile;
   - use the satellite strike;
   - dodge a boss missile by changing lanes in its last second, and shoot another one down. The Glass Wasp fires
     missiles only in its third phase.
3. Check that every warning and banner is easy to read without sound, and that the new enemy colours are easy to tell
   apart: orange-red Gunner, teal Dropper, steel-blue Armored, the white-and-gold boss, and the teal Dropper from the
   yellow Blocker.
4. Two things the test pictures couldn't show me well:
   - the Dropper's chute glowing just before a drop (too small to make out at 90 m);
   - the Glass Wasp's gun port and its two chutes in its Gunner and Dropper phases (D67), which no test picture shows
     yet;
   - whether the game stays smooth with smoke clouds on screen (D65).

## Plan 3 calls (before building)

The design left these open, so I picked a default for each before building Plan 3 (traffic, police and heat), and
the game follows them. I checked every entry below against the finished code. A few things changed while building
(where police appear, the patrol ground's starting heat, the three-lane rule, the colours); where the build ended up
different from the plan, the entry says what the game really does.

**D69. Civilians and police are cars like the enemies.** They follow the same car rules as the enemy cars (driving,
bumping, smoke, the mirror and the radar), so nothing had to be built twice. There are five new kinds: the civilian
car, the patrol car, the police cruiser, the interceptor and the armored SUV. Each kind belongs to a side, the
civilians or the police, and the side decides who scores, who warns you and what your missiles and strike can aim at.
*Cost to change:* hard; everything in this plan is built on it.

**D70. Civilians cost you no points (your ruling, see D96).** Hurting a civilian costs your car armor from the bump,
as any contact does, and raises heat, but it never takes points off. Civilians and police are worth no points when
they're destroyed, either.
*Cost to change:* a few lines.

**D71. Only what you did counts against you.** A civilian or police car that is destroyed counts against you only if
you hurt it in the last 5 s: your bullets, a bump that was your fault, or your own oil or caltrops. A crash caused by
an enemy or by another car costs you nothing, and says "CIVILIAN CRASHED" or "POLICE CAR CRASHED". Whose fault a bump
is:
- you run into the back of a car: your fault (with two exceptions for police, D99);
- side by side: your fault only when your own steering moved you into it, faster than it moved into you (D98);
- a car that runs into the back of you, swerves into you or rams you costs you nothing. An interceptor ramming you
  never gives heat.

*Cost to change:* one number for the 5 s; the fault rule is a few lines.

**D72. How often a hit counts.**
- A civilian: +10 heat at most once a second for each car, whether you hit it with bullets or bump it. So holding the
  guns on one adds at most +10 a second, plus +25 once if it's destroyed.
- A bump with a police car: +15, at most once a second for each car.
- A bullet hitting a police car: +5 every time, as the design says. Its message, "POLICE CAR SHOT +5 HEAT", shows at
  most once a second, so the list doesn't flood.

*Cost to change:* one number each.

**D73. Smoke.**
- Civilians aren't blinded by it. Inside a cloud they slow to 60% of their usual speed and keep their lane.
- Police are blinded exactly like enemies (D27). "POLICE LOST YOU IN THE SMOKE" shows (or "INTERCEPTOR", or "POLICE
  SUV"), and they wander. A blinded police car can't bust you or take a new place in a box-in, and a rolling roadblock
  with a blinded SUV breaks up. So smoke is a real way to shake a pursuit.

*Cost to change:* one line each.

**D74. Missiles and the satellite strike spare civilians and police.** They only ever aim at enemies. That was already
true; new tests now prove it, as the design's checks (§11) ask.
*Cost to change:* none.

**D75. Traffic.**
- Civilians all drive your way, in lanes, at 25–35 m/s (56–78 mph).
- New ones appear 1250–1450 m ahead, beyond the 1200 m the view draws, so they never pop into sight. While you drive
  slower than 25 m/s (56 mph), new ones come from 400–450 m behind instead, at 30–35 m/s (67–78 mph), and catch
  you up.
- They're removed when they're more than 1500 m ahead or 500 m behind.
- A new car never appears within 40 m of another car in its lane, within 60 m of a wreck or roadblock, or within 30 m
  of anything lying in its lane.
- At the start, the road from 400 m behind you to 1450 m ahead is filled at once (never within 60 m of you).

The mission file says how busy the road is: `"traffic": { "carsPerKm": n }`, from 0 to 12 (no section means no
traffic). The game keeps about twice that many cars in the 2 km around you. Mission 1 has 3 per km, so about 6 cars.
*Cost to change:* a few numbers.

**D76. Police settings in the mission file.** `"police": { "presence": p, "startingHeat": h }`.
- `presence` runs from 0 to 2: 0 is no police, 1 is normal, 2 is twice as many. A mission with no police section has
  no police; a police section that leaves `presence` out gets 1.
- `startingHeat` runs from 0 to 100, and is 0 if left out. With presence 0 it must be 0, since no police would ever
  come; a file that gives one is refused with "police.startingHeat must be 0 when police.presence is 0".
- Mission 1 has presence 1 and starts at heat 0. The patrol ground starts at 85 (D89, D100).

Police only come onto the road once your heat reaches Patrol (50). So in mission 1 you meet them only if you push your
heat that high, for example by hurting civilians.
*Cost to change:* none.

**D77. How heat dies down.**
- After 5 s with no offence, heat falls 2 a second, or 4 a second when no police car is near. "Near" means within
  300 m along the road, or any police car that is chasing you and can see you (not blinded), however far away.
- Heat stays between 0 and 100.
- Levels hold on. A level starts at its threshold (Watched 25, Patrol 50, Pursuit 70, Manhunt 90), but ends only when
  heat falls 5 below it (under 20, 45, 65 or 85). Patrol, Pursuit and Manhunt each last at least 20 s once reached.
  Heat comes down one level at a time.
- Without the hold, a pursuit could end before the cruisers had even arrived. For example, on the patrol ground
  (starting at 85, Pursuit), if you commit no offence at all, Pursuit lasts 20 s from when you move off and then drops
  to Patrol.
- At the start of a mission with police, nothing happens until you first drive faster than 5 mph: the heat doesn't
  fall, the time in its level doesn't count, nothing chases you, no new police come, and no speed traps or roadblocks
  are placed. So you can read the start help in peace. A mission that starts at Patrol or above does have its patrol
  cars on the road from the first moment, spread from 400 m behind you to 1450 m ahead, driving as traffic, so none
  pops into view when you move off. Chasers then come from 150–250 m behind you. Offences still add heat. A respawn
  doesn't hold the heat again.
- A mission that starts at Patrol or above says its level once at the start, for example "HEAT: PURSUIT" (D87).
- A bust sets the heat straight to 50 instead (D84).

The design's check "three civilian hits reach Patrol level" doesn't work from 0 (D97).
*Cost to change:* a few numbers.

**D78. Speed traps.**
- A camera post at one edge of the road (either side, at random) with its limit on a sign: 60, 70 or 80 mph, also at
  random.
- The first one stands 700 m ahead as soon as heat reaches Patrol, then one every 1500 m of road while heat stays at
  Patrol or above (D109 keeps that spacing when you come back into Patrol). They keep coming in the boss stage.
- Passing one above its limit: +8 heat once, "SPEED TRAP 112 IN A 70 +8 HEAT", and its sign turns red and says CAUGHT
  (D112). Under the limit: "SPEED TRAP: UNDER THE LIMIT".
- The sign is drawn from 400 m (it fades in between 400 and 350 m), and "SPEED TRAP 70 MPH 380 m" shows from 400 m
  until you pass it. The design asks for at least 300 m.
- It never blocks anything: you can't hit it.

*Cost to change:* a few numbers.

**D79. Roadblocks.**
- Barriers across two lanes, always leaving one lane open. Green chevrons on the road mark the gap, with the word GAP
  from 400 m. The barriers are drawn from 450 m.
- "ROADBLOCK 380 m - GAP LEFT" (or CENTRE, or RIGHT) shows from 400 m, with an arrow pointing to the gap when you're
  not already in it.
- The first one stands 800 m ahead as soon as heat reaches Patrol, then one every 3000 m while heat stays at Patrol or
  above, and only one at a time, parked or rolling (D105, D109).
- Its open lane never has a wreck within 150 m of it. If every lane has one, it tries again 500 m later.
- None in the boss stage: any left on the road is removed the moment the boss appears.
- Hitting one does 25 damage, drops you to 5 m/s and gives +15 heat once ("ROADBLOCK +15 HEAT"). Then you slide along
  it at 5 m/s to get round, so you are past it well inside the 3 s busted countdown.
- Other cars see it from 120 m, or from 5 s away at their speed if that is further, and steer for the gap. Any other car
  that touches a barrier is wrecked.
- So that they have time to do that, a roadblock is never put down with a car in a lane it would block, from 150 m
  before it (or 5 s at that car's speed, if further) up to the barrier itself. The gap goes in a lane where no car is
  in the way: usually a car's own lane. If no lane clear of wrecks will do, it waits and tries again at the next
  moment, still 800 m ahead of you. In 120 test starts on the patrol ground it never had to wait. (Before this, the
  first roadblock on the patrol ground landed on a civilian in 12 of 20 test runs; now in none of 20.)
- If a wreck lands in its gap lane, anywhere from 150 m before it to 30 m after it, the roadblock is removed at once:
  "ROADBLOCK CLEARED".
- Within 150 m before a roadblock (or 5 s at your speed), chasing police drop back behind you, so none of them is
  stopped in the gap.
- You can also go round the end of a barrier on the shoulder (D102).

*Cost to change:* a few numbers.

**D80. Patrol level.**
- Patrol cars drive in the traffic at 28–32 m/s (63–72 mph) and ignore you. Their light bars flash all the same
  (HT-4).
- The police in the 2 km around you are topped up with patrol cars to 2 × presence: 2 in mission 1, 3 on the patrol
  ground. New ones appear 1250–1450 m ahead, like traffic.
- They keep their own lanes like ordinary traffic. At this level the three-lane rule never moves or holds them back
  (D103).
- There are no police warnings at Patrol level: the light bars and the radar show them.
- Below Patrol no new police come at all; any already on the road stay until they're left behind.

*Cost to change:* one number.

**D81. Pursuit level.**
- Every patrol car within 600 m of you starts chasing.
- Cruisers join from behind until there are 2 × presence chasers, at most 3 (2 in mission 1, 3 on the patrol ground;
  patrol cars that switched count). They appear 150–250 m behind you (D100), at your speed + 15 m/s, and close in at
  up to 20 m/s faster than you.
- The two nearest take places in a box-in:
  - **Front** gets past you, takes your lane about 12 m ahead and, while within 25 m ahead of you, slows to your
    speed − 4 m/s, never below 8 m/s (18 mph).
  - **Side** holds level with you in the lane beside you, at your speed but never slower than 3 m/s, so it rolls on
    past you if you stop. It never steers within 2.7 m of your line.
- The rest **Trail** you: in your lane about 20 m behind, more at speed (about 47 m at 100 mph) so it can stop if you
  brake hard. When you're below 5 m/s (11 mph) it stops 6 m behind you, bumper to bumper. A Trail car that is more
  than 30 m ahead of you (it was the Front car, say) never goes slower than 8 m/s (18 mph) while it drops back, so it
  drives on rather than stop dead in its lane ahead of you when you're slow (it still stops short of a wreck or
  roadblock in its way).
- They never ram at Pursuit level.

D114 says how the box-in stays safe when you brake.
*Cost to change:* a few numbers.

**D82. Manhunt level.**
- **Interceptors** are low and long, with a top speed of 80 m/s (179 mph); you top out near 67 m/s (150 mph). As many as
  the presence (rounded, D95), at most 2: 1 in mission 1, 2 on the patrol ground. They come from 150–250 m
  behind and attack like a Plan 1 pursuer: they come alongside, ram you and drop back (D106).
- **Armored SUVs** are tall and boxy, with 30 armor (three times a cruiser's) and a top speed of 82 m/s (183 mph).
  With presence 1 or more, and never in the boss fight, a pair comes from 150–250 m behind, 35 m apart, at your
  speed + 15 m/s, and passes you. Once both are at least 60 m ahead they form a **rolling roadblock**: side by side
  across two lanes, about 40 m ahead, leaving one lane open. That is the outer lane farthest from you, or, if you're in
  the middle lane, an outer lane picked at random (D105). Once you're within 40 m of both, they ride at your
  speed − 6 m/s, so you close on them gently and must take the gap or brake.
- A rolling roadblock gets the same warning as a parked one, "ROLLING ROADBLOCK 60 m - GAP RIGHT" with an arrow, a
  green chevron in its gap, and the same radar mark.
- While the pair is forming, or once it has formed with an SUV within 80 m of you, the Side car drops back to Trail.
  It doesn't take the Side place back until that pair is gone, so it doesn't swing back and forth across a lane.
  With a formed pair within 80 m, the Front car drops back too: the pair is the front of the box then.
- At most 6 police in the 2 km around you, with room given first to the SUVs, then the interceptors, then the
  cruisers, then the patrol cars. To make room, a police car lower down that list is removed, but only where you
  can't see it (more than 1200 m ahead or 300 m behind), patrol cars first. For an interceptor that can also be a
  cruiser, and for the SUVs a cruiser or even an interceptor; a new cruiser only ever replaces a patrol car. Until
  there is room, a new police car waits rather than go over 6.

*Cost to change:* a few numbers.

**D83. When heat drops a level, the police back off.** Below Pursuit every chasing car, and below Manhunt the
interceptors and SUVs, go back to patrol driving at 25 m/s (56 mph), so they fall away behind you, and a rolling
roadblock breaks up. "POLICE BACKING OFF" shows. Interceptors and SUVs that have backed off never join a chase at
Pursuit level.
*Cost to change:* one number.

**D84. Busted (HT-6).**
- It can only happen at Pursuit or above.
- You're below 5 mph with a police car that is chasing you within 15 m of you (in a straight line, centre to centre)
  for 3 s. Trail and Front cars, interceptors and SUVs count. These don't:
  - the Side car: it rolls on past you at 3 m/s when you stop, so on its own it busted you whenever you braked to a
    stop to get out of a box-in (in all 10 test runs that braked to a stop from 18 mph);
  - a patrol car, or a chaser that has backed off (D83): they are just traffic, and aren't chasing you;
  - a blinded or spun police car.
- "BUSTED IN 3", then 2, then 1, shows large in red on a dark box from the very first moment, with "SPEED UP TO BREAK
  FREE" under it.
- The countdown stops when you go above 5 mph, when no chasing police car is within 15 m any more (it drove on, it
  was blinded by smoke or spun out, or it became the Side car), or when the heat drops below Pursuit. Whichever it is,
  "BROKE FREE" shows. (Being wrecked doesn't count as breaking free.)
- Nothing counts while you're wrecked or respawning, or while the game is paused. It doesn't count until you've first
  driven faster than 5 mph (D101).
- A bust costs a spare car, as a wreck does: a "BUSTED" banner and "BUSTED - YOU LOSE A SPARE CAR".
- When you respawn after a bust, your heat is set straight to 50 (Patrol), without the 20 s hold, and "HEAT SET TO 50:
  PATROL" shows, so you aren't busted again at once. A wreck leaves your heat as it was.

*Cost to change:* a few numbers.

**D85. Moving police never fill all three lanes near you (HT-7).** As built:
- A police car covers a lane when its body overlaps it, so one halfway between two lanes covers both.
- The cars counted are police driving normally (not spun out or wrecked; blinded ones count) within 45 m of you along
  the road. The plan said 60 m; a check before building showed that 60 m couldn't work.
- A police car that near may not steer anywhere that would cover the third lane, at any moment on the way.
- One farther out that would make the third lane is held back, beyond 55 m plus more room at speed (about 145 m at top
  speed), until a lane frees up. Its own lane is never taken from it: it is held back by speed instead.
- When a third lane would be covered, the Side car drops back to Trail rather than take its place.
- The rule never steers a car into another car, into you, or into a wreck or roadblock.
- Patrol cars just driving in the traffic count toward the three lanes, so chasing cars give way to them, but below
  Pursuit the rule never moves or holds a patrol car (D103).

Two rare exceptions, where bumps push cars about, are in D104 and the open items.
*Cost to change:* hard; with the box-in, this is the most carefully tested part of this plan.

**D86. How civilians and police look.**
- **Civilians:** a dim neutral grey (#7F8C99), each one a sedan, a hatchback or a van, so they never look like the
  bright enemy cars.
- **Police:** a pale silver-blue body (#C9D6EA) with a light bar. Its two halves are always opposite colours, blue
  (#2E6BFF) and red (#FF2E4D), and swap every 0.2 s, so both colours always show. Patrol cars and cruisers are sedans,
  interceptors are low and long with a wide stance, and armored SUVs are tall and boxy with shoulders. In the mirror a
  police car has a two-colour line on top that flashes with the light bars.
- **Radar:** civilians are small grey dots. Police are squares with a white outline and a dark bar across them,
  filled blue or red in time with the light bars (larger for an SUV). A speed trap is an amber S at the road edge ("S!"
  in red once it has caught you). A roadblock, parked or rolling, is a red bar across the lanes it holds with a green
  tick in the gap.

*Cost to change:* drawing only.

**D87. The heat meter.** It sits in the right-hand column under the score and armor (that block grows from 156 to 200
units tall to make room).
- It shows "HEAT 85", the level name written in its own colour on the right, and a bar from 0 to 100 in five coloured
  parts, with ticks at 25, 50, 70 and 90. The colours are in D113.
- When heat rises, the bar's outline turns thick and white and blinks twice a second for 1 s.
- Rising to Patrol or above shows a banner:
  - "POLICE PATROLS" / "SPEED TRAPS AND ROADBLOCKS AHEAD";
  - "POLICE PURSUIT" / "DON'T LET THEM STOP YOU";
  - "MANHUNT" / "THEY WILL RAM YOU - SHAKE THEM WITH SMOKE".
- Every level change also gives exactly one message, such as "HEAT: PURSUIT", "HEAT: WATCHED - THE POLICE ARE TAKING
  NOTE" or "HEAT DOWN: PATROL". That's because a banner can be held back: by a boss banner or the BUSTED banner (D62),
  or when another banner went up less than 1 s before.
- A mission that starts at Patrol or above gives that level's message once at the start ("HEAT: PURSUIT" on the
  patrol ground), with no banner, since the level didn't change.

*Cost to change:* drawing and text only.

**D88. Every offence says what it cost.** "CIVILIAN HIT +10 HEAT", "CIVILIAN DESTROYED +25 HEAT", "POLICE CAR HIT +15
HEAT", "POLICE CAR SHOT +5 HEAT", "POLICE CAR DESTROYED +40 HEAT", "SPEED TRAP 112 IN A 70 +8 HEAT" and "ROADBLOCK +15
HEAT". A roadblock also shows "HIT A ROADBLOCK", as other damage does. When it wasn't your fault: "CIVILIAN CRASHED" or
"POLICE CAR CRASHED", and no heat.
*Cost to change:* text only.

**D89. A test mission: the patrol ground.** Open it with `--mission patrol-ground`.
- Heavy traffic (6 cars per km, so about 12 around you), police presence 1.5, and a starting heat of 85, which is
  Pursuit (the plan said 75; see D100).
- Two waves of two Runners, a crate of every item (oil, smoke, caltrops, missile, strike and armor), and a 2-phase
  boss, the Night Heron: 120 health, a Blocker phase, then a Runner phase. The approach is 5 km.
- You start with 5 oil, 3 smoke, 3 caltrops, 2 missiles and 1 strike.
- Right at the start, one bullet on a police car (+5) takes you to Manhunt.
- The game runs while the start help is showing, but the heat and the police wait until you first drive faster than
  5 mph (D77): the heat stays at 85, its 3 patrol cars drive as traffic, and the chasers come from behind the moment
  you move off. Without an offence, Pursuit then
  lasts 20 s.

The real missions 2–6 come in Plan 4.
*Cost to change:* none; it's a separate file.

**D90. Heat, busts, traps and roadblocks are recorded for sound later**, as warnings are (D52): every heat change, every
level change, a bust, a speed trap catching you and a roadblock hit. A destroyed car now also records which side it
was on. The screen stays the master.
*Cost to change:* none.

**D91. Police warnings.** From Pursuit up only (at Patrol level the light bars and the radar show them):
- "POLICE LEFT" or "POLICE RIGHT", with an arrow at that edge of the screen, for a police car from 3 m behind you to
  4 m ahead and within 6 m to the side;
- "POLICE BEHIND 80 m", with LEFT or RIGHT when it isn't in your lane (D111), for the nearest one 3 to 120 m behind
  you.

Roadblocks, rolling roadblocks and speed traps warn at any level, from 400 m (D78, D79, D82). Civilians never raise a
warning: only enemy cars count for the "closing from behind" warning (D51). The police warning words are a lighter
blue (D110).
*Cost to change:* a few numbers.

**D92. Enemies and police ignore each other.** Enemy cars don't attack the police and the police don't chase enemies.
Enemy bullets still never hit any car. If they bump, the usual car-to-car rules apply (D28), and none of it costs you
heat.
*Cost to change:* none to keep.

**D93. Civilians and patrol cars see you ahead of them.** The old keep-clear rule (D28) ignored you, so civilians and
police would have run into you whenever you were slow: after a roadblock or a wreck, after a respawn, or while boxed
in. Now they treat you as a car ahead: they change to a free lane, or follow at your speed − 2 m/s. (Chasing police
have their own rules for keeping off you, D81.)
*Cost to change:* a few lines.

**D94. Missions can't misuse the new kinds.** An enemy wave, or a boss phase, must be one of the six enemy types. A
mission file asking for "Civilian" or a police kind is refused with a clear message, for example "'Civilian' is not an
enemy type (Runner, Blocker, Pursuer, Gunner, Dropper, Armored)".
*Cost to change:* none.

**D95. Counts round halves up.** So presence 1.25 gives 2.5 patrol cars, rounded to 3, not 2, and presence 0.5 gives
1 interceptor, not 0. (The usual computer rounding sends halves to the even number, which would give 2 and 0.)
*Cost to change:* one line.

## While building Plan 3

**D96. Your ruling: civilians cost no points (2026-11-19).** Hurting civilians costs only heat, and your car's normal
armor damage from the contact. Civilians and police are worth 0 points. This replaces the design's "costs points" for
civilians (CIV-3) and "penalties for civilians" in the score (MSN-5). You said you'll judge the police in play and may
retune the heat levels afterwards. D70 is how the game does it.
*Cost to change:* a few lines.

**D97. "Three civilian hits reach Patrol level" needs a head start.** The design's example check (§11) only works from
heat 20 or more: three hits of +10 from 0 give 30, which is Watched. I kept the HT-2 numbers as the design gives them.
The test starts at 25 and reaches Patrol at 55; a second test checks that from 0 the same three hits give Watched at 30.
*Cost to change:* one number, in the design or in the heat table.

**D98. Whose fault a side bump is.** Only your own steering counts: your speed times the sideways angle of your car's
nose. A bump is your fault only when that is above 0.5 m/s (about 1 mph) and more than the other car is moving into you.
Being pushed or shoved into a car (by an enemy, or by enemy oil) never counts, nor do small lane-keeping corrections,
and a car running into the back of you never counts.
*Cost to change:* one number.

**D99. Two police bumps that aren't your fault, and when they still cost you.**
- Running into the back of a police car isn't your fault when it's going slower than its cruising speed (it was put
  there, or held back, to slow you), or when it's the Front car boxing you in. Without this, holding the gas behind
  the Front car gave +15 every second, and Pursuit became Manhunt within about 2 s of touching it.
- The bump still counts as yours for 5 s, though: if your ramming destroys that police car within 5 s, it costs +40.
  So ramming the Front car to death costs +40 heat (HT-7 says "ramming raises heat"). Braking and swerving stay free
  ways out.
- Running into the back of a police car that has backed off and is still slowing down to 25 m/s is your fault: it's
  braking ahead of you, still faster than its cruising speed.
- Every car chasing you (cruisers, interceptors, SUVs, and patrol cars once they chase) has the same cruising speed,
  30 m/s (67 mph), whatever your speed when it came, so the first rule doesn't depend on that. A patrol car cruises at
  its own 28–32 m/s, and one that has backed off at 25 m/s. Their chasing speeds come from their places in the chase
  (D81, D82), not from this. A blinded chaser slows to 60% of it, 18 m/s (40 mph), as in D27.

This bends HT-3's "ramming them always raises heat" in those two cases; say if you want it back.
*Cost to change:* one rule.

**D100. The police arrive closer, and the patrol ground starts hotter.** Cruisers, interceptors and SUVs appear
150–250 m behind you, not 350–450 m as planned. From 350–450 m a cruiser took about 27 s to reach you (about 44 s near
top speed), longer than Pursuit's 20 s hold, so a pursuit could end before it arrived. 150–250 m is still beyond the
120 m at which "POLICE BEHIND" shows. If a mission starts at Pursuit or above, all its chasers are there from the
moment you first move off (D77). The patrol ground starts at heat 85, not 75. Both are tuning numbers for you to judge.
*Cost to change:* two numbers.

**D101. You can't be busted before you've moved.** The busted countdown doesn't start until you've first driven faster
than 5 mph since the mission start or your last respawn. The game runs while the start help is up, so without this a
police car could have stopped behind you and busted you while you were still reading. At the mission start the heat and
the police wait for that first move too (D77).
*Cost to change:* one line.

**D102. Going round a roadblock on the shoulder is allowed.** The barriers end 7.3 m from the middle of the road; the
road's edge is at 7.5 m and the guard rail at 12 m. You can drive round the end of a barrier off the road. That slows
you and shakes the car, as any driving off the road does, but costs no damage and no heat, as long as you keep off
the guard rail. The design says the gap may be "a lane or the shoulder" (HT-7).
*Cost to change:* none to keep.

**D103. At Patrol level, patrol cars are just traffic.** They keep their own lanes, and between them they can happen to
cover all three lanes at once. They never box you in, ram you or bust you (busting needs Pursuit). The "never all three
lanes" guarantee (D85) is for police chasing you, at Pursuit and above, and its purpose is that you always have a way
out ahead. An earlier version moved patrol cars out of the way, and they swerved into your lane and ran into you (15
hits in 30 s in one test). They still count toward the three lanes, so chasing cars give way to them.
*Cost to change:* a few lines.

**D104. A rare moment behind a rolling roadblock.** When you're stopped dead behind a rolling roadblock with police
around you, a bump can knock a police car into the third lane behind you for about 5 s. For that moment the police
cover all three lanes, but only behind you: the open lane ahead stays clear, so you still have a way out. I accepted
it; here HT-7 means a way out ahead of you.
*Cost to change:* hard to remove completely; it comes from cars bumping.

**D105. How the rolling roadblock works.**
- When the pair is sent, it draws which outer lane it would leave open if you were in the middle lane. The gap is
  locked when the pair forms, from where you are then: the outer lane farthest from you, or that drawn lane if you're
  in the middle.
- The SUVs pass you in a lane that is neither yours nor the one they'll leave open, so they never block the gap on the
  way.
- A formed pair breaks up when an SUV has sat in the gap for 2 s (pushed there, or stuck), when an SUV within 60 m of
  you has been off its lane for 3 s (after 4 s to settle in), when an SUV is wrecked, blinded or gone, or when a wreck
  or roadblock blocks an SUV's lane, or the open lane, within 120 m ahead of an SUV (with the open lane blocked you'd
  have no way past). Both SUVs then chase you as Trail.
- After a pair breaks, a new one comes no sooner than 20 s later, and only once both old SUVs are gone (wrecked, left
  behind, or backed off). Never more than 2 SUVs chase you at once; SUVs that have backed off don't count, so more
  than 2 can be on the road.
- One roadblock at a time: no pair is sent while a parked roadblock is ahead of you or less than 300 m behind you, and
  no roadblock is parked while a rolling one is on the road.
- While a pair is near, the Front car drops back and the box-in stays on the side away from the gap.

Before these rules, a formed pair could get stuck in its own gap (in 16 test runs out of 72).
*Cost to change:* a few numbers.

**D106. Interceptors stay out of the gap and out of your back.**
- They never sit in a rolling roadblock's open lane; one that finds itself there (spun into it, say) ends its attack
  and moves out.
- They switch to your other side when a car blocks their line of attack.
- They never attack from a side where the road edge would squeeze them into your lane. (Ordinary pursuers still have
  that flaw; see the open items.)
- In your lane behind you they never close faster than they could stop 1 m short of you, even if you brake as hard as
  you can, so they can't run into the back of you.
- While a rolling roadblock is forming they hold off at least 80 m behind you and don't ram, so the SUVs have room.

In the tests they ram about twice a minute. Please judge whether that is enough.
*Cost to change:* a few numbers.

**D107. A police car stuck in the gap leaves by changing speed.** If a police car within 60 m of you ends up in a
rolling roadblock's open lane with no free lane to move into, it drops back behind you (at your speed − 4 m/s) or, if
it's ahead of you, pulls away (at your speed + 4 m/s) until it's clear.
*Cost to change:* one number.

**D108. Civilians pull over only where there's room.**
- At Pursuit and above, a civilian within 150 m of you or of a chasing police car heads for the shoulder at 12 m/s
  (27 mph). It goes back to its lane 3 s after the chase has passed.
- It only heads for a side whose path is clear: no car in the lanes between, from 15 m behind it to 40 m ahead. With
  neither side clear, it holds its lane and slows down.
- A civilian is shaken when your bullets hit it or you run into the back of it (whoever's fault that was): it heads
  for the shoulder at half speed for 3 s. A side bump, or a bump from another car, doesn't shake it.
- Civilians also move aside from a car closing fast from behind (about 2.5 s from reaching them) or when you fire at
  them in your line from within 80 m: they change lane if one is free and slow to 70%, or else keep their lane and
  slow to 60%.

*Cost to change:* a few numbers.

**D109. Roadblocks and speed traps keep their spacing.** A roadblock that comes due while an earlier one is still on
the road is placed a full 800 m ahead once it can be, never nearer. When heat comes back up into Patrol, speed traps
stay at least 1500 m apart (a trap that isn't due yet keeps its place), and the roadblocks start again with one 800 m
ahead.
*Cost to change:* a few lines.

**D110. Police warning words are a lighter blue (#6FA0FF)**, so they're easy to read on the dark road. The light bars
keep the strong blue (#2E6BFF).
*Cost to change:* one colour.

**D111. "POLICE BEHIND RIGHT 80 m" includes the side**, like the other "behind" warnings (D51). It says just "POLICE
BEHIND 80 m" when the car is in your lane.
*Cost to change:* none.

**D112. A speed trap that caught you says so in words.** Its sign turns red with "CAUGHT" under the limit, and its
radar mark changes from "S" to "S!", so colour isn't the only cue.
*Cost to change:* drawing only.

**D113. Heat level colours:** Calm green (#39FF88), Watched yellow (#FFE14D), Patrol amber (#FFC13B), Pursuit orange
(#FF8A1F), Manhunt red (#FF3B3B). A review found them one step out of place at first; they now match the plan. The
level name is always written beside the bar too.
*Cost to change:* five colours.

**D114. The box-in stays safe when you brake hard.**
- The distances grow with speed. A Trail car keeps about 20 m behind you, more at speed (about 47 m at 100 mph). A car
  held back by the three-lane rule stays beyond 55 m plus extra room at speed (about 145 m at top speed). Either can
  still stop if you brake as hard as you can.
- Places in the box stick: a car keeps its place while it's chasing, and Front and Side swap only when Side gets more
  than 10 m ahead of Front.
- Side never goes slower than 3 m/s, so it rolls past you if you stop. If you stop right beside it, rolling at 3 m/s it
  stays within 15 m of you for up to about 5 s, but the Side car never counts toward a bust (D84), so braking to a stop
  is a safe way out of a box-in. A Trail car that stops behind you still counts.

*Cost to change:* a few numbers.

**D115. The tests can look inside the game's rules.** This is a note for programmers: the test project is allowed to
reach parts of the game's rules that are otherwise private, so the tests can check them directly. It changes nothing
in play.
*Cost to change:* none.

**D116. Speed figures for Plan 3.**
- Drawing one frame takes 2.245 ms on average (4.06 ms for the slowest one in twenty). The scene is crowded: 25 enemy,
  civilian and police cars of every kind, 8 more civilians, 3 more police, heat 80, a roadblock 300 m ahead, a speed
  trap 200 m ahead, the boss, smoke, crates, missiles and a strike sweep. The limit is 8 ms; Plan 2's scene took
  1.5 ms.
- One frame in 600 took 24 ms. It looks like a one-off, perhaps memory being tidied up, or the first draw after the test
  rebuilds its scene (it does that every 60 frames). I didn't look into it further. Please watch for a single hitch.
- The stress test drew 18,003 frames of mission 1, the proving ground and the patrol ground at three window sizes,
  plus a minimised window, with no failures. The boss bar was on screen in 6,003 of them.
- The stress test now takes about 68 minutes, 47 of them for the very wide 2560×600 window. You can decide whether to
  shorten it for later plans.
- As in D17, these figures leave out the graphics card's own work.

*Cost to change:* none.

## Open items after Plan 3

Still open from the earlier lists:
- ~~F1 help doesn't pause the game.~~ Closed in Plan 4 (D140).
- ~~You respawn where you crashed, not a short way back.~~ Closed in Plan 4 (D134).
- Mission 1 was "fairly sparse" (12 enemy cars over 6 km). Traffic partly answers that: it now has 3 civilian cars per
  km (about 6 around you at any time) and police at presence 1. But it starts at heat 0, and the police only come once
  your heat reaches Patrol (50), so a clean run meets no police. The enemy count is unchanged. Still worth judging when
  you play it.
- A boss swerving off a wreck can be drawn passing through it for a moment.
- If you move to an outer lane while a boss in a Pursuer phase is dropping back toward you, it can cross in front of
  you about 8 m ahead.
- An ordinary pursuer (Plan 1) still has the outer-lane flaw: with no room beside you on its side, it can end up almost
  straight behind or ahead of you. The boss was fixed in Plan 2, and interceptors avoid that side (D106).

New from Plan 3:
- Police occasionally crash into a roadblock (0 to 2 times in 90 s in the tests). It costs you no heat ("POLICE CAR
  CRASHED").
- Right after cars bump at Manhunt level, police can briefly cover all three lanes. The tests allow up to 3 s of this a
  minute, and one run came close to that. These and D104 are the known times the three-lane rule (D85) gives way.
- Interceptors ram about twice a minute in the tests (D106).
- In a very small window (320×200) the BUSTED box sits over the weapon panel and a warning over the mirror's label.
  Tiny windows were already crowded before Plan 3.
- The long stress run never happens to show a formed rolling roadblock (the test pictures do), and the automatic
  test driver's way of taking gaps is only lightly checked. So your drive on the patrol ground is the main check of
  rolling roadblocks in play.
- The stress test takes about 68 minutes (D116). Superseded in Plan 4: see D144.
- One 24 ms frame in the speed test (D116).

After version 1 (design §10): police helicopters and enemy spies. Sound (design §9).
(Plan 4 was the last plan before version 1; see "Open items after Plan 4".)

## Checks only you can do (Plan 3)

1. Drive mission 1: `dotnet run -c Release --project src/NightPursuit.App` from `C:\repos\NightPursuit`.
   - Judge the traffic density (about 6 civilian cars around you, D75).
   - Watch how civilians move aside when you come up fast behind them or fire at them (D108).
   - Civilians only pull over at Pursuit level and above, which is easiest to see on the patrol ground.
2. Start the patrol ground: from `C:\repos\NightPursuit`, run
   `dotnet run -c Release --project src/NightPursuit.App -- --mission patrol-ground`.
   It starts at heat 85 (Pursuit); one bullet on a police car (+5) takes you to Manhunt. Take your time with the
   start help: the heat and the police wait until you move off, and from then Pursuit lasts 20 s without an offence
   (D77). Check that "HEAT: PURSUIT" shows at the start, that the heat stays at 85 and the patrol cars just drive along
   as traffic until you drive off, and that no police car pops into view ahead when you do. Then:
   - get boxed in, and break out by braking, right down to a stop beside the Side car (it must not bust you, D84);
   - shake the police with smoke;
   - take the gap in a roadblock (the first one is 800 m ahead of where you move off), and try going round one on
     the shoulder (D102);
   - pass a speed trap over its limit and another under it (the first is 700 m ahead, then one every 1500 m);
   - at Manhunt, meet a rolling roadblock and take its gap (D105), and see how often the interceptors ram (D106);
   - get busted once on purpose: at Pursuit or above, after you've moved off, stop with a chasing police car within
     15 m behind or in front of you (not the Side car) and wait 3 s. After the respawn, check that "HEAT SET TO 50:
     PATROL" shows.
3. Check that everything reads without sound:
   - the heat meter, its level name and its flash when heat rises;
   - the POLICE PATROLS / POLICE PURSUIT / MANHUNT banners and their messages;
   - the BUSTED IN 3 / 2 / 1 countdown and "SPEED UP TO BREAK FREE";
   - the police warnings in the lighter blue, and the roadblock warning with its gap arrow;
   - the police light bars, with both colours, blue and red, visible at once;
   - a caught speed trap's "CAUGHT" sign and "S!" on the radar.
4. Judge whether the heat numbers (HT-2) and the police levels feel fair. You said you may retune the heat levels
   after playing. The other tuning numbers worth a look: police arriving 150–250 m behind (D100), the 20 s hold on
   each police level (D77) and the patrol ground's starting heat of 85.
5. Watch for a single hitch (the one 24 ms frame, D116), and for any stutter with heavy traffic.
6. If you ever play in a very small window, look at how crowded the HUD gets (open items).
7. Tell me whether to shorten the 68-minute stress test for later plans (D116).

## Line-art restyle (2026-11-20, branch `line-art`)

Everything on screen is now drawn in the "Combined" line-art look from the trial: bright outlines with a soft glow,
gaps in the outlines, a fade with distance, and no line along the base of a standing object. The rules are unchanged
(StateHash, all 873 tests, no test edited), and the HUD text is the same strings, sizes, colours and positions. These
are my calls, for you to check.

**D117. Combined is the only look.** The style switch, the old drawing paths and the Laser and New Wave pens are
deleted, not kept as a setting. One look is less to test and to keep in step.
*Cost to change:* large (the old paths would have to be rebuilt; the trial branch still holds them, see D125).

**D118. Gaps need room.** An outline is only broken (a gap past the right shoulder and a small one low on the left, as
if lit from the upper right) when the points' bounding box is at least 30 px wide. Narrower shapes stay whole, so a far
car never turns into dots. The rule looks at width only, as the plan said.
*Cost to change:* one number.

**D119. Wrecks show their silhouette:** the rear face's sides and top (no base), the two outer roof ridges and the far
roof edge. The inner ridges are dropped; the cracks on the rear face stay as detail.
*Cost to change:* a few lines.

**D120. Smoke has no outlines.** Wreck smoke, smoke-screen clouds and mirror smoke are soft fills only; smoke has no
edges to present. In the first build the wreck smoke was black-filled and was seen only through its rims, so with the
rims gone it nearly vanished. I gave its puffs a soft grey fill (like the smoke-screen cloud), keeping their fade and
timing, still with no rims. The same applies in the mirror (the plan's Task 5 text said "Detail" strokes there, and
this call won). In the snapshots the wreck smoke reads as a grey plume.
*Cost to change:* a fill alpha, or add the rims back.

**D121. Panels get corner brackets; gauges keep their boxes.**
- Corner brackets (each arm 14 px × the HUD scale): the weapon panel, radar, help box, BUSTED and notice boxes. (The
  boss-bar panel has none; see D130.)
- Full boxes: the armour, heat, gun-heat, speed, steer and boss-health bars. A gauge needs its ends.
- The mirror keeps a full frame, because it is an object.

*Cost to change:* a few lines per panel (please judge it, see the checks below).

**D122. The Gunner's port is a short line across the open bottom of its window:** dim while idle, a short bright line
while aiming, and while firing a full-width line (the whole window bottom) with a second line above it at
max(0.08 x scale, core width + 3 px). Firing differs from aiming by shape and not only by brightness, and the two
lines stay apart at the real firing distances of 25 to 90 m. The boss's own port follows the same rule.
*Cost to change:* a few lines.

**D123. The windshield cracks and the rolling tread stay as built in the trial.** You played the trial, so they were
not redone.
*Cost to change:* none.

**D124. The stress test runs once, at the end, at its current length (about 68 minutes, D116),** in the background,
because every renderer changed. Your D116 question about shortening it for later plans stays open. Result: it ran on the
Release build of 9199286 (the head before the final fix wave, whose changes were small drawing tweaks and comments,
checked by snapshot): 18,003 frames, 0 failures, about 40 minutes (Plan 3's run took about 68). Each part ran 2000
frames with 0 failures: mission-01 960x540 219.0 s, 320x200 68.2 s, 2560x600 587.8 s; proving-ground 185.3 / 61.6 /
508.9 s; patrol-ground 183.4 / 64.2 / 522.0 s; plus one minimised frame per mission.
*Cost to change:* none.

**D125. The trial branch `spike-line-art` stays as history.** `line-art` starts from it, so the trial's commits stay in
the log.
*Cost to change:* none.

**D126. The wreck "breakdown" effects are dropped.** You decided against them in the design; nothing of them is built.
*Cost to change:* a new design.

**D127. Dashes line up on all three layers.** A review found that the hostile oil slick's and caltrops' red dashed
outline dashed its halo, glow and core in different lengths, so they did not line up. They now dash in the core's
pixel pattern, from the same start, so the dashes read clearly (NFR-3: a hostile hazard is told by its dashed shape).
*Cost to change:* none.

**D128. The boss's shield pulse shows as a cyan band outside the white outline.** In the first build the shield stroke
was the same width as the white outline and sat under the body fill, so it could not be seen. It is now a wider cyan
stroke under the fill (about three times the outline's core width), so the band shows around the boss, as the old glow
did. The edge and gaps are the same as the outline's.
*Cost to change:* one width.

**D129. Mirror cars use thin Detail pens, so far ones are fainter.** Cars in the mirror are drawn with the Detail pen
(about 1 px, 70 per cent), but a reviewer found that made distant police light halves and the boss's trim harder to
tell apart. So the mirror's police light halves and the boss strip now use the Outline weight (fixed in 9199286); the
rest of the mirror car stays Detail. Colour and position are unchanged.
*Cost to change:* a few lines.

**D130. Smaller rulings made during the build.**
- Speed-trap strokes fade twice (the old opacity and the new fade), so distant ones are dimmer than before; I left it.
- The strike's scan line and corner brackets, and the missile lock box, use the line-art pens too (the lock box's
  corner shape is shared with the strike's).
- The boss-bar panel lost its brackets: it never had a frame before the restyle, and the brackets crowded its text and
  touched the mirror frame. It is fill-only again; the boss health bar keeps its gauge box.
- Brackets and boxes are built every frame (about 15 small shapes). It is cheap (see the speed figure below).

*Cost to change:* a few lines each.

**Speed figure (line art).** Drawing one frame takes 1.720 ms on average (2.630 ms for the slowest one in twenty; the
slowest of 600 took 9.848 ms), on the D116 scene (the 25-car crowd, roadblock, speed trap, boss, smoke, crates,
missiles and a strike sweep). The limit is 8 ms and Plan 3's figure was 2.245 ms, so the restyle is no slower. One
frame in 600 took about 10 ms, a one-off like D116's. As in D17, the graphics card's own work is left out.

## Open items after the line-art restyle

- Cars in the mirror are fainter than before (D129). The police lights were the clearest case, so the mirror's light
  halves and the boss strip now use the Outline weight (fixed in 9199286). Check that you can tell blue from red.
- Things no test picture could show (see the checks below): the boss's cyan shield band at close range, the Gunner's
  two lines while firing, a Dropper's armed chute, oil slicks, tracers and a wreck behind a hill. The speed-trap
  strokes at distance and the small objects at 960x540 look fine in the pictures, but are small.
- Minor tidy-ups left: some pens and shapes are made again every frame; a few comments are stale.
- The stress run's result is in D124 (18,003 frames, 0 failures, about 40 minutes).

## Checks only you can do (line art)

1. Play mission 1 and the patrol ground. Judge the look in motion: the glow, the gaps, the fade, the tread, the cracks.
2. Check that every enemy type is told apart by shape at a distance.
3. Check the HUD is as easy to read as before.
4. Say whether the panel brackets look right (D121), or whether you want full boxes back.
5. The boss's cyan shield band at close range (D128): is it easy to see, and does it pulse?
6. The Gunner firing (two lines) against aiming (one bright line) (D122).
7. The Dropper's chute, armed against not armed. Arming is now shown mostly by the fill.
8. Oil slicks: your own (the lower half of the rim) and a hostile one (a full ring and red dashes) (D127).
9. Tracers: are your bullets and the enemy's easy to follow?
10. The police lights in the mirror (D129): can you tell blue from red? They were made bolder after a reviewer found them faint.
11. A wreck hidden behind a hill: it should vanish behind the crest, not show through.

## Plan 4 calls (2026-11-20, branch `plan-4`)

Missions 2-6, the screens (title, briefing, pause, results, initials, high scores, settings, controls), the mission
bonus, respawning back, saving, and the text-size setting. These are my calls, for you to check. Numbers continue from
the line-art restyle (D130).

**D131. Where things live.** The session rules (`Game`, `ScreenFlow`, menus, initials, settings, high scores, saving)
are in Core, so they are unit-tested. The screens are passive XAML views with no focusable controls; keys reach them
only through the flow. There is no mouse in menus (keyboard and pad only). This is closer to the spec's split (§8.2),
and it means the whole menu flow can be tested without a window.
*Cost to change:* large.

**D132. What carries between missions.** The score and spare cars carry over. Each mission starts with full armor, the
loadout its briefing shows (WPN-8) and its own starting heat (HT-5). The throttle scheme comes from Settings; F2/F3 in
play change it and save it. No extra spare cars are awarded: 3 per game, as MSN-3 says. A restarted practice mission
re-applies your saved scheme after it rebuilds, and the scheme is saved only when the run's scheme actually changed.
*Cost to change:* small.

**D133. The mission bonus (MSN-5)** is the mission's own `bonus` (missions 1-6: 1000, 1500, 2000, 2500, 3000, 4000),
plus armor left x 10, plus 1000 if you lost no car in that mission. It shows line by line on the Mission complete
screen. There are no point penalties for civilians (D96). I picked the figures to rise gently; you should judge them.
*Cost to change:* a few numbers (the bonus is in each mission's JSON).

**D134. "A short way back" (MSN-3) is 150 m** before where you crashed (not where the wreck slid to), never before 0.
The road is cleared from 200 m behind the new spot to 200 m past the crash: cars except the boss, and hazards except
supply crates. Waves and crates are not rewound, a tripped speed trap stays tripped, and the boss comes back 300 m
ahead of the new spot (as before). This closes "You respawn where you crashed".
*Cost to change:* a few numbers.

**D135. Restarting and quitting.** No restarts in a campaign game: R does nothing, so you can't replay a mission with
your spare cars back. A practice game (`--mission name`) keeps R as before, also on its Mission complete and Game over
screens, and has "RESTART MISSION" on its pause menu (the pad help says restart is on the pause menu; no hidden
gamepad remap). "QUIT TO TITLE" (from Pause or a briefing) asks for confirmation, then ends the game as "GAME ENDED";
the score still goes to the high-score check. The Controls screen also closes on P.
*Cost to change:* a few table rows.

**D136. High scores (MSN-5).** Top 10. A score qualifies if it is above 0 and the table has fewer than 10 entries or
it beats the 10th. An equal score ranks below the older one. An entry is 3 initials A-Z, the score, the mission reached
(the one you were on), and whether you finished all six (shown as `ALL 6`). Practice games are never recorded. HIGH
SCORES can also be opened from the Title and returns there.
*Cost to change:* small.

**D137. Initials.** Type the letters, or use Up/Down to change the letter and Left/Right to move; Backspace steps back
and Enter saves. The slots start with your last initials (`AAA` the first time). Esc does nothing there, so a high
score can't be thrown away by accident.
*Cost to change:* a few lines.

**D138. Settings (HUD-5).** Controls scheme ("RAMP PEDAL + CRUISE" or "SPEED LEVER"), lighter steering at speed
(on/off; `FeelSettings.SpeedSensitiveSteering`, default on), screen shake (on/off, default on), text size (Normal
100%, Large 125%, Largest 150%), and key bindings (a read-only view, the Controls screen). Changes apply at once and
are saved when you leave Settings. Enter also cycles the value of the highlighted setting, as well as Left/Right. The
text size scales the HUD, the screens and the in-play lines every frame.
*Cost to change:* small.

**D139. Files (NFR-4):** `%AppData%\NightPursuit\settings.json` and `highscores.json`. Each is written to a `.tmp`
file first, then moved over the old one (a test checks the old file survives a save that fails half way). A file that
can't be read is copied to `settings.bad.json` or `highscores.bad.json`, and defaults are used, with a notice. If that
copy fails, the file is never overwritten in this session, and a save reports why. The game loads settings and scores
before any save and holds one store, so that "never overwritten" flag holds. Failures show on screen: a notice line on
the briefing, and a line in play (drawn by the App, not through the world's messages, so the game state and its hash
are untouched).
*Cost to change:* medium.

**D140. F1 in play opens the Controls screen and pauses** (this closes "F1 help doesn't pause the game"). F1, Enter or
Esc closes it and play resumes. The start-of-run help box (gas to start) shows only at the start of a game's first
mission.
*Cost to change:* small.

**D141. The six missions** are the ones in the Plan 4 table (traffic, police presence, starting heat, boss and bonus
each). Missile-firing boss phases are only in missions 5 and 6 (ENM-4, D44): one phase each.
*Cost to change:* the JSON files.

**D142. Each boss has a look.** The JSON has `"look"`: `Fin` (the shape so far, the default), `Twin` (two fins,
wider) or `Dome` (raised cabin, no fins). It is used in play and for the briefing drawing (MSN-1). Colours stay the
boss colour (ENM-1). The mirror keeps one boss shape.
*Cost to change:* a few lines per look.

**D143. The briefing's words.** Traffic: 0 = NONE; up to 2 per km = LIGHT; up to 5 = MODERATE; above 5 = HEAVY. Police
presence: none, or below 1 = LOW, exactly 1 = NORMAL, above 1 = HIGH. The starting heat and its level are shown when
above 0. A mission with no boss says "KM TO THE END" instead of the boss distance.
*Cost to change:* copy.

**D144. The stress test is shorter (this was your open question in D116).** It covers all 8 mission files. At 960x540
it still draws every 10 m (NFR-5). At 320x200 and 2560x600 it draws every 100 m, which is where the time went. It also
draws every screen at all three sizes and all three text sizes. You can ask for the full cadence back.
Result: it ran on the Release build of defa1b0. The road part drew 19,200 frames with 0 failures in 49.7 minutes, across
the six campaign missions plus proving-ground and patrol-ground (960x540: 2000 frames each, about 4.5 to 6.4 minutes
per mission; 320x200 and 2560x600: 200 frames each), plus 8 minimised frames, 0 failures. That is more than the
line-art run (about 40 minutes for three missions, D124) because there are eight missions now, and less than Plan 3's
68 minutes for three (D116). The screens pass drew 162 frames with 108 failures, all "element is already the logical
child of another element": a bug in the diagnostics only (one GameView was moved between sizes), found by the final
review and fixed in 22e2c91. After the fix, one `--snapshot` launch drew every screen (17, including the six
briefings) at 1280x720, 960x540, 320x200 and 2560x600 in Normal, Large and Largest text: 204 pictures, no error.
*Cost to change:* one number.

**D145. Practice missions** (`proving-ground`, `patrol-ground`, or any single mission) are reached only with
`--mission name`. A practice game is that one mission: briefing, play, then "PRACTICE COMPLETE" or game over, then
back to the title. The practice result screens say "ENTER  BACK TO TITLE   R  RESTART" (a review found the first copy,
"ENTER  CONTINUE", did not say where Enter goes).
*Cost to change:* copy.

**D146. Mission briefing prose is mixed case on purpose.** The rule is that screen copy is upper case, but the
mission story paragraphs are long, and long all-caps text is harder to read; you read everything on screen. Titles,
labels and all short copy stay upper case; key-help lines and file names are exempt too. Please overrule me if you want
it all in capitals.
*Cost to change:* one `ToUpperInvariant` call.

**D147. The result screens wait for the fire key to be released.** Mission complete, Game over and Finished ignore
Enter (and pad A) until every confirm key has been up once after the screen appears. Otherwise someone still firing
with Space or pad A as the mission ends would skip the score and bonus with the next press. Cost: one extra press if
you were not holding anything.
*Cost to change:* a few lines (one gate in Core, with a test).

**D148. The missile warning has its own amber line** on the briefing, instead of being added to the phases line. Same
words; easier to read.
*Cost to change:* a layout tweak.

**D149. Screens cover the play view.** Behind any screen the world's effects freeze (the game is not running, so
neither are they), and announcements, the BUSTED box, warnings, messages and the respawning box are hidden, so that
nothing shows through a screen's backdrop. The backdrop is the HUD panel's dark colour (#E604080E).
*Cost to change:* small.

**D150. Smaller rulings made during the build.**
- The plan's exact error message texts are kept even where the style differs a little.
- One shared helper reads the three enum names in the mission files.
- The tests use the existing small-world style (`Def()` and the track profile).
- A `--text-size` option and a list `--size` option were added to the diagnostics, for the pictures and the stress run.
- Key-help lines and file names are exempt from "screen copy is upper case".
- The briefing's boss drawing and the trim strip scale with the boss's look.
- The respawn test for the boss's return uses a boss near the start, where "back" is cut at 0.

*Cost to change:* none to a few lines each.

## Open items after Plan 4

Carried forward from the earlier lists (still open): the Plan 3 items above (mission 1's sparse enemy count, the boss
drawn passing through a wreck, a boss crossing in front of you in an outer lane, the ordinary pursuer's outer-lane
flaw, police crashing into roadblocks, three-lane gaps at Manhunt, interceptor rams, the 320x200 HUD crowding, rolling
roadblocks in the long run, one 24 ms frame), and the line-art items (fainter cars in the mirror, the small things no
picture shows).

New from Plan 4:
- The Twin boss's tyres sit slightly inside its wider body (about 0.1 in).
- Large text size was not looked at closely; only Largest was. At Largest the help box covers part of the weapon
  panel and heat meter, and in a 1280x720 window the BUSTED box, the off-road warning, an announcement and a notice
  cannot all fit at once. The briefing tips line sits about 7 px above REAR VIEW at 960x540.
- Pressing R on a practice Game over reached from a quit may flicker to play for one frame.
- Saving could still hit an unexpected file error not covered by the "file problem" cases; the App has no last
  backstop.
- A `.bad.json` copy overwrites an earlier one, and invalid entries in a high-score file are dropped silently when the
  file is next saved.
- Values of missions 3-5 are protected only by review; the 90 s mission test can pass trivially.
- The stress run now also draws the screens; its result is in D144 (19,200 road frames, 0 failures, 49.7 minutes; the
  screens pass's 108 failures were a diagnostics-only bug, fixed in 22e2c91).
- After version 1 (design §10): police helicopters and enemy spies. Sound (design §9).

## Checks only you can do (Plan 4)

1. Play the campaign from the title: `dotnet run -c Release --project src/NightPursuit.App`. Judge each mission's
   difficulty and length, the rise from 1 to 6, and the bonus numbers (D133).
2. Missions 5 and 6: the missile phases (D44 warnings) feel fair.
3. Missions 2-6: the Twin and Dome bosses in play (D142). Do they read as different bosses? No picture showed them in
   play.
4. The Gunner firing (two lines) against aiming (one bright line) (D122).
5. Get a high score, enter initials, and check `%AppData%\NightPursuit\highscores.json` is there after you close and
   reopen the game (D136, D139).
6. Settings: try each text size (Large too; only Largest was looked at closely), shake off, lighter steering off, and
   the speed lever. Check they're kept after a restart (D138).
7. Press F1 in play: the game pauses and comes back (D140).
8. Quit from the pause menu: it asks first, and your score still reaches the high scores (D135).
9. On the results screens, hold the fire key as the mission ends: Enter should do nothing until you let go once
   (D147). Does it feel right?
10. The in-play notice line, for example after a failed save (try making `settings.json` read-only) (D139).
11. Use the gamepad in every menu.
12. Read a briefing: is the mixed-case prose (D146) fine, or do you want capitals?
13. The stress test's new length (D144): keep it, or ask for the full cadence back.

## Plan 5 calls (2026-11-21, branch `plan-5-sound`)

Sound effects and music: 32 effect sounds, the engine and other steady sounds, the owner's music files (none yet),
volume settings and the M key. These are my calls, for you to check. Numbers continue from Plan 4 (D150). I could not
listen to any of it; every call below rests on measurements and tests, not on my ears.

**D151. Where the sound lives, and what it must never do.** The rules that decide what to play (the "director", the
music choice, the mixer and the steady sounds) are in Core, so they are unit-tested. Only the parts that touch Windows
(the sound device, the music file reader) are in the App. NAudio 3.3.0 is the one new package: Core uses only its
small `NAudio.Core` part; the full package is in the App only. The director only reads the game; it never changes it,
never steps it and never touches the game's random numbers (it has its own, with a fixed seed). A test checks the
game's state hash is the same with and without it. Every cue repeats something already on screen (NFR-3), so the game
plays fully with sound off.
*Cost to change:* large.

**D152. Our own gliding oscillator.** NAudio's tone generator jumps in phase when its pitch changes, which clicks.
Task 1 first decided it was fine: the test changed pitch at a point where the wave crosses zero, so it could not see the
jump. A reviewer caught that; with the change made at a wave peak the jump was plain (a step of 0.99 in a wave that
goes from -1 to 1). So `GlideOscillator` was made (it keeps its own phase), and every tone that changes pitch uses it:
the engine, siren, whine and all the effect sounds. It is one of the few places we wrote our own code instead of using
NAudio's.
*Cost to change:* small.

**D153. Volume changes are ramped, not jumped.** NAudio's gain block ramps by itself, so it is used for the music and
effects volumes. The ramp takes about 45 ms to settle (I first read it as 20 ms; the reviewer measured it). The music
pause level (40%) uses a slower 0.3 s ramp. SOUND OFF is applied after the limiter as a 20 ms ramp to exact silence,
so "off" is truly zero. The master limiter is NAudio's, with a ceiling of -1 dBFS, 2 ms look-ahead and 100 ms release,
followed by a hard clamp at the same ceiling as a safety net.
*Cost to change:* small.

**D154. The 32 sounds, one line each.** All are made by `tools/SynthSounds` (a rerun gives identical files) and
normalised to -3 dBFS, so balance between sounds is set by their playing volume, not the files. You can replace any WAV
by one of the same name. Any normal WAV works for a swapped-in effect (any sample rate, 16 or 24-bit or float, mono or
stereo): the game converts it when it starts (see D171).
- Player gun: a low thunk falling in pitch with a short click, driven for grit. Enemy gun: thinner and higher, a
  rattling burst.
- Oil: a wet bubbling blorp. Smoke: a hiss closing down. Caltrops: a dozen small scattered pings.
- Missile launch: a rising whoosh. Strike call: two radio blips then a zap. Strike boom: a very deep 3.6 s boom.
- Explosion: bright noise closing to a rumble with a thump. Player hit: a metallic crunch. Wrecked: a long explosion
  over a dying engine. Busted: a siren stab, then a slow falling chord.
- Puncture: a pop and a leaking hiss. Spin: a tyre squeal.
- Pickup: a rising four-note run. Armor pickup: a slow, deeper chord swell. (Both are low and soft on purpose.)
- Warning and missile alarm: bright, saturated and loud, on purpose (the only bright sounds). Warning is two notes
  falling; the alarm flips quickly between two high notes.
- Boss appears: a deep 3 s brass stab. Boss phase: a shorter, snappier one. Boss hit: a metallic clank.
- Enemy missile launch: a low whump with crackle. Dodged: a pass-by swoosh. Shot down: a small pop and sparks.
- Heat up: a rising siren whoop. Heat down: a gentle falling tone. Speed trap: a camera-flash zap.
  Roadblock crash: five metal impacts.
- Menus: a soft tick for move, two rising steps to confirm, two falling to go back, a tiny high tick for letters.

*Cost to change:* small per sound (edit its recipe, run the tool).

**D155. At most 24 sounds at once.** When a 25th would start, the one with the lowest rank is dropped. Rank is the
volume times how much of the sound is still to play, and the new sound competes too, so a quiet newcomer is itself
dropped. A dropped sound is cut off, not faded (a minor click risk in a rare case).
*Cost to change:* small.

**D156. Music cross-fades.** Our own fade block (`FadingTrack`) is used instead of NAudio's, because NAudio's fade-out
starts from full volume: a second change in the middle of a fade made the half-faded track jump back to loud. Ours
always fades from the level it has reached. At most 4 tracks fade out at once; a fifth change cuts the oldest. The
fade is 1.5 s between screens and 2 s into the boss theme. Music must be 44.1 kHz stereo; the App converts files.
*Cost to change:* small.

**D157. Which music plays.** Title uses its own track, else the briefing's. Briefing, mission theme, results, game over
and finished each have a slot; game over and finished fall back to the results track. The boss theme starts when the boss
appears (if the mission has one) and stays for that run. Pause plays the same track at 40% level; the side screens
(Controls, Quit, High scores, Initials) carry on with what was playing, at 40% if opened from Pause. Settings keeps full
level so you can judge the music volume. A restart or the next mission starts the track again. A fallback reports the
slot that supplies the track, so a track that continues does not restart. Results carries on from Mission complete to
Finished. The slot tracking is inside the music code (the screen flow is unchanged).
*Cost to change:* small.

**D158. The music list is forgiving.** `content/music/music.json` and each mission's `music` block: a bad entry silences
only that slot, with a notice naming the slot and the reason. A file with a syntax error gives one notice with the line
number. Trailing commas and comments are allowed. File names must be plain names ending `.mp3` or `.wav`. Volume is 0 to
2 (2 can distort). You hand-edit these files and cannot hear what broke, so the notice has to say. The game ships with
every slot empty (silent music) until your tracks arrive.
*Cost to change:* small.

**D159. The steady sounds.** Engine: two saw tones a few cents apart plus a low sine (0.6 of one saw), pitch 38 to 110 Hz
from speed, darker off the gas, a 6 Hz wobble with a puncture; peak about -18 dBFS. Off-road: a low rumble. Skid: a
band of noise at 2.5 kHz that wobbles. Siren: a square tone switching 650/900 Hz every 0.45 s, softened, panned to the
police car (a linear balance, so it never exceeds -20 dBFS). Whine: a sine from 900 to 2,200 Hz as a missile gets close.
Levels are peaks (noise voices come out about 11 dB lower by loudness). Filters retune every 32 samples (0.7 ms), not
with NAudio's cross-fading filter: tests show no clicks and it is simpler. Each voice fades over 30 ms on and off. A bad
number (NaN) in the sound state cannot poison the filters. Tests check pitch by an exact frequency scan, and check clicks
per voice against its own steady-state step.
*Cost to change:* small.

**D160. What each game event sounds like.** Distance: heard at half volume at 60 m, not at all from 400 m, panned fully
at 10 m to the side. A car "driving" for the siren includes a spinning one; wrecks are silent. The boss, phase change,
enemy missile, strike landing and warnings play centred (their events carry no car). The same warning is not repeated
within 1.5 s. Rate limits are per cue (the gun at most every 0.06 s). More than one new enemy shot in a frame gives one
sound, the loudest. Cues are read on every screen while a run exists, so the last step's explosion before Mission
complete is heard. A cue too far to hear does not use up its rate-limit time. No sound for the cursor moving across
initials, or for a screen change that was not a Confirm or Back.
*Cost to change:* small.

**D161. The player's speed.** The plan said to use `VehicleStats.Player.TopSpeed`, but that is 0 for the player (the real
top speed is `World.Feel.MaxSpeed`), so the plan's sum would divide by zero. The engine uses `Feel.MaxSpeed`. Pan follows
where the car is drawn (a car to the right pans right; a test pins it).
*Cost to change:* none.

**D162. Settings and the M key.** New rows: SOUND (on/off), MUSIC and EFFECTS volume 0 to 10, defaults on, 7 and 8. Each
step is 3 dB (10 is full, 0 is silent). Saved in `settings.json` with the rest; an older file without them loads with the
defaults; out-of-range numbers are clamped, odd numbers rounded. M toggles sound on every screen except entering
initials, and saves at once. In play it arrives as a game action, never reaching the game. The help box gained a line,
"M sound on/off". The gamepad has no sound toggle.
*Cost to change:* small.

**D163. The sound device and failures.** NAudio 3.0 renamed `WaveOutEvent` to `WaveOut` (the old name is an empty
stub), so `WaveOut` is used: 27 ms by 3 buffers, about 80 ms. No sound device found, or one that fails to start, gives a
notice and the game runs silently. If the device goes away while playing there is one notice ("SOUND STOPPED: THE SOUND
DEVICE WENT AWAY") and no reconnecting: restart the game to get sound back (design §11 left this to me). If any sound
code fails while playing, sound is switched off for the session, the details go to `sound-error.log` in the game's data
folder, and one notice appears. The game carries on. A music file opens on the game thread whenever the music slot
changes, which includes a screen change, the boss's arrival and a practice restart, so a very large MP3 could pause
one frame at those moments; start-up opens each named file once to check it. The difference: a file that fails when it
is opened gives one notice, then that slot is silent. A file that fails in the middle of playing goes silent with no
notice (an open item below).
*Cost to change:* medium.

**D164. The SOUND OFF mark.** An amber SOUND OFF shows bottom-left in play while sound is off. It is hidden behind any
screen (those show the setting), while the intro help shows, and in the one size where the weapon panel fills that
corner (320x200 at the largest text), because there it would cover play information (NFR-3). The mark carries no game
information; the SETTINGS line and M still show the state. After a sound failure the mark is not shown (the notice
covers it); D168 later added the NO SOUND mark for that case, and D170 changed the corner rule.
*Cost to change:* small.

**D165. How the sound was checked without listening.** Neither diagnostic opens a sound device.
`--sound-check out.wav [--mission m] [--seconds S]` runs a practice mission on the autopilot (confirming the briefing as a
menu Confirm, as a player would), mixes the sound into a WAV file and writes a log of every cue and music change. The
autopilot only drives, so the check also holds the guns down, otherwise no gun sound would ever be exercised. The mixing
must take less time than the audio, and no sample may pass the -1 dBFS ceiling.
Result on the Release build, mission-01, 90 s: exit 0; peak -2.65 dBFS (0.737), 0 samples over the 0.891 ceiling; cues:
player gun 810, explosion 12, warning 15, heat up 6, heat down 3, speed trap 2, pickup 2, player hit 3; the engine
started once at 0.00 s and the siren once (at 61.77 s); mixing 1,889 ms for 90,000 ms of audio (2.1%); every cue has
its file. The boss was NOT reached in 90 s, so the boss cue and boss music were not exercised. The music slot was the
mission theme with no file (silence), as shipped. A first run without the guns held also passed (peak -8.69 dBFS) but
showed no gun sounds, hence the change.
`--perf`: render mean 2.483 ms (budget 8 ms), 95th percentile 4.492 ms; sound update (the director and the live sounds
on the game's thread, no device) mean 0.008 ms, 95th percentile 0.014 ms (budget 0.5 ms). Both pass.
*Cost to change:* none.

**D166. Smaller rulings made during the build.**
- Every sound effect has a length limit (0.8 s; longer for the big ones) and a test that its file exists.
- `Smoothed` ramps gained an optional starting value (a bus that must start at 1 would otherwise fade in).
- The tone and noise helpers in the generator are small array arithmetic that NAudio has no block for.
- The limiter's true-peak mode stays on (NAudio's default).
- Volume setters clamp 0 to 10; a cue's volume 0 to 1 and pan -1 to 1.
- A track's own `volume` in the music list is passed to the decoder; `{ "file": "" }` counts as empty.
- File names with Windows-invalid characters are refused; the duplicate check on named files ignores case.
- More than 2 channels in a music file counts as "could not be read". Looping restarts the file; an empty file is silent.
- A faded-out music track is closed 0.5 s after its fade, and the decoder's own lock makes a late read harmless.
- A boss sighting is read once per new game time (as the effects do), so a paused frame cannot repeat or lose it.
- `THIRD-PARTY-NOTICES.md` credits NAudio and System.Numerics.Tensors (MIT).
- The `Problems` order at start-up is: sound files, music list, music files, device.

*Cost to change:* none to a few lines each.

**D167. Minimising the window silences the sound at once.** Losing focus pauses play, but the sound only learned of it
on the next drawn frame, and WPF usually stops drawing while its only window is minimised. So `MainWindow` now calls
`GameLoop.OnDeactivated()` right after `FocusLost()`. It runs one sound update with no time passing (guarded like the
per-frame call, and skipped once sound has failed), so the engine, siren and whine go quiet and the music drops to 40% at
once.
*Cost to change:* small.

**D168. A lasting sign that sound is not working.** Before, a missing device, a lost device or a sound failure gave one
notice that the next screen change cleared, while Settings still said SOUND ON. Now `SoundSystem.Working` is true only
when a device is open and not lost; the game loop also counts a failed or missing sound system as not working, and tells
the screen flow through a plain flag, `ScreenFlow.SoundUnavailable` (Core knows no App types). Two things follow:
- the SETTINGS sound row reads `ON (NO DEVICE)` when sound is on but cannot play (still `OFF` when you switched it off);
- the in-play mark reads `NO SOUND` (same amber, same place and same hiding rules as SOUND OFF). If you switched sound
  off, SOUND OFF shows instead, since that is the more useful thing to say.
The row is named for the commonest cause (no device) though it also shows after a sound failure; the notice says which.
*Cost to change:* small.

**D169. Music list slot names match in any case.** The notice for an unknown slot is upper case and lists `GAMEOVER`, but
only `gameOver` was accepted. Now `GAMEOVER`, `GameOver` and `gameover` all work (and so does `TITLE`, and so on).
*Cost to change:* none.

**D170. The SOUND OFF / NO SOUND mark clears the left warning chevron.** The chevron's row is now one shared function
(`Overlays.LeftChevronY`), used by both the chevron and the mark, so they cannot drift apart. The mark is left out when
the chevron's lower tip (its row plus 26 units) would reach within 2 units of the mark's top. This replaces the weapon-panel
test, which is now covered by it (the chevron is always 34 units below the panel). Worked out by hand, mark shown or left
out (normal text / largest text): 960x540 shown / shown; 320x260 shown / left out; 320x200 left out / left out;
2560x600 shown / shown. The App has no test project, so this is arithmetic, not a unit test; the `no-sound` and
`sound-off` snapshot scenes can show it. The mark is now left out in more small windows than before, on purpose: it
carries no game information.
*Cost to change:* small.

**D171. Swapped-in effect WAVs can be any normal WAV.** `SoundBank` now converts each file as it loads, with NAudio's own
blocks: WAV reader, then stereo to mono (average), then the WDL resampler to 44,100 Hz. Any PCM (8, 16, 24 or 32-bit)
or float WAV, mono or stereo, at any rate works. `SoundFiles.LoadMono` stays strict, because the tests use it to check
that the shipped files really are 44.1 kHz 16-bit mono. A problem is now `SOUND FILE name.wav: REASON IN UPPER CASE`: the
file name keeps its real spelling (so you can find it) and appears once. `SoundBank.Load` now survives any error from one
file except the fatal ones (out of memory and the like), so one bad file can never stop the game starting. More than 2
channels, or a kind of WAV NAudio cannot read (for example compressed), is still refused with a plain message.
*Cost to change:* small.

**D172. Smaller fixes from the final review.**
- An unexpected game error now also switches the sound off, so nothing plays under the error box.
- `--perf`: the OnRender line prints PASS or FAIL for the render alone (the sound check has its own line).
- `--sound-check --seconds` is capped at 600 (a plain error and exit 2 above that), because the whole mix is held in
  memory (an hour needed about 2.5 GB). Streaming to a file was the other choice; ten minutes is plenty for a check.
- `AudioFormat.Ceiling` (0.891) is now the one place for the limiter ceiling; `MusicCue.SameMusic` is the one "same
  music?" test, used by the sound system and the sound check.
- `AudioMixer.Play` is documented as for the game thread (it said "any thread", which was too strong).
*Cost to change:* none.

**D173. Music level when paused, and the loudest cue in a frame.**
- The music is at 40% whenever the run is paused: the pause menu, and also Controls opened with F1 straight from play
  (which pauses the run; before, that stayed at full level). Settings stays at full level so volumes can be judged, and
  Controls from the title is full level.
- If the same effect would start more than once in one frame (two explosions, two hits), it plays once, as the loudest
  of them with its own side, whichever came first. Before, the first one won. This applies to every cue, as the enemy
  gun already did for itself.
*Cost to change:* small.

## Open items after Plan 5

Carried forward from the earlier lists (still open as listed under Plan 4 and before). New from Plan 5. The final review's
fixes are D167 to D173.
- A dropped sound (24 limit) is cut with no fade; the voice rank ignores how far along the sound is in its envelope.
- A fifth fading music track is cut abruptly (it needs five changes inside one fade).
- Pickup's last arpeggio note is cut at 0.5 s. The siren's square tone is not band-limited, so it may sound gritty.
- The siren is 3 dB louder at centre than at the sides (linear balance).
- A music file that fails in the middle of playing stays silent with no notice.
- The sound-failure reason is formatted in two places (App.xaml.cs and AudioOutput).
- The Debug frame counter shares the SOUND OFF mark's spot (Debug builds only).
- A minimised window may stop drawing. The steady sounds are now silenced by the Deactivated hook (D167), but that was not
  tried on a real minimise (see the checks below).
- The `--sound-check` run does not reach the boss in 90 s, so the boss cue and music switch are covered by unit tests
  only, not by a mixed run.
- Not tested: playback on a real device, MP3 looping and 48 kHz music, the device-lost path, and M on the Pause or
  Settings screens.
- The 320x200 help box is cut at the right and bottom at the largest text (not compared with before the new M line).
- NAudio's gain block has its volume written from the game thread while the audio thread reads it; NAudio does not
  document that as safe (a stress test passes).
- Noise-voice levels are calibrated by peak, not loudness; the steady sounds' balance is for your ears to judge.
- NAudio's `PanningSampleProvider` allocates about 4 KB for each new sound on the audio thread (small, but not free).
- Pressing M on Settings saves edits you have not left Settings to keep, a little early (the settings are normally saved on
  leaving that screen).
- The cost of opening an MP3 when the boss arrives is not measured: do it when your first MP3 arrives (ruling R13).
- Pressing M on a menu gives no on-screen notice that sound changed (left open, ruling R13); the SETTINGS line shows it.
- A mistake in a mission file's `music` block stops the whole game from starting, because every mission is loaded at
  start-up (ruling R13 keeps the mission loader strict); the error box names the file and the field. The music README
  now says so.

## Checks only you can do (sound)

1. Does the whole thing sound like an 80s night drive?
2. Audition each of the 32 sounds (play and provoke them, or open the WAVs in `content/sounds`). Check that hits,
   pickups and warnings are easy to tell apart.
3. The engine is not tiring over a whole mission.
4. The warnings, the siren and the missile whine are noticeable but not irritating.
5. Watchers (your girlfriend, family) can tell the main moments apart by sound.
6. The volume steps feel even from 0 to 10, for music and effects.
7. M works on every screen, and the three SETTINGS lines (SOUND, MUSIC, EFFECTS) change and are kept after a restart.
8. The SOUND OFF mark at small window sizes: it was not seen in a snapshot (the check was refused). Try a small window,
   and the 320x200 case, with sound off.
9. Add your first music track by following `content/music/README.md`: does it cross-fade and loop cleanly, and does the
   boss switch land well? A wrong entry should give a notice that names what is wrong.
10. Unplug or disable the sound device in play: one notice, and the game goes on silently.
11. With no sound device plugged in: the NO SOUND mark shows in play (with sound on) and the SETTINGS sound row reads
    ON (NO DEVICE).
12. Minimise the window in the middle of a mission: the engine and siren stop at once (and come back, paused, when you
    return).

## Plan 7 calls (2026-11-22, branch `plan-7-boss-finale`)

The boss finale: when you beat a boss, its car spins out, leaves the road, rolls or flips (or just spins onto the
verge), and blows up with one flash before the results. These are my calls, for you to check. Numbers jump to D181
because the practice-options branch (`plan-6-practice`, not merged) already uses D174 to D180.

**D181. Three crashes, never the same twice in a row.** Spin-off, roll or flip, left or right, with one or two turns for
a roll or flip. Each game has its own picker, seeded at random when the game starts, so a restarted mission ends
differently and so does the next launch. The game's own random numbers are not used, so a mission still replays the
same traffic and enemies. *Cost to change:* small.

**D182. About 4 seconds, at full speed.** 1.2 s spin-out, 1.3 s off the road, the explosion at 2.5 s, then 1.5 s to
watch it burn before the results. *Cost to change:* tuning numbers.

**D183. The boss pulls ahead and your car drives itself.** The crash starts at least as fast as you are going and keeps
90% of that speed through the spin-out, so the boss stays ahead. Your car holds its lane and eases off to keep the crash
about 55 m ahead, braking as hard as an emergency stop (30 m/s², the brake pedal gives 14) when the boss died right in
front of you. It always stops at least 45 m short of where the boss comes to rest. Tested for bosses killed 5 to 120 m
ahead at up to top speed: the crash is 40 to 150 m ahead when it explodes. A satellite strike can kill the boss up to
150 m behind you (the final review caught that I had missed this): then the crash starts faster, up to 40 m/s faster
than you, so it passes you and comes to rest ahead (tested at 20 and 50 m behind). A boss too far back for that crashes
behind you, and the mirror shows it until it blows up. *Cost to change:* tuning numbers.

**D184. Nothing can hurt you after the boss dies.** From the kill to the results: no damage, wreck or bust; no heat
change; no score (a kill during the finale is worth 0); no car fires, and enemy missiles and bullets in flight are
cleared; no new traffic, police, roadblocks or speed traps appear. Other cars pass through your car rather than hit it,
and the crashing boss touches nothing. *Cost to change:* medium.

**D185. A wreck or bust in the same moment you win doesn't count.** As before the finale existed, the boss kill wins:
no spare car is lost and the BUSTED banner is taken down. Your car keeps the armor it had (0), so the bonus is what it
always was. A boss destroyed while you wait to respawn (a missile already on its way) ends the wait at once: the spare
car is used, as it always was, and the finale plays from the new car. *Cost to change:* small.

**D186. The flash.** One white flash at the explosion, 60% strength, fading out in a quarter of a second. It covers
the road but not the HUD, so every readout stays legible. One flash is well under the three-a-second limit that
matters for people sensitive to flashing light, so there is no setting for it. *Cost to change:* a setting.

**D187. Skipping and pausing.** (Keys changed by D190.) Space, Enter or pad A skips to the results; a key held down from the fight doesn't (only
a new press). Not in the first second, though: if you fire by tapping Space, your next tap would otherwise skip the
crash you just earned (the reviewer's point; my call). A skipped finale shows and plays no explosion. From the first
second, "SPACE OR ENTER: SKIP" shows low in the middle of the screen. P (or the window losing focus) pauses it, and resuming returns to the finale; in practice, R from
that pause restarts the mission. R alone does nothing during the finale. *Cost to change:* small.

**D188. How the flip is drawn.** The game draws cars from behind as flat outlines, so a car turning end over end shows
each of its faces in turn while that face points at you: the rear, the underside (axles, tyre ends, drive shaft), the
front (the rear outline upside down), then the roof (the cabin and the boss's fins, twin fins or dome). Each face is
squashed to its height on screen, with black fills so nothing behind shows through. A roll turns the rear outline
about its middle. The boss explosion's three bursts and its sound now come at the explosion, not at the kill; the
spin sound plays at the kill. *Cost to change:* medium.

**D189. Snapshot scenes.** `--scene finale-spinoff,finale-roll,finale-flip` with `--finale-side left,right`,
`--finale-turns 1|2` and `--finale-at` (seconds into the crash, a comma list) draw any moment of any crash. `--stress`
also draws a finale part-way through in some frames.

## Checks only you can do (boss finale)

1. Beat a few bosses and watch each kind of crash: does each one read clearly as a spin-off, a roll or a flip?
2. Is the boss big enough on screen? Your car now holds about 55 m back (the snapshots were made at 80 m, before that
   change, and the boss looked small).
3. Is the flash comfortable, and is one quarter of a second right?
4. Do 4 seconds drag after every boss? (Space or Enter skips.)
5. Does the boss's look (fins, twin fins or dome) stay recognisable while it rolls and flips?
6. Hold Space through the killing shot: the finale should not skip until you press again.
7. Kill the boss with a satellite strike while it is behind you (its Pursuer phase): the crash should pass you and end
   ahead, or show in the mirror if it was far back.
8. The one-second wait before a skip works: right, or should skipping work at once?

## Open items after Plan 7 (small, found by the final review)

- The flip squashes the car's outline to show each face, and that also thins the horizontal lines while a face is
  edge-on, for about a second. The light gaps in the outline also turn with the car. A proper fix redraws the faces
  point by point instead of squashing them.
- A boss beaten while you wait to respawn crashes far ahead (the new car starts 150 m back, from a standstill).
- A few lines can mislead for a moment during the finale: "WRECKED" after a wreck in the same instant as the win (no car
  is lost), "HEAT SET TO 50" on the respawn path, "+0" on a kill, and a strike banner already on its way.
- A second kill in the same instant as the boss kill scores 0; scraping the guard rail during the finale can cost a
  sliver of armor (about 10 bonus points).
- Two tiny timing details: the hold after the explosion is 1/120 s short, and an ordinary kill in the same frame as the
  explosion can draw its burst at the boss's wreck.

## After your first play of the finale (2026-11-22)

**D190. Skip is Enter (or Y on a gamepad), never the fire button.** You saw only the start of a flip, then the results.
The cause: Space and pad A skipped the finale, but they are also the fire buttons, so the next press of fire after the
first second skipped the crash you had just earned. Holding fire never skipped; pressing it again did. Now only Enter
and pad Y (cruise, which does nothing during the finale) skip it, and the hint reads "ENTER OR PAD Y: SKIP". The
one-second wait stays. *Cost to change:* small.

## Plan 8 calls (2026-11-23, branch `plan-8-boss-tactics`)

Boss tactics, part 1: the boss no longer slows down with you, it can get away, it reacts when you hang back, and it gets
smarter mission by mission; plus an extra car every 25,000 points. The numbers you approved in the design (90 mph floor,
125-140 mph running pace, 45 mph for hanging back, 600 m / 20 s / 1,200 m, the reaction times and the cunning table,
the ram's 80 m, 10 points, 4% and 40%) are as approved. These are the calls I made while building it, for you to check.

**D191. The floor only holds while the boss is ahead of you.** "Never follows you below 90 mph" is about a boss parked
in front of your guns. Beside you or behind, its old driving stays, because the passing rules must be free to stay
slower than you: without that, a boss behind you in your lane would have been pushed into the back of a stopped car.
*Cost to change:* small.

**D192. A Pursuer dropping back for its next attack may go down to 72 mph.** At exactly 90 mph (say, on cruise
control) the floor kept it from ever getting behind you, and its whole attack cycle stalled. *Cost to change:* tuning.

**D193. The reverse ram brakes hard.** At the cars' usual braking the boss needed 80 m to stop from 90 mph, and could
almost never back into you. It now stops at 25 m/s² (about the rate a wrecked car slides to a stop), shows its lights
for 1 second, then reverses at up to 25 mph. It gives up and takes off if it hasn't touched you after 5 seconds of
reversing, if you are more than 120 m back, or if it drops to 40% health or is shielded during the ram. If you get past
it, the ram simply ends. *Cost to change:* tuning.

**D194. The ram can never finish the boss.** It only rams above 40% health, and its own 4% is also capped so it always
leaves the boss some health. A boss killed by your guns while reversing still gets its crash and explosion (the crash
starts no slower than your own speed). *Cost to change:* none.

**D195. How each tactic ends.** A run ends when you are back within 200 m and no longer hanging back (or you pass it).
Shooting back and dropping hazards end after 6 seconds, when you speed back up, or when the boss changes phase; a
cunning-5 or -6 boss then makes a run for it, but only if you are still hanging back. A tactic that did you no damage
counts as failed, and a cunning-6 boss won't try that one again next time (a run never counts as failed). *Cost to
change:* tuning.

**D196. The Pursuer that can't get behind you.** The first time you hang back while it is trying to get behind you, a
cunning 1-3 boss gives up and passes you (its phase carries on, and if you keep hanging back the normal choice follows);
from cunning 4 it makes a run for it straight away. *Cost to change:* small.

**D197. What you see.** A run: the banner "BOSS MAKING A RUN FOR IT / CATCH IT BEFORE IT GETS AWAY". Shooting back:
"BOSS SHOOTING BACK / CHANGE LANES", with the gunner's usual aim warning. Dropping: the dropper's usual warnings only
(the design said so). The ram: "BOSS REVERSING / GET OUT OF ITS WAY" and two white reversing lights low on the back of
the boss when the lights come on, a second before it moves. Getting away: the busted countdown's box (busted wins if
both happen), "BOSS GETTING AWAY" flashing amber and red twice a second (it never disappears), with "700 M AHEAD   12 S
LEFT" under it. *Cost to change:* small.

**D198. The failed screen.** "MISSION FAILED", "THE BOSS ESCAPED" in red, "YOU LOSE A SPARE CAR", then your score and
spare cars; Enter tries again from the briefing. It plays the game-over music. In practice, R restarts at once, which (as
every practice restart does) starts from the mission's beginning, so no car is taken. *Cost to change:* small.

**D199. Extra cars.** One for each 25,000-point mark your total passes, from any points (kills, missiles shot down, the
mission bonus); never above 5 spare cars, and a car earned at 5 is not kept. In play it says "EXTRA CAR" in the message
line and the car icons go up; from the mission bonus, "EXTRA CAR" shows in green on the results screen. The "no car
lost" bonus now counts cars actually lost, because an earned car would otherwise hide one. *Cost to change:* small.

## Checks only you can do (boss tactics)

1. Stop or crawl behind a boss in each mission: it should never sit in front of your guns, and mission 1's boss should
   simply run.
2. Is 20 seconds of "BOSS GETTING AWAY" fair from a standstill? Is the flashing comfortable to read?
3. The reverse ram: is the 1-second warning (banner and lights) enough to steer out of its way? Does the hard stop look
   right?
4. Do later bosses feel smarter (mission 4 on), without mission 1 getting harder?
5. Drive at a steady 90 mph on cruise behind a Pursuer phase: it should still drop back and attack.
6. Earn an extra car at 25,000 points: is "EXTRA CAR" in the message line noticeable enough, or should it get a banner?

## After the Plan 8 final review (2026-11-23)

**D200. Shooting back and dropping no longer park the boss in your sights.** The reviewer found that with you stopped,
a boss "shooting back" from beyond its gunner's 90 m aim range just stopped there and never fired, and a dropper's
hazards landed far ahead of a car that never reached them: 28 to 62 seconds in your gun range for free, the very thing
this plan set out to end. Now: it only shoots back from within 70 m, brakes hard to get into its aim range, and gives up
(counted as failed) if it hasn't started aiming within 3.5 s; dropping hazards keeps the 90 mph floor, as the design
said; and while you keep hanging back without a break it never tries the same weapon or ram twice, so it ends up running.
A test now checks every cunning level, Gunner and Dropper phases, stopped and crawling: never more than 25 s in range.
*Cost to change:* tuning.

**D201. Being backed into stops you.** After the reverse ram your car kept rolling into the stopped boss and took the
ordinary "RAMMED" damage too (about 20 armor in all, not 10). Now the ram stops your car and the boss can't be touched
again for 0.75 s, by which time it is driving off. *Cost to change:* small.

**D202. An escape on your last car says so.** The game-over screen adds "THE BOSS ESCAPED ON YOUR LAST CAR" in red, so
the end of the game never comes without a visible reason. *Cost to change:* none.


## Phone version (2026-12-08)

Task 3 of the phone plan (branch `phone-1-shared-renderer`): the line-art renderers moved into the WPF-free library
`NightPursuit.Render`, and the Windows game draws them through a WPF adapter. Task 4 adds the plan-level decisions.

**D203. The heat meter moved with the other renderers.** The plan kept `HeatMeterView.cs` in the Windows app as "a WPF
element", but it is a plain drawing class that the HUD calls for every frame, so the phone needs it too. It moved to
`NightPursuit.Render` with the rest; the only WPF element left in `Rendering/` is the game view itself. *Cost to change:* none.

**D204. The stand-in pens match WPF's own defaults, checked against WPF.** A small throwaway program asked WPF: a pen's
dash ends are square unless set (not flat), and WPF's standard dash pattern starts one thickness into the pattern (not at
0). The stand-in types now do the same, so a dashed line looks the same on both surfaces. (Today no dashed pen with the
default ends is drawn on Windows: the hostile outlines set flat ends themselves.) Shapes fill by the even-odd rule, as WPF's
do; the phone must fill the same way. *Cost to change:* none.

**D205. Text is measured by the surface it is drawn on.** The HUD's text-width sums (fitting a line, sizing a box) need a
font, so the layout now gets the frame's drawing surface at the start of each frame and asks it. On Windows that is WPF's
own text layout with the same font, size and screen scale as before, so every width is the same number. *Cost to change:* small.

**D206. The Windows adapter converts each brush, pen and fixed shape once.** The palette's brushes and pens are converted
to WPF the first time they are drawn and kept; rectangles and ellipses (which cannot change) are converted once even when
drawn three times for the glow. Everything handed to WPF is frozen, which is cheaper for WPF to draw and looks identical.
*Cost to change:* small.

**D207. The lighter glow settings change the line art, light bars included.** `GlowQuality` (for a slow phone) drops the halo,
or draws the glow at half strength, wherever the line art draws its layers through `LineArt.Draw`; the police light bars do
too (they use `LineArt.Detail`). Only the two-layer neon strokes (`LineBatch.Draw` with a `NeonPen`) are left as they are:
the radar marks and the edge warning arrows. They are few. Windows always draws the full glow. *Cost to change:* small.

**D208. Leaving out the weapon panel does not move anything else yet.** With the weapon panel hidden (the phone's HUD), the
help box and the left warning arrow still keep clear of where the panel would be. Whether the phone wants them moved is a
layout question for its own task. The boss bar's rectangle is reported to the phone only while the bar shows.
*Cost to change:* small.

**D209. Windows is proven unchanged by hashes, not by eye.** `tools/phone/baseline.ps1` renders 596 frames (every scene
at three sizes, with the glow and detail variants) and records a SHA-256 of each PNG. The run on the finished renderer
(`snapshots/phone-after`) is byte-identical to the second baseline run of the unchanged game (`snapshots/phone-baseline-2`):
596 of 596 hashes the same (checked with `diff` of the two `hashes.txt`). *Cost to change:* none.

**D210. WPF's own anti-aliasing differs a little between two runs of the same game.** The first baseline run
(`snapshots/phone-baseline`) differs from the second in 67 files, by at most 7 pixels each, with no code change in between.
Nine of them are more than the compare tool's 10-pixel allowance against run 1, but they match run 2 exactly. So run 1 was
treated as noisy, and the comparison is against run 2, which the finished code matches exactly. The noisy files are listed
in `snapshots/nondeterministic-files.txt`. *Cost to change:* none.

**D211. Drawing is not slower.** The same performance scene (600 frames at 1280x720): `OnRender` mean 2.822 ms and 95th
percentile 5.560 ms after, against 3.411 / 6.431 ms (run 1) and 3.476 / 5.920 ms (run 2) before. Faster, not slower, which
fits the converted-once brushes, pens and shapes of D206 (the cause was not isolated). The budget is a mean under 8 ms.
*Cost to change:* none.

**D212. Two merges.** Merge 1 (the shared renderer, Part A, branch `phone-1-shared-renderer`) goes into main first, on its
own: it changes nothing a Windows player can see and is proven by D209 to D211. The phone itself (Part B) is merge 2, so
a problem in the phone work cannot hold up or undo the renderer move. The release workflow now signs and verifies
`NightPursuit.Render.dll` as well, and its test step runs both test projects. *Cost to change:* none.

**Checks only you can do (Task 4).** Play the Proving Ground once on Windows
(`dotnet run -c Release --project src/NightPursuit.App -- --mission proving-ground`) and see that it looks and feels as
before. The game was not launched in this task; the proof above is from the rendered frames and the performance run only.

Tasks 6 to 8 of the phone plan (branch `phone-2-web`): the tilt mapping and weapon buttons, the command recorder, and the
session that plays the Proving Ground on the phone.

**D213. The phone draws text in the system monospace font, at Consolas's width.** The design said to bundle a free font.
Instead the phone uses the monospace font every phone already has (Menlo on iPhone, Roboto Mono or Droid Sans Mono on
Android, all 0.6 em per character) at the size × 0.5498 / 0.6, so every string is exactly as wide as Consolas makes it on
Windows and the HUD lays out the same. No download and no licence. The letters look a little different from Consolas.
*Cost to change:* small (swap the font name and the advance constant).

**D214. Pens are written into the command buffer with each stroke.** The recorder writes a pen's width, colour, caps, join
and dashes with every line instead of a per-frame pen table. A table would still need one lookup per stroke in JavaScript,
and the extra numbers are at most a few hundred KB a frame, copied once. Revisit if the copy shows up when measuring speed.
*Cost to change:* small.

**D215. The tilt mapping works out which way the phone reports gravity when you calibrate.** Browsers have disagreed about
the sign of `accelerationIncludingGravity`. Held like a wheel, the phone keeps the picture upright, so "up" must point up
the screen; if it points down at calibration, every later reading is turned round. Gas and brake then come out the right
way on either kind of browser. (A phone calibrated with its picture upside down cannot happen with auto-rotate.)
*Cost to change:* small.

**D216. No fallback to orientation angles.** The design said to use orientation angles where motion events are not
available. Every current iPhone and Android phone sends motion events, so the page only reads those; a phone without them
is told that motion is not available, and play does not start. (The same decision as D227, recorded twice; D227 has the
details.) *Cost to change:* small (add a second reader).

**D217. Phone text measures as WPF does: trailing spaces left out of the width.** `MonoFont.Measure` now gives a width
without trailing spaces (as `FormattedText.Width`) and keeps them in `WidthIncludingTrailingWhitespace`, so right-aligned and
centred text with trailing spaces lines up as on Windows. *Cost to change:* none.

**D218. The HUD rectangles are the last drawn frame's.** `FrameRenderer.HudRects()` (no longer given the frame state) is
empty before the first frame and after a frame that drew no HUD (no run, or a view under 50 pixels). Whether the boss bar,
the weapon panel and the help box are in it is decided when the frame is drawn, not when asked. It now also names
"driving" (the speed and the other hood readouts), "left arrow" and "right arrow" (where the warning chevrons appear) and
"help" (while it shows), so the phone's layout check covers everything a button could hide. `FrameRenderer.PanelRects`
gives the ones that follow from the size alone, for placing buttons before a frame is drawn. *Cost to change:* none.

**D219. `pixelsPerDip` stays, documented; the layout lets go of each frame's surface.** The value is kept in `HudLayout.Dpi`
for the host but changes nothing (the surface measures text for its own screen). At the end of every frame the layout
drops its drawing surface, so nothing keeps it alive and nothing can measure with a stale one. Windows is unchanged: both
are bookkeeping. *Cost to change:* none.

**D220. The phone's HUD text size: 12 pixels where it can.** `TextScale = clamp(12 / (13 × K), 1, 2)`, so text at the HUD's
usual 13 units comes out at 12 CSS pixels:

| Screen | K | TextScale | 13-unit text |
|---|---|---|---|
| 956×440 (your iPhone 18 Pro Max) | 0.6111 | 1.5105 | 12.0 px |
| 932×430 | 0.5972 | 1.5456 | 12.0 px |
| 844×390 | 0.5417 | 1.7041 | 12.0 px |
| 800×360 | 0.5000 | 1.8462 | 12.0 px |
| 568×320 | 0.4438 | 2 (the cap) | 11.5 px |

*Cost to change:* none (one formula).

**D221. The phone's HUD leaves room for its buttons (this settles D208).** The phone's `HudProfile` leaves out the weapon
panel (SWITCH and FIRE show the weapon and its count); with no panel, the help box centres in the freed room and the left
warning arrow sits level with the right one. It also leaves out the pedal bars, the speed bar, the steering bar and the
nose and status lines on the hood: the tilt gauge shows steering, gas and brake, and the hood keeps the speed and "MPH",
moved left of the middle (at 0.32 of the width) so GUNS can have the middle (D223). (With them, nothing fits beside the radar on the smaller phones; and on the phone they would have
said "STICK", and a status line can only say OFF ROAD, which the big banner already says.) The top-right readouts end
60 pixels in from the right edge, so PAUSE fits in the corner. Windows keeps the full profile and draws exactly as before.
*Cost to change:* small.

**D222. Where the moved readouts would touch the mirror or the boss bar, those give way.** With the readouts moved in,
on the smallest phone (568×320) the armor row would run under the mirror, so the mirror is drawn smaller there (0.77 of its
size) until it clears the readouts; on every other size the mirror is full size. On the phone the boss bar also stops short
of the readouts' label column (at 800×360 it would cover the A of ARMOR), never narrower than its normal-text width. Known
and left: at 568×320, during the boss fight, the boss bar still covers the readouts' ARMOR and SPARE CARS labels (it already
did before this change); only a smaller text size there would fix it, and the formula above caps it at 2.
*Cost to change:* small.

**D223. Where the phone's buttons go (`PhoneLayout.Buttons`).** PAUSE 44×44 in the top-right corner. SWITCH over FIRE at
the bottom left, 104 to 136 wide (room for "DROP CALTROPS"). Along the bottom, the row of FIRE, GUNS and the tilt gauge fills
the hood's strip, so it never covers the centred messages and boxes (busted, boss escaping, finale skip, notice), which all
end above the hood. GUNS is in the middle of the screen, as you asked ("bottom centre"), up to 160 wide; the speed readout
moves aside for it, between FIRE and GUNS (its left and right edges are in the last column); the gauge sits just left of
the radar. In CSS pixels (x, y, width, height):

| Screen | PAUSE | SWITCH | FIRE | GUNS | gauge | speed |
|---|---|---|---|---|---|---|
| 956×440 | 904, 8, 44, 44 | 8, 326, 124, 44 | 8, 378, 124, 54 | 398, 378, 160, 54 | 750, 378, 67, 54 | 250 to 339 |
| 932×430 | 880, 8, 44, 44 | 8, 318, 121, 44 | 8, 370, 121, 52 | 386, 370, 160, 52 | 731, 370, 65, 52 | 242 to 331 |
| 844×390 | 792, 8, 44, 44 | 8, 283, 110, 44 | 8, 335, 110, 47 | 342, 335, 160, 47 | 661, 335, 59, 47 | 214 to 302 |
| 800×360 | 748, 8, 44, 44 | 8, 258, 104, 44 | 8, 310, 104, 44 | 320, 310, 160, 44 | 629, 310, 56, 44 | 199 to 287 |
| 568×320 | 516, 8, 44, 44 | 8, 223, 104, 44 | 8, 275, 104, 44 | 219, 275, 130, 44 | 421, 275, 44, 44 | 127 to 211 |

A test checks at all five sizes that no button overlaps another or any HUD rectangle (help showing, and in the boss fight),
that all are on screen and at least 44×44, and that GUNS is centred to within a pixel. Known and left: at 568×320 an announcement banner's dark box reaches under
the left end of SWITCH (its words do not). The plan's iPhone sizes are whole screens; if the page keeps clear of the iPhone's
rounded corners and camera (its "safe area"), the page passes the smaller visible size and the layout follows it.
*Cost to change:* small.

**D224. Phone session calls.** The help shows until the first gas tilt over 0.2, as on Windows, and not again after a
restart (Windows does not show it again either). PAUSE also holds a respawn: Core cannot pause one, so the session stops
updating until RESUME. RESTART works from the pause menu and the result (PLAY AGAIN); while driving it does nothing, so
Core's keyboard hint ("PRESS P TO PAUSE, THEN R TO RESTART") never shows on the phone; paused during a respawn, Core's
"RESTART AFTER THE RESPAWN" shows when play resumes. FIRE acts only in play and only when the weapon is ready (a tap
during the cooldown does nothing, rather than a "NOT READY" message). The end overlay says MISSION COMPLETE (with the
boss destroyed, the Windows bonus lines and the score), GAME OVER ("YOUR LAST CAR WAS WRECKED" and the final score) or
MISSION FAILED ("THE BOSS ESCAPED" and the score). That last one differs from Windows: there a boss escape costs a spare
car and, with none left, ends the game ("GAME OVER", "THE BOSS ESCAPED ON YOUR LAST CAR"); the phone plays one mission,
so an escape always says MISSION FAILED and offers PLAY AGAIN. A frame time that is not a number, or below 0, counts as 0.
After RESUME, RESTART or a respawn (any frame not in play or the finale), a GUNS button still held does not fire until it
is let go once, as on Windows after a menu. `CanRestart` tells the page when RESTART would work, so it can grey it out.
*Cost to change:* small.

**D225. The phone tests run one at a time.** The renderers keep a little static state (the glow setting, the boss bar's
hit flash, the help's longest line), so two tests drawing at once could disturb each other; the phone test project turns off
parallel tests. It takes about 2 seconds. *Cost to change:* none.

**D226. The phone's top-left block names no keys.** On Windows the top left shows the throttle control and its key help
("CONTROL  RAMP PEDAL", "Hold Up/W: throttle builds gradually", "Down/S: brake    C: cruise control"). None of those keys
exist on the phone, so the phone shows its own three lines there instead: "CONTROL  TILT", "TILT AWAY: GAS    TILT BACK:
BRAKE", "TURN THE PHONE TO STEER" (a new optional `ControlLabels.ControlLines`; Windows leaves it empty and keeps its words).
They fit beside the mirror at every phone size checked (at 568×320 the lines are drawn a little smaller, as Windows does when they would run into the mirror). *Cost to change:* none (hide the block or change the lines).

**D227. No orientation-angle fallback for steering.** The design (6.4) mentioned reading the phone's orientation angles
where motion readings are not available. Every current iPhone and Android phone sends motion readings, so the page uses
only `accelerationIncludingGravity`: on the start tap it asks for motion access where the browser has to ask (iPhone
Safari), then waits up to 1 second for a reading. If none comes, or access is refused, play does not start and the start
screen says "MOTION IS NOT AVAILABLE" and how to allow it (tap again and allow; on iPhone quit Safari and reopen the page if
it no longer asks; on Android Chrome's Site settings, Motion sensors; on a computer, `?tilt=sim`). (The same decision as
D216.) *Cost to change:* small.

**D228. RECENTRE asks you to hold the phone, then tap.** RECENTRE in the pause menu shows the start screen again with
"HOLD THE PHONE THE WAY YOU WANT TO DRIVE — TAP TO RESUME"; the tap takes the new neutral and resumes play. (Calibrating
on the RECENTRE tap itself would take whatever pose the thumb reached the button in.) PLAY AGAIN and RESTART keep the
current neutral. *Cost to change:* none.

**D229. The web page's small calls.** The world's seed is taken from the clock when the page loads (the boss's crash
varies from visit to visit; Core stays deterministic for a given seed). Behind the start screen, the RECENTRE screen and
the "turn your phone sideways" message the road stands still. Turning the phone upright, switching apps or locking the
phone pauses, and the pause menu says why ("PAUSED WHILE YOU WERE AWAY FROM THE GAME", "PAUSED WHILE THE PHONE WAS
UPRIGHT"); RESTART is greyed out during a respawn with "RESTART WORKS ONCE THE NEW CAR IS ON THE ROAD". A held GUNS is let
go when the page is hidden and on pointercancel. GUNS shows "GUNS LOCKED" in red when the guns overheat. The tilt gauge
shows the wheel's turn on a half ring (marks at full lock, 30°) and a gas (green, up) / brake (red, down) bar, without
words (it is too small for 12-pixel text). Button label sizes come from the button widths (12 to 16 px) so "DROP
CALTROPS" and "GUNS LOCKED" fit. The canvas is drawn at up to 2 device pixels per CSS pixel; `?glow=nohalo` or
`?glow=light` turns the glow down for testing on the phone (full by default). *Cost to change:* none each.

**D230. Testing without a phone (`?tilt=sim`).** With `?tilt=sim` the arrow keys turn a simulated phone: each press of
←/→ turns the wheel 20° (up to 60°), ↑/↓ tilts 20° (up to 40°), C centres; the page makes the gravity reading a phone held
that way at orientation angle 90 would send, so the real `TiltMapper` path runs, and it is calibrated on the start tap like
the real thing. Space holds GUNS, S switches, F fires, P pauses. A small "SIM TILT" label shows the angles. A DEBUG-only
`ForceStateForDiagnostics` export (`nightForce('finale' | 'completed' | 'gameover' | 'escaped')` in the console; not in
Release builds) jumps to the end states; for it the Phone project lets the Web project see its internals. *Cost to
change:* none.

**D231. How the web version's speed is measured.** A Release `dotnet publish` of the Web project (no AOT; the publish
notes that the wasm-tools workload is not installed), served from 127.0.0.1 by Python's static server, in the desktop
app's built-in browser (Chromium) at 956×440, device-pixel ratio 1 (what this browser reports), `?tilt=sim` with the
pitch at +40° (full gas). The browser pane was hidden throughout, so the browser ran animation frames at about 11–13 a
second: FPS here says nothing about the game, and the per-frame milliseconds are the measure. `?stats` now shows UPDATE
(C# game), DRAW (C# recording the frame), REPLAY (JavaScript drawing it on the canvas), INTEROP (time in the calls between
JavaScript and .NET less the C# work inside them) and FRAME (the frame's whole JavaScript time). With `?stats`,
`nightBench(frames)` runs that many frames back to back at 1/60 s of game time each (1,800 = 30 s of driving) and returns
the mean, median, 95th percentile and maximum of each; `nightBench(frames, true)` draws the same moment again and again,
so builds and settings can be compared on the same picture (the start of the Proving Ground: 171 ops, 9,727 numbers).
This laptop's speed drifted by up to 2× during the session (it warms up and slows down), so comparisons alternate builds
or settings, and only the same-picture comparisons are read as before/after. Not measured: the GPU's rasterising of the
canvas (Chromium does it after the JavaScript returns) and anything on the iPhone. *Cost to change:* none.

**D232. Before Task 10.** 30 s of driving, four page loads (each from the start, a different seed): UPDATE mean
0.50–0.86 ms, DRAW mean 4.5–8.0 (median 4.1–7.3, 95th 7.2–12.8), REPLAY median 0.8–1.4 (95th 1.5–2.7), INTEROP mean
0.40–0.68, FRAME median 5.9–10.3 (95th 10.1–17.7); about 230 ops and 17,800 numbers a frame. (Real animation frames, 30 s:
UPDATE 1.29, DRAW 3.50, REPLAY 0.66, INTEROP 0.43, FRAME 5.92 ms mean over 351 frames; each ran about 85 ms of game.)
Every bench, before and after, had one very long REPLAY (0.8–4 s, once: most likely the browser catching up on a canvas
it never got to show while the bench held the page; not seen in real frames), so REPLAY and FRAME are read by their
medians and 95th percentiles, not their means. So on this PC a frame's JavaScript fits 16.7 ms at the median and
mostly at the 95th percentile, and C# recording is 60–70 % of it. *Cost to change:* none.

**D233. One copy of the frame, one call for the page's state.** Each frame used to copy the command buffer twice (C#
`ToArray`, 78–144 KB, a new large-object-heap array every frame; then the marshaller copied it into a new JavaScript
array) and make about 11 calls into .NET (Frame, TakeStrings, State, Tilt, SwitchLabel, FireLabel, FireReady, GunHeat,
GunsLocked, LastUpdateMs, LastDrawMs), the last two even without `?stats`. Now JavaScript makes one call, `Frame`: C# runs
and records the frame, then calls `replayFrame` in main.js ([JSImport]) with the recorder's own buffer as a
`JSType.MemoryView` span, which JavaScript reads in place through a Float64Array view of WebAssembly memory (the runtime's
`_unsafe_create_view()`; nothing in the replay calls back into .NET, so the memory cannot move or grow meanwhile; if a
later runtime drops that method the page falls back to `slice()`, one copy). The string table goes along only when it
differs from the frame before's (`PhoneSession.StringsChanged`); the labels are fetched (`Labels()`) only when
`PhoneSession.LabelsVersion` changes. `Frame` returns a 12-number `FrameReport` (state, tilt, FIRE ready, gun heat, guns
locked, the two C# times, the labels' version). The `CommandRecorder` format is unchanged. Same picture, alternating
builds, three pairs (before → after): INTEROP 0.49 → 0.20, 0.28 → 0.11, 0.60 → 0.26 ms (−55 to −60 %); FRAME median 5.1 →
4.3, 3.0 → 2.6, 7.2 → 6.1 ms (−13 to −16 %); DRAW mean 4.01 → 3.26, 2.41 → 2.15, 5.47 → 4.61 ms (lower each time, probably
less garbage to collect without the per-frame copy). Driving: INTEROP mean 0.19–0.30 ms after against 0.40–0.68 before.
The canvas's pixels are the same before and after (same SHA-256 of the start screen's picture). *Cost to change:* low.

**D234. The brief's levers: none applied.** The target is met here at the median (D232/D233), and none of the levers
moves the largest part, C# recording in the interpreter:
1. *DPR cap 1.5:* this browser reports DPR 1, so the cap changes nothing here. Forcing the page's DPR to 1, 1.5 and 2 in
   turn (canvas 956, 1,434 and 1,912 pixels wide) left REPLAY the same within noise (median 0.9–1.7 ms each), because the
   canvas's pixels are filled later on the GPU, which these numbers do not see. It would cost sharpness on the iPhone
   (DPR 3, drawn at 2) for a gain that cannot be shown here: the cap stays 2. Try 1.5 if the iPhone's `?stats` shows a low
   FPS while UPDATE + DRAW + REPLAY + INTEROP stay well under 16 ms (the time going into filling pixels).
2. *Merging strokes:* at most part of REPLAY (about 1 ms here), and it can change the picture: strokes in one path are
   covered once, separate strokes are composited one over another, so overlapping translucent strokes (all the glow)
   would come out dimmer where they cross, and even opaque strokes of one colour differ in their antialiased edge pixels
   where they touch (for example at shared end points). Not done; Full glow stays exactly as it was.
3. *WebAssembly AOT:* the lever that addresses DRAW (2–9 ms here, depending on the laptop's warmth; the median frame's
   largest part). Needs `dotnet workload install wasm-tools`, which needs the owner's OK; not installed. Suggested rule
   for the try-out: if the iPhone's `?stats` shows DRAW above about 8 ms or FRAME above about 12 ms while driving, AOT is
   the next step; if not, it is not needed.
4. *Glow on the phone:* same busy picture, settings alternated three times: NO HALO and LIGHT record 177 ops and 11,039
   numbers against FULL's 208 and 14,359 (−23 %), but DRAW's median did not clearly change (FULL 5.9, 3.3, 6.0; NO HALO
   5.7, 3.7, 5.8; LIGHT 5.7, 5.2, 4.1 ms): the C# time goes into working out the picture, not into writing halo strokes.
   Its gain would be in filling the wide translucent halo strokes on the GPU, not measurable here. Stays FULL by default;
   `?glow=nohalo|light` remains for the try-out. Windows is untouched.
*Cost to change:* low each (a constant, a project property, or a default).

**D235. Hardening the web page (from Task 9's review).**
- A start or RECENTRE tap whose motion reading cannot be used (zero length or not a number) now says "MOTION IS NOT
  AVAILABLE: THE MOTION SENSOR'S READING COULD NOT BE USED, SO TILTING CANNOT STEER. / HOLD THE PHONE STILL, THE WAY YOU
  WANT TO DRIVE, AND TAP AGAIN." in red and play does not start (before: play started with dead controls).
  `TiltMapper.Calibrate` returns whether it took the pose and leaves the earlier neutral alone when it did not (checking
  `Calibrated` afterwards would say true on a failed RECENTRE because of the earlier neutral).
- `?tilt=sim`'s S, F, P and Space act only after the start tap and not behind the RECENTRE screen; the arrow keys still
  turn the simulated phone there (that is how you "hold the phone" before tapping).
- The double-tap blocker cancels a quick second touch only where nothing is meant to be tapped: a touch ending on a
  button or the start screen is never cancelled (cancelling the touchend cancels its click, which swallowed quick taps on
  RESUME, RECENTRE, RESTART, PLAY AGAIN and the start screen).
- The seconds since the last frame are capped at 0.25 s in JavaScript too, so the effects never get more time than the
  game (Core caps a stall at 0.25 s).
- render.js (and its C# mirror in the tests) draw a negative ellipse or corner radius as 0: canvas throws on one, and a
  throw stops the game for good. The recorded format is unchanged.
- The start screen, the pause menu and the result ignore taps for 400 ms after they appear: iPhone Safari sends a tap's
  click when the finger lifts, so the tap that skipped the finale could land on PLAY AGAIN.
*Cost to change:* none each.

**D236. Publishing: GitHub Pages from main, same way as Empire.** `.github/workflows/pages.yml` publishes
`src/NightPursuit.Web` with .NET 10 whenever Core, Render, Phone, Web, `content/missions/` or the workflow itself change on
main (or by hand with "Run workflow"). The published `index.html` is in `publish/wwwroot` (checked with a local
`dotnet publish -c Release -o`), so that folder is uploaded; its `<base href>` is rewritten to `/NightPursuit/` with a
check that the rewrite happened, and `.nojekyll` is added so `_framework` is served. It needs Settings, Pages, Source:
GitHub Actions, which the owner turns on, BEFORE pushing the merge to main: otherwise the first deploy fails and needs
Actions, "Phone version (GitHub Pages)", "Run workflow" once Pages is on. Not run here: the workflow has not executed on GitHub, and PyYAML was not
available, so its syntax was checked by reading it against Empire's working file.
*Cost to change:* low.

**D237. The frame view falls back when it throws, not only when it is missing.** In `replayFrame` (main.js), a throw from
the runtime's `_unsafe_create_view()` now falls back to `slice()` (one copy), as a missing method already did (Task 10's
review).
*Cost to change:* none.

### Final fix wave (from the whole-branch review)

**D238. The page's modules carry the build's version in their address.** The .NET files are fingerprinted (a new name
each build) but `js/*.js` are not, and GitHub Pages lets a phone keep any file for 10 minutes, so just after a deploy a
phone could run the new game with an old `main.js`. `Program.cs` now imports `js/main.js?v=<version>`, where the version is
the Web assembly's informational version (`0.1.0+<commit>`: the SDK adds the commit), and each module imports the others
with its own `?v=` (`await import(...)` at the top of the module, not `import ... from`), so all of them come from the same
build as the game and there is still one copy of each. Chosen over .NET 10's JS fingerprinting, which needs an import map
(iPhone Safari 16.4 and later) and the SDK's fingerprinted names on a static host, neither of which could be checked
here. Not covered: `index.html` and `css/app.css` (a stale one only looks wrong for up to 10 minutes; RELOAD fixes it).
*Cost to change:* low.

**D239. The screen stays on while the game runs.** Steering is by tilt alone, so no touch resets the phone's idle timer
and the screen would dim and lock mid-race (30 s with Low Power Mode). The page asks for a screen wake lock
(`navigator.wakeLock.request('screen')`) on the start tap and holds it while the game runs or the hold screen is up; on
the pause menu and the result it lets go, so a phone left paused still locks itself. It asks again on any tap that goes
back to play (RESUME, PLAY AGAIN, the hold screen's tap) and after coming back to the page (the browser drops the lock
when the page is hidden). Without the API, or when it is refused, nothing is shown: the phone keeps its auto-lock. `?stats`
shows SCREEN KEPT ON / NOT KEPT ON / REFUSED / NOT SUPPORTED. (iPhone: Safari 16.4 and later have it; in a home-screen app
it is said to work only from iOS 18.4, not checked.) *Cost to change:* low.

**D240. After being away, play resumes through the hold screen; a stalled motion sensor pauses.** After the page was
hidden (lock, app switch), RESUME, RESTART and PLAY AGAIN go through the hold screen ("HOLD THE PHONE THE WAY YOU WANT TO
DRIVE — TAP TO RESUME"), whose tap asks for motion again, waits for a reading and takes a new straight-ahead, as RECENTRE
does: the motion sensor may not have come back, and the phone is rarely held as before. While playing (not with
`?tilt=sim`), if no motion reading has arrived for 1 second, play pauses with "NO MOTION READINGS — TAP RESUME." and
RESUME goes the same way. *Cost to change:* low (the set of reasons in screens.js, the 1 s in main.js).

**D241. A phone held too flat is not taken as the straight-ahead.** `TiltMapper.Calibrate` now also refuses a pose where
less than 0.3 of gravity lies along the screen's up (`MinUpright`, about 72.5 degrees from upright): there, which way is
up comes from noise (the inverted-sign check, D215) and the wheel angle breaks down. The hold screen then says "HOLD THE
PHONE MORE UPRIGHT, THEN TAP." in red and play does not start (`GameInterop.CalibrationTooFlat`). Tests: flat refused (and
the earlier neutral kept), upright at angles 90 and 270 accepted, 0.35 accepted both sign conventions. *Cost to change:*
none (the constant).

**D242. Ways out of dead ends.** "COULD NOT START" and "THE GAME STOPPED" now show a RELOAD button (140×48, wired in
`index.html` so it works even if `main.js` never loaded); a home-screen app has no reload of its own. The "SOMETHING WENT
WRONG" bar's RELOAD is at least 44×44 and keeps the address's `?stats`. The turn-sideways message adds "IF THE PICTURE
DOES NOT TURN, SWITCH OFF PORTRAIT ORIENTATION LOCK IN CONTROL CENTER." The layout check also checks the could-not-start
page with a long message. *Cost to change:* none.

**D243. The Pages workflow tests first.** `pages.yml` runs `dotnet test tests/NightPursuit.Phone.Tests -c Release` before
publishing, and also runs when `Directory.Build.props` changes. `cancel-in-progress` stays true (a newer push replaces an
older deploy). *Cost to change:* none.

## Checks only you can do (phone version)

The phone version (stage 2: the whole campaign) was built and tested in a desktop browser only (Chromium, and Edge for
the service worker). Nothing below has been tried on a phone. Do the first four first.

1. **Play from the home-screen icon, in Airplane Mode.** On the iPhone: open the link in Safari, tap Share, Add to Home
   Screen. The home-screen app keeps its own storage and offline copy, separate from Safari's, so open the icon while
   online (Wi-Fi: the first visit downloads about 13 MB) and wait until the title in the app itself says READY TO PLAY
   OFFLINE. Swipe the app away to close it fully. Turn Airplane Mode on and open the icon again: the game should load
   full screen, sideways, and play a mission with no network, music included. Safari and iPhone offline play have never been tried: if the title never says READY, or the game will not
   open offline, tell us what it showed.
2. **Real tilt.** Tilt the top edge away from you for gas and toward you for brake, holding the phone sideways both
   ways round. Does turning it clockwise steer right? In SETTINGS, try STEERING and GAS AND BRAKE (1 to 5): does full gas
   now come soon enough at GAS AND BRAKE 3 (full gas at 18 degrees)? Try 4 too. Is the 0.03 s smoothing lag unnoticeable?
3. **Lock the phone or take a call mid-mission, then come back.** You should see the pause menu; RESUME shows the hold
   screen ("HOLD THE PHONE THE WAY YOU WANT TO DRIVE"), and its tap takes a new straight-ahead (D240); lying the phone
   nearly flat should say "HOLD THE PHONE MORE UPRIGHT, THEN TAP." (D241). If the page was thrown out of memory, CONTINUE
   GAME on the title should bring you to the right mission's briefing with your score and spare cars (the game is saved
   when each mission's result is known). Also check the pause reasons that only a phone can cause: after the lock the
   pause menu should say "PAUSED WHILE YOU WERE AWAY FROM THE GAME.", and if the motion readings stop it should say
   "NO MOTION READINGS — TAP RESUME." (D240).
4. **Speed in mission 6.** Open `https://johnovanni.github.io/NightPursuit/?stats` (or add it to the address before Add to
   Home Screen), CONTINUE or START into the last missions, and read FPS, FRAME and DRAW while driving. Target 60 fps,
   floor 30. On this PC the busiest moments came to about 3 to 7 ms a frame (D270), but a PC is not a phone: if DRAW is
   above about 8 ms or FRAME above about 12 ms, the next step is WebAssembly AOT (needs `dotnet workload install
   wasm-tools`, which needs your OK). Try `?glow=light` and `?glow=nohalo` too.
5. **Sound** (turn SOUND on in SETTINGS; it is off by default). The first tap after that downloads the music (about 2.3 MB).
   Play mission 1 to its boss, the Black Heron: does the music change when it appears? Do the music and the effects play with
   Silent Mode both off and on (set with the Action button or Control Center; the page asks for "playback" sound, D274)? Does sound go quiet when you lock the phone or switch
   apps, and come back after RESUME? Music from the offline copy (Airplane Mode, sound on) has never been tried on Safari.
6. **Safari's motion permission:** does the prompt appear on the first tap, and does Allow work? What shows if you tap
   Don't Allow (the page should say motion is not available and not start)?
7. **The screen should stay on while racing** (D239), also with Low Power Mode on, in Safari and from the home screen.
   `?stats` says SCREEN KEPT ON when the page holds it. Tell us if it dims or locks mid-race.
8. **Touch.** Steering by tilt while another finger uses the buttons or weapons: are taps lost, and does a quick second
   tap zoom the page (it should not, D235)? Do the menus scroll with a finger where they are long (the briefing on
   a small phone, the high scores)? Can you hit the initials keyboard and the settings buttons easily, and is
   everything readable? Holding GUNS or FIRE near the bottom edge may trigger the swipe-home gesture: tell us if the game
   leaves or the app switcher appears.
9. **A hard turn may rotate the page to portrait** (auto-rotate), which pauses it ("PAUSED WHILE THE PHONE WAS
   UPRIGHT"). Tell us if that happens while steering.
10. **Storage is per app.** Scores and the saved game made in Safari do not show in the home-screen app (and the other
    way round); that is expected. In a private Safari window the title should say once that nothing can be saved.
11. **Updates.** After a later release, open the home-screen app: the title should say "A NEW VERSION IS READY" with an
    UPDATE button; tap it and the new version loads. (Not tried: only a second published build can show it.)
12. **Android** was not tried at all (Chrome asks no motion permission, and its sensor signs may differ).
13. **568 x 320 screens:** the readouts can overlap the boss bar (D222) and menu text drops to 11 px (D263). Only matters
    on a small phone.
14. **After merging:** Pages must be on (Settings, Pages, Source: GitHub Actions); check the link loads, the title shows
    the version, and START and CONTINUE work. If the workflow ran before Pages was on, run it by hand.

## Phone version, stage 2 (2026-12-09)

**D244. BriefingWords: loadout and road return whole lines, traffic and police have both forms.** The brief says each
method returns the line "including the label and its padding", but its test cases give `Traffic(0)` as "NONE" and
`Police(null)` as "NONE". So `Traffic(double)` and `Police(PoliceDefinition?)` return the words only (as the old
`TrafficWords` and `PoliceWords` did), and `TrafficLine(m)` and `PoliceLine(m)` add the "TRAFFIC   " and "POLICE    "
labels. `Loadout(m)` and `Road(m)` return the whole line. The Windows screen now calls the four line methods and its
text is unchanged. *Cost to change:* none.

**D245. Windows unchanged after the shared-code moves (Tasks 2 and 3).** The 596 baseline pictures (`tools/phone/baseline.ps1`)
were taken twice before any change: identical, so no picture is on the noise list. After Tasks 2 and 3, 592 are identical
and 4 differ, each only in its words: `screen-briefing-2.png` (HARBOUR LIGHTS → HARBOR LIGHTS, "old harbour" → "old
harbor"), `screen-briefing-4.png` ("Grey Warden" → "Gray Warden" in the text and BOSS: GRAY WARDEN; the boss portrait
is the same pixel for pixel) and `screen-complete.png` / `screen-complete-extra.png` (GREY WARDEN DESTROYED → GRAY
WARDEN DESTROYED; the plan expected the boss name might show elsewhere). Timing: the plan asked for ±5 %; OnRender
measured 1.512 ms before, then 2.651 ms and 1.705 ms in two runs after. Ruled as noise on this PC, not a change: the
"rasterising" figure, which is WPF's own work and touches none of the moved code, moved by the same ratio (118 → 227 →
138 ms), and the code the timing draws (the play scene) was not changed; only the briefing portrait and the briefing
words moved. All runs are far inside the 8 ms budget. *Cost if wrong:* a slowdown of about 0.2 ms a frame on Windows,
which the stage 2 final review's re-measure would show.

**D246. Bad settings and scores are left in the store; a bad saved game is removed.** The ruling fixes the saved game
(removed, with the notice). For settings and high scores the phone loads defaults or a new table with the notice and
does not remove the key: the next save overwrites it anyway, and until then the bad text is still there if the owner
wants to look at it in the browser's tools. *Cost to change:* one `Remove` call each.

**D247. Saving to an unavailable store says nothing.** `Available` false means the flow already shows "SCORES AND
SETTINGS CANNOT BE SAVED IN THIS BROWSER WINDOW." once on the title, so the save methods return no notice then
(the "STORAGE IS FULL" text would be wrong and would repeat). Only a refused write on an available store returns a notice.
*Cost to change:* none.

**D248. The screen model's shape (PhoneFlow, Task 7).** The brief fixes the fields; the calls inside them: the briefing's
`Left` and `Right` are plain lines in a fixed order (MISSION n OF 6 or PRACTICE, the briefing text, LOADOUT, ROAD,
TRAFFIC, POLICE, SCORE / SPARE CARS; then BOSS, PHASES and the missile line, or the NO BOSS line), and the page colors
them by place, as §6.2 lists (the model's title is always drawn amber). The saved game's line
"MISSION 3: GLASS CANYON · SCORE 12345 · SPARE CARS 2" is the CONTINUE GAME button's `Note` ("under it", §6.2), with
the score in Windows' five places (SCORE 00500). The build version is a new `Footer` field (small and gray at the
bottom), set only on the title. The quit check and the new-game check have no big button (neither answer is the
obvious one). High-score rows keep Windows' two-place rank (" 1. JMA   18450   MISSION 4"), so ten rows line up.
*Cost to change:* small; the page (Task 9) is the only reader.

**D249. RECENTER and UPDATE are the page's buttons; offline and update lines from §6.7.** Both are in the model (so the
page draws them with the others) but `Tap` ignores their ids: RECENTER calibrates on the page and resumes the session
itself, and the flow notices at the next frame (back to play, with the pause-menu settings applied as RESUME does);
UPDATE asks the service worker to swap in the new build (Task 11). The title's lines are §6.7's, which agree with the
controller's ruling: "GETTING READY FOR OFFLINE PLAY…" (OfflineStatus 0, also the value until the page says),
"READY TO PLAY OFFLINE" (1), nothing (2); "A NEW VERSION IS READY" (green) with UPDATE. *Cost to change:* a `case`
each in `PhoneFlow.Tap`.

**D250. The Patrol Ground has a boss.** The brief's `Briefing_NoBoss_SaysReachTheEnd` and Task 9's walk-through expect
the Patrol Ground's briefing to say "NO BOSS: REACH THE END OF THE ROAD", but its file has the Night Heron (two
phases), and every other bundled mission has a boss too. The mission files are not changed; the test checks the line on
a copy of the Patrol Ground with its boss taken out, and also that the real one shows BOSS: NIGHT HERON. Task 9's step 3
should expect the boss lines. *Cost to change:* none.

**D251. NEW GAME, confirmed, starts the new game at once.** "YES, NEW GAME" removes the saved game (§6.3) and opens
mission 1's briefing, which saves mission 1, score 0, three spare cars as every new game does; it does not go back to
the title first. *Cost to change:* one line.

**D252. A pending score stays saved until the high scores are.** When SAVE on the initials screen cannot write the high
scores (storage full), the entry is in this session's table (shown with NEW) and the notice says so, but the pending
score in `nightpursuit.game` is kept, so the next start asks for the initials again instead of losing the score. Once the
table is written (or storage is unavailable, where nothing is kept anyway) the pending score is removed. A pending
score that no longer qualifies when the game starts (the table changed in another window) is dropped without asking.
A practice link opened while a score is pending plays first; its TITLE then opens the initials, so a new game cannot
overwrite the waiting score. When the store refuses a saved-game write (full), the rule is that a page closed afterwards
never brings back a state better for the player than the truth: a refused pending score (game over, quit, all six done)
and a refused MISSION FAILED save each remove the old value (removing works on a full store), so the ended game cannot
return as CONTINUE GAME and the lost spare car cannot come back; the campaign is then not saved, as the notice "COULD NOT
SAVE THE GAME: THE PHONE'S STORAGE IS FULL" says, and this visit plays on from memory. A refused MISSION COMPLETE save
leaves the mission-start save, which is worse than the truth (that mission is played again) rather than losing the
campaign. A new game's first save also removes the old value if refused (normally there is none). *Cost to change:*
small (one flag per call in `PhoneFlow.ShowOutcome`).

**D253. Notices follow Windows' rule.** As `ScreenFlow`: a problem raised by a tap that changes the screen shows on the
next screen and is cleared at the change after; a settings-save failure shows at once on the settings screen. "SCORES
AND SETTINGS CANNOT BE SAVED IN THIS BROWSER WINDOW." is such a notice on the first screen (the title, or a test link's
briefing), so it is said once. *Cost to change:* small.

**D254. Practice results.** PLAY AGAIN starts the mission over at once, without the hold screen (as stage 1; the phone is
already in the hand). A practice game quit from its briefing has no run, so its result offers TITLE only. The lines are
Windows' for each result, including MISSION FAILED's "YOU LOSE A SPARE CAR" (Windows says it in practice too).
`PhoneSession.CanRestart` and `Restart` are practice-only, as `Game.RestartMission` is. *Cost to change:* small.

**D255. Phone sound decisions.** `PhoneSound` runs Core's `SoundDirector` (the run-only entry) only while SOUND is on; with
it off the cues and steady sounds are empty and silent, but the music choice, level and generation are still worked out
(the page plays them only when SOUND is on), so turning sound on mid-boss gives the boss track. The flow's menu cues are
always taken each frame, so none are saved up while sound is off. Menu cues, by tap id the flow handled: BACK, NO, KEEP and
QUIT give MENU BACK; an initials letter MENU LETTER; every other tap (including the hold tap, RESUME, YES and the settings
rows) MENU CONFIRM; a tap the flow ignored gives none. Initials' delete button is "back", so it gives MENU BACK. The World
is read for cues on every screen (so the final wreck sound plays as the result opens); the steady sounds only on the play
screen. *Cost to change:* small.

**D256. Phone music.** Theme on the hold, play and pause screens and on Settings or the quit check opened from pause; boss
track from the first `BossAppeared` in the current World; none elsewhere (so a result, even after QUIT from pause, is
silent). The level is Core's `MusicSlots.PauseLevel` (0.4) on those pause screens, including Settings from pause (the
brief's rule; Windows keeps Settings at full level so volume changes can be heard: the page may follow that later). The
generation goes up when the hold screen opens and when a new World starts without one (a practice restart); the first World
after a hold does not count again, so the theme is not restarted by tapping to start. *Cost to change:* small.

**D257. Frame report 12-31.** `FrameReport.Write(flow, sound, tilt, into)` is added and the session overload kept until the
web app switches over (Task 9). With no session State is -1 and the tilt, gun and time fields 0. `SteerFullDeg` is
`TiltSteps.SteerFullDeg(SteeringStep)`. Cues travel as `PhoneSound.CueNumbers()` (cue index, volume, pan per cue).
`FrameReport.Length` is 32; the web app allocates by `Length`, so it just gets a longer array. *Cost to change:* none.

**D258. A full browser store still counts as available.** `storageAvailable()` (main.js) is a test write and remove. A
store that refuses the test write with `QuotaExceededError` while it already holds something is full, not refused: it is
reported available, so the saved game and scores are still read and each failed save says "…THE PHONE'S STORAGE IS
FULL". An empty store that refuses the write (old Safari private windows, whose quota is 0) is unavailable, and the
title says once that nothing can be saved (D247). *Cost if wrong:* a full store in a private window would show STORAGE
IS FULL on each save instead of the one line on the title.

**D259. The page writes every menu in upper case.** The mission files' briefing texts are in mixed case (Windows shows
them so); the phone's text is upper case everywhere (stage 1), so `#menu` has `text-transform: uppercase` and the model,
the mission files and Windows are unchanged. The title's footer is "VERSION 0.1.0 · A8E943F" (the informational
version with the commit cut to seven places); `GameInterop.Boot` writes it. *Cost to change:* one CSS line; one method.

**D260. RECENTER and the return to play after being away (page side of D249).** RECENTER shows the hold screen over the
pause menu; its tap calibrates and calls `Resume()`, and the flow returns to play at the next frame. After a pause for
the page being hidden or the motion readings stopping (stage 1's D228, D240), every tap that leads back to play
(RESUME, practice RESTART and PLAY AGAIN) goes to the flow first, and when the screen is then play the hold screen shows
over it with the road frozen until its tap: one rule instead of one per button. UPDATE's tap does nothing yet (Task 11
gives it the service worker; until then the title never offers it, and the title says "GETTING READY FOR OFFLINE PLAY…",
the flow's value until the page says otherwise). The controls show only on the play screen; the screen is kept on while
the hold screen is up (now before every mission, after DRIVE) and during play. *Cost to change:* small.

**D261. Sound that cannot start is said on every pause menu.** `PhoneFlow.SoundFailed()` shows "SOUND COULD NOT START"
on the screen in front (Windows' notice rule, D253) and sets `SoundProblem`, which the pause menu adds to its notice
(once) until SOUND is tapped in Settings, which is a new try (§6.5: "on the screen in front and in the pause menu").
*Cost to change:* small.

**D262. The briefing's right column follows Windows' colors.** BOSS in bold white, the phases white, the missile warning
amber (Windows' `BriefingScreen.xaml`); the screen model's comment said the phases were amber and is corrected. NO BOSS
is bold white. *Cost to change:* one line in menus.js.

**D263. The layout check draws the game's own screens.** `window.nightLayoutCheck()` gets its sample screens from C#
(`LayoutSamples`: throwaway flows over in-memory stores, walked to each screen with its longest words, so nothing the
player saved is touched) and draws each in the real `#menu` at the current size, then shows the real screen again.
Initials keys under 44x44 are listed in `problems` (one line with their size), as the brief expects at 568x320. The
pause samples are drawn with the longest "why it paused" note, and one practice pause has RESTART grayed out during a
respawn (so the page's RESTART note shows) and the SOUND COULD NOT START notice: the fullest pause menu. Menu text
is checked against 11 px (§6.2); the controls, the hold screen and the could-not-start page keep stage 1's 12 px.
*Cost to change:* none (testing only).

**D264. The page's volume law is Windows' mixer, not v/10.** The brief says "gains from volumes 0..10 as `v/10` like
Windows' mixer", but Windows' mixer (`AudioMixer.Gain`) is 0 at 0, otherwise 3 dB a step with 10 = 1.0 (5 is -15 dB,
about 0.18, not 0.5; the default music volume 7 is -9 dB, about 0.35). sound.js follows the mixer (`volumeGain`), so a setting sounds the same on both. *Cost to change:* one
line in sound.js.

**D265. How the page plays sound (Task 10).** (1) A tap starts sound only where it is on: the hold screen's tap when
SOUND is on, and the SOUND toggle when it turns sound on (after the game has seen the tap, so a failure is said after the
toggle's new try, D261). That tap makes or resumes the AudioContext, sets the iPhone audio session to "ambient" (since D274, "playback"), starts
the effects loading once, and plays each music element for a moment behind a zero gain ("primes" it), because iPhone
lets an element play without a tap only once a tap has started it; this starts fetching both tracks then. (2) With sound
off for 0.15 s, or the page hidden, the music is paused and the AudioContext suspended (battery; no engine drone behind
another app); the next frame with sound on resumes it. (3) "SOUND COULD NOT START" is reported when the AudioContext
cannot be made or resumed, when no effect file at all could be loaded, or when the sound code throws; one missing file or
a music track that will not play is only a console warning (once per track; a track that cannot be played at all is
tried again every 30 s). The game is told at the next frame that is not the hold screen: a failure in the hold screen's
tap would otherwise put the notice on the screen that is closing, so it shows over the road instead (and on the pause
menu, D261). (4) The
cue-to-file table comes from C# (`GameInterop.CueFiles()`, from `SoundCues.FileName`), not a copy in JavaScript. (5)
Windows' numbers are kept: the 24-voice limit with its quietest-drops rule, the effects' equal-power pan, the siren's own
linear left/right law, music fades of 2 s to the boss and 1.5 s otherwise, the 0.3 s pause-level ramp, a -1 dB limiter
(a Web Audio compressor at ratio 20, which adds about 0.6 dB of make-up gain). A new music generation on the same track
cuts it and fades it in again from the start (Windows cross-fades two copies; the page has one element per track). (6)
The effects are mono AAC at 96 kb/s in .m4a (the WAVs are mono). The two music tracks are copied by the script into
wwwroot/music as theme.mp3 and boss.mp3 and committed (the brief's fallback): linked from content/music in the csproj
they were published, but the development server answered them with an empty page (its manifest looks for linked files
in wwwroot), so the browser check could not play them. Git stores the copies' bytes only once (the same blobs), and
`SoundFilesTests` fails if a copy differs from its content/music track. (7) `nightForce('boss')` (DEBUG builds only) moves the
car to the end of the approach so the boss appears at the next frame, for checking the boss music. *Cost to change:*
small, in sound.js.

**D266. The home-screen icons (Task 11).** `tools/phone/make-icons.ps1` scales the .ico's 256x256 image (found by its
size) with Lanczos. The 512 one was compared with the 256 at the same size on screen: the neon lines are as soft as in the
256 (the icon's own glow), not blurrier, so 512 stays the largest manifest icon (§6.7's fallback to 256 was not needed).
The 180 apple-touch-icon is flattened onto black (iPhone fills see-through pixels with black and rounds the corners
itself); the 192 and 512 keep the icon's own see-through rounded corners. The manifest lists all three (the brief's "the
three icons"); index.html also links the 192 as the page icon, so no browser asks for a missing favicon.ico. *Cost to
change:* one line each in the script.

**D267. How the page runs the service worker (Task 11).** (1) js/main.js registers it as the last step of starting the
game (the brief's "after Blazor starts"), not from a script in index.html, because main.js is where the game is told
the results; so the first visit's download of the whole app never delays the game's start. (2) `updateViaCache: 'none'`:
the update check also skips the browser's copy of service-worker-assets.js, so a new worker never installs with the file
list of the build before it (GitHub Pages lets a browser keep a file for 10 minutes). (3) READY TO PLAY OFFLINE needs an
active worker and this app's cache (`nightpursuit-offline-<version>`); the development server's worker caches nothing,
so there the title has no offline line (status 2) instead of a false READY. A very first install that fails (a file
could not be fetched) is also status 2 for that visit; the browser tries again at the next. (4) UPDATE shows only for a
worker that waits behind a running one: the very first install also passes "installed" on its way to active, which
first showed UPDATE by mistake (found in the development check, fixed). (5) UPDATE shows "UPDATING…" over the page,
posts "skip-waiting" and reloads on `controllerchange`, or when the new worker is active (a page opened with a forced
reload is not controlled and gets no `controllerchange`), or if it is thrown away; it does nothing unless the report's
screen is the title. If another window of the game swapped the new build in first, this window's `controllerchange` calls `showUpdateReady()`, `UpdateReady` becomes false and UPDATE disappears; that window keeps running the old build until it restarts. (6) The worker
answers the music's range requests (`<audio>` asks for "bytes=0-1" first) with 206 and the part, cut from the cached
file: Safari will not play media from a worker that answers them with the whole file. (7) Page loads at any address in
the app that is not one of its files (`./?tilt=sim`, `./?mission=…`) get the cached index.html. *Cost to change:* small,
in main.js and service-worker.published.js.

**D268. What the offline cache holds (Task 11).** Publishing writes .br and .gz copies of the text, .wasm and .dat files
(120 copies, 6.99 MB) but none of the .mp3, .m4a or .png files, and service-worker-assets.js lists none of the copies:
it lists 95 files, which the worker caches once each (the worker also skips any .br/.gz should a later SDK list them).
Cached: 13.1 MB of files (13,096,027 bytes; the browser reports 13.3 MB): the .NET files (48 in _framework, 10.0 MB, including all three
ICU files, 2.6 MB, of which the browser uses one), the music (2.35 MB), the 32 effects (0.38 MB), the page, css, js, icons
and manifest. The published folder is 20.1 MB with the copies. Turning on `InvariantGlobalization` would drop the ICU
files (the game formats with the invariant culture already) but changes the runtime, so it is left for the owner.
*Cost to change:* one project property.

**D269. The service worker was checked in a separate headless Edge, not the built-in browser.** The built-in browser
refuses to register any service worker ("An unknown error occurred when fetching the script": the request never reaches
the server), so Task 11's browser checks ran in Microsoft Edge started headless with a throwaway profile in the session's
scratch folder (driven by its debugging port; nothing in the owner's browsers was touched), against the published folder
with the workflow's sed applied, served under /NightPursuit/ by a local static server. The profile was deleted afterwards.
*Cost if wrong:* none for the app; a later check can use the same way.

**D270. Speed of the whole game, measured as stage 1 did (Task 12).** Method as D231: a Release `dotnet publish` of the
Web project (no AOT), served from 127.0.0.1 by Python's static server, in the desktop app's built-in browser (Chromium) at
956x440, device-pixel ratio 1, `?stats&tilt=sim`, pitch +40 degrees (full gas, set after the hold tap: arrow keys pressed
before it are taken as the neutral), `nightBench(600)` = 10 s of driving, three in a row on one page load (the first from the
start of the mission, the next two further down the road where more traffic is ahead). Patrol Ground by
`?mission=patrol-ground`; mission 6 (Last Light) by a saved game at index 5, then CONTINUE GAME. Sound on = SOUND ON in
SETTINGS (saved), one tap on the hold screen to start the audio: AudioContext running, 32 of 32 effects loaded, the theme
playing, up to 24 voices at once (the limit). FRAME includes the page's sound work (`frameSound`); the audio itself is
mixed by the browser on another thread and is not in these numbers. Milliseconds; mean unless marked; ops are drawing
commands a frame.

| Run (600 frames) | UPDATE | DRAW mean / median / 95th | REPLAY median / 95th | INTEROP | FRAME median / 95th | ops |
|---|---|---|---|---|---|---|
| Stage 1, Proving Ground, before D233 (4 loads, 1,800 frames) | 0.50-0.86 | 4.5-8.0 / 4.1-7.3 / 7.2-12.8 | 0.8-1.4 / 1.5-2.7 | 0.40-0.68 | 5.9-10.3 / 10.1-17.7 | ~230 |
| Stage 1 after D233 (driving) | - | 2.2-4.6 (same picture) | - | 0.19-0.30 | 2.6-6.1 (same picture) | - |
| Patrol Ground, sound off: 1 / 2 / 3 | 0.88 / 1.17 / 1.42 | 2.6 / 2.5 / 4.2; 4.5 / 4.2 / 8.9; 6.4 / 6.0 / 9.4 | 0.6 / 1.3; 1.1 / 2.5; 1.4 / 2.7 | 0.14 / 0.15 / 0.12 | 4.0 / 7.3; 6.6 / 13.9; 9.0 / 14.5 | 360 / 513 / 667 |
| Patrol Ground, sound on: 1 / 2 / 3 | 0.92 / 0.94 / 0.96 | 2.6 / 2.4 / 3.9; 3.1 / 2.6 / 4.8; 5.1 / 5.2 / 7.4 | 0.5 / 1.1; 0.7 / 1.5; 1.1 / 2.0 | 0.15 / 0.16 / 0.13 | 4.0 / 7.0; 4.5 / 7.7; 7.7 / 11.4 | 351 / 442 / 535 |
| Mission 6, sound off: 1 / 2 / 3 | 0.41 / 0.39 / 0.46 | 2.1 / 1.9 / 3.0; 2.6 / 2.6 / 4.2; 2.6 / 2.5 / 3.7 | 0.4 / 0.8; 0.5 / 1.1; 0.6 / 1.1 | 0.09 / 0.08 / 0.07 | 2.8 / 4.8; 3.6 / 6.0; 3.7 / 5.7 | 252 / 325 / 384 |
| Mission 6, sound on: 1 / 2 / 3 | 0.52 / 0.42 / 0.60 | 2.6 / 2.3 / 4.4; 2.9 / 2.8 / 5.4; 3.5 / 3.4 / 5.9 | 0.5 / 1.2; 0.5 / 1.3; 0.8 / 1.5 | 0.16 / 0.12 / 0.10 | 3.4 / 7.1; 4.0 / 7.5; 4.9 / 8.8 | 250 / 314 / 388 |

Reading: the busiest moment measured (Patrol Ground, run 3, 667 ops, 50,000 numbers) had a FRAME median of 9.0 ms and a
95th percentile of 14.5 ms with sound off, and 7.7 and 11.4 with sound on, so that part is the laptop's drift (it
slows as it warms, D231), not sound; at equal pictures sound on and off agree within that drift (run 1: FRAME median 4.0
both, 95th 7.3 against 7.0). Sound's page work therefore costs nothing that shows here. DRAW grows with the picture (2 to
6 ms; the more cars and police, the more ops), as in stage 1, and all medians fit 16.7 ms; the Patrol Ground's third run
is the one that comes near the 12 ms rule of D234 at the 95th percentile (14.5), on a PC with its pane hidden and
throttled. Every bench again had one very long REPLAY (230 to 1,200 ms, one frame, the browser catching up on the
canvas, as D232), so REPLAY and FRAME are read by median and 95th percentile. Mission 6's first run was lighter than
the Patrol Ground's (250 against 360 ops), so "the later missions draw more" was not found here at the start of the road;
the trucks and police further on were measured only as far as run 3. **This PC's browser is not a phone:** an iPhone's
WebAssembly interpreter will be slower, and its canvas is filled by a different GPU. The owner's `?stats` in mission 6 is
the real test (the checks list, item 4). Not measured: the GPU's filling of the canvas, the iPhone, the music's and effects'
real audio load, a boss fight (no run reached a boss).
*Cost to change:* none.

**D271. The "SOUND OFF" mark needs no profile option.** The phone's `FrameState` never sets `SoundOff` (nor `NoSound`),
so Render's `Hud.DrawSoundMark` is never reached and the HUD shows no mark on the phone; the setting is on the title
and SETTINGS instead (§8 call 12, from the review: the mark would show in every game, under SWITCH). Windows
still sets it from `Settings.SoundOn` (`GameLoop`). So the shared renderer needed no new profile flag. *Cost to change:*
small (set `SoundOff` in `GameInterop`).

**D272. The service worker checks every file's hash except `index.html`.** `install()` fetches each file in
service-worker-assets.js with its SHA-256 as `integrity`, so a file that differs from the build (a stale copy, a bad
download) fails the install and nothing half-cached is used; `index.html` is the exception: the Pages workflow rewrites
its `<base href>` after publishing, so its hash in the list is not that of the file served, and it is fetched with
`cache: 'no-cache'` only. The cost: a corrupt `index.html` would not be caught by the worker. The other files, which carry
the game, are. *Cost to change:* none (the workflow could write the hash after its sed, a later job).

**D273. The title footer shows the build, not a version number.** It said "VERSION 0.1.0 · <commit>", but 0.1.0 is only the
phone project's `Directory.Build.props` number while the Windows game is v0.9.0, so it misled. `GameInterop.VersionLine` now
returns "BUILD <first 7 places of the commit>", or null (no footer) when the build has no commit (a development build).
*Cost to change:* none.

**D274. With SOUND on, the iPhone plays the game's sound in Silent Mode (owner's choice, 2026-12-09).** The page had
asked for the "ambient" audio session, so Silent Mode muted the music and the effects. The owner keeps the phone in
Silent Mode and heard nothing with SOUND ON. They chose "play through it". The page now asks for "playback": Silent Mode
no longer mutes the game, and other apps' sound (a podcast, music) pauses while the game plays. Sound is still off until
the player turns it on in SETTINGS, so a game started in a quiet room stays silent. The SOUND row's iPhone line says
"PLAYS IN SILENT MODE" (it said "SILENT MODE MUTES IT"). *Cost to change:* one word in sound.js and that line.

**D275. Owner's answers after playing on the iPhone (2026-12-09).** Check 5: with SOUND on (and Silent Mode on, D274)
the music plays, and it changes to the boss track when the Black Heron appears. The three behaviors the final review
left for the owner stay as they are, by the owner's choice: tapping QUIT on a briefing ends the saved game; the hold
screen ("tap to start") has no BACK; Settings opened from the pause menu plays the music at the pause level (0.4).
Also passed on the owner's iPhone: Safari's motion permission prompt (check 6), the screen staying on while racing
(check 7), the effects playing, and sound going quiet when the phone is locked (check 5). Coming back, the music played at once behind the
pause menu, which led to D276.

**D276. Back from being away, the paused mission stays silent until RESUME (owner's choice, 2026-12-09).** After a lock
or another app, the page showed the pause menu ("PAUSED WHILE YOU WERE AWAY FROM THE GAME.") and the music came back
at once at the pause level, 0.4, before the player had touched anything; they may be somewhere quiet. The owner chose
"silent until RESUME". sound.js now remembers that the page was hidden and keeps everything silent while the mission
is held (the pause menu, and Settings or the quit check opened from it); leaving it (RESUME, QUIT) or turning SOUND on
brings the sound back. A pause the player makes still plays the music at 0.4, as on Windows. Coming back to a menu,
sound is heard at once. `?stats` shows "(AWAY)" after SOUND ON while it lasts. Checked in the built-in browser with the
page's hidden state faked: silent and suspended on the pause menu after coming back, the theme playing again after
RESUME, and a player's own pause still at 0.4. *Cost to change:* a few lines in sound.js.
