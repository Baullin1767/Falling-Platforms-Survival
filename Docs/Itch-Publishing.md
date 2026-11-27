# Toxic Panda Jump — itch.io release

## Current release: 1.2.0 (18 November 2026)

Published WebGL and `Builds/Itch-Android/Toxic-Panda-Jump-1.2.0.apk` on the existing project page. Android version code: 3; package: `com.toxicpandajump.umd`; Android 8.0+, ARM64. The signing certificate matches 1.1.0. The old APKs are hidden and retained for recovery.

Devlog: https://baullin.itch.io/toxic-panda-jump/devlog/1787299/update-120-every-platform-counts . Both new release files are attached. Download instructions reference 1.2.0.

Score now counts the first landing on each newly activated platform, including special platforms. Repeated landings and starting ground do not score. `bestPlatformsPassed` is saved separately from the retained legacy time record; skins and existing profile data are preserved. HUD, loss overlay and personal record use platform counts. The loss overlay has bamboo frames and visible English action labels; touch controls are smaller.

Validation: 107/107 EditMode tests passed. Both release builds succeeded. WebGL launch, gameplay UI, jump, loss overlay and restart were checked in a browser; the hosted itch.io build also launches and displays the new HUD and controls. APK signature, package, version, minimum SDK and ABI were verified; no physical Android device test was performed. Release builds and tests ran in an isolated project under `output/itch-1.2.0/project`.

WebGL ZIP SHA-256: `8dc76c0603b66a013bbf132acd754c9ae7a27fe3d3e965155e8b32824de58949`.

Android APK SHA-256: `30334a53e62eb80461e90ae07e6a009b25cb13e53e47b7da20ec185343966e5d`.

The sections below retain the original 1.1.0 release history. The build menu now produces Android 1.2.0.

Branch: `codex/itch`.

Existing public page: https://baullin.itch.io/toxic-panda-jump (project ID 4728300). Keep its existing title, description, artwork, and $0-or-donate pricing when updating.

Build with Unity menu **Tools → Falling Platforms → Build itch WebGL**, then run:

```powershell
python Tools/PackageItch.py
```

Upload `Builds/Falling-Platforms-Survival-itch-WebGL.zip` as an HTML game and enable **This file will be played in the browser**. The archive contains `index.html` at its root. The release build has no Yandex SDK and uses uncompressed WebGL files for compatibility with static hosting. The ZIP itself is compressed.

Pricing: **$0 or Donate**, minimum $0. Donations are optional and grant no in-game entitlement. Use a suggested donation of $2 if no other preference is specified. Payment-provider and payout setup must be completed by the account owner if itch.io requires it.

Suggested page metadata:

- Title: **Toxic Panda Jump**
- Short description: **Keep jumping. Keep moving. Survive the falling platforms.**
- Kind: HTML
- Genre: Platformer
- Status: Released (existing setting)
- Tags: 2D, Singleplayer, Survival, Platformer
- Embed: 960 × 640, click to play, fullscreen button enabled

## Android signing and builds

The original keystore referenced by the project was missing. The owner requested a new signing key for this release. The replacement is `.itch-signing/itch-release.jks`, alias `itch-release`; its password is stored locally in `.itch-signing/signing.json`. The whole directory is ignored by Git. Keep a secure backup of both files: future APK updates must use the same key. Never upload these files to itch.io or commit them.

Use **Tools → Falling Platforms → Build itch Android** to build `Builds/Itch-Android/Toxic-Panda-Jump-1.1.0.apk`. Package name: `com.toxicpandajump.umd`; version 1.1.0, version code 2. The build command reads the local signing password and clears Unity's in-memory password fields afterwards.

Because the signing key changed, existing Android players may need to uninstall the old version, which can remove local progress. Include this warning in download instructions and the devlog.

The November update devlog is at https://baullin.itch.io/toxic-panda-jump/devlog/1747206/november-update-browser-play-and-android-110 . Published on 2 November 2026 with both new files attached. The old June APK is hidden, retained for recovery. The public page shows the new APK and the devlog; browser launch and jumping were verified on itch.io. APK signature and manifest were verified; no physical Android device test was performed.

## Page description draft (for reference)

**How long can you survive?**

Jump between platforms, react to changing footing, and keep the run alive. Try again to beat your personal best.

### Controls

- Move: **A / D** or **Left / Right arrows**
- Jump: **Space**
- On-screen movement and jump buttons are also available.
- Use the pause button to take a break.

Your selected skin and personal record are stored locally in your browser. Clearing browser storage can remove that progress. Online leaderboards, ads, rewarded revives, and in-game purchases are unavailable in this edition.

**Play for free.** If you enjoy the game, you can leave an optional donation to support the developer. Payment is never required to play.
