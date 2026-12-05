# Independent AI Review Prompt

Send this exact prompt, together with the current repository files and docs/TEST_MATRIX.md, to each reviewer (for example Gemini, Grok and ChatGPT). Keep the same input set and prompt so the reviews are comparable.

---

You are reviewing a Windows WPF application named SwiftUI Preview Studio. It parses a deliberately limited SwiftUI-inspired language, renders a simulated iPhone preview, and exports an XcodeGen project ZIP for a macOS GitHub Actions workflow.

Do not assume that this is Apple's SwiftUI runtime. Do not recommend running arbitrary Swift code on Windows. The Windows app must not claim to generate or sign a real iOS IPA.

Review the supplied source files for:
1. C# compile/runtime defects and exception paths.
2. Lexer correctness: strings, escaped characters, comments and token boundaries.
3. Parser correctness: nested stacks, TabView children, tabItem labels, malformed/missing braces and unsupported syntax.
4. Renderer correctness: tab selection, nested VStack/HStack orientation, button interaction, clipping and scroll behavior.
5. SwiftCodeGenerator correctness: generated Swift syntax, escaping, nesting and tabItem placement.
6. ZIP exporter correctness: complete paths, UTF-8 encoding, safe overwrite/cancel behavior and reproducibility.
7. XcodeGen project.yml and macOS workflow correctness, including the distinction between unsigned and signed IPA.
8. Any regressions or hidden assumptions.

For every finding:
- Give severity (Critical / High / Medium / Low).
- Name the exact file and line or symbol.
- Explain the concrete failure scenario.
- Propose the smallest safe fix.
- State how to reproduce or test it.

Separate verified defects from hypotheses. Do not invent test results. If you cannot verify a claim from the supplied source, label it unverified.

Finish with:
- Top five risks in priority order.
- A test plan.
- A list of findings that require runtime verification on Windows or macOS.

---

## Review record template

- Model:
- Review date:
- Repository commit:
- Files supplied:
- Findings:
- Reproduced findings:
- Accepted fixes:
- Rejected suggestions and rationale:
- Remaining runtime checks:
