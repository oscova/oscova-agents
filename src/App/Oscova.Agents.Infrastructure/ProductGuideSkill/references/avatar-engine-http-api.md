# Engine HTTP API

Oscova Agents calls the Avatar Engine's HTTP server to select avatars, queue speech, show message-panel text and apply visual settings. The usual address is `http://127.0.0.1:11318`.

An HTTP API is a set of callable web addresses. The Avatar Engine binary provides this API. For Oscova's internal host proxy, see [Bridge Service](references/avatar-engine-bridge-service.md).

All engine routes use the `/avatarbridge` prefix. JSON responses use the engine's standard lower-camel field names. The complete presentation request requires the PascalCase field names shown in its example.

## Base URL

For a local engine, the base URL is usually:

```text
http://127.0.0.1:11318
```

An engine endpoint is the base URL plus the route. For example:

```text
http://127.0.0.1:11318/avatarbridge/health
```

The `api/avatarbridge` prefix identifies Oscova's host proxy. Direct engine requests use the public routes.

## Pairing and authorization

Pair once to receive a durable client credential:

1. Call `GET /avatarbridge/identity` and retain the nonsecret `engineId` with your saved credential.
2. Call `POST /avatarbridge/pairing/start`. The engine shows a six-digit code through its configured message panel for the code's remaining lifetime and never returns the code over HTTP.
3. Ask the user for that code, then call `POST /avatarbridge/pairing/complete` with a client name.
4. Save the returned `clientId` and `bridgeToken`. The token is returned only once. After the credential is saved, the engine replaces the code with `Paired` for five seconds.

```json
{ "pairingCode": "123456", "clientName": "Oscova Assistant - Office PC" }
```

```json
{
  "success": true,
  "description": "Avatar Engine paired.",
  "engineId": "0f3fae72-5253-4db4-b607-bbc966f07229",
  "clientId": "1592be03-d11f-4012-a73d-9a92c033c7b2",
  "bridgeToken": "v1.<credential>"
}
```

Send the token on authenticated requests:

```http
Authorization: Bearer <BridgeToken>
```

An authenticated client can call `health` before activation. Before sending any command, call `POST /avatarbridge/activate` with either `Shared` or `Exclusive` access:

```json
{ "accessMode": "Shared" }
```

The access mode lasts until the engine restarts. A restart clears activation from memory and keeps paired credentials.

| Access mode | Who can activate during one engine run |
| --- | --- |
| Shared | Multiple paired clients |
| Exclusive | One client |

The engine keeps one pending code. Calling `pairing/start` again redisplays the valid code and returns the remaining `expiresInSeconds` without extending its lifetime. Successful pairing consumes the code. The next client must start pairing again.

Each public route has its own limit. The engine rejects excess requests with `429 Too Many Requests` and `Retry-After`.

| Public route | Requests per minute per client IP |
| --- | --- |
| `identity` | 60 |
| `pairing/start` | 3 |
| `pairing/complete` | 10 |

| Credential or command state | Response |
| --- | --- |
| Missing, malformed or unknown credential | `401 Unauthorized` with `errorCode` set to `pairing_required` and `WWW-Authenticate: Bearer realm="AvatarBridge"`. |
| Valid client calls a command before activation | `409 Conflict` with `activation_required`. |
| Another client has Exclusive access | `403 Forbidden` with `exclusive_access_denied` takes precedence. |

Pairing and activation failures use these status codes:

| Status | `errorCode` | Meaning |
| ---: | --- | --- |
| `400` | `invalid_json` | The body is not valid JSON. |
| `400` | `invalid_request` | A required field has the wrong JSON type. |
| `400` | `pairing_code_missing` | `pairingCode` is absent. |
| `400` | `pairing_code_malformed` | The code is not exactly six digits. |
| `400` | `client_name_invalid` | The client name is absent or violates its length or control-character rules. |
| `400` | `pairing_code_invalid` | The well-formed code is incorrect and attempts remain. |
| `400` | `access_mode_invalid` | The access mode is not exactly `Shared` or `Exclusive`. |
| `401` | `pairing_required` | The bearer credential is missing or invalid. |
| `403` | `exclusive_access_denied` | Another client owns Exclusive access. |
| `409` | `pairing_not_started` | No pending code exists or the code was already consumed. |
| `409` | `activation_required` | The paired client has not activated for this engine run. |
| `409` | `exclusive_unavailable` | Shared mode is already active. |
| `409` | `access_mode_conflict` | The Exclusive owner requested Shared mode. |
| `410` | `pairing_code_expired` | The pending code expired. |
| `413` | `request_too_large` | The pairing or activation body exceeds its route limit. |
| `429` | `pairing_attempts_exhausted` | Five wrong codes cancelled the pending session. |
| `429` | `rate_limited` | The client IP exceeded this public route's limit. |
| `500` | `pairing_persistence_failed` | A new credential could not be saved. |
| `503` | `pairing_registry_unavailable` | The durable registry is unavailable or invalid. |
| `503` | `peer_address_unavailable` | The public route could not determine a client IP. |
| `503` | `crypto_unavailable` | Secure random generation or hashing failed. |

The engine stores only token verifiers in `Saved/AvatarBridge/pairings.json`. There is no reset endpoint or UI. To invalidate every credential:

1. Stop the engine.
2. Delete the file.
3. Restart the engine. It creates a new identity. All clients must pair again.

> **Warning:**
> The engine uses ordinary HTTP. Treat non-loopback access as trusted-network only because bearer tokens are not protected from network observers.

## Naming rules

Use the route for the kind of state you want to read or change.

| Operation | Route |
| --- | --- |
| Read or choose a named value | `{domain}/list` to read, `{domain}/select` to choose. |
| Set a scalar or structured property | `{domain}/{property}` with `POST`. |
| Run a lifecycle action | Imperative name such as `activate`, `speech/stop`, `message/clear` or `shutdown`. |
| Apply the entire visual presentation atomically | `presentation/settings`. |
| Read status | `health`. |

Speech uses a queue model. `speech/queue` enqueues an audio URL, and `speech/queue-file` enqueues a file already available to the engine.

Only the selected avatar processes speech. Selecting a different avatar stops the outgoing avatar's playback and clears its queued clips. Selecting the same avatar leaves its speech running.

## Response shape

Most command responses include:

```json
{ "success": true, "description": "ok" }
```

Some responses add the applied value, such as `selectedAvatar`, `selectedEmotion`, `volume`, `width`, `height`, or `savedFilePath`. Protocol failures use one stable shape:

```json
{ "success": false, "errorCode": "pairing_required", "description": "A valid Avatar Bridge credential is required." }
```

`health`, `avatar/list`, `hair/list`, `clothing/list`, and `emotion/list` return status or catalog data. These reads have no single applied setting.

Check both the HTTP status and `success`. Runtime command handlers can report validation, download, or asset-loading failure in their JSON response without a protocol-level HTTP error. Their failures generally contain `description`, rather than the pairing protocol's `errorCode`.

| Successful selection | What it confirms |
| --- | --- |
| `hair/select` | The engine validated the avatar and hair IDs, loaded the configured runtime assets and dispatched the runtime event. |
| `clothing/select` | The engine validated the avatar, slot and clothing ID and dispatched the selection. |

Check visual completion separately. Direct selections last for the current Engine session. Oscova settings can save and restore hair and outfit choices. Only the native API exposes individual garments. The C# bridge and MCP server omit those APIs.

## Message panel behavior

Use the message panel for subtitles, captions, persistent announcements or settings previews.

| Action | Panel behavior |
| --- | --- |
| `message/text` | Replaces the text without audio. |
| `message/display` | Replaces the text for this request's `durationSeconds`. The global display duration stays the same. |
| `message/clear` | Hides the panel. |
| Queue speech with a non-empty `message` | Replaces the panel text while the clip plays. |
| Queue finishes | The display delay starts after playback. New speech cancels the delay. On expiry, Auto layout and gesture framing reset together. |
| Queue speech with an empty `message` | Keeps the current text. |
| `presentation/settings` | Sets Auto, Subtitle or Side mode, both layouts and the display duration shared by ordinary text and speech messages. |
| `pairing/start` | Shows the engine-generated code for its remaining lifetime. Successful pairing shows `Paired` for five seconds. Both preserve panel position, style, opacity and global duration. |

## Validation

The engine rejects invalid input and leaves the supplied value uncorrected.

| Setting | Accepted values |
| --- | --- |
| `pairing/complete` | Body up to 1 KiB. `pairingCode` is six ASCII digits after trimming. `clientName` is 1 through 100 trimmed characters with no control characters. The code lasts two minutes, is one-use, and is cancelled after five well-formed wrong attempts. |
| `activate` | Body up to 256 bytes. `accessMode` is exactly `Shared` or `Exclusive`. |
| `speech/volume` | `0.0` through `1.0` |
| `message/text` | Non-empty `message` after trimming |
| `message/display` | Non-empty `message` after trimming and finite `durationSeconds > 0` |
| `presentation/settings` | `mode` is `Auto`, `Subtitle` or `Side`. Duration must be finite and `>= 0`. Each layout accepts yaw `-5` through `5` and font size `8` through `120`. Position and RGBA values must be finite and in the range `0` through `1`. Width and height must be finite and in `(0, 1]`. Each rectangle must fit within the screen. |
| `background/color` | RGB components `0` through `255` |
| `resolution` | width `1` through `7680`, height `1` through `4320` |
| `emotion/select` | case-sensitive emotion name, `blendSpeed > 0`, and finite `intensity` from `0` to `1` inclusive (default `1`) |
| `gesture/select` | Required `GestureName` string matching a case-sensitive name from `gesture/list`. `None` stops the current gesture. |
| `avatar/select` | case-sensitive avatar name |
| `hair/list` | required case-sensitive `AvatarName` query value |
| `hair/select` | case-sensitive `avatarName` and a `hairId` returned for that avatar |
| `clothing/list` | required case-sensitive `AvatarName` query value |
| `clothing/select` | case-sensitive `avatarName`, `slot` set to `top` or `bottom`, and a `clothingId` returned for that avatar and slot |
| `outfit/list` | required case-sensitive `AvatarName` query value |
| `outfit/select` | case-sensitive `avatarName` and an `outfitId` returned for that avatar |
| `graphics/preset` | `level` from `0` through `4`, mapping to Low, Medium, High, Epic, and Cinematic. Missing or other levels are rejected |

`speech/queue` requires a non-empty URL beginning with `http://` or `https://`. The download must succeed with a 2xx response and non-empty content. The engine recognizes MP3, WAV, FLAC, Ogg Vorbis, Opus, and Bink audio from the URL extension or response content type. An unsupported type, failed download, or failed local save returns `success: false`.

- An activated client can count cached speech downloads or clear them for all clients.
- Both file routes take an empty body and a fixed path with no query.
- Partial deletion returns HTTP 500 with `speech_file_delete_failed` and both totals.
- An incomplete scan returns `speech_file_access_failed`. A clear can still report progress.

Downloaded clips are saved under the engine's `Saved/AvatarBridge/SpeechFiles/` directory. A successful response means the file was saved and dispatched to the runtime, not that playback or lip sync has finished. `speech/queue-file` dispatches an engine-local `fileName` and does not download or verify the file in the HTTP handler. Oscova normally uses `/tts/` URLs generated by its speech synthesis service.

> **Important:**
> Each layout's yaw uses the engine range `-5.0` through `5.0`. The settings editor displays this as `-45` through `45` degrees. Position, size, and color controls display percentages and send normalized fractions.

## Host proxy differences

Use engine routes for direct integrations. The Blazor UI calls the Oscova host proxy.

| Host proxy route | Engine route |
| --- | --- |
| `api/avatarbridge/hair?avatarName=Oliver` | `/avatarbridge/hair/list?AvatarName=Oliver` |
| `api/avatarbridge/outfits?avatarName=Olivia` | `/avatarbridge/outfit/list?AvatarName=Olivia` |
| `api/avatarbridge/outfit/select` | `/avatarbridge/outfit/select` |
| `api/avatarbridge/emotions/set` | `/avatarbridge/emotion/select` |
| `api/avatarbridge/gestures` | `/avatarbridge/gesture/list` |
| `api/avatarbridge/gestures/select` | `/avatarbridge/gesture/select` |
| `api/avatarbridge/presentation/settings` | `/avatarbridge/presentation/settings` |

