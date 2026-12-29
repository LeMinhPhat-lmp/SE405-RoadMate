# RoadMate frontend

## Mobile configuration

Open `frontend/roadmate` in your IDE, select Android or iOS, and press **Run**. Plain `flutter run` also works. With no local configuration, RoadMate uses the deployed Northflank API and the tracking links it returns.

To customize the URLs, copy [config/.env.example](config/.env.example) to `config/.env` once and edit it in your IDE.

```dotenv
ROAD_MATE_API_URL=https://se405--roadmate-api--ljblxjftqwc2.code.run/api/v1
ROAD_MATE_TRACKING_ORIGIN=
```

- Keep `/api/v1` at the end of the API URL.
- Leave the second value blank to use server-generated links, or supply the HTTPS origin of the tracking Worker without `/track`. This changes links shared from navigation. The backend controls SMS links.
- Stop and run the app again after editing. Already installed builds require a rebuild. Explicit `--dart-define` values take precedence over the file.
- The local file is Git-ignored. Flutter packages the contents of `config/` on Android and iOS, so keep only public settings there. Never include credentials or tokens. The web viewer uses its own build settings.

## Mounted motorcycle crash detection

Confirm **Gắn trên giá đỡ xe máy** at trip start. Secure the phone, hold the bike upright for a few seconds and keep the mount fixed. Use rest mode before removing it. The detector compares gravity direction relative to the mount and cannot determine rider separation, injuries or whether the mount itself broke. A bike already stationary before impact is excluded. Missing sensors limit detection. Manual SOS remains available.

- The requested accelerometer and gyroscope period is 20 ms. The detector uses measurement times, a ten-second motion history and GPS speed quality. Acceleration gaps over 250 ms invalidate a candidate. A stable trailing window needs at least 12 readings spanning 1.3 seconds out of 1.5 seconds.
- A shock or rapid rotation opens up to 15 seconds of observation. The detector considers changes in orientation, peak count, deceleration, movement recovery and post-event GPS. The point weights are provisional. A score alone cannot authorize automatic escalation.
- A **check** closes after 30 seconds unless the rider requests help. An **emergency** starts a 30-second cancellable countdown. The runtime stores the trip, deadline, evidence and an available recent position on the device. It rechecks on resume or restoration. OS suspension or process death can delay escalation until the app runs again. No GPS fix or network can delay delivery. A separate opt-in lets the app post to the same attached riding group using the alert's retry key.
- The crash simulation and trace replay cannot dispatch real alerts. Simulated GPS speed also puts crash handling into demonstration mode. Turn it off before riding. Other debug features and normal trip monitoring can send real alerts.

### Record and evaluate clips

In a test trip, enable **Debug Simulator → Ghi thử cảm biến trên giá đỡ**. Operate controls only when safely parked. The rolling capture lives in memory for up to 25 seconds, freezes on detection and is erased at trip end. Stop capture before reviewing a clip. Label it, replay locally or explicitly export JSON before ending the trip. Exports contain relative microseconds, acceleration in m/s², rotation in rad/s and qualified speed in km/h. They exclude coordinates and user identifiers. Use distinct filenames.

Run from this directory. Place each rider's files in a separate directory. Keep every clip from a trip in the same directory and assign labels independently of the app decision.

```sh
flutter test --no-pub test/mounted_crash_test.dart
dart tool/replay_crashes.dart /path/to/clips/*/*.json > /tmp/replays.jsonl
uv run --no-project --with scikit-learn python tool/evaluate_crashes.py /tmp/replays.jsonl
```

Replay compares all sensitivities. The optional random forest benchmark holds out one rider at a time and excludes unverified clips. It requires both incident and non-incident examples from at least two riders each. It never installs a model in the app. Clip-level precision and recall do not estimate false alarms per riding hour. For field validation, separately log uninterrupted ride hours, sensor outages, battery drain, prompt latency and successful delivery with staging contacts on locked and unlocked phones. Use verified recordings for crashes. Never stage a crash.

## Test the accelerometer on a phone

With no trip active, open **Tôi → An toàn → Cảm biến trực tiếp**. For a standalone run without sign-in, use `flutter run -t tool/sensor_monitor.dart` from this directory. Run `flutter run` again to return to the full app.

### Walking with real GPS

Select **Đi bộ · GPS**, choose the speed and acceleration thresholds, and tap **Bắt đầu đi bộ**. Grant precise location access and keep the monitor open. Walk outdoors at a comfortable pace. Lower the speed threshold if needed. After exceeding the selected speed, stop, lift the phone gently and hold it still for five seconds. Do not strike or drop the phone.

The defaults require a GPS reading **above 5 km/h** in the previous ten seconds, acceleration of **at least 1.3 g**, a new GPS reading **below 3 km/h** after the movement, and stability during the five-second check. GPS speed readings older than three seconds cannot confirm a stop. The result stays on screen, and **Đủ 4 điều kiện · Không gửi SOS** means all four checks passed. GPS stops when the trial ends. Leaving the foreground cancels a running trial.

### Stationary comparison

Select **Tại chỗ** for simulated speed and live acceleration.

1. Rest the phone on a table. The sample count should rise and the magnitude should stay near 1 g. Tilt the phone to see X, Y and Z change.
2. Select **40 → 0 km/h** and tap **Bắt đầu thử**. Gently lift the phone until the trace crosses the yellow line, then hold still for five seconds. Never drop or strike the phone.
3. Repeat with **40 → 40 km/h**. The speed check should fail even if the phone stays still.

Optional GPS in stationary mode is for display only. Both modes use a separate lift-and-hold exercise, leave trip settings unchanged and cannot send SOS alerts. They verify the sensor connection. Use replay for the mounted detector. Real-world accuracy requires separate validation.

## Testing the integrated ride features

The Android app needs the Firebase client file described below. Use a test account and consented test contacts. A live backend can persist telemetry and send real SMS or push alerts, including automatic low-battery alerts.

```bash
flutter pub get
flutter test --no-pub --concurrency=1
flutter run
```

| Where | Check |
|---|---|
| Trang chủ | Open **Tiện ích**. Grant location access, change categories and open a marker. Tap **Theo dõi** to paste a shared link. |
| RoadMate AI | Open **RoadMate AI** from Home or **Thêm → RoadMate AI** during a ride. Send a suggested question, then use **Lịch sử trò chuyện** to reopen or delete the conversation. |
| Tạo | Plan a trip, create a group or pick a completed trip to publish. Review visibility before saving. |
| Trang chủ → Chuyến đi | Tap the weather icon on a draft before starting. Compare hourly times and warnings at each stop. |
| Navigation | Tap **Thêm** or swipe up on the ETA. Open weather, nearby places or a group. Return to check the map orientation, voice guidance, recenter and night mode. |
| Nhóm | Create a route, join from a second account, then follow the group ride steps below. |
| Tôi | Manage emergency contacts. Use a staging API with delivery sinks for crash, SOS and low-battery tests. |
| Khám phá | Search public routes, open a rider profile, comment, bookmark or copy a route. Use **Tìm đoàn** to request a place and the inbox icon to review or withdraw requests. |
| Tôi → Nhật ký | Open a trip and use the menu for videos, all memories and alert history. Tap the pencil to change the location label, mood or rating. |

## Community and journal

- **Khám phá → Cung đường** shows recent and popular public trips. **Gần bạn** requests location only when tapped and selects departures within 25 km. Tap again to clear the location filter.
- Swipe between up to five photos, tap to zoom or double-tap to like. Use the bookmark to save the post. **Lưu thành chuyến đi** makes a separate draft after confirmation.
- **Tôi** shows public totals and recent posts. Tap the gear for private account and safety controls. Open **Nhật ký** for album and list views, the timeline and the photo map.
- **Nhóm → Nhập mã** accepts a six-character invitation. Tap a chat bubble to read messages or **Vào phòng** to manage the ride. The dot compares the latest message with the last one read on this device for this account. Refresh the list to fetch current previews.
- Run this branch’s API for nearby route filtering, galleries, journal covers and chat previews. It uses the existing database schema.

## Packing, publishing and group chat

