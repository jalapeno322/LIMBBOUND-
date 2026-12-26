# LIMBBOUND: Phase 1 locomotion prototype

This drop covers the first milestone from the brief: a playable arm-based locomotion
prototype in a test arena. It does not yet include the facility, the four game modes,
networking, art, or hand tracking.

**Status: not compiled or run.** The sandbox used to write this has no Unity or C# compiler,
so the scripts are untested. The first step is to compile, then test each system in order (see
"Test plan"). The code targets Unity 6 (6000.0+) and the Unity XR input API used by the OpenXR
runtime on Quest 3S.

## What is implemented

| Priority | System | Script |
|---|---|---|
| 1 | Controller and headset tracking, grip with hysteresis | `VRInputSource.cs` |
| 2 | Arm physics: each hand is a rigidbody that follows the controller and collides with the world | `ArmHand.cs` |
| 3 | Surface detection: per-surface grippable, grab strength, release boost | `SurfaceProfile.cs`, `ArmHand.cs` |
| 4 | Push-based movement: grab a surface and push into it, which pushes you away | `ArmHand.cs`, `PlayerBody.cs` |
| 5 | Stretchable arms: hand travel beyond about 0.55 m is multiplied, so reach is roughly 2x | `ArmHand.cs`, `ArmStretchVisual.cs` |
| 6 | Climbing, slingshot and swinging: pulling the body toward the anchor, momentum kept on release | `ArmHand.cs`, `PlayerBody.cs` |

Support: `PlayerBody.cs` (body, ground probe, drag, speed cap, optional smooth turn),
`LocomotionDebugHUD.cs` (desktop readout), `LocomotionTestArenaBuilder.cs` (editor menu).

### How the locomotion works

- Each hand's target is the controller position relative to a shoulder anchor, scaled by the
  stretch curve. The hand is driven with velocity, so walls stop it.
- Holding grip while a hand touches a grippable surface anchors the hand to that point.
  The body is then pulled toward the anchor with a velocity target of `error * pullGain`, where
  `error = anchor - controllerTarget`. Consequences:
  - Push into a wall past the anchor: the error points away from the wall, so you move away from it.
  - Pull the controller back: the error points at the wall, so you move toward it (climb,
    slingshot).
  - Hang from a bar: gravity and the same pull produce a swing that damps out.
- Letting go keeps the body's current velocity, which is where the momentum comes from.
  Bounce pads add a `releaseBoost` impulse on release.
- Ground friction is zero on the body (it slides along walls), and horizontal drag applies only
  while standing and not gripping (so you don't skate).
- Hands ignore each other and their own body (layer collision matrix in `PlayerBody.Awake`).
- No joystick locomotion. The only stick use is optional smooth turn on the right thumbstick,
  which can be turned off with `PlayerBody.smoothTurn`.

## Folder layout (what goes where)

```
Assets/
  LIMBBOUND/
    Scripts/
      Locomotion/
        VRInputSource.cs        <- XR poses, grip, stick
        PlayerBody.cs           <- physical player capsule, moves the XR Origin
        ArmHand.cs              <- one hand (used twice: Left and Right)
        SurfaceProfile.cs       <- component for environment objects
        ArmStretchVisual.cs     <- line drawn from shoulder to hand
      Debugging/
        LocomotionDebugHUD.cs   <- desktop-only text readout
    Editor/
      LocomotionTestArenaBuilder.cs   <- MUST be inside an Editor folder
```

`Editor/` must be a folder named exactly `Editor`, or the menu item will not appear.

## Unity setup

1. **Create the project.** Unity 6 LTS (6000.0+), Android build target, 3D template (URP or
   Built-in; both work).
2. **Install packages** (Package Manager, Unity Registry and the Meta/Unity asset stores):
   - XR Plug-in Management
   - OpenXR Plugin
   - Meta XR SDK (Core), for Quest support (use the latest version the Meta docs recommend)
   - XR Interaction Toolkit, only if you want its "XR Origin (XR Rig)" prefab. Meta's
     OVRCameraRig also works. Either root is fine as long as its name contains "XR Origin"
     or "OVRCameraRig".
3. **XR settings.** Edit > Project Settings > XR Plug-in Management:
   - Android tab: check OpenXR.
   - Under OpenXR, enable the Meta Quest feature group (for Quest 3S).
   - Interaction profiles: add Meta Quest Touch Plus (or Touch Pro) controller profile.
4. **Build settings.** Android, Texture Compression ASTC, Architecture ARM64, Scripting Backend
   IL2CPP, Minimum API Level 32 or higher.
5. **Copy the `Assets/LIMBBOUND` folder** from this package into your project's `Assets/`.
   Wait for the compile to finish and fix any error in the Console before continuing.
6. **Scene.** Delete the default `Main Camera`. Add an XR Origin rig to the scene at the origin
   (0, 0, 0). On the XR Origin's tracking setting, use **Floor** tracking origin mode.
7. **Build the arena.** Menu LIMBBOUND > Build Locomotion Test Arena.
   - This creates the layers `PlayerBody` and `Hand` automatically if they are missing.
   - It creates `LIMBBOUND_Player` (with `PlayerBody`, `VRInputSource` and the debug HUD),
     `LIMBBOUND_LeftHand` and `LIMBBOUND_RightHand`, and the arena geometry.
   - It assigns the XR Origin to `PlayerBody.xrOrigin`. If the Console warns that no XR Origin
     was found, drag the rig into that field by hand.
8. **Run.** Press Play with Quest Link or Air Link on a desktop, or build and run on the Quest 3S.
   The debug HUD is drawn on the desktop Game view only; it does not appear inside the headset.

### Arena layout

| Object | Surface behaviour |
|---|---|
| Floor, Ceiling, four walls | Default grippable |
| Climbable_Wall (x=8) | `grabStrength` 1.2, pulls harder |
| Pillar (x=4, z=-6) | Grippable, for orbiting and slingshot |
| Swing_Bar (y=4, z=10) | Grippable, for swinging |
| Ice_Pad (x=-8, z=4) | `grippable = false`: stand on it, you can't grab it |
| Bounce_Pad (z=-12) | `releaseBoost` 6: release a grip here to be launched |
| Ramp (x=-8, z=-6) | Plain ramp |

## Tuning (Inspector, on LIMBBOUND_LeftHand / RightHand and LIMBBOUND_Player)

| Setting | Default | Effect |
|---|---|---|
| ArmHand.comfortReach | 0.55 | Real arm length before stretching starts |
| ArmHand.stretchFactor | 5 | 5 is about 2x reach; 8 is about 3x |
| ArmHand.maxReach | 2.5 | Hard cap on reach (m) |
| ArmHand.pullGain | 6 | Higher means snappier pulls |
| ArmHand.maxPullSpeed | 12 | Caps pull and push speed (m/s) |
| ArmHand.pullResponse | 8 | Higher means stiffer. Too high will oscillate |
| PlayerBody.maxBodySpeed | 14 | Caps total body speed (m/s) |
| PlayerBody.groundDrag | 8 | Horizontal stop rate on the ground |
| SurfaceProfile.releaseBoost | 0 / 6 | Launch on release |

If the body vibrates when hanging, lower `pullResponse` first. If pushes feel weak, raise
`pullGain`.

## Test plan (run in order; do not move on until a stage passes)

1. **Tracking.** Put on the headset. The HUD should show `touching` and `grabbing` as false.
   Move each controller. Pass: the stretch line (`*_StretchLine` in the Hierarchy) follows
   your hands in the headset.
2. **Arm physics.** Hold each hand at your side, then walk it into the floor and a wall.
   Pass: the hand stops at the surface and does not pass through it. It moves freely in air.
3. **Surface detection.** Touch the Ice_Pad with grip held (no grab should occur), then touch
   the Climbable_Wall with grip held. Pass: HUD says `grabbing: True` only on the wall.
4. **Push.** Stand next to the Climbable_Wall, grab it, then push your controller into it.
   Pass: you move away from the wall. Release and the momentum carries you a little.
5. **Stretch.** Reach to the far side of the arena without moving your body. Pass: the arm
   line thickens and turns orange beyond about 0.55 m of real arm travel, and the hand reaches
   about 2x further than your arm could.
6. **Climb and swing.** Grab the Climbable_Wall high up and pull your controller down.
   Pass: you rise. Grab Swing_Bar, step back and let go. Pass: the swing decays and releasing
   at speed carries you forward. Grab the Bounce_Pad and release: you should be launched.

Log what fails in the Console. Note the HUD values when it fails: speed, grounded, grabbing.

## Known limitations and next steps

- **Hand tracking is not yet wired.** This uses controllers. Replace `VRInputSource`'s internals
  with XR Hands joint data (wrist pose) when you're ready.
- **No networking.** Multiplayer comes after the single-player feel is right.
- **Visuals are placeholders** (spheres and a line). No Gorilla Tag assets, characters, maps or
  sounds are used anywhere. All code here is original.
- **Not yet built:** the underground facility, the four modes, horror systems, optimisation
  passes (Quest 3S batch and draw-call budget), and comfort options such as vignette.
- **Tuning is expected.** The numbers above are starting points for a first feel test, not
  finished values.