The host proxy also rejects `speech/queue` requests unless `url` is an absolute `http` or `https` URL whose path starts with `/tts/`. The engine route itself is documented as accepting an absolute audio URL.

`/avatarbridge/message/display` is available only through the direct Engine API. The Oscova host proxy does not expose a matching route.

## Endpoint reference

| Method | Path | Request | Response |
| --- | --- | --- | --- |
| `GET` | `/avatarbridge/identity` | none | `AvatarIdentityResponse` |
| `POST` | `/avatarbridge/pairing/start` | none | `AvatarPairingStartResponse` |
| `POST` | `/avatarbridge/pairing/complete` | `AvatarPairingCompleteRequest` | `AvatarPairingCompleteResponse` |
| `POST` | `/avatarbridge/activate` | `AvatarActivationRequest` | `AvatarActivationResponse` |
| `GET` | `/avatarbridge/health` | none | `AvatarHealthCheckResponse` |
| `GET` | `/avatarbridge/avatar/list` | none | `AvatarListResponse` |
| `POST` | `/avatarbridge/avatar/select` | `AvatarSelectRequest` | `AvatarSelectResponse` |
| `GET` | `/avatarbridge/hair/list?AvatarName={avatarName}` | none | `AvatarHairListResponse` |
| `POST` | `/avatarbridge/hair/select` | `AvatarHairSelectRequest` | `AvatarHairSelectResponse` |
| `GET` | `/avatarbridge/clothing/list?AvatarName={avatarName}` | none | native clothing list response |
| `POST` | `/avatarbridge/clothing/select` | native clothing selection request | native clothing selection response |
| `GET` | `/avatarbridge/outfit/list?AvatarName={avatarName}` | none | `AvatarOutfitListResponse` |
| `POST` | `/avatarbridge/outfit/select` | `AvatarOutfitSelectRequest` | `AvatarOutfitSelectResponse` |
| `GET` | `/avatarbridge/emotion/list` | none | `AvatarEmotionListResponse` |
| `GET` | `/avatarbridge/gesture/list` | none | `AvatarGestureListResponse` |
| `POST` | `/avatarbridge/gesture/select` | `AvatarGestureRequest` | `AvatarGestureResponse` |
| `POST` | `/avatarbridge/emotion/select` | `AvatarEmotionRequest` | `AvatarEmotionResponse` |
| `POST` | `/avatarbridge/speech/queue` | `AvatarSpeechQueueRequest` | `AvatarSpeechQueueResponse` |
| `POST` | `/avatarbridge/speech/queue-file` | `AvatarSpeechQueueFileRequest` | `AvatarSpeechQueueFileResponse` |
| `POST` | `/avatarbridge/speech/stop` | `AvatarSpeechStopRequest` | `AvatarSpeechStopResponse` |
| `GET` | `/avatarbridge/speech/files/count` | Empty | `fileCount` (64-bit integer) |
| `DELETE` | `/avatarbridge/speech/files/clear` | Empty | `deletedCount`, `failedCount` |
| `POST` | `/avatarbridge/speech/volume` | `AvatarSpeechVolumeRequest` | `AvatarSpeechVolumeResponse` |
| `POST` | `/avatarbridge/message/text` | `AvatarMessageTextRequest` | `AvatarMessageTextResponse` |
| `POST` | `/avatarbridge/message/display` | `AvatarMessageDisplayRequest` | `AvatarMessageDisplayResponse` |
| `POST` | `/avatarbridge/message/clear` | none or `{}` | `AvatarMessageClearResponse` |
| `POST` | `/avatarbridge/presentation/settings` | `AvatarPresentationSettingsRequest` | `AvatarPresentationSettingsResponse` |
| `POST` | `/avatarbridge/background/color` | `AvatarBackgroundColorRequest` | `AvatarBackgroundColorResponse` |
| `POST` | `/avatarbridge/resolution` | `AvatarResolutionRequest` | `AvatarResolutionResponse` |
| `POST` | `/avatarbridge/graphics/preset` | `AvatarGraphicsPresetRequest` | `AvatarGraphicsPresetResponse` |
| `POST` | `/avatarbridge/shutdown` | `AvatarShutdownRequest` | `AvatarShutdownResponse` |

