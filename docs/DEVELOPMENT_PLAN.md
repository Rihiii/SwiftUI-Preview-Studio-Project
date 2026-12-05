# Development Plan

## Product boundaries
- Native Windows desktop application using C# and WPF.
- The preview engine interprets a documented SwiftUI-inspired subset. It does not execute arbitrary Swift code and is not Apple's SwiftUI runtime.
- The ZIP exporter creates a reproducible XcodeGen project for GitHub Actions.
- Local IPA generation and Apple signing are out of scope.

## Architecture
1. Editor: editable UTF-8 Swift source.
2. Lexer: tokenizes identifiers, strings, braces, parentheses, commas and modifiers.
3. Parser: creates a typed UI node tree and recoverable diagnostics.
4. Layout: calculates rectangles against a 390 x 844 point logical canvas.
5. Renderer: draws the supported node tree using WPF primitives.
6. Hit testing: maps pointer positions to tab and button actions.
7. Exporter: writes Swift sources, project.yml, README and macOS workflow into a ZIP.

## MVP grammar
- TabView { ... }
- VStack { ... }, HStack { ... }
- Text("...")
- Button("...") { ... }
- Spacer()
- .tabItem { Label("...", systemImage: "...") }

## Quality gates
- Empty input and malformed braces must not crash the app.
- Parser diagnostics identify line and column where possible.
- Layout remains bounded by the phone content rectangle.
- Tab and button hit targets match rendered bounds.
- ZIP entries use UTF-8 and contain the complete expected project tree.
- GitHub Actions validates and builds the Windows application.
- macOS workflow builds the generated iOS project; IPA signing remains optional and secret-driven.

## AI review protocol
Gemini, Grok and ChatGPT can independently review the same design and test cases. Record each review in docs/ai-reviews/ with model/date, exact prompt, findings, reproduced tests, and accepted/rejected decisions with rationale.

Do not treat an AI assertion as proof. Reproduce findings with tests or code inspection.