- Open **Chuyến đi → Hành lý**. Use a template or enter one item per line. For a trip attached to a group, choose **Cả nhóm** before adding shared items. The progress bar counts personal and shared items together. The room menu also opens **Đồ chung của nhóm**. Members can claim unassigned items and leaders can reassign them.
- Open a finished trip in **Nhật ký → Tổng kết & chia sẻ → Chia sẻ lên cộng đồng**. Public trips include the route and all memories, including coordinates. Select **Chỉ mình tôi** to remove the trip from the public feed. Live tracking links are managed separately under **Thêm** during a ride.
- Leaders can change visibility, approval rules, pace, capacity and the cover in the room menu under **Cài đặt nhóm**. Review applicants under **Yêu cầu tham gia**. In chat, long-press a message to reply or delete it. Image and video uploads require configured backend storage.
- On Home, the weather search icon opens a forecast for any place. During navigation, **Thêm → Tên đường** shows the current street and direct travel times to remaining stops. **Đổi giờ về** changes the expected return time. **Thu hồi link theo dõi** disables an existing viewer link.
- Tap the photo in **Tôi → Thông tin cá nhân** to view, change or remove it. The language preference is stored on the account. The interface is in Vietnamese.

Use the backend from the same branch for saved publishing settings and the initial chat presence list. Forward the SignalR hub at `/hubs/group-chat` on the API host. Chat can retrieve messages over HTTP during a hub outage. Use `flutter test --no-pub test/api_features_test.dart` for the mock API workflow tests.

## RoadMate AI

New chats use the active trip when you open the assistant. The server can include route details in the model prompt. Reopening a conversation keeps its original trip association. The first successful reply creates the conversation, and drafts stay in memory while the assistant is open.

Configure the model provider on the backend. The app uses the authenticated RoadMate API and needs no model key. Run `flutter test --no-pub test/assistant_test.dart` for chat tests with simulated HTTP responses.

## Profile and personal phone

Tap the camera badge on **Tôi** or **Thông tin cá nhân** to view, replace or remove the profile photo. Choose a picture from the library or camera, pan and zoom, then tap **Dùng ảnh này**. This saves the photo separately from name and phone edits. The whole square is public, including corners outside the circular guide.

Deploy the matching API first, then rebuild the client. Confirm the phone's `ROAD_MATE_API_URL` points to that deployment. Run the following from `frontend/roadmate` with the HTTPS address of your updated API in place of the example host.

```bash
flutter pub get
flutter run --dart-define=ROAD_MATE_API_URL=https://your-api.example/api/v1
```

A physical phone needs a reachable API address. The default configuration targets Northflank. Hot reload alone cannot remove the old native storage plugin or apply a new build-time URL.

**Upload flow.** Tapping **Dùng ảnh này** sends a single authenticated `PUT /api/v1/me/avatar` with a JSON `png` field containing a base64-encoded 512 × 512 PNG (up to 2 MiB decoded). The API writes a unique object under `users/{internalUserId}/avatars/`, saves the download URL and returns the updated profile. The app no longer writes directly to Firebase Storage. The URL allows anyone who has it to see the photo. Treat the photo as public. Removing it uses `PUT /api/v1/me` with an empty `avatarUrl`. Cleanup of replaced API-managed files is best effort. Older client-uploaded and external files are left alone.

**Backend setup.** Configure `Firebase__CredentialPath` with the path to a service account file mounted on the server and `Storage__Bucket` with the Firebase bucket name without `gs://`. The service account needs permission to create objects and to delete old ones in the avatar folder. Keep credentials on the server. No client write rule is needed. Restart the API after configuration changes.

| Symptom | Check |
|---|---|
| No API call | Check the installed build, API origin and signed-in session. Canceling the picker or crop screen sends nothing. An accepted upload logs `Avatar upload started` before the bucket write. The standard HTTP log appears at completion. |
| 404 or 405 | Check that the API version and reverse proxy serve `PUT /api/v1/me/avatar`. |
| 401 or 403 from RoadMate | Check the account session and access to the API. |
| `STORAGE_NOT_CONFIGURED` | Check the bucket name and whether the API loaded its credential file at startup. |
| `AVATAR_STORAGE_DENIED` | Check the backend service account's write access to that bucket. Changing phone gallery permissions will not fix this error. |
| `AVATAR_TIMEOUT` or no confirmation | The storage operation has a 15-second deadline. The client stops waiting after 25 seconds. Pull down on **Tôi** to reload before retrying in case the write completed. |

