# Open-source references for PreviewOS

This document records the open-source projects researched while improving PreviewOS. The implementation in this repository remains an independent, preview-only runtime.

## SwiftUI-CrossPreview

- Repository: https://github.com/EhsanAzish80/SwiftUI-CrossPreview
- License: MIT
- Relevant design: parse SwiftUI source into a view/layout representation, then render that representation through a platform-independent renderer.
- Applied conceptually: keep Swift syntax parsing, preview scene construction, layout, rendering and input as separate stages.
- Code policy: no source files from SwiftUI-CrossPreview are copied into this repository in this change. Its MIT license is therefore not being used to relicense PreviewOS.

## vphone-windows

- Repository: https://github.com/atomsprout/vphone-windows
- License: MIT for the project's own code; see its licensing document for third-party components.
- Relevant design: clear separation between host integration, guest/device lifecycle, graphics, input and control.
- Applied conceptually: strengthen PreviewOS host/runtime/compositor boundaries and treat system surfaces as part of one device display.
- Not adopted: QEMU, Apple firmware images, Apple virtual research-device emulation, Metal-to-Vulkan translation or firmware patching. These components are for booting a real iOS guest and are not needed for a SwiftUI preview runtime. The upstream project documents a tested RTX 4080 SUPER / 32 GB host, which is outside the low-resource target for this project.
- Code policy: no vphone-windows source or binaries are copied into this repository in this change.

## Tree-sitter

- Project: https://github.com/tree-sitter/tree-sitter
- Purpose: incremental concrete syntax tree parsing.
- Existing project integration: the native Swift grammar/parser DLL and its managed bridge are already part of SwiftUI Preview Studio. PreviewOS consumes the resulting SwiftUI-oriented scene representation; it does not execute arbitrary Swift code.

## PreviewOS implementation boundary

PreviewOS independently implements the device profile, scene lifecycle, state bridge, logical-point layout, single-surface renderer, system compositor and pointer routing. The visual language is inspired by common iOS conventions but does not use Apple's private assets, firmware, UIKit or SwiftUI runtime. System UI and controls are approximations, not an Apple iOS clone or a general-purpose iOS virtual machine.
