# PreviewOS Runtime Foundation v2

## Direction

The user-provided HTML prototype is a visual and interaction reference, not a target implementation and not production code. PreviewOS remains a native WPF/C# runtime with its own state model, compositor, hit testing, and input routing.

Reference prototype features identified:
- iPhone-style lock screen and unlock interaction
- Home screen pages, app grid, widgets, and dock
- Control Center with connectivity toggles and brightness/volume sliders
- Dynamic Island expansion
- App surfaces for Calculator, Clock, Notes, and Music
- Wallpaper selection and gesture-driven navigation
- Stopwatch/timer state and music transport controls

## Runtime work in this change

PreviewOSAppLifecycle introduces a real application-session model:
- stable app catalogue with app identifiers and display metadata
- launch/reuse of app sessions
- foreground/background (suspended) transitions
- return-to-home lifecycle handling
- explicit session activation and close operations

PreviewOSRuntime now owns this lifecycle and exposes active sessions to system UI. Launching Preview Studio or a system app creates or activates a session; returning home suspends the foreground session.

## Runtime work in the follow-up batch

- Starting the runtime registers Preview Studio as the initial foreground app session.
- App Switcher cards are now generated from live app sessions rather than hard-coded Safari / Preview Studio / Settings placeholders.
- Each card exposes activation and close hit targets; activating a card restores the matching Preview Studio or system-app surface.
- Closing a background card removes its session. Returning Home now suspends the foreground session consistently.
- Calendar and Files have explicit catalogue entries so the Home screen no longer routes those icons to Settings.
- Smoke tests cover session creation, foreground/background transitions, App Switcher selection, closing a session, and Home navigation.

## Remaining implementation layers

1. Replace placeholder system-app panels with stateful Clock, Calculator, Notes, Photos, Music, and Settings scenes.
2. Introduce a reusable gesture arena (edge swipes, long press, drag, cancellation) instead of screen-specific coordinate checks.
3. Move system settings into a typed observable state store and persist preview-device preferences.
4. Build a multi-state screenshot harness that captures lock screen, home screen, Control Center, Settings, and app switcher independently.

## Scope

This is a preview-only iOS-inspired environment. It does not boot Apple's iOS, reproduce SpringBoard, or guarantee full SwiftUI/UIKit compatibility.

## Stateful built-in apps

The runtime now keeps per-device state for its built-in apps:
- Calculator evaluates basic arithmetic, decimal input, sign changes, percent, and clear.
- Clock includes a stopwatch with start/stop and reset controls.
- Notes supports creating a note and keyboard text editing, including Enter and Backspace.
- Music has a play/pause state and clearly identifies itself as a local demo; it does not output audio.

The four app surfaces have dedicated renderers and pointer input is routed to their controls. Smoke tests exercise the calculation, stopwatch, note editing, and playback state transitions. Photos, Safari, Camera, Calendar, and Files still use the generic preview surface and remain future work.

## Additional interactive system apps
- Photos renders a local generated thumbnail grid and retains the selected item; it does not read the host photo library.
- Calendar supports month navigation and selected-day state.
- Files supports a small in-memory folder navigation model.
- Safari provides a local browser-style shell with tab count and a local PreviewOS page; it does not access external websites.
- Camera provides a local viewfinder-style surface, capture counter, and composition-grid toggle; it does not access a physical camera.
- These app controls are pointer-driven and covered by PreviewOS smoke tests.
## Settings detail and shared system state
- Settings now opens dedicated Display & Brightness and General detail surfaces, with a return path to the Settings root.
- Brightness changes from Display & Brightness update the same runtime property rendered by Control Center.
- Wi-Fi, Bluetooth, Airplane Mode, Focus, and notification values remain owned by the runtime and are shared by Settings and Control Center.
- Control Center changes increment the runtime revision and emit synchronization events so the host surface can invalidate consistently.
- General's update-check action is a local simulation; it does not contact an update service.

## Persistence and live system feedback

- PreviewOS system preferences (Wi-Fi, Bluetooth, Airplane Mode, Focus, Flashlight, notifications, brightness, and volume) are stored as JSON under the current user's LocalAppData directory.
- Preference writes use a temporary file followed by replacement, and a missing, inaccessible, or malformed preference file does not prevent PreviewOS from launching.
- The preferences path can be injected by smoke tests so automated validation never reads or writes the developer's real settings.
- The Clock stopwatch surface refreshes while the stopwatch is running and stops its refresh timer when the Clock is no longer the active foreground surface.
- These are PreviewOS-local settings and simulated controls; they do not change the host computer's Wi-Fi, Bluetooth, camera, or audio devices.


## iOS 26-inspired visual and interaction layer

This implementation batch upgrades the visual foundation rather than presenting the earlier flat panels as finished iOS reproduction:

- A reusable WPF Liquid Glass drawing layer adds multi-stop translucent surfaces, edge highlights, top sheen, layered glow and a multi-orb wallpaper composition. It is an original approximation; it is not Apple's private Liquid Glass renderer and does not claim physically accurate refraction or real backdrop blur.
- Home and Lock screens share a richer wallpaper compositor. Widgets, Dock, notification cards, Control Center panels, sliders and app icons now use the same glass visual primitives.
- Home has two swipe-selectable pages with page indicators and page-aware app hit testing. The second page includes Clock, Calculator, Notes and Music.
- Dynamic Island can expand/collapse from a tap and reflects the active PreviewOS app in its expanded state.
- Calculator hit testing now follows the actual rendered key rectangles. Smoke test taps use key-center coordinates rather than approximate row thresholds.

The implementation remains a native Windows drawing/runtime environment. It does not run Apple's iOS 26 binaries, use Apple's private system assets, or provide full UIKit/SwiftUI compatibility. The purpose is to reproduce the user-visible interaction language and system composition with an independently implemented PreviewOS.
