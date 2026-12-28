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