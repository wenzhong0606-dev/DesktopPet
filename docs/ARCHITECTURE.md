# Architecture

## Solution layout

- src/BichonDesktopPet.App: WPF executable, views, window lifecycle, platform services, tray icon, audio, and particle rendering.
- src/BichonDesktopPet.Core: platform-independent models and settings contracts.
- tests/BichonDesktopPet.Tests: unit tests for core defaults and behavior.
- assets: source and production character assets, animation frames, audio, and icons.
- docs: product, architecture, and visual specifications.

## Runtime flow

1. App creates the pet window and system tray icon.
2. MainWindow loads local settings and the versioned avatar catalog, then resolves the selected avatar ID.
3. AvatarCatalogService resolves built-in assets from the packaged Assets folder and imported assets from LocalAppData. If the selected custom avatar is missing, the app falls back to the built-in Bichon.
4. MainWindow decodes the selected image at a bounded display width. If the built-in image is missing or invalid, the temporary vector fallback remains visible and the status label reports the asset state.
5. SnowAnimationService owns a single render-priority dispatcher timer and a bounded particle collection.
6. SettingsService reads and writes JSON defensively; malformed settings never block startup.
7. AvatarCatalogService imports PNG/JPG/JPEG/BMP files into the user's LocalAppData folder, validates extension/signature, protects the built-in Bichon and persists a versioned JSON catalog.
8. AudioService looks for an optional authorized audio file and does nothing when it is absent.
9. TrayIconService provides show, hide, settings, avatar management, snow, lights, music, and exit actions.

## Engineering constraints

- Keep the window lightweight and avoid one timer per particle.
- Keep all animation updates on the WPF dispatcher.
- Bound particle counts and release timers/media resources on exit.
- Keep user settings, companion identities and chat history local; do not add telemetry. M4-A sends a request to Qwen only after the user explicitly submits a message. Local history browsing never sends network requests.
- Keep original artwork separate from optimized runtime assets.
- Do not commit generated binaries, build outputs, or user-specific settings.
- Avoid adding third-party runtime dependencies unless a concrete requirement justifies it.

## Character asset loading

The app uses a content file copied beside the executable. BitmapImage is initialized with BitmapCacheOption.OnLoad, then frozen so the source file can be released and the image can be used safely by WPF rendering.

The expected repository path is assets/characters/bichon/base/bichon-idle.png. The project file's existing content wildcard copies the PNG to Assets/characters/bichon/base/ in the build output.

## Build and test

Run on Windows with the .NET 10 SDK:

~~~powershell
dotnet restore BichonDesktopPet.sln
dotnet build BichonDesktopPet.sln -c Release
dotnet test BichonDesktopPet.sln -c Release
~~~

The WPF application is Windows-targeted. EnableWindowsTargeting is set so SDK-based builds can restore Windows targeting packs from non-Windows build agents, but runtime visual validation must be performed on Windows.


## Local avatar catalog (M2)