For a smoke test, save a new photo, reload **Tôi**, check the public profile from a second test account, then replace and remove the photo. Keep the URL token, authorization headers and image body out of logs and recordings.

Open **Tôi → Thông tin cá nhân** or the pencil. The name syncs to the account. An old email-as-name is repaired automatically when the Firebase account provides a display name. Use the editor when that name is unavailable.

The editable phone number stays in local app preferences under your account ID. Clear the field to delete it. It is unverified, sends no SMS and does not change Firebase, the server phone or emergency contact matching. A server phone, if present, is shown separately. Use **Thông tin y tế & xe** for medical and vehicle details.

## Start a group ride

1. On the leader's phone, choose **Nhóm → Tạo nhóm**. Enter a name, select **Điểm tập trung** and **Điểm đến**, then add any stops in order. The preview shows the route, distance and estimated time. A room can also start without a route. The leader can set both endpoints in the room.
2. Share the invitation code. Join from another account. The leader taps **Cả đoàn xuất phát**.
3. Each rider opens the room and taps **Bắt đầu chuyến đi cùng đoàn**. Review the safety settings and enable the group switch to share GPS and battery. Public tracking is a separate switch. Both start off for group rides.
4. Tap **Bắt đầu ngay**. Each rider has a personal trip and their own safety settings. On the navigation map, tap **Cả đoàn** to frame the riders, then **Định tâm** to follow yourself again.
5. To change sharing on a running trip, use **Thêm → Đi nhóm**, open the room and toggle **Chia sẻ vị trí chuyến đang đi**.

Each phone calculates directions from the same meeting point, destination and ordered stops. Directions may vary with traffic or rerouting. Group settings store endpoints. New rooms with stops also store a readable itinerary in the group description, up to eight stops with abbreviated names and coordinates. Editing that text outside the app can remove the shared stops. Keep the room private if the itinerary is sensitive.

Positions come from trip uploads. The map checks for updates every ten seconds when heartbeats are sparse. The API supplies last known positions without a per-member sharing flag. The app marks positions older than two minutes as stale and removes them from the map after five minutes. Position updates are not instantaneous.

## Try the web viewer without an account

Run **one** command from this directory. The first build needs the Flutter SDK, Python 3 and dependencies. Stop the local viewer with Ctrl+C.

```bash
bash tool/tracking.sh demo
```