> **Note:**
> The old byte-stream speech route is not exposed by the host proxy. Use `speech/queue` for URL clips or `speech/queue-file` for engine-local files.

## Stationary gestures

Read `gesture/list` for the installed gesture names instead of assuming a particular animation pack. Its response contains `success`, `description` and `gestures`, including `None`. Send a listed name to `gesture/select` as `{ "GestureName": "<catalog name>" }`. The response contains `success`, `description`, `selectedGesture` and `durationSeconds`.

- A successful gesture plays once on the body, blends in and out over 0.25 seconds and returns to relaxed idle.
- Selecting another gesture replaces the previous one. Facial expression and lip sync have independent controls.
- `None`, a forced speech stop, avatar selection or server shutdown stops the gesture. A normal speech stop lets it finish.

Unknown names, malformed payloads, unavailable animation assets, or an incompatible body return `success: false` with a description, an empty `selectedGesture`, and zero duration. These handler failures use HTTP 200, matching the setting endpoints. Pairing and activation authorization apply to both gesture endpoints.

## Request examples

Use the engine's JSON field names as shown. Most responses include `success` and `description`.

Queue an audio URL:

```json
{ "url": "http://localhost:11317/tts/session/line.wav", "message": "Hello" }
```

Queue an engine-local file:

```json
{ "fileName": "C:\\audio\\line.wav", "message": "Hello" }
```

Stop speech:

```json
{ "forcedStop": false }
```

Keep `forcedStop` set to `false` for the recommended graceful stop. Set it to `true` to interrupt immediately.

The response field `stopped` echoes `forcedStop`. A successful graceful stop returns `stopped: false`. Check `success` for request acceptance. The echoed `stopped` value does not confirm playback completion.

Set speech volume:

```json
{ "volume": 0.75 }
```

Select an avatar:

```json
{ "avatarName": "<name returned by avatar/list>" }
```

List that avatar's hair options with `GET /avatarbridge/hair/list?AvatarName=Oliver`, then select one of the returned IDs:

```json
{ "avatarName": "Oliver", "hairId": "nomad-wave-undercut" }
```

List that avatar's clothing options with `GET /avatarbridge/clothing/list?AvatarName=Oliver`, then select one returned ID for its slot:

```json
{ "avatarName": "Oliver", "slot": "top", "clothingId": "t-shirt-and-jacket" }
```

- Selecting a separate top or bottom keeps the other separate garment and hair. Selecting a separate garment also clears any full outfit.
- A full outfit appears in the `top` slot and replaces both visible garments. Select `default` for both slots to restore the original clothing and body.
- Select hair and clothing from the target avatar's list. Unavailable or incompatible options leave its appearance unchanged.
- A response of `success: true` confirms validation, asset loading and runtime event dispatch. Check the visible result separately. On failure, `description` gives the reason.
- A clothing ID identifies a garment option. Changing its material color preserves that ID.

For a complete clothing combination, list `GET /avatarbridge/outfit/list?AvatarName=Olivia` and send one returned ID to `POST /avatarbridge/outfit/select`:

```json
{ "avatarName": "Olivia", "outfitId": "altena-jeans" }
```

Each avatar has its own curated outfits. An avatar without configured outfits returns an empty list.

- The engine resolves and validates the internal top and bottom together before changing the clothing. A dress or combined outfit hides the separate bottom.
- Invalid IDs, missing garments or incompatible fitted meshes return `success: false` and preserve the current appearance.
- Selection lasts for this engine session and preserves hair and the active avatar.
- Success confirms application. Garments may still intersect during an animation.

Select an emotion:

```json
{ "EmotionName": "<name returned by emotion/list>", "BlendSpeed": 0.25, "Intensity": 0.5 }
```

