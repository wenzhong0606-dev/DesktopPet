# AI Desktop Companion

**Current repository / engineering project name:** \`BichonDesktopPet\`

AI Desktop Companion is a Windows desktop companion platform developed in small, runnable milestones. The Bichon Frise is the first built-in character, not the only character the platform supports. Users can add their own locally owned image assets and select different desktop companions.

## Current milestone

- **M0 — Image display:** complete.
- **M1 — Daily-use desktop pet:** user acceptance passed.
- **M2 — Multiple image avatars:** user acceptance passed.
- **M3 — Companion foundation:** user acceptance passed.
- **M4-A — AI text conversation and environment awareness:** implemented.
- **M4-B — Local memory and personality growth:** implemented with opt-in controls.
- **M4-C — Proactive care:** implemented with shared delivery limits and local pause/resume.
- **M4 — AI text, local memory, personality growth and proactive care:** implemented; M4 environment and provider acceptance items remain explicitly deferred in the M4 review documents.
- **M5 — Voice interaction:** code candidate complete; latest CI passed 393/393 tests. Real Windows microphone/speaker, Beijing cloud accounts, mainland network and provider privacy acceptance remain deferred. Cloud ASR/TTS stay disabled by default.
- **M6 — Single-character 3D integration:** M6-2C and M6-4 are user-accepted; M6-3A/B/C code and CI coverage are complete; M6-5 integration review and renderer selection are closed. Explicitly deferred WebView2/WebGL fault-injection scenarios remain documented as non-passed stability risks.
- **M7 — User GLB productization:** per-avatar Transform, preview, production display, capability summary and compatibility regression are merged; real user-GLB field acceptance remains open.
- **M8 — Rig Profile and behavior animation:** M8-1 through M8-4 are merged; post-merge Windows CI Run 47727588403 and Run 47729897846 passed 487 .NET / 47 Node tests. Real target-device behavior animation acceptance remains open; see the M8 field checklist.

## Technology

- C# / .NET 10
- WPF (Windows desktop)
- Platform-independent Core library
- Local JSON settings/avatar catalog and a SQLite companion identity store
- Local image import; core desktop-pet features work offline without an account. Explicit AI chat sends the submitted message and bounded context to the configured Qwen endpoint.

## Current implementation

The WPF app retains the transparent 280 × 360 DIP desktop-pet window, Bichon PNG display, vector fallback, dragging, position persistence, system tray, settings, snow, decorative lights and optional local audio integration. M5 adds opt-in push-to-talk/ASR and explicitly authorized TTS code paths; real-device and live cloud acceptance remain open. M6 has an isolated WebView2 preview, an original self-contained GLB sample and a dependency-free WebGL2 subset viewer. The technical-preview menu is hidden by default in both Debug and Release; set `BICHON_M6_3D_PREVIEW=1` to expose it in either configuration. The formal MainWindow prefers the bundled 3D Bichon when the local runtime and both GLB LOD assets are present; its context menu can switch to PNG, and missing/invalid 3D assets or runtime failures fall back to PNG. Run locally with `dotnet run --configuration Debug --project src/BichonDesktopPet.App/BichonDesktopPet.App.csproj`. CI passed 401/401 on Run 46578507340; M6-1B local Windows acceptance is confirmed. M6-4 target-device performance acceptance and M6-5 code/architecture closeout are complete. M7 and M8 automated implementation and regression coverage are merged; real user-GLB visual playback and behavior-animation checks remain separate target-device acceptance tasks. The formal MainWindow uses the bundled 3D Bichon by default when its local runtime and LOD assets are available; users can switch to PNG, and custom image avatars or any 3D load failure continue to use the PNG/vector fallback.

M2 provides:

- A versioned local avatar catalog with stable avatar IDs.
- The built-in Bichon as the protected default role.
- A role manager accessible from the pet context menu and system tray.
- Import of PNG, JPG, JPEG and BMP images (maximum 20 MB per image).
- Editable display name and simple species metadata.
- Switching, deleting imported roles, restoring the Bichon default and persistence across restarts.
- Local-only imported image storage and image validation.

M3-C adds:

- A persistent `CompanionIdentity` separate from the current avatar image/profile, with a stable ID and core/evolving personality data boundaries.
- A local SQLite database at `%LOCALAPPDATA%\\BichonDesktopPet\\companions.db`.
- A local interaction journal for single/double clicks, gift opening, hide-to-tray, tray wake and explicit application exit; it does not record free-form user text.
- Removed avatars are archived so their companion identity and interaction history are not automatically destroyed.
- A replaceable `IAiChatProvider` contract and Qwen Chat Completions client using the exact model name `qwen-plus`.
- Qwen configuration from local app settings or environment variables; the API key is not committed to Git.

M4-A adds:

- An explicit WPF chat window, opened from the pet context menu or system tray; no AI request is sent at application startup.
- Chat sessions and messages are stored locally in `companions.db`, isolated by companion identity. Reopening chat restores the latest session.
- Message history loads 30 rows at a time with SQLite keyset pagination; older pages are loaded on demand and the WPF list virtualizes item containers.
- Session switching, per-session deletion and clearing the current companion's history are supported.
- Only the latest 12 messages are included in each AI context; viewing older pages does not enlarge the prompt.
- The chat window uses a restrained desktop conversation workspace with neutral surfaces, fine dividers, generous whitespace and subtle message treatment rather than nested cards and oversized bubbles.
- `AvatarProfile.Name` is only a management label. The first pet nickname is the primary conversational name; remaining nicknames are aliases. Chat titles, greetings and AI identity context never use the management label as the pet's name.
- Empty-session welcome messages are generated locally from the primary nickname and active persona. Welcome text is not persisted or sent to Qwen.
- Qwen context prioritizes factual correctness, excludes internal animation state and catchphrases, and prohibits action/facial-expression stage directions. Persona settings influence tone only, not facts or reasoning.
- Messages and selected persona/context are sent to Qwen only when the user sends a message; history storage itself is local. Current-time/date/weekday questions are answered locally. Optional IP location and weather requests require explicit settings opt-in.

M3-B adds:

- A separate `PersonaProfile` for each avatar, plus optional breed/subtype metadata.
- A WPF editor for names, nicknames, self-reference, user address, up to three traits, speech style, response length, emoji level and catchphrases.
- Avatar catalog schema v2 with non-destructive v1 migration; selected-avatar settings and imported image files remain untouched.
- Deterministic persona-aware message templates with per-avatar/state rotation. This is not AI conversation.

M3 first increment provides:

- A platform-independent behavior state engine: Idle, Greeting, Happy, Excited and Sleepy.
- Rule-based transitions for startup/wake, clicks, gift interactions, rapid repeated clicks and inactivity.
- Persona-aware rotating behavior messages using each avatar's identity, traits and speech preferences, with species-based fallback.
- A separate presentation resolver mapping behavior states to WPF image effects.
- Subtle whole-image breathing, bounce, wiggle and sleepy sway effects.
- Unit tests for state transitions and presentation mapping.

Only the Bichon artwork is bundled. Users can import other images they own or have permission to use. M3 currently animates the whole static image; it does not claim skeletal movement, tail wagging or limb animation.

## Local environment awareness and proactive care

- Current time, date and weekday questions are answered from the Windows system clock locally; they do not require a Qwen API key or cloud request.
- Local break reminders use only Windows' last-input idle duration. They do not record typed text, mouse paths, application names, URLs or window titles.
- Automatic IP city estimation and weather reminders are off by default. Users can set a city manually. Automatic IP city estimation is currently unavailable pending a verified mainland China risk provider; no IPLogs runtime requests are made.
- Weather care uses QWeather with a dedicated API host and credentials supplied via QWEATHER_API_HOST and QWEATHER_API_KEY. Without valid configuration it is unavailable; no Open-Meteo fallback. See [QWeather configuration](docs/QWEATHER_CONFIGURATION.md). See [Local environment and care design](docs/LOCAL_ENVIRONMENT_AND_CARE.md) for thresholds, privacy details, providers and limitations.

## Local memory, growth and care

- Automatic memory formation and retrieval are independently opt-in per companion; growth is separately opt-in. No fixed total memory count limit; retrieval is bounded and relevance-based.
- Local extraction covers supported preferences, experiences, communication feedback and expiring short-term states. Optional cloud evidence and query expansion have separate consent and bounded request budgets; these are not general semantic memory.
- Growth uses repeated explicit feedback, supports pause, rollback and reset, and does not rewrite core personality.
- Care uses a shared persisted delivery budget, suppresses reminders during visible chat, known inactivity, busy feedback or temporary quiet. Exact local pause/resume commands work without Qwen.
- Automatic IP location is suspended; historical IP cities are never reused. Manual cities retain priority. Default external service selection targets mainland China access without VPN; live connectivity remains unverified.
- SQLite is local but not encrypted by the application. Real Windows interaction, performance and live provider acceptance remain outstanding.

## Build and test (Windows)

~~~powershell
git pull origin main
dotnet restore BichonDesktopPet.sln
dotnet build BichonDesktopPet.sln -c Release
dotnet test BichonDesktopPet.sln -c Release
~~~

## Run

~~~powershell
dotnet run --project src/BichonDesktopPet.App/BichonDesktopPet.App.csproj
~~~

## Local data

- Settings: \`%LOCALAPPDATA%\\BichonDesktopPet\\settings.json\`
- Diagnostic log: \`%LOCALAPPDATA%\\BichonDesktopPet\\logs\\app.log\`
- Avatar catalog: \`%LOCALAPPDATA%\\BichonDesktopPet\\avatars\\catalog.json\`
- Companion identities, interaction journal, paginated chat history, memory and growth: \`%LOCALAPPDATA%\\BichonDesktopPet\\companions.db\`
- Local Qwen settings: \`%LOCALAPPDATA%\\BichonDesktopPet\\appsettings.Local.json\` (optional; ignored by Git)
- Imported images: \`%LOCALAPPDATA%\\BichonDesktopPet\\avatars\\{avatar-id}\\avatar.{png|jpg|jpeg|bmp}\`

Imported images remain on this computer. They are not copied into the Git repository or uploaded to a service. Only import artwork that you own or have permission to use.

## Development documents

- [Product definition and MVP roadmap](docs/PRODUCT_DEFINITION_AND_MVP_ROADMAP_V1.md)
- [M1 baseline and acceptance](docs/M1_BASELINE_AND_ACCEPTANCE.md)
- [M2 local avatar management](docs/M2_AVATAR_MANAGEMENT.md)
- [M3 behavior system](docs/M3_BEHAVIOR_SYSTEM.md)
- [M3-B persona system](docs/M3B_PERSONA_SYSTEM.md)
- [M3-C companion foundation](docs/M3C_COMPANION_FOUNDATION.md)
- [Qwen local configuration](docs/QWEN_CONFIGURATION.md)
- [Project baseline](docs/PROJECT.md)
- [Architecture](docs/ARCHITECTURE.md)
- [Local environment and proactive care](docs/LOCAL_ENVIRONMENT_AND_CARE.md)
- [M4-B memory system](docs/M4B_MEMORY_SYSTEM.md)
- [M4-D stability acceptance](docs/M4D_STABILITY_ACCEPTANCE.md)
- [M4 acceptance matrix](docs/M4_FEATURE_ACCEPTANCE_MATRIX.md)
- [M4 technical debt and freeze gates](docs/M4_TECHNICAL_DEBT_AND_FREEZE.md)
- [M5 voice architecture](docs/M5_VOICE_ARCHITECTURE.md)
- [M5 candidate freeze review](docs/M5_CANDIDATE_FREEZE_REVIEW.md)
- [M5 voice acceptance matrix](docs/M5_FEATURE_ACCEPTANCE_MATRIX.md)
- [M6 3D technical spike plan](docs/M6_3D_TECHNICAL_SPIKE.md)
- [M7 model productization plan](docs/M7_MODEL_PRODUCTIZATION_PLAN.md)
- [M7-5 target-device field acceptance checklist](docs/M7_5_FIELD_ACCEPTANCE_CHECKLIST.md)
- [M8 Rig Profile and animation plan](docs/M8_RIG_PROFILE_ANIMATION_PLAN.md)
- [M8 target-device animation field acceptance checklist](docs/M8_FIELD_ACCEPTANCE_CHECKLIST.md)
- [Visual specification](docs/VISUAL_SPECIFICATION.md)

## Scope discipline

M3-A/M3-B provide local behavior and per-avatar persona templates; M3-C adds persistent companion identity and a local interaction journal. M4-A adds explicit Qwen text chat, local SQLite history, session management and paginated history browsing. The chat prompt prioritizes factual answers over role-play, excludes internal behavior state, and forbids action/facial-expression stage directions. Bounded local memory extraction, growth and proactive care are implemented in M4-B/C. M5 voice code is implemented as an opt-in candidate; live device/provider acceptance remains outstanding. M6's formal MainWindow prefers the local 3D Bichon when runtime and model assets are present, while retaining manual PNG selection and automatic fallback; M6-4 target-device performance acceptance is complete. M7/M8 real user-GLB visual and behavior-animation checks remain field acceptance tasks. Advanced auto-rigging/retargeting, cloud sync, accounts and a character marketplace remain later milestones. Local time awareness, manual city resolution (automatic IP resolution suspended), local activity reminders and opt-in weather care are part of the M4-A environment-awareness increment. Each milestone must build on the user-accepted baseline and remain independently runnable.


## Current M6 status (2026-12-04)

M6-4 target-device acceptance and M6-5 code/architecture closeout are complete. Explicit WebView2 process-failure and forced WebGL context-loss field tests remain documented as deferred risks; they are not marked passed.


## Current M7 status (2026-12-04)

- M7-0 productization audit completed.
- M7-1 per-avatar ModelTransform persistence merged (schema v4; 464 .NET / 18 Node tests passed).
- M7-2 independent preview transform controls merged (PR #7, commit 6f7ae467); Windows CI passed 466 .NET / 27 Node tests, Debug/Release/Publish, 0 .NET warnings/errors.
- M7-3 production transform application merged (PR #8, commit 3420f1a8); Windows CI passed 466 .NET / 29 Node tests and Debug/Release/Publish.
- M7-4 model capability summary merged (PR #9, commit 20694d26); Windows CI passed 472 .NET / 31 Node tests, Debug/Release/Publish, 0 .NET warnings/errors. Real-device UI and resource-estimate acceptance remain pending.
- M7-5 compatibility regression merged (PR #10, commit 8cd07d89); real bundled GLB animation smoke test merged (PR #12, commit b04250e3); skinned/joint-animated/Morph GLB fixture merged (PR #13, commit 96a6b92c). Field checklist merged in PR #16 (commit 77f8b595); its main-branch Windows CI Run 47299773516 passed. Automated tests passed 473 .NET / 37 Node, Debug/Release/Publish, 0 .NET warnings/errors. Real user-GLB field and target-device visual acceptance remain pending.


## M8 implementation status (2026-12-07)

- M8-0 scope audit is documented in docs/M8_RIG_PROFILE_ANIMATION_PLAN.md.
- M8-1 per-avatar AvatarRigProfile schema v5 merged in PR #17 (commit d79a6c75).
- M8-2 preview mapping UI and audition merged in PR #18 (commit 580e7e75); mappings save atomically with ModelTransform and do not modify the source GLB.
- M8-3 production behavior-state playback merged in PR #20 (commit a3f9ec80): Idle/Sleepy loop, Greeting/Happy/Excited play once, with safe fallback, latest-revision handling, model/LOD replacement recovery and live Rig Profile updates.
- M8-4 real bundled GLB and skinned/joint-animated/Morph fixture integration coverage merged in PR #21 (commit 4e0add80).
- PR #22 documentation closeout merged in commit 7720ea50. Post-merge Windows CI Run 47729897846 passed 487 .NET / 47 Node tests; Debug/Release/Publish succeeded with 0 .NET warnings/errors.
- Automated M8 implementation and regression coverage are complete. Real user-GLB playback, visual behavior transitions, per-avatar mapping, offline operation and long-duration stability remain target-device acceptance tasks. See [M8 field acceptance checklist](docs/M8_FIELD_ACCEPTANCE_CHECKLIST.md).
