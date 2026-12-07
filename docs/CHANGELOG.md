# Changelog

## 2026-12-07 — M8 production animation and field acceptance closeout

- Merge per-avatar Rig Profile schema, preview mapping/audition, and production behavior-state animation.
- Loop Idle/Sleepy and play Greeting/Happy/Excited once; safely fall back for missing clips and preserve the latest behavior across model/LOD replacement.
- Add NullEngine integration coverage using the bundled Bichon GLB and a skinned/joint-animated/Morph GLB fixture.
- Record successful post-merge Windows CI: 487 .NET / 47 Node tests, Debug/Release/Publish, 0 .NET warnings/errors.
- Add a dedicated M8 Windows field checklist. Real user-GLB visual playback, mapping, offline behavior and long-duration acceptance remain separate and unexecuted until performed on the target device.

## 2026-12-01 — M6-1B acceptance and M6-1C local diagnostics

- Record user-confirmed local Windows acceptance of the M6-1B standalone GLB/WebGL2 preview.
- Add a local-only WebGL2 diagnostics overlay with FPS, render submission time, draw calls, triangle count and graphics capability limits.
- Report WebGL context loss in the preview instead of leaving a silent blank canvas.
- Extend CI asset validation to require the diagnostics surface and local capability metrics.
- Keep all diagnostics on-device; no telemetry, CDN or remote model requests.
- Begin M6-1C comparison of the constrained viewer with a pinned, locally bundled full glTF loader.


## 2026-12-01 — M6 preview startup fault isolation

- Switch the standalone opaque preview window from WebView2CompositionControl to the standard WPF WebView2 control.
- Expand async initialization error handling and record full exception details in the local diagnostic log.
- Report local navigation and WebView2 renderer-process failures in the preview window.
- Guard preview-window creation and renderer shutdown so preview failures do not unnecessarily terminate the desktop pet.
- Real Windows Runtime, WebGL2 and hardware acceptance remain pending.


## 2026-12-01 — M6-1B local GLB and WebGL2 preview prototype

- Add an original procedural bichon-style GLB sample with a gentle idle/tail animation; dedicate the sample model under CC0 1.0.
- Add a dependency-free WebGL2 subset viewer with orbit, zoom, reset and animation pause controls.
- Map only the local Assets/3d folder into WebView2 using a virtual host and DenyCors; do not enable remote resources, WebMessages or host objects.
- Add a fail-closed C# GLB inspector, Node asset structure validation and JS syntax check; add tests for the bundled model and rejection of invalid/external-resource files.
- Keep the existing PNG MainWindow unchanged; make the preview menu visible by default in Debug builds and retain the explicit opt-in for Release builds.
- Add unit tests for Debug-default visibility and exact Release flag matching.
- CI Run 46566411466 passed: GLB validator reported 14,436 bytes / 16 nodes / 6 meshes / 1 animation; JS syntax check and Release Build passed; .NET tests 399 passed / 0 failed / 0 skipped.
- This is a constrained glTF 2.0 proof, not a general-purpose importer; Babylon.js/full-loader comparison remains M6-1C. Real Windows WebGL2/GPU acceptance remains pending.

## 2026-12-01 — M6-1A isolated WebView2 preview and Runtime probe

- Pin Microsoft.Web.WebView2 SDK 1.0.4370.26 in the WPF App project.
- Add a separate opaque ThreeDPreviewWindow using WebView2CompositionControl; it loads only an inline static placeholder and does not load external resources.
- Add a fail-closed WebView2RuntimeProbe and three unit tests for available, unavailable and empty-version results.
- Reveal the preview menu only when BICHON_M6_3D_PREVIEW=1 is explicitly set; no preview initializes at app startup.
- Dispose the preview control on close and close the preview during explicit app exit.
- Keep the existing transparent PNG MainWindow unchanged. No GLB/Babylon renderer, model import or production integration yet.
- CI Run 46557833977 passed: 396 passed, 0 failed, 0 skipped; real Windows Runtime/GUI acceptance remains pending.

## 2026-12-01 — M5 candidate complete; M6 3D technical validation prepared

- Record M5 voice code candidate as complete with 393/393 automated tests passing on CI Run 46550603431; retain real Windows audio, domestic cloud account, mainland network and provider data-processing acceptance as open.
- Correct the current README and project baseline so M5 is no longer described as planned/not implemented.
- Start M6 according to the existing product roadmap: single-character 3D technical validation.
- Audit the repository: no WebView2/Babylon/GLTF runtime dependency and no GLB/glTF sample assets exist yet; no open GitHub Issues or Pull Requests.
- Add an offline-first M6 technical spike plan. The first implementation must use an isolated preview window and must not replace or modify the production transparent PNG desktop-pet window.
- Record WebView2 runtime deployment, WPF airspace/composition, local-only Babylon assets, GLB input hardening, renderer lifecycle and integrated-GPU performance as explicit go/no-go gates.
- No 3D runtime, third-party model, cloud request or application code was added in this planning increment.

# Changelog

## 2026-11-27 — Pet nickname semantics, response quality and restrained desktop UI

- Treat `AvatarProfile.Name` strictly as a role-management label; the first `PersonaProfile.Nicknames` entry is the primary pet name and remaining entries are aliases.
- Use the primary nickname in chat title, welcome greeting, behavior greeting templates and AI identity context; never substitute the role-management label.
- Replace nested-card chat styling with a restrained desktop conversation workspace using neutral surfaces, thin rules, whitespace and subtle message treatment.
- Refresh role management and persona editing with the same low-chrome visual system and explicit management-name/nickname labels.
- Remove internal behavior state and catchphrases from Qwen context. Prioritize accurate, relevant answers and prohibit action, facial-expression and stage-direction narration; conservatively sanitize common bracketed action asides before display/persistence.
- Add regression tests for nickname precedence, management-label isolation, factual-answer priorities and stage-direction constraints.


## 2026-11-27 — M4-A modern chat presentation and persona-aware welcome

- Refresh the WPF chat window with a modern, lightweight IM layout, clearer companion identity, session actions, aligned message bubbles and a dedicated composer.
- Retain keyset-paginated local history, 30-message pages, recycling list virtualization and keyboard send behavior.
- Replace the fixed welcome text with a Core welcome-message builder driven by the active avatar's display name, self-reference, user address, speech style, personality traits, nicknames, catchphrases, response length and emoji preference.
- Keep the welcome greeting local and transient: it is not persisted, sent to Qwen or included in the AI conversation context.
- Add unit tests for all six speech styles, personalized names/address/self-reference, optional persona details and fallback behavior.

## 2026-11-27 — M4-A local chat history and pagination

- Add `ChatHistoryStore` with additive SQLite `chat_sessions` and `chat_messages` tables in the existing companions database.
- Persist user messages before sending and assistant replies after receipt; keep chat text out of the interaction journal.
- Isolate sessions by stable companion ID and support latest-session restore, session switching, per-session deletion and per-companion history clearing.
- Add indexed keyset pagination: load the latest 30 messages first, then query older pages on demand (maximum 100 per page).
- Use a recycling WPF `VirtualizingStackPanel` so only visible message item containers are realized.
- Keep the AI prompt context bounded to the latest 12 messages regardless of how much history the user browses.
- Add SQLite tests for pagination order/bounds, session titles, persistence, companion isolation and cascade deletion.

## 2026-11-27 — M4-A first chat vertical slice

- Add an explicit WPF chat window reachable from the desktop-pet context menu and system tray.
- Reuse the provider-neutral Qwen `IAiChatProvider`; no request is sent at application startup.
- Build bounded system context from the active avatar persona and current behavior state, plus up to 12 recent in-window user/assistant messages.
- The first chat increment initially kept conversation content in window memory; the follow-up M4-A history increment now persists it in local SQLite without adding message text to the interaction journal.
- Disable sending and show local setup guidance when the Qwen API key is not configured; offline pet functions remain available.
- Handle asynchronous requests, cancellation/timeout and provider/network failures without logging conversation text.
- Add unit tests for persona context, history filtering and message-size bounds. Windows CI and local UI acceptance are tracked per increment.


## 2026-11-27 — Correct delayed single/double-click recognition

- Delay writing \`pet_clicked\` until the Windows double-click interval expires.
- Recognize a double-click using the Windows time and pointer-distance thresholds; emit \`pet_double_clicked\` and \`gift_opened\` without emitting either constituent single-click event.
- Keep two clicks outside the system time or position threshold as two independent single clicks.
- Flush a pending single click before hiding, switching/deleting an avatar, or explicitly exiting so real clicks are not lost.
- Stop and detach the click timer during application shutdown.
- Add platform-independent regression tests for single, double, separate, spatially distinct and pending-click lifecycle cases.

## 2026-11-27 — M3-C interaction lifecycle event coverage

- Record double-click gestures separately as pet_double_clicked, while retaining gift_opened for the resulting gift action.
- Distinguish gift opening from double-click and context-menu sources in the event payload.
- Record hidden_to_tray for explicit hide actions and window-close gestures that are converted into tray hiding.
- Record application_exited when the user explicitly exits through the application exit command.
- Keep tray wake events and single-click events as separate timestamped rows.
- Add persistence coverage for the complete interaction lifecycle event vocabulary.

## 2026-11-27 — M3-C companion identity and Qwen provider foundation

- Separate persistent \`CompanionIdentity\` IDs from the avatar currently used to display each companion.
- Add a local SQLite identity store and event journal under LocalAppData.
- Record only local pet-click, gift and tray-wake metadata; do not store raw conversation text.
- Archive removed avatar identities while retaining their interaction history.
- Add provider-neutral \`IAiChatProvider\` and Qwen Chat Completions adapter using the exact \`qwen-plus\` model and the user's configured DashScope endpoint.
- Load API keys from \`Qwen__ApiKey\` or a local ignored settings file; environment variables take precedence.
- Do not send AI requests during startup; no chat UI or memory extraction is included yet.
- Add automated tests for SQLite persistence, event journaling, Qwen config precedence, request construction, response parsing and missing-key behavior.
- Use Microsoft.Data.Sqlite 10.0.15 to avoid the vulnerable older SQLite native dependency chain.
- Pass Windows Release CI with 0 warnings, 0 errors and 61/61 tests on commit `527edd58cec592d7c3a43775c587d151c26a1c44` ([run #224](https://github.com/wenzhong0606-dev/DesktopPet/actions/runs/45960178698)); local Windows acceptance pending.

## 2026-11-27 — M3-B per-avatar persona system

- Add a separate \`PersonaProfile\` to every avatar, including nicknames, self-reference, user address, personality traits, speech style, response length, emoji level and catchphrases.
- Add optional breed/subtype metadata while retaining species as the broad role type.
- Migrate the local avatar catalog from schema v1 to v2 with default personas, preserving avatar IDs, image paths, local image files and the separate selected-avatar setting.
- Avoid downgrading catalogs written by a newer schema version.
- Add a WPF persona editor for built-in and imported avatars.
- Validate persona field lengths and list limits (3 traits, 5 nicknames, 5 catchphrases).
- Connect the active avatar persona to deterministic local message templates with per-avatar/state rotation.
- Keep AI, free-form language understanding, dialogue memory, voice and network access out of M3.
- Add migration, persistence, validation and persona-aware message tests.
- Keep personality traits independent from speech style and make nicknames/catchphrases available across speech styles.
- Pass Windows Release CI with 0 warnings, 0 errors and 47/47 tests on code commit `30d6ae0139335c09b5bcfc6926fc6df43e55acb9` ([run #179](https://github.com/wenzhong0606-dev/DesktopPet/actions/runs/45950812579)); local acceptance pending.


## 2026-11-27 — M3 behavior system (first increment)

- Add a deterministic, platform-independent behavior state engine for Idle, Greeting, Happy, Excited and Sleepy.
- Map startup/tray wake, pet clicks, gift interactions, rapid repeated clicks and 60-second inactivity to state transitions.
- Add species-aware status messages and a separate state-to-visual-effect resolver.
- Add a WPF animation adapter for subtle whole-image breathing, bounce, wiggle and sleepy sway.
- Add a single MainWindow-owned state timer and dispose it and the animation adapter on exit.
- Add automated tests for timed transitions, rapid clicks, gift interaction, inactivity, wake and species presentation mapping.
- Pass Windows Release CI with 0 warnings, 0 errors and 30/30 tests on commit `5db5f4dd135f9226665f4defc187c8fe5767ff1d` ([run #124](https://github.com/wenzhong0606-dev/DesktopPet/actions/runs/45946659068)).
- M2 formally marked accepted after the user's confirmation.


## 2026-11-27 — M2 local avatar management (first increment)

- Add a versioned local avatar catalog and a stable `AvatarProfile` model.
- Seed the existing Bichon artwork as the protected built-in default avatar.
- Add a role manager window reachable from the pet context menu and system tray.
- Support local PNG/JPG/JPEG/BMP imports up to 20 MB, with extension/signature checks and WPF decode validation.
- Copy imported images into LocalAppData without modifying the source file or repository assets.
- Add role names and species/type metadata, switching, deletion of imported roles, and restoring the Bichon default.
- Persist the selected avatar ID and restore it on application startup; fall back to Bichon if a selected custom role is missing.
- Add Core unit tests for catalog seeding, import/reload, invalid files, protected default role, deletion, oversized-file rejection, legacy settings compatibility and corrupt-catalog recovery.
- Pass Windows CI Release build with 0 warnings and 0 errors; all 17 automated tests pass on commit `87e7c5225491b46d851d403738afb48655b9f02a` ([run #97](https://github.com/wenzhong0606-dev/DesktopPet/actions/runs/45944152242)).
- M1 marked complete after the user confirmed local acceptance.


## 2026-11-27 — Settings window layout fix

- Make the settings content area vertically scrollable so all options and the reset-position action remain reachable on shorter displays and at higher DPI scaling.
- Keep the completion button in a fixed footer outside the scroll area.
- Increase the default settings-window size and allow resizing, with a minimum size to preserve the layout.

## 2026-11-27 — M1 settings and diagnostics

- Add a dedicated settings window, accessible from the pet context menu and system tray.
- Add live controls for always-on-top, snow, decorative lights and optional background music.
- Disable the music control and explain the missing asset when the optional audio file is unavailable.
- Add a reset-to-default-position action.
- Move settings persistence into a Core service with injectable path and diagnostic callback.
- Save settings through a temporary file and replace the previous JSON file after serialization.
- Return persistence success/failure to the UI so save failures are not presented as successful saves.
- Add local application logging for settings failures, startup failures, image-load failures, and unhandled UI/application/task exceptions.
- Add tests for settings round-trip, missing-file defaults, corrupt JSON fallback and save-failure logging.
- Pass Windows CI Release build with 0 warnings and 0 errors; all 7 tests pass on commit `a6dbd3ea9bda607d2d19b224d4975e9647cec205` ([run #58](https://github.com/wenzhong0606-dev/DesktopPet/actions/runs/45934852652)).
- Record that the user confirmed the previous M1 desktop-pet and tray baseline works locally; the new settings window and diagnostics still require local interactive verification.

## 2026-11-27 — M1 implementation progress

- Add an explicit “hide Bichon” action to the pet context menu and system tray menu; hiding keeps the application running and the tray can restore it.
- Correct the missing-image status text so it no longer claims a 3D asset is pending.
- Update the M1 checklist to distinguish code implementation from Windows runtime verification.

## 2026-11-27 — Product definition and M1 baseline audit

- Define AI Desktop Companion as a multi-avatar Windows desktop companion platform; Bichon remains the first sample avatar.
- Add the product definition, staged MVP roadmap, and M1 baseline/acceptance checklist.
- Confirm from the current main branch that PNG loading, dragging, click/gift reactions, snow, lights, tray integration, and local JSON settings already exist.
- Verify the committed runtime PNG as 420 × 540 RGBA, 132,158 bytes, SHA-256 `326d10ace28d53e8a4289b9f103c648ecb79d6b1b32e4a8f76d715793b97d210`.
- Keep M1 limited to daily-use image desktop pet improvements. AI, voice, 3D, and user model import remain future milestones.

## 2026-11-27 — Local time, activity rhythm, VPN-aware location and weather care

- Add local system clock context to Qwen prompts and handle clear current-time/date/weekday questions entirely offline.
- Add Windows last-input idle monitoring without keyboard/mouse content collection; implement session-based break reminders with idle reset and cooldown.
- Add opt-in city-level IP location using IPLogs, local system proxy/VPN adapter checks, fail-closed VPN/proxy/relay/hosting assessment, and manual city override.
- Add Open-Meteo city geocoding/hourly forecast integration and conservative cold/rain/heat reminder rules with persisted per-type cooldown; cross-check IP-derived city time zone against Windows local time.
- Keep automatic IP location and weather reminders disabled by default; document provider data handling, attribution and non-commercial API usage constraints.
- Add unit coverage for local time intent, activity-session policy, weather thresholds and IP-location trust decisions.
- Add fake-HTTP integration tests for IPLogs response parsing and Open-Meteo geocoding/forecast timestamps; cancel in-flight weather/location requests when the user disables care or changes the selected city.

## Unreleased

- Add image-based Bichon character loading with a transparent PNG runtime asset path.
- Retain the temporary vector character as a fallback when the PNG is absent or invalid.
- Move gift interaction to character double-click and the context menu so the full-body image is unobstructed.
- Keep decorative lights behind the character and retain the snow overlay.
- Record source-image provenance and runtime derivative metadata.
- Initialize the .NET 10 WPF solution and shared Core library.
- Add a transparent, draggable 280 × 360 DIP pet window.
- Add bounded snow particles and decorative light pulsing.
- Add tray controls, local settings persistence, and optional audio integration point.
- Add core settings tests and Windows CI workflow.


## 2026-11-28 — M4-B first memory increment

- Add companion-scoped local memory storage, explicit management, opt-in bounded retrieval and regression tests.
- Keep memory management available without a Qwen key; restore offline time input on chat initialization.
- M4-A Windows acceptance remains deferred; automatic memory formation and personality growth remain subsequent work.


## 2026-11-28 — M4-B1 revision and initial M4-B2

- Remove fixed 200-memory cap; index and paginate memory management, query all records with bounded results.
- Add opt-in local automatic extraction of explicit ordinary preferences from new persisted user messages, with source, category and evidence metadata.
- Preserve existing databases through additive migration; do not overwrite same-topic memories automatically.
- Add regression coverage for capacity, paging, migration, consent, role isolation, extraction and conflict preservation.


## 2026-11-28 — M4-B2 language coverage and initial M4-B3 conflict handling

- Expand conservative local preference grammar, categories and coordinated/explicit correction expressions.
- Update older automatic same-topic memories from newer user evidence; protect manual entries and advance a persisted replay cursor even on duplicates.
- Add regression coverage for preference changes across sessions, replay after deletion, and unsupported mixed/sensitive clauses.


## 2026-11-28 — M4-B3 smart memory management increment

- Canonicalize finite synonym groups; migrate legacy duplicate automatic entries into reversible archives without deleting original rows or overriding manual confirmations.
- Add expiry metadata, default 180-day lifetime for new automatic preferences, reaffirmation renewal, explicit expiry controls and archive/restore.
- Rank relevant memories using topic/alias/category/intent scores and bounded importance bonus; dynamically select JSON payload under 2,400 UTF-8 bytes and a 12-entry ceiling instead of a fixed four.
- Add regression tests for alias migration, expiry, archive, consent-preserving scoped retrieval, importance ranking and serialized budget.


## 2026-11-28 — M4-B4 initial experience and relationship memory

- Add finite explicit user-reported milestones and communication preferences, and verified persisted conversation exchanges with distinct evidence labels and replay protection.
- Extend retrieval for experience topics and narrow same-session follow-ups without introducing additional model calls.
- Retain independent opt-ins, local storage, archive and delete controls; no base personality changes or real-world completion claims.


## 2026-11-28 — M4-B5 initial personality growth

- Add independently authorized, bounded evidence-based expression tendencies with persisted per-companion growth records, replay protection, pause, rollback and reset.
- Integrate fixed growth hints into chat and concise care wording without mutating base persona or reminder policy.
- Add growth management window and regression tests. No additional AI requests or engagement-based inference.


## 2026-11-28 — M4-B intelligence hardening, first increment

- Extend ordinary preference syntax, lexical relevance and shared explicit feedback recognition.
- Add default-off, bounded Qwen JSON literal-clause selection, double consent and local validation; preserve normal chat on failure.
- Add regression tests for opt-in, exact source evidence, unsupported text, request shape and fallback.


## 2026-11-28 — M4-B6 second increment

- Add independently authorized open-vocabulary ordinary preferences and model-assisted semantic query expansion with local-only retrieval.
- Bound optional requests to one per turn and 20 per companion UTC day; add consent and replay-safe budget regression coverage.
- Add fixed labeled extraction quality evaluation and reverse explicit growth feedback. No vector embeddings or unrestricted personal fact extraction.
