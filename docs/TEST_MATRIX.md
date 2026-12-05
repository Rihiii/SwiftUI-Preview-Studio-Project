# Manual Test Matrix

Run these cases in the Windows application after downloading the latest successful Actions artifact.

| ID | Input / action | Expected result |
|---|---|---|
| P-01 | Open with default sample | Two tabs appear; first tab content is visible |
| P-02 | Click second tab | Second tab content and selected-tab styling appear |
| P-03 | Click preview Button | Status bar reports the button tap |
| P-04 | Add a Text inside VStack and refresh | New text appears in preview |
| P-05 | Use nested VStack and HStack | Nested content appears in corresponding stack direction |
| P-06 | Change tab Label title and systemImage | Tab title and mapped icon update |
| P-07 | Remove a closing brace and refresh | Error appears; app remains open |
| P-08 | Clear editor and refresh | A readable parse error appears; app remains open |
| P-09 | Edit source, then export without refreshing | ZIP uses the latest editor source |
| P-10 | Export ZIP | ZIP contains ContentView.swift, app entry point, project.yml, README and build-ipa.yml |

## Exported project checks
1. Extract the ZIP.
2. Confirm ContentView.swift contains the current editor content translated into SwiftUI.
3. Confirm project.yml includes the iOS application target and Swift sources.
4. Run the included macOS workflow from a GitHub repository.
5. Confirm the workflow creates an unsigned IPA artifact.
6. Do not treat an unsigned IPA as installable.

## Scope notes
This matrix is a planned manual verification list. A listed expected result is not evidence that the case has already passed.
