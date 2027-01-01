# Development Plan

## Product boundary

- Windows 10/11向けのWPFデスクトップアプリ。
- Swift全体の構文解析にはTree-sitter Swift grammarを利用する。
- Viewプレビューは独自のSwiftUI互換サブセットを解釈し、単一のWPF DrawingContextサーフェスへ描画する。
- PreviewOSは端末プロファイル、ランタイム状態、シーン、状態ブリッジ、論理ポイントのレイアウト、入力配送、システム画面合成を独立した層として管理する。
- WPFはWindowsホスト／IDE／DrawingContext描画バックエンド。アプリとOSの端末画面は単一の独立描画サーフェスで合成する。
- 任意のSwiftコードを実行したり、AppleのSwiftUIランタイムやiOS Simulatorを再実装したりするものではない。
- ZIPエクスポートは元のSwiftソースと対象アセットを保持し、XcodeGenプロジェクトとmacOSビルドworkflowを追加する。
- Windows側のiOS署名・IPA生成は行わない。macOS workflowのIPAはunsigned。

## Current implementation status

| Area | Implementation | Notes |
|---|---|---|
| Workspace UI | Implemented | Project Navigator / Swift Editor / Canvas、dark editor、iPhone-like frame |
| Swift syntax | Implemented | Tree-sitterでSwiftファイル全体の構文解析と位置付きdiagnostic |
| Preview lexer/parser | Expanded subset | SwiftUI ViewBuilder用lexer、ContentView.body選択、カスタムView展開 |
| State preview | Restricted | 基本@State、$Binding、限定的Button action、基本的な式展開 |
| PreviewOS lifecycle | Implemented foundation | Stopped / Booting / Running / Paused / Faulted、scene revision、runtime event history |
| PreviewOS device profile | Implemented first profile | iPhone 17 Pro preview logical size / scale / safe area |
| PreviewOS layout | Implemented foundation | Logical-point Measure / Arrange snapshot; VStack / HStack / ZStack and Spacer basics |
| PreviewOS input | Expanded first pass | Host pointer normalization; app/system edge gestures; Button / Toggle / Slider / Stepper / Picker hit-testing; text entry and backspace for TextField / SecureField / TextEditor; single pointer stream |
| PreviewOS renderer | First independent surface | Single DrawingContext surface paints PreviewOS layout snapshots; app content no longer creates one WPF control per SwiftUI View |
| PreviewOS system shell | Expanded first compositor | App / Home / Lock / Notification Center / Control Center / App Switcher / lightweight Settings; status bar, Dynamic Island, tab bar, home indicator, edge gestures and local settings state |
| Control flow | Restricted | bool/比較/論理式を使うif/else |
| Collection view | Restricted | @Stateの静的配列、ForEach(collection)と0..<N |
| Navigation | Basic | NavigationStack、NavigationLink closure destination、Back |
| Layout / style | Approximation | Stack spacing、padding/frame/background/color/text style、shape/gradient |
| Animation | Approximation | transition/animation durationの基本フェード |
| Liquid Glass | Two renderers | SwiftUIの`.ultraThinMaterial`はWPF近似。CanvasのLiquid Glass Opticalモードはv4 HTMLをWebView2で独立実行し、CSS backdrop-filter / SVG屈折 / ポインター追従反射を使用。SwiftUIコードをHTMLへ変換する機能ではない |
| Project loading | Implemented first pass | フォルダツリー、複数Swiftファイルの統合解析、ContentView.swiftを優先 |
| Live preview | Implemented | 入力停止後のdebounce refresh |
| ZIP exporter | Expanded | 元のSwiftファイル、Assets.xcassets/Resources、XcodeGenとmacOS workflow |
| Windows artifact | CI pipeline | self-contained x64、Swift grammar DLL、LiquidGlassOptical.html、screenshot、ZIP artifact |
| Windows interactive acceptance | Pending | 実機Windowsで編集・タブ・入力・遷移・保存・ZIPを確認する |
| Generated iOS build | Pending | 実際に出力されたZIPをmacOS runnerでビルドして確認する |
| Apple signing | Out of scope | 有効なApple証明書とProvisioning Profileが必要 |

## Architecture

1. **Editor / Host Adapter** — AvalonEditとWPFの入力・表示境界。
2. **Syntax analysis** — Tree-sitterでファイル全体を解析し、構文エラーをline/column付きで表示。
3. **Preview parser** — Preview用Swift lexerがViewBuilder内の対応する構文をUiNode sceneに変換。
4. **PreviewOS Runtime** — Device Profile / Lifecycle / Revision / Event Historyを管理。
5. **State Bridge** — 制限された状態ストアが基本state、条件式、Button action、ForEach変数を保持。
6. **Layout Engine** — 論理ポイント単位でMeasure / Arrangeを行い、Safe Areaとレイアウト矩形を計算。
7. **Input Router** — マウス／タッチ座標を端末座標へ正規化し、基本ジェスチャーを認識。
8. **System Compositor** — App / Home / Lock / Notification Center / Control Center / App Switcher / System Appを同じ端末画面内で管理し、端末端ジェスチャーとシステム設定を処理。
9. **Renderer / Host Adapter** — 単一DrawingContextサーフェスへPreviewOS ViewとSystem surfaceを描画。WPFはWindowsホストとIDEを担当。
10. **Project loading / Exporter** — Swiftファイル群を読み込み、元のソースとアセットをZIPに保持し、XcodeGen定義とmacOS build workflowを追加。

## Supported preview subset

- Containers: TabView, VStack, HStack, ZStack, ScrollView, NavigationStack, List, Form, Section, lazy stacks and basic grid containers.
- Views / controls: Text, Button, Label, Image(SF Symbols), Spacer, Divider, common shapes, Toggle, TextField, SecureField, Slider, ProgressView, DatePicker, Stepper, TextEditor, NavigationLink and menu-like controls.
- State: simple @State literals and static arrays; $property bindings for Toggle/TextField.
- Actions: simple assignment, numeric += / -=, toggle(), and basic append/remove collection operations.
- Conditions: boolean properties, !, comparisons, &&, ||, and simple collection .count / .isEmpty.
- ForEach: a named static @State array or literal half-open integer range 0..<N.
- Custom views: referenced struct View body expansion and simple labeled string/number/bool initializer values.
- Modifiers: supported font/color/background/padding/frame/opacity/lineLimit/cornerRadius and basic text styles/animation transitions.

Unsupported or partially supported examples include arbitrary expressions, generic View builders, switch/pattern matching, if-let, dynamic async data, model collections with arbitrary property access, advanced environment/preferences/observation, custom property wrappers, complex gestures, full shape paths, complete layout priorities, and arbitrary modifiers.

## Verification gates

The automated CI workflow is expected to perform:
- [x] Build the native Tree-sitter Swift grammar DLL.
- [x] Restore and compile the WPF application (verified in earlier branch runs; latest commit must be rechecked).
- [x] Run parser / state / ViewBuilder / navigation / collection / archive smoke tests (latest commit must be rechecked).
- [x] Publish self-contained Windows x64 application and verify the native DLL beside the EXE on the latest main commit.
- [x] Launch the app and capture a screenshot on the latest main commit.
- [x] Create and upload the Windows package ZIP on the latest main commit.
- [x] Open the exported project ZIP in a macOS runner and complete XcodeGen / xcodebuild integration build (unsigned).
- [ ] Re-run the Windows Build workflow for the expanded PreviewOS System surfaces and collect a fresh screenshot / package.
- [ ] Perform manual acceptance on Windows with representative user projects (the planned next debugging stage).
- [x] Move status bar / Dynamic Island / home indicator and TabView tab bar into the full-screen PreviewOS compositor.

A green smoke test proves only the tested subset. It does not prove complete SwiftUI compatibility or Apple runtime equivalence.

## AI review protocol

External model reviews should use the same prompt and test matrix. Record reviewer, model/date, exact prompt, findings, reproducer, and accept/reject decision in docs/ai-reviews/. Do not adopt an AI claim without code inspection or a reproducible test.
