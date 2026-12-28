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
| A-14 | System compositor frame | Full screen, status bar, Dynamic Island, app viewport and home indicator rectangles use the selected device profile |
| A-15 | System surfaces | App Preview, Home, Lock Screen, Notification Center, Control Center, App Switcher and lightweight system-app surfaces transition correctly |
| A-16 | Edge gestures | Top-left swipe opens notifications; top-right swipe opens Control Center; bottom swipe opens Home or App Switcher |
| A-17 | System settings | Wi-Fi, Bluetooth, airplane mode, Focus, flashlight, brightness, volume and battery values remain within valid ranges |
| A-18 | System history / animation | Surface and settings changes enter bounded history; transition progress stays normalized |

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
| W-11 | Swipe down from the upper-left edge | Notification Center appears; swipe up or tap close dismisses it |
| W-12 | Swipe down from the upper-right edge | Control Center appears and controls can be toggled |
| W-13 | Change brightness / volume sliders | System values update and remain visible when the panel is reopened |
| W-14 | Swipe up from the bottom edge | Home screen appears; tap Preview Studio to return to the app |
| W-15 | Long-swipe up from the bottom edge | App Switcher appears and can return to the preview |
| W-16 | Open Settings from Home | Lightweight system-app placeholder appears and can return Home or Preview Studio |

## Exported iOS project acceptance

1. Extract the generated ZIP.
2. Confirm the project contains all copied Swift sources, asset catalog files, project.yml and workflow.
3. Run the macOS workflow on GitHub.
4. Verify XcodeGen generation and xcodebuild succeed.
5. Verify the IPA artifact is present and unsigned.
6. Do not describe an unsigned IPA as installable on a normal iPhone.

## Known limits

The app does not run arbitrary Swift or provide Apple's SwiftUI runtime. Complex generic builders, advanced Binding / Observation, dynamic async data, custom property wrappers, all modifiers, exact UIKit coordinate layout, and true Liquid Glass backdrop refraction remain out of scope for this preview-engine stage.
