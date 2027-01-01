# Verification Matrix

This document separates automated smoke coverage from manual acceptance. Expected outcomes are not proof of execution; a row is marked complete only when the latest CI / manual run verifies it.

## Automated smoke coverage

| ID | Feature | Test expectation |
|---|---|---|
| A-01 | Lexer / parser | Nested stacks, multiline strings, comments and malformed braces are handled |
| A-02 | Whole-file Swift syntax | Tree-sitter parses complete Swift declarations and produces source-position diagnostics |
| A-03 | ContentView selection | ContentView.body is selected rather than a helper View.body |
| A-04 | Modifiers | Common color, font, padding, frame, opacity and text-style modifiers are captured |
| A-05 | State | Primitive @State values, string interpolation and safe assignment/arithmetic/toggle are evaluated |
| A-06 | Bindings | Toggle and TextField $property names are parsed |
| A-07 | Button closure | Statements are read from the Swift source closure and applied to preview state |
| A-08 | Conditional | if/else branch is represented and bool/comparison/logical expressions evaluate |
| A-09 | ForEach | Static state arrays and 0..<N ranges expand into item values |
| A-10 | Custom View | Custom body and literal initializer parameters are expanded with per-instance local scope |
| A-11 | Navigation | NavigationStack, NavigationLink destination and back history are handled |
| A-12 | Animation | Common animation duration and conditional transition modifiers are captured |
| A-13 | Export | ZIP contains original Swift files, updated editor content, app entry point, XcodeGen workflow and asset catalogs |
| A-14 | Notification Center | Top-left edge swipe opens the panel; upward swipe and tap route back to the foreground app |
| A-15 | Lock Screen | Settings action locks the preview device; tap / upward swipe unlocks to the active preview app |
| A-16 | App Switcher | Long bottom-edge swipe opens the app card; tapping the card restores Preview |
| A-17 | System apps | Home-screen icons resolve to Settings / Calendar / Photos / Safari / Files / Music / Camera; Settings actions route to Lock / Home / Preview |

## Manual Windows acceptance

| ID | Action | Expected result |
|---|---|---|
| W-01 | Launch published EXE | Window opens without missing DLL or runtime dependency error |
| W-02 | Open a multi-file SwiftUI project | File tree loads; ContentView.swift is selected; referenced custom views appear |
| W-03 | Edit Text and pause typing | Canvas refreshes automatically |
| W-04 | Switch TabView tabs | Selected tab and screen content change |
| W-05 | Tap a state-backed Button | The supported state changes and text/conditional/ForEach content updates |
| W-06 | Change Toggle / TextField | Bound preview state updates and refresh remains stable |
| W-07 | Open NavigationLink and go Back | Destination and previous screen render |
| W-08 | Use nested stacks, shapes, gradients and glass styles | Layout remains inside the rounded phone viewport and text is readable |
| W-09 | Save a file and reopen it | Latest source is retained |
| W-10 | Export a project ZIP | Original source and assets are preserved and latest editor contents are included |
| W-11 | Swipe down from upper-left edge | Notification Center is drawn on the same PreviewOS surface; swipe up dismisses it |
| W-12 | Swipe up slowly from bottom edge | App Switcher appears; tap the preview card to return |
| W-13 | Open Settings from Home | Settings surface appears; Lock Device shows Lock Screen; tap unlocks |
| W-14 | Use system surfaces | No detached WPF overlay or separate window is created; all surfaces remain inside device clipping bounds |
| W-15 | Select Liquid Glass in Canvas | The bundled v4 optical HTML opens inside the Canvas area; the Swift editor and project navigator remain available |
| W-16 | Select SwiftUI after Liquid Glass | The WebView2 surface hides and the normal PreviewOS SwiftUI canvas returns |
| W-17 | Launch without WebView2 Runtime | A clear installation message appears; the app and native SwiftUI preview remain usable |
| W-18 | Publish the Windows package | `Assets/LiquidGlassOptical.html` is present under the published `Assets` folder |

## Exported iOS project acceptance

1. Extract the generated ZIP.
2. Confirm the project contains all copied Swift sources, asset catalog files, project.yml and workflow.
3. Run the macOS workflow on GitHub.
4. Verify XcodeGen generation and xcodebuild succeed.
5. Verify the IPA artifact is present and unsigned.
6. Do not describe an unsigned IPA as installable on a normal iPhone.

## Known limits

The app does not run arbitrary Swift or provide Apple's SwiftUI runtime. Complex generic builders, advanced Binding / Observation, dynamic async data, custom property wrappers, all modifiers, and exact UIKit coordinate layout remain out of scope. The native SwiftUI `.ultraThinMaterial` renderer is still a WPF approximation; true optical backdrop refraction is available in the separate WebView2 Liquid Glass Optical preview mode, not as a SwiftUI modifier translation.