- \`AvatarProfile\` is a platform-independent model with stable ID, display name, species/type metadata, relative image path, built-in flag and creation timestamp.
- \`AvatarCatalogService\` owns \`%LOCALAPPDATA%\\BichonDesktopPet\\avatars\\catalog.json\` and imported image folders.
- Built-in Bichon art resolves from the packaged \`Assets/characters/bichon/base\` directory. Imported art resolves only inside the local avatars directory.
- User images are copied into LocalAppData; the original source file is never modified.
- Supported file types are PNG, JPG, JPEG and BMP, limited to 20 MB per image. The UI performs WPF decode validation before import.
- \`PetSettings.ActiveAvatarId\` stores the current role. If the saved custom role no longer exists, startup restores the built-in Bichon.
- The manager UI is a WPF view; catalog persistence and file validation remain in Core so they can be unit-tested without WPF.
- M2 does not add 3D, animation retargeting, AI, voice, network sync or a marketplace.


## Behavior system (M3)

- \`PetBehaviorEngine\` lives in Core and is independent of WPF. It accepts caller-supplied timestamps and deterministically transitions among Idle, Greeting, Happy, Excited and Sleepy.
- Startup and tray restore trigger Greeting; click triggers Happy; gift interaction or three rapid clicks trigger Excited; 60 seconds of inactivity triggers Sleepy.
- Greeting, Happy and Excited have bounded durations and return to Idle unless the inactivity threshold has already elapsed.
- \`PetBehaviorPresentationResolver\` maps the state to a short message and a \`PetVisualEffect\`. Species-specific wording is separate from state transitions.
- \`PetBehaviorAnimationService\` is the WPF adapter. It maps effects to subtle transforms of the whole static image. It does not claim skeletal or per-limb animation.
- MainWindow owns one low-frequency DispatcherTimer for state advancement. The timer and animation service are stopped/disposed on application exit.
- Keep behavior rules in Core and rendering in App. Future animated frame sequences or 3D rigs can replace the presenter without rewriting the state machine.
- M3 first increment is offline and does not call AI, network services, microphone or speech APIs.


## Per-avatar persona and message presentation (M3-B)

- \`AvatarProfile\` owns a separate \`PersonaProfile\`; appearance metadata (species/breed/image path), identity/personality, behavior state and rendering remain separate concerns.
- \`PersonaProfile\` stores nicknames, self-reference, user address, up to three personality traits, speech style, response length, emoji level and up to five catchphrases.
- \`AvatarCatalogService\` owns schema v2. On v1 load it adds safe persona defaults and writes v2 while preserving valid avatar IDs, image paths, creation times and existing files. \`PetSettings.ActiveAvatarId\` is stored separately and is not modified by the catalog migration.
- A catalog with a schema version newer than the app's supported version is opened read-only to avoid accidental downgrade writes.
- \`PersonaProfileValidator\` validates editor input and normalizes persisted data. The WPF \`PersonaEditorWindow\` edits both built-in and imported profiles through \`AvatarCatalogService.UpdateProfile\`.
- \`PetBehaviorPresentationResolver\` accepts the active \`AvatarProfile\`, selects bounded local templates using state/species/persona, and rotates templates per avatar/state. Speech style is independent from personality traits; common trait tags add variations, while nicknames/catchphrases are available across speech styles. It does not call an AI provider, interpret free-form user text or store conversation memory.
- The older species-only resolver overload remains as a fallback for callers that do not have a full avatar profile.
- Future AI integration should consume \`PersonaProfile\` as context, but must remain behind a separate provider adapter and user opt-in; persona persistence itself has no network dependency.


## Companion identity and local interaction journal (M3-C)

- \`AvatarProfile\` remains the current visual/avatar catalog record. \`CompanionIdentity\` is a separate persistent individual with its own stable ID.
- \`CompanionIdentityStore\` uses SQLite at \`%LOCALAPPDATA%\\BichonDesktopPet\\companions.db\`; it does not rewrite \`settings.json\` or \`avatars/catalog.json\`.
- On startup, existing avatars are synchronized to companion records. The identity ID and creation timestamp remain stable when display name or initial persona is refreshed.
- The initial persona snapshot is stored separately from the evolving-personality placeholder. M3-C does not yet calculate personality growth.
- The local interaction journal records only bounded event metadata for pet clicks, gift interactions and tray wake. It does not record free-form user text.
- Deleting an avatar archives the linked companion record and retains its event history. Reattachment/archive management UI is a later increment.

## AI provider foundation (M3-C)

- \`IAiChatProvider\` is the provider-neutral text generation boundary.
- \`QwenChatCompletionProvider\` calls the DashScope OpenAI-compatible Chat Completions endpoint using model \`qwen-plus\`.
- \`QwenOptionsLoader\` reads the local settings file under LocalAppData and lets \`Qwen__ApiKey\`, \`Qwen__Endpoint\` and \`Qwen__Model\` environment variables override file values.
- The application creates the provider at startup and exposes it as \`App.AiChatProvider\`. M4-A's explicit chat window calls it only after a user sends a message; startup never sends a network request.
- Missing or invalid local configuration does not prevent the offline desktop pet from starting. API keys are not logged.
- Version one supports only system/user/assistant messages, non-streaming responses and usage extraction. Conversation persistence and pagination are implemented by the separate local ChatHistoryStore, not by the provider adapter. Tool calls, automatic retries, semantic memory retrieval and streaming remain out of scope.
- Qwen is the default provider, but companion identity, local storage and behavior code depend on the provider-neutral contract.



## AI text conversation (M4-A, first vertical slice)

- The explicit chat window is opened by the user from the pet context menu or tray menu. App startup never sends an AI request.
- `ChatWindow` calls the existing provider-neutral `IAiChatProvider`; the first configured provider remains Qwen `qwen-plus`.
- `ChatContextBuilder` builds a system message from the primary pet nickname and active persona; it excludes the management label and internal behavior/animation state. It appends only the latest 12 user/assistant messages and bounds each message to 2,000 characters.
- Before sending, the UI discloses that user text, pet nickname/persona settings and recent turns are sent to Qwen cloud for processing, and warns against entering sensitive information.
- `ChatHistoryStore` persists sessions and user/assistant messages locally in the existing `companions.db`, keyed by stable companion ID. It does not write message text to the interaction journal.
- Message history uses keyset pagination by the indexed auto-increment message ID. The initial view loads the latest 30 messages; older pages are queried only when requested, with a maximum page size of 100.
- The WPF message list uses a recycling `VirtualizingStackPanel`; only visible item containers are realized. The in-memory AI context remains bounded to the latest 12 messages and is independent of how many historical pages are viewed.
- The chat window uses a lightweight modern IM layout with a dedicated identity header, session toolbar, aligned role-specific bubbles and a separate composer. Existing pagination controls, keyboard submission and list virtualization remain in place.
- `ChatWelcomeMessageBuilder` generates the empty-session greeting locally from the first pet nickname and normalized `PersonaProfile` (self-reference, user address, speech style and recognized traits). The greeting is a transient UI-only placeholder with message ID 0; it is cleared before the first user message is appended, never saved to SQLite and never included in `ChatContextBuilder` history.
- The chat UI restores the latest session for the active companion and supports session switching, deleting one session and clearing all sessions for that companion. Foreign-key cascade removes messages when a session is deleted.
- User messages are committed locally before an outbound Qwen request; successful assistant responses are persisted after receipt. Closing/reopening the window does not remove saved history.
- When Qwen is not configured, explicit current-time/date/weekday questions remain available through the local clock; other AI chat requires a configured key. Existing desktop-pet features remain available.
- Requests are asynchronous, single-flight and bounded by a 50-second cancellation timeout. The UI handles cancellation, provider failures and network failures without logging conversation content.
- M4-A first slice does not implement streaming, semantic memory retrieval, automatic memory extraction, personality growth, voice, tool calls or arbitrary system actions.


### Conversation identity and response constraints

- `AvatarProfile.Name` is a management-only label. The first `PersonaProfile.Nicknames` entry is the primary pet name; subsequent entries are aliases. Chat title, local welcome and AI context use the primary nickname only, never the management label.
- `ChatContextBuilder` prioritizes factual correctness and direct task completion over persona performance. It excludes internal animation state and catchphrases, and instructs the model to avoid stage directions, physical actions, facial expressions and emotional narration. `ChatReplySanitizer` conservatively removes common parenthesized/asterisk-wrapped action asides from the returned text while preserving ordinary parenthetical explanations. Persona traits affect wording only, never factual content.
- The chat window and avatar/persona management windows share a restrained desktop visual language: neutral surfaces, thin rules, generous whitespace and minimal corner treatment rather than nested cards or conventional oversized chat bubbles.


## Local environment awareness and proactive care

- `SystemClockService` reads the Windows local clock and time zone. `LocalTimeQueryHandler` answers explicit current-time/date/weekday questions locally before the Qwen path; other Qwen prompts include a fresh local timestamp and UTC offset.
- `WindowsActivityMonitor` reads only the Windows `GetLastInputInfo` idle duration. `ActivityRhythmEngine` resets after 5 minutes idle, suggests a break after 60 minutes continuous activity, and applies a 90-minute cooldown. No keystrokes, mouse coordinates, active application, URLs, window titles or fixed bedtime are collected.
- `IpLocationService` checks the current public network exit through IPLogs only after weather reminders and automatic IP location have both been explicitly enabled. The request omits the `ip` field so IPLogs checks the request source. Raw IP addresses are not persisted.
- `NetworkPrivacyInspector` blocks automatic IP location when a Windows system proxy or likely active VPN/tunnel adapter is detected. `LocationTrustPolicy` requires a clean verdict, score below 0.30 and `is_vpn=false`; any positive proxy/Tor/relay/hosting/satellite flag rejects the location. Missing optional flags are not treated as positive evidence.
- IPLogs returns city/country, not reliable city coordinates. The city is resolved through Open-Meteo Geocoding. The resulting time zone must be within 90 minutes of the Windows system time zone before an IP-derived city is accepted. Manual city always overrides IP location. If an anonymous route is detected, a trusted IP city may be reused for at most 7 days; older cache is discarded.
- `OpenMeteoWeatherService` retrieves hourly temperature, apparent temperature and precipitation probability. `WeatherReminderPolicy` uses conservative thresholds and fresh data only; per-alert six-hour cooldown timestamps are persisted. Weather refresh runs hourly and only while weather care is enabled. Disabling weather care or changing the selected city cancels in-flight HTTP requests before another refresh is scheduled.
- Automatic IP location and weather care are disabled by default. IPLogs receives the public IP when opted in; its FAQ states access logs are retained for 30 days. IP location fields are attributed to DB-IP. Open-Meteo receives city coordinates and network requests; its free API is non-commercial and uses CC BY 4.0, while geocoding data is attributed to GeoNames. The weather reminder includes provider/source links.
- The app-level HTTP adapters are covered with fake `HttpMessageHandler` tests for IPLogs response parsing, fail-closed VPN decisions, Open-Meteo geocoding, city offsets and ISO-8601 timestamps; tests do not call live services. The current implementation uses manual city or privacy-checked IP city; Windows precise location API is not integrated. IP detection cannot reliably identify every residential proxy. Cross-day activity-pattern learning is also deferred; the current reminder policy is session-based and local.


## M4-B local memory (B1 revision and B2 initial increment)

`CompanionMemoryStore` uses additive SQLite tables keyed by stable companion ID. No fixed per-companion count cap; indexed timestamp/topic pagination defaults to 30 entries, max 100 per page. Topics and content remain bounded at 40 and 200 characters. Idempotent additive migration preserves older entries. `LocalMemoryExtractor` conservatively recognizes explicit ordinary preferences using a finite vocabulary and strict first-person grammar. `ObserveUserMessage` reads a persisted same-companion user message, stores category, source message ID, source and evidence grade, and updates only an older automatic entry when a newer explicit statement differs; manual confirmations are protected. A persisted per-companion message cursor rejects replay, including after deletion. Expanded finite-vocabulary grammar supports favorite-item, interest, coordinated preferences and explicit past/current corrections. Automatic local extraction and cloud retrieval are independent per-companion opt-ins, default off. Retrieval ranks companion-scoped records by exact topic, finite synonym groups, category and intent hints, with a bounded relevance bonus for important records. It excludes archived/expired representative entries, and selects from at most 48 candidates using actual serialized UTF-8 JSON bytes (2,400 bytes and a 12-entry safety ceiling). The prompt builder repeats the budget check. This is lexical matching, not embeddings or precise tokenization. New automatic preferences have a 180-day default lifetime, refreshed on reaffirmation unless manually overridden; older records are not retroactively expired. Legacy duplicate automatic aliases are archived without deleting original records. Manual confirmations are protected. `MemoryWindow` displays source metadata, paging, consent controls, importance, archive/restore and expiry settings. No backfill, extra AI extraction calls, semantic embeddings or personality updates. Chat and memory deletion remain separate.


### M4-B4 initial experience and relationship memory

`ExperienceMemoryExtractor` recognizes finite explicit user milestones and communication preferences. User-reported milestones are labeled as statements with UTC recording day, not independently verified events. `ObserveCompletedExchange` verifies persisted adjacent user and assistant messages in the same companion/session, only called after a valid reply is saved; records fixed topic/day descriptions and both source IDs, not assistant claims. A separate persisted reply cursor prevents replay after deletion. Experiences default to no expiry; communication preferences use existing automatic preference lifetime. Existing per-companion opt-ins, archive/delete and bounded JSON retrieval apply. A narrow follow-up vocabulary can reuse the preceding user query from the current session. No extra model calls, broad semantic inference, historical backfill or personality mutation.


### M4-B5 bounded expression adaptation

PersonalityGrowthStore owns additive companion-scoped settings, axis and adjustment tables; existing base persona and reserved evolving_personality_json remain untouched. Independent default-off consent enables local explicit user-feedback observation and application of fixed derived expression hints in normal Qwen requests and local care messages. Three distinct UTC dates within a 60-day window per step, magnitude at most two, replay cursor, conflict reset and no backfill. Pause disables learning/application, rollback restores the latest prior score, reset deletes growth records while retaining replay protection. No sentiment, attachment or engagement inference, no extra model calls. Growth records remain independent of history and memory deletion.


### Optional cloud-assisted literal evidence selection

CommunicationFeedback unifies explicit communication memory and growth evidence. Local preference syntax and lexical retrieval hints expand conservatively. CloudMemoryEvidence optionally selects literal complete clauses from narrowly gated current messages (160 characters max), only if whole-message local extraction found no candidates. Separate default-off opt-in requires automatic memory; disabling automatic memory atomically revokes cloud opt-in. One JSON-object request with 180 output tokens and a five-second cancellation deadline, no history or stored memory. Persisted message, consent, exact clauses, local extraction, duplicate/conflict checks are revalidated before any write. Source grade cloud_selected_literal identifies assisted selection. Unsupported models, malformed replies and failures fall back without preventing ordinary chat. No semantic embeddings or unrestricted model-authored facts.


### Advanced preference and semantic query extension

OpenPreferenceExtractor accepts explicit ordinary category statements with bounded open Chinese vocabulary under a separate default-off opt-in, preserving local validation and source labels. SemanticMemoryQuery optionally expands a locally unmatched current question into bounded category and search terms without sending stored memories; expansion applies only to automatic ordinary preference records, not manual facts or experiences. It is model-assisted query expansion, not vector retrieval. Both cloud assistance paths share a persistent per-companion 20 attempts/UTC day budget and at most one extra request per chat turn. Failed attempts count; prerequisites revoke dependent grants atomically. Fixed labeled corpus tests measure precision/recall/false positive rate, with mock provider and scoped retrieval tests. Explicit opposite communication feedback may reverse learned tendencies under existing growth thresholds.


## Planned 3D presentation boundary (M6)

M6 is an isolated technical validation, not a production renderer replacement.

- Keep 3D rendering in the WPF App presentation adapter; Core must not reference WebView2, Babylon.js, GPU or browser types.
- Preserve the existing transparent 280×360 DIP PNG window as the production path and fallback.
- Prototype in a separate preview window. Do not embed a WebView2 control into MainWindow until airspace, transparency, topmost behavior, hit testing, dragging and shutdown are verified on Windows.
- If WebView2 + Babylon.js is selected, bundle all HTML/JS/CSS/shaders/models locally. No CDN, remote texture, telemetry or model URL is allowed at runtime.
- Detect WebView2 Runtime availability before creating the renderer. Missing runtime or GPU support must return to the image path without blocking the rest of the app.
- Expose only a small, versioned and allowlisted message bridge between WPF and renderer; do not expose arbitrary host methods, file access or shell commands.
- Treat GLB files as untrusted input. Bound file size, mesh/node/material/texture/animation counts and decoded memory; reject external URIs and remote resources.
- Renderer ownership is explicit: stop animation/render loops, detach events and dispose GPU/model resources on model switch and window close.
- Do not add a 3D package to the production app until the isolated spike demonstrates offline operation, real GLB loading, Windows transparency/input compatibility and acceptable integrated-GPU performance.

M6-1A adds an opaque `ThreeDPreviewWindow` and fail-closed WebView2 Runtime probe. The standalone opaque preview uses the standard WPF `WebView2` control; `WebView2CompositionControl` remains a separate future evaluation for transparent overlays. Its context-menu entry is visible automatically in Debug builds; Release builds require the explicit `BICHON_M6_3D_PREVIEW=1` opt-in. M6-1B maps only the bundled `Assets/3d` folder through a virtual host and loads an original self-contained GLB using a limited WebGL2 viewer. The viewer supports basic triangle meshes, node TRS, base-color factors, linear translation/rotation animation and orbit/zoom controls; it is not a complete glTF implementation. No remote URI, CDN, WebMessage or host object is enabled. CI Run 46578507340 passed 401/401, and the user confirmed local Windows preview acceptance. M6-1C adds local-only FPS/render-submit/draw-call/triangle and WebGL capability diagnostics; no telemetry or remote requests are introduced. The active M6 plan and go/no-go gates are in [M6_3D_TECHNICAL_SPIKE.md](M6_3D_TECHNICAL_SPIKE.md).