Open [the simulated ride](http://127.0.0.1:8080/track/00000000000000000000000000000000). The viewer refreshes every ten seconds. Demo mode generates the position locally and rejects other tokens. The browser still requests map tiles.

To use a real test link instead, stop the demo and run

```bash
bash tool/tracking.sh live
```

This uses the deployed RoadMate API by default. Optionally export `ROAD_MATE_API_URL` with a different HTTPS API ending in `/api/v1`. Use a test account with controlled contacts, since the live app can trigger alerts. On the phone start a ride, open **Thêm → Chia sẻ link theo dõi** and copy the message. Paste it at [the local viewer](http://127.0.0.1:8080/). You can also open `http://127.0.0.1:8080/track/<token>` in a private browser window. Treat a real link as private.

The map starts centered on the latest position. Pan or zoom with gestures, a mouse wheel or **+ / −** to explore without automatic recentering. Tap **Toàn tuyến** for the route overview or **Về vị trí** to follow the rider again.

Keep the viewer's referrer policy set to `strict-origin` in HTML and on the web host. This lets OpenStreetMap identify the site without receiving the private tracking path. If map tiles show a blocked notice after an update, restart the preview server and open the demo in a fresh browser tab. See the [OpenStreetMap tile policy](https://operations.osmfoundation.org/policies/tiles/).

The preview server only listens on the same computer. It forwards anonymous reads of the trip, route and alert, plus explicit same-origin ACK submissions. For a previously built relative-URL bundle, skip the rebuild with `python3 tool/preview_tracking.py --demo` or set `ROAD_MATE_API_URL` and run `python3 tool/preview_tracking.py`.

## Development login

For a local development API, the app can run without a Firebase cloud project. It uses
the ASP.NET Core API with `X-Dev-Uid: user1`, matching the backend's
development authentication mode. The UI also opens when the backend is offline;
API-backed screens show their request error until the backend is available.

## Run against the local backend

Set `ROAD_MATE_API_URL` in `config/.env` to `http://10.0.2.2:5000/api/v1` for the Android emulator. For a physical Android device use the computer's LAN address, for example `http://192.168.1.10:5000/api/v1`. Then stop the app and press **Run** again.

Make sure the backend listens on the LAN interface, Windows Firewall allows
port `5000`, and the phone and computer are on the same network.

## Parent tracking website (Flutter Web)

The public share page opens at `/track/<token>` without requiring a RoadMate
account. It reads live trip data from the backend; publishing a new website
build is only needed when the Flutter app itself changes.

Run locally in Chrome from `frontend/roadmate`:

```bash
flutter run -d chrome --dart-define=ROAD_MATE_TRACKING_ONLY=true --dart-define=ROAD_MATE_API_URL=http://localhost:5027/api/v1
```

### Hosting without changing the API

Run `bash tool/tracking.sh build`. Serve `build/web` at the root of a dedicated HTTPS host. Rewrite `/track/<token>` and `/ack/<token>` to `/index.html`. Reverse proxy GET and POST for `/api/v1/public/ack/<token>` and GET for `/api/v1/public/track/<token>` and its `/route` suffix to the same paths on the API host. Tokens are 32 hexadecimal characters. Disable caching and request-path logging on these routes. Do not forward cookies or authorization headers. The Python preview server is for local use.

To change mobile share links, see [Mobile configuration](#mobile-configuration).

### Deploy tracking and ACK to Cloudflare Workers

Run these commands from `frontend/roadmate` with Flutter, Node.js 22.19+ and npm. The separate `roadmate-tracking` Worker serves both pages. The admin Worker has its own configuration.

```bash
# Verify the release build and Wrangler configuration without publishing.
bash tool/deploy_tracking.sh --dry-run

# Sign in once if needed, then publish to the intended Cloudflare account.
npx --yes wrangler@4.177.0 login
npx --yes wrangler@4.177.0 whoami
bash tool/deploy_tracking.sh
```

The script builds the tracking-only release in `build/tracking-web`. Use `bash tool/deploy_tracking.sh build` to build without invoking Wrangler. The site calls the deployed Northflank API directly. To target another API, set `ROAD_MATE_API_URL` to its public HTTPS URL ending in `/api/v1` before building. Never put credentials in this value. The relative-URL build produced by `tool/tracking.sh` requires a proxy and stays in `build/web`.

Wrangler prints the deployment URL. Open the root and both direct paths in a browser. The [SPA setting](https://developers.cloudflare.com/workers/static-assets/routing/single-page-application/) serves Flutter at `/track/<token>` and `/ack/<token>`. The [asset headers](https://developers.cloudflare.com/workers/static-assets/headers/) limit referrers to the site origin and disable caching on private routes. Avoid logging private paths.

#### Backend handoff after deployment

Use the actual HTTPS origin from Wrangler in place of `https://roadmate-tracking.example.com`. Keep existing CORS origins and use the next unused array index (shown as 1 if the admin site occupies 0).

```dotenv
Tracking__BaseUrl=https://roadmate-tracking.example.com/track
Tracking__AckUrl=https://roadmate-tracking.example.com/ack
Cors__AllowedOrigins__1=https://roadmate-tracking.example.com
```

The API needs the private ACK preview and confirmation endpoints. Until the updated backend allows this origin and issues new links, the website can load but live requests or SMS links may still fail. If the mobile app overrides `ROAD_MATE_TRACKING_ORIGIN`, update that build setting too. Test with controlled contacts before sharing real links.

## Firebase setup

Use the existing Firebase project [`se405-roadmate`](https://console.firebase.google.com/project/se405-roadmate/overview).
Enable **Authentication > Sign-in method > Email/Password**. Register an
Android app with package name `com.example.roadmate`, then download
`google-services.json` into `android/app/`. The Gradle build applies the
Google Services plugin when this file exists. Run `flutter pub get` and start
the app. The app displays a Firebase email/password sign-in screen when Firebase
is configured.

After sign-in or registration, the app calls `/api/v1/auth/sync` and sends the
Firebase ID token as `Authorization: Bearer <token>` on subsequent requests.
The backend validates that token and maps its Firebase UID to the RoadMate
user.

After sign-in, RoadMate requests notification permission, obtains an FCM token,
and syncs it to `/api/v1/auth/sync`; refreshed tokens are synced again. The app
shows incoming foreground FCM alerts as local notifications. The backend sends
FCM to emergency contacts who have a RoadMate account linked to their verified
phone number. SMS remains the fallback for contacts without a linked account.

For the backend, create a Firebase service-account key from **Project
settings > Service accounts** and store it outside the repository. Configure
the backend with .NET user secrets (run from `backend/src/RoadMate`):

```powershell
cd backend/src/RoadMate
dotnet user-secrets init
dotnet user-secrets set "Firebase:ProjectId" "se405-roadmate"
dotnet user-secrets set "Firebase:CredentialPath" "D:\Secrets\roadmate-firebase-admin.json"
```

For real SMS delivery, configure an eSMS account and set its credentials as
user secrets; the default provider only logs SMS and does not send anything:

```powershell
dotnet user-secrets set "Sms:Provider" "esms"
dotnet user-secrets set "Sms:ESms:ApiKey" "<your-eSMS-api-key>"
dotnet user-secrets set "Sms:ESms:SecretKey" "<your-eSMS-secret-key>"
dotnet user-secrets set "Sms:ESms:Sandbox" "true"
```

Confirm the eSMS account's supported SMS type/brandname before using live
delivery. Test first with sandbox mode or a controlled test number. Never put
service-account keys or SMS credentials in app settings, source control, or the
Flutter app. Set `Auth:UseDevAuth` to `false` when testing Firebase
authentication; keep it `true` for the development-header fallback before
Firebase is configured.

Do not commit `google-services.json` or the Firebase service-account JSON.
FCM push requires the backend service-account credential; Firebase client
configuration alone only enables client authentication and token registration.

### Safe notification smoke test

1. Start the backend with the Firebase service account and eSMS configured.
2. Sign in on two devices/accounts. Add the second account's verified phone
	number as an emergency contact on the first account.
3. Start a trip on the first account and trigger the SOS demo only with consent
	and a controlled test recipient. Verify the backend alert delivery records
	show SMS and, for the linked account, push.
4. Do not test by sending messages to emergency services or uninvolved people.

## MVP trip flow

The current Android MVP includes route calculation through
`/api/v1/routes/directions`, trip lifecycle through `/api/v1/trips`, GPS point
and heartbeat uploads through `/api/v1/trips/{id}/points` and `/heartbeat`,
tracking-link creation and sharing, long-press SOS, emergency-call shortcut,
crash-alert demo, text notes, and camera photo memories uploaded to Firebase
Storage before being saved through `/api/v1/trips/{id}/memories`.

The backend needs a Goong API key for directions/place search and a Firebase
Admin service-account key for push notifications. Location tracking requires
granting Android location permission on the device. When Firebase is enabled,
the app re-syncs a restored Firebase session with `/api/v1/auth/sync` before
showing the authenticated shell.

Telemetry points that cannot be uploaded immediately are persisted locally and
retried when tracking resumes. The tracker flushes on lifecycle changes and requests an Android foreground service while recording. Test background operation on your device before relying on it.

### Private alert acknowledgements

Deploy the Cloudflare viewer and complete the backend handoff above before enabling private links in SMS. Set `Tracking__AckUrl` to an empty string to omit private links.

For a local test, run `bash tool/tracking.sh demo` and open [the simulated private link](http://127.0.0.1:8080/ack/11111111111111111111111111111111). Reloading the page only reads status. Press **Đã liên lạc được** to acknowledge for this contact. Restart the demo to reset. Ordinary tracking links never grant this action. The map shows the alert coordinates unless live sharing is enabled and a newer fix is available. Keep each private link confidential.
