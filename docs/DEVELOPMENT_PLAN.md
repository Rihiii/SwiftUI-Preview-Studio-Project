# Development Plan

## Product boundaries
- Native Windows desktop application using C# and WPF.
- The preview engine interprets a documented SwiftUI-inspired subset. It does not execute arbitrary Swift code and is not Apple's SwiftUI runtime.
- The ZIP exporter creates an XcodeGen project and a macOS GitHub Actions workflow.
- Local IPA generation and Apple signing are out of scope.

## Current implementation status

| Area | Status | Notes |
|---|---|---|
| WPF editor and phone frame | Implemented (first pass) | Xcode-style three panes, project navigator, editor, iPhone 17 Pro aspect frame |
| Lexer | Implemented | Identifiers, strings, numbers, symbols, line/block comments |
| Parser / UiNode | Expanded subset | Navigation, stacks, forms, controls, shapes, gradients, material detection |
| WPF preview renderer | Expanded approximation | ZStack layering, iPhone frame, Liquid Glass-inspired overlays; not Apple's SwiftUI runtime |
| Tab interaction | Implemented | Clicking generated tab buttons switches visible tab |
| Button interaction | Implemented | Preview button click updates status |
| ZIP exporter | Implemented | Swift source, app entry point, XcodeGen spec, README, macOS workflow |
| Windows EXE CI | Verified | Build, self-contained publish and artifact upload succeeded |
| Windows GUI runtime test | Not yet verified | Must inspect actual layout, file tree behavior, iPhone frame and glass rendering on Windows |
| Generated iOS build | Not yet verified | The embedded macOS workflow must be run against an exported ZIP repository |
| Apple signing | Not implemented | Generated IPA is unsigned and is not normally installable |

## Architecture
1. Editor: WPF text editor for the supported SwiftUI-inspired syntax.
2. Lexer: tokenizes identifiers, strings, braces, parentheses, commas, modifiers and comments.
3. Parser: creates a typed UiNode tree.
4. Renderer: maps the supported node tree to WPF controls.
5. Interaction: tab and button events are wired to the preview controls.
6. Exporter: generates ContentView.swift, app entry point, project.yml, README and a macOS workflow inside a ZIP.

## MVP grammar
- TabView { ... }
- VStack { ... }, HStack { ... }
- Text("...")
- Button("...") { ... }
- Spacer()
- .tabItem { Label("...", systemImage: "...") }

Modifiers outside this subset may be ignored or rejected. This is a constrained preview language, not a Swift compiler.

## Verification gates
- [x] Windows restore and compile through GitHub Actions.
- [x] Self-contained Windows x64 publish.
- [x] Windows artifact upload.
- [ ] Launch the EXE on Windows and manually test editor, preview, tab switching and button click.
- [ ] Test empty input, missing braces, nested stacks, escaped strings and multiple tabs.
- [ ] Inspect ZIP contents and verify generated Swift source.
- [ ] Run the generated macOS workflow and confirm the unsigned IPA artifact.
- [ ] Verify signing separately with valid Apple credentials before describing any IPA as installable.

## AI review protocol
Gemini, Grok and ChatGPT can independently review the same design and test cases. Record each review in docs/ai-reviews/ with model/date, exact prompt, findings, reproduced tests, and accepted/rejected decisions with rationale.

Do not treat an AI assertion as proof. Reproduce findings with tests or code inspection.
