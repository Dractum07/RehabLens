# Level 1 Verification Procedure

Use this to confirm Level 1 (project foundation & MediaPipe integration test) is actually
working, not just configured. Go in order — each step assumes the previous one passed. If a
step fails, stop and fix it before moving to the next; don't skip ahead.

Config/code items below (Steps 0) were already verified by reading the project files directly —
you don't need to re-derive them, just eyeball-confirm they match in the Editor once.

---

## Step 0 — Confirm Editor config matches the files (2 min)

1. Open the project in Unity Hub → confirms **Unity 6000.3.19f1** launches without errors.
2. `Edit > Project Settings > Player > Android tab > Other Settings`:
   - [ ] **Scripting Backend** shows `IL2CPP`
   - [ ] **Target Architectures** shows only `ARM64` checked
   - [ ] **Minimum API Level** shows `API 25` (or whatever you last set — should be 24–26)
   - [ ] **Target API Level** shows `Automatic (highest installed)`
3. `Window > Package Manager > In Project`:
   - [ ] `AR Foundation 6.3.5` and `Google ARCore XR Plugin 6.3.5` both listed
   - [ ] No import errors in the Console (clear the console, look for a fresh compile pass with 0 errors)

**Pass condition:** all boxes checked, zero compile errors in Console.

---

## Step 1 — Switch active build platform to Android (2 min)

1. `File > Build Settings`.
2. Select **Android** in the platform list → click **Switch Platform**.
3. Wait for the reimport/recompile to finish (progress bar in bottom-right).

**Pass condition:** Android is listed with the Unity logo next to it (confirms it's the active
platform), and the Console shows no new errors after the switch.

---

## Step 2 — Run the sample scene in the Editor with a webcam (5 min)

1. Open `Assets/MediaPipeUnity/Samples/Scenes/Pose Landmark Detection/Pose Landmark Detection.unity`.
2. Make sure a webcam is connected/enabled on this machine.
3. Press **Play**.
4. When prompted, allow camera access.
5. Stand where the webcam can see your upper body and move around.

**Pass condition:** the Game view shows your live webcam feed, and colored dots/lines
(pose landmarks) track your joints in real time with no more than ~1 second of lag, updating
smoothly as you move — not frozen, not stuck at the origin, not throwing red errors in the
Console.

**If it fails:**
- Black/frozen Game view → check Windows camera privacy settings (Settings > Privacy > Camera)
  allow desktop apps.
- Console error about missing `.bytes` model → re-check `Assets/StreamingAssets/pose_landmarker_lite.bytes` exists (it does as of this writing) and that the model dropdown in the scene's config component points at a model that's present.
- No errors but no landmarks drawn → confirm you're fully in frame and well lit; the guide's
  Level 2 calibration step exists precisely because this sample has no lighting/distance checks.

Stop here and fix before continuing if this step doesn't pass — everything downstream depends
on this working.

---

## Step 3 — Build & install on the phone (10–15 min)

1. Enable **USB debugging** on the phone (Settings > About Phone > tap Build Number 7x >
   Developer Options > USB debugging).
2. Connect the phone via USB, accept the "Allow USB debugging" prompt on the phone screen.
3. Verify the machine sees it — open a terminal and run:
   ```
   adb devices
   ```
   **Pass condition for this sub-step:** the phone's serial appears with state `device` (not
   `unauthorized` — if unauthorized, re-check/re-accept the USB debugging prompt on the phone).
4. In Unity: `File > Build Settings` → confirm the **Pose Landmark Detection** scene is the only
   one in "Scenes In Build" (or at least is included) → **Build And Run**, targeting the phone.
5. Only one Unity Editor window should have this project open during the build (per Phase 0 —
   license/IPC conflict otherwise).
6. Wait for the build to compile, install, and auto-launch on the phone.

**Pass condition:** the app launches on the phone, the Android camera permission prompt
appears (grant it), and you see the live camera feed with pose landmarks tracking your body in
real time — same behavior as Step 2, but running as a real installed APK, not the Editor.

**If it fails:**
- Build succeeds but app crashes on launch → connect `adb logcat` and look for a native library
  load failure (`.so` for the wrong ABI, or IL2CPP mismatch) — this is the scenario the guide's
  Phase 0 NDK-version caution exists for.
- App launches but camera feed is black → permission may have been denied; check
  Settings > Apps > [app name] > Permissions > Camera is allowed, relaunch.
- App launches, feed shows, but no landmarks → same lighting/framing check as Step 2.

---

## Step 4 — Repeat Step 3 on the tablet (10–15 min)

Same procedure as Step 3, with the tablet instead of the phone. Do not skip this even if the
phone passed — the guide's Level 1 completion criterion explicitly requires both devices.

**Pass condition:** identical to Step 3 — live pose tracking on the actual installed build.

---

## Level 1 sign-off

Level 1 is complete only when **all** of the following are true:

- [x] Step 0 config confirmed in Editor
- [x] Step 1 platform switched to Android with no errors
- [x] Step 2 passed — live tracking in Editor via webcam
- [x] Step 3 passed — live tracking on the physical **phone** (Redmi 11 Prime 5G), as a real build
- [x] Step 4 passed — live tracking on the physical **tablet**, as a real build (tablet model not
      yet recorded — get this from the user for the project record)

Once all five are checked, update `CLAUDE.md`'s "Current state" section to mark Level 1 done
(with the date and which phone/tablet models were used), and move on to Level 2 in
`RehabLens_Setup_Guide_v2.md`.
