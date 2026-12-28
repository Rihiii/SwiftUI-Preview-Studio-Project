# PreviewOS: iOS 26-inspired reproduction plan

## Objective

PreviewOS is a native Windows/WPF runtime for reproducing the visible interaction model and visual language of an iPhone running an iOS 26-inspired system. It is not Apple's operating system, does not boot iOS firmware, and does not claim complete UIKit or SwiftUI compatibility.

## External visual reference

The interactive reference prototype is pinned to
[`Rihiii/ios-` commit `87ac00e9a2ccaee87c3f2970bce9be0a1e38fcd4`](https://github.com/Rihiii/ios-/commit/87ac00e9a2ccaee87c3f2970bce9be0a1e38fcd4).
It is a 692-line HTML/CSS/JavaScript iPhone 17 Pro mock-up. PreviewOS uses it as a
behavior and composition reference, while retaining the native WPF compositor and
independent input/state implementation.

Reference details now reflected in the native compositor:
- A dark optical-glass tab capsule with a translucent layered fill, bright upper rim,
  lower tint and a moving magnification lens.
- A Home Screen weather-card composition, compact page dots, search capsule and Dock.
- Existing native equivalents for Lock Screen, Dynamic Island, Control Center,
  app switching and the reference system-app set.

The HTML prototype is not embedded as a WebView and its JavaScript is not used at
runtime. This keeps PreviewOS independent of browser rendering and allows the
native hit-testing, persistence and smoke tests to validate each interaction.

## Implemented in this batch

- Shared Liquid Glass-inspired drawing primitives: translucent layered panels, specular top edge, highlight gradients and ambient glow.
- Multi-layer wallpaper used by Home and Lock screens.
- Glass treatment applied to Home widgets, Dock, app icon highlights, Lock Screen notifications, Control Center and notification cards.
- Two Home Screen pages with page indicators and horizontal swipe navigation.
- Dynamic Island compact/expanded states and tap interaction.
- Page-aware Home icon hit testing.
- Calculator hit testing aligned to the visible key rectangles and corrected smoke-test tap coordinates.

## Next layers required for higher fidelity

1. **System shell:** accurate safe areas, status-bar spacing, lock screen layout, app grid geometry, Dock and Control Center composition at multiple window aspect ratios.
2. **Liquid Glass:** backdrop sampling/blur, material tint and vibrancy, edge refraction approximation, depth-aware transitions and reduced-transparency accessibility mode.
3. **Interaction engine:** gesture arena for tap/drag/long-press/swipe, icon rearrangement, folders, widget editing, app launch/return transitions and Control Center page navigation.
4. **System apps:** coherent, navigable implementations of Settings, Photos, Calendar, Safari, Camera, Clock, Notes, Files and Music, with persistent state where appropriate.
5. **Verification:** screenshot matrix for Lock Screen, each Home page, Control Center, Notification Center, App Switcher, Settings and representative apps; image comparison at consistent device dimensions.

## Constraints

- Keep rendering lightweight for ordinary Windows PCs without a dedicated GPU.
- Keep device settings simulated inside PreviewOS; never change host Windows settings.
- Use original artwork and drawing primitives. Do not copy Apple's private assets or firmware.
- Every visible control must have a matching input target and state transition; a static screenshot is not considered implementation.