`BlendSpeed` is the transition duration in seconds. `Intensity` is normalized emotion strength from `0` to `1`.

| Input | Effect |
| --- | --- |
| Omit `Intensity` | Uses `1` even after a request with zero strength. |
| `0` | Removes emotion influence while speech and blinking continue. |
| `0.5` | Applies half the configured influence. The visible expression may differ from half strength. |

Each successful selection applies the supplied intensity, including repeated selection of the same emotion. Success echoes the accepted value as `intensity` in the response. Negative, above-one or non-finite intensity fails before the emotion or its strength changes. The description reads `Intensity must be a finite number between 0 and 1.` The failure response uses `intensity` of `0` regardless of current scene state. Intensity is scoped to the request and is not persisted as a setting.

Show text without audio:

```json
{ "message": "Text to show without audio" }
```

Show text for a one-shot duration without changing the global display duration:

```json
{
  "message": "Temporary announcement",
  "durationSeconds": 10
}
```

The response echoes `message` and `durationSeconds` with `success` and `description`.

Submit both presentation layouts with `POST /avatarbridge/presentation/settings`:

```json
{
  "Mode": "Auto",
  "DurationSeconds": 5,
  "Subtitle": {
    "Yaw": 0,
    "PositionX": 0.25,
    "PositionY": 0.75,
    "Width": 0.5,
    "Height": 0.2,
    "FontSize": 32,
    "Red": 1,
    "Green": 1,
    "Blue": 1,
    "Alpha": 1
  },
  "Side": {
    "Yaw": 1.5,
    "PositionX": 0.05,
    "PositionY": 0.2,
    "Width": 0.4,
    "Height": 0.6,
    "FontSize": 32,
    "Red": 1,
    "Green": 1,
    "Blue": 1,
    "Alpha": 1
  }
}
```

Every field shown above is required, using the exact field casing. `Mode` must be exactly `Auto`, `Subtitle`, or `Side`. `DurationSeconds` must be a finite, nonnegative number. Each layout has these limits:

| Fields | Requirement |
| --- | --- |
| `Yaw` | Finite number from `-5` through `5`. |
| `PositionX`, `PositionY` | Finite screen fractions from `0` through `1`. |
| `Width`, `Height` | Finite screen fractions greater than `0` and at most `1`. |
| Rectangle extent | `PositionX + Width <= 1` and `PositionY + Height <= 1`. |
| `FontSize` | Integer from `8` through `120`. |
| `Red`, `Green`, `Blue`, `Alpha` | Finite numbers from `0` through `1`. |

To select another mode, submit the complete configuration with `Mode` changed. The Side example requires visual calibration for your avatar and window size. A valid rectangle does not prove that the avatar is within the camera frame.

In Auto, the engine chooses the layout before revealing the message characters:

1. It measures the full message against the Subtitle layout's available inner height.
2. The first message that overflows selects Side. Later messages (even short speech sentences) keep Side. Each new message restarts the existing display timer.
3. Explicitly clearing the panel or letting the timer expire resets Auto to Subtitle.

Forced Subtitle and Side keep the selected layout after the panel clears. Camera yaw, box position and box size animate toward the selected layout.

Successful requests return HTTP `200` with `success: true`, `description: "Presentation settings accepted successfully."`, and `settings` containing the accepted complete configuration. Invalid settings return HTTP `200` with `success: false` and a field-specific `description`, before any presentation update is delivered. Failure `settings` contain neutral defaults and do not report current scene state. The endpoint requires the existing paired bearer token and activation.

> **Note:**
> Request acceptance confirms validation and delivery only. It does not prove completed viewport animation or avatar containment.

Set window and rendering state:

```json
{ "red": 32, "green": 32, "blue": 32 }
```

```json
{ "width": 1920, "height": 1080, "fullscreen": false }
```

Set the quality preset and the independent runtime ray-tracing state:

```json
{ "level": 4, "rayTracingEnabled": false }
```

The response reports the effective state:

```json
{
  "success": true,
  "description": "Graphics preset set to level 4 (Cinematic); ray tracing disabled.",
  "level": 4,
  "presetName": "Cinematic",
  "rayTracingEnabled": false
}
```

Ray tracing is independent of `level` and defaults to Off. Omitting `rayTracingEnabled` requests Off.

- Ray tracing requires supported hardware and rendering configuration. If the engine cannot apply the requested state, the request fails before it dispatches the quality preset.
- Enabling the master runtime switch does not automatically enable Lumen or another ray-traced effect.

Request shutdown:

```json
{ "forceShutdown": false }
```

## Health and catalog examples

Select names and IDs from the running engine's lists for your avatar. The examples illustrate the response shape. A successful hair or clothing list can be empty if the avatar has no configured options.

Successful responses expose these fields. Commands include `success` and `description` unless listed otherwise:

| Route | Additional response fields |
| --- | --- |
| `identity` | `success`, `engineId` only |
| `pairing/start` | `expiresInSeconds` |
| `pairing/complete` | `engineId`, `clientId`, `bridgeToken` |
| `activate` | `accessMode` |
| `health` | `success`, `status`, `version`, `port` only |
| `avatar/list`, `emotion/list` | `avatars` or `emotions`, each an array of names |
| `avatar/select`, `emotion/select` | `selectedAvatar`, or `selectedEmotion`, `blendSpeed` and normalized `intensity` |
| `hair/list`, `clothing/list` | `avatarName` and `hairOptions` or `clothingOptions`, as shown below |
| `hair/select` | `selectedAvatar`, `selectedHair` |
| `clothing/select` | `selectedAvatar`, `selectedSlot`, `selectedClothing` |
| `outfit/list` | `avatarName`, `outfits`, each containing `outfitId` and `displayName` |
| `outfit/select` | `selectedAvatar`, `selectedOutfit` |
| `speech/queue` | `savedFilePath` |
| `speech/queue-file` | No additional fields |
| `speech/stop`, `speech/volume` | `stopped` or `volume` |
| `message/text`, `message/display` | `message`, plus `durationSeconds` for `message/display` |
| `message/clear` | `cleared` |
| `presentation/settings` | `settings`, containing accepted mode, duration, and both complete layouts |
| `background/color` | `red`, `green`, `blue` |
| `resolution` | `width`, `height`, `fullscreen` |
| `graphics/preset` | `level`, `presetName`, `rayTracingEnabled` |
| `shutdown` | `shutdownInitiated` |

Health response:

```json
{ "success": true, "status": "running", "version": "1.0.0", "port": 11318 }
```

Avatar list response:

```json
{ "success": true, "description": "ok", "avatars": ["<engine-provided avatar name>"] }
```

Hair list response:

```json
{
  "success": true,
  "description": "Available hair options retrieved successfully.",
  "avatarName": "Oliver",
  "hairOptions": [
    { "hairId": "default", "displayName": "Original" },
    { "hairId": "nomad-wave-undercut", "displayName": "Nomad Wave Undercut" }
  ]
}
```

Clothing list response:

```json
{
  "success": true,
  "description": "Available clothing options retrieved successfully.",
  "avatarName": "Oliver",
  "clothingOptions": [
    { "slot": "bottom", "clothingId": "default", "displayName": "Original Shorts" },
    { "slot": "top", "clothingId": "default", "displayName": "Original T-Shirt" },
    { "slot": "top", "clothingId": "t-shirt-and-jacket", "displayName": "T-Shirt and Jacket" }
  ]
}
```

Outfit list response:

```json
{
  "success": true,
  "description": "Available outfits retrieved successfully.",
  "avatarName": "Olivia",
  "outfits": [
    { "outfitId": "altena-jeans", "displayName": "Altena Blouse & Jeans" }
  ]
}
```

Emotion list response:

```json
{ "success": true, "description": "ok", "emotions": ["<engine-provided emotion name>"] }
```

Speech queue response:

```json
{ "success": true, "description": "queued", "savedFilePath": "C:\\Avatar\\clips\\line.wav" }
```

## Related articles

- [Bridge Service](references/avatar-engine-bridge-service.md)
- [Speech and Avatar Flow](references/avatar-engine-speech-flow.md)
- [Avatar Settings](references/avatar-engine-settings.md)
