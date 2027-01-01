# SwiftUI Preview Studio

Windows 10/11向けのSwiftソースエディター、iPhone風プレビュー、SwiftUI互換サブセットの独自プレビューエンジンです。

> **重要:** Apple公式のSwiftUIランタイム、Xcode、iOS Simulator、Swiftコンパイラーではありません。Tree-sitterでSwiftファイル全体の構文を解析し、プレビュー対象のViewサブセットを独自のパーサーとWPFで描画します。任意のSwiftコードをコンパイル・実行するものではありません。

## PreviewOSランタイム（独自プレビューOS）

アプリ内に、SwiftUIプレビュー専用の独自ランタイム **PreviewOS** の基盤を追加しています。端末プロファイル、シーンの起動・停止、状態更新、レイアウト計算、タップ／スワイプ／長押し入力を独立して扱います。

アプリ画面だけでなく、PreviewOS独自のホーム画面、Dock、アプリアイコン、ロック画面、通知センター、Control Center、App Switcher、簡易System App、ステータスバー、Dynamic Island、TabViewタブバー、ホームインジケーターを同じDrawingContextサーフェスへ描画します。下端スワイプでHome、長い下端スワイプでApp Switcher、上端左側スワイプで通知センター、右側スワイプでControl Centerを開けます。Settingsの簡易画面から端末ロックとHome／アプリへの復帰ができます。Wi-Fi／Bluetooth／機内モード／集中モード、明るさ・音量もプレビュー用のシステム状態として操作できます。WPFはWindows上のホストウィンドウ、IDE、端末外枠を担当し、端末内の画面はPreviewOSの独立描画面で合成します。これはApple製iOSそのものを起動する仮想マシンではなく、SwiftUIアプリプレビュー専用の独自OS環境です。

詳細: [PreviewOS Runtime設計書](docs/PREVIEW_OS_RUNTIME.md)

## 主な機能

- Xcode風3ペインUI（Project Navigator / Swift Editor / Canvas）
- AvalonEditベースのSwiftコード編集とシンタックスハイライト
- 実フォルダーのプロジェクト読み込み、Swiftファイルの作成・保存・名前変更・削除
- プロジェクトを開いた際に ContentView.swift を優先して開く
- プロジェクト内の複数Swiftファイルをまとめて構文解析し、カスタムView宣言をプレビューに展開
- 入力停止後に自動更新するデバウンス付きライブプレビュー
- iPhone 17 Pro比率の端末フレーム、Dynamic Island、ステータスバー、タブバー、ホームインジケーター
- TabViewのタブ切り替え
- VStack / HStack / ZStack / ScrollView / NavigationStack / List / Form / Section / Lazy Stack / Grid系コンテナのプレビュー
- Text / Button / Label / Image(SF Symbols) / Spacer / Divider / Shapes / Gradients / Form controls
- .ultraThinMaterial等を使ったLiquid Glass風のWPFレイヤー表現
- Canvasの表示モード切替（SwiftUI / Liquid Glass Optical）
- WebView2を利用した屈折・反射・透明度・ぼかしを含むLiquid Glass HTMLプレビュー
- @Stateの基本値（文字列・数値・真偽値・静的配列）のプレビュー保持
- $stateを使ったToggle / TextField / SecureField / TextEditor / Slider / Stepper / DatePicker / Pickerの基本Binding
- Button("タイトル") { ... } と Button { ... } label: { ... } の2形式、およびクロージャー内の限定的な代入・加算・減算・.toggle()・配列append/remove
- Text("Count: \(count)")のような状態値展開
- 基本的なif / else条件表示、比較演算、&& / || / !
- ForEachの静的配列・半開区間（0..<N）展開
- カスタムViewのbody展開と単純な文字列・数値・真偽値引数
- NavigationStack / NavigationLink(destination closure + label closure) の基本的な画面遷移・戻る操作
- Pickerの選択値と.tagの基本対応、ColorPickerの簡易色選択
- .ignoresSafeArea() を指定した背景のステータス領域・ホームインジケーター背面への描画
- 文字サイズ・色・太字・斜体・配置・余白・幅・高さ・不透明度・角丸などのmodifier近似
- .animation / .transitionを使う簡易フェードアニメーション
- 元のSwiftファイルを保った複数ファイルZIP出力、Assets.xcassets / Resourcesのコピー
- GitHub ActionsによるWindows x64 self-contained EXE発行、ネイティブSwift文法DLL同梱、スモークテスト、起動・スクリーンショット、ZIP成果物

## 対応範囲と制限

Swift全体の構文解析と、画面の意味を再現する処理は別レイヤーです。Tree-sitter層はSwiftファイル全体（型宣言、関数、ジェネリクス、async/await、マクロ等）の構文解析を行います。一方、画面描画は次の制限付きサブセットです。

- 任意のSwift関数、クロージャー、ジェネリクス、独自Property Wrapperを実行しません。
- @Stateは基本リテラルと静的配列を対象にした簡易ストアです。Swiftの型システム、Observation、複雑なBindingや環境値を再現しません。
- Buttonのアクションは安全のため単純な代入・数値加減・toggle・限定的なコレクション操作のみを解釈します。
- ForEachは基本配列と0..<Nを対象とし、任意のコレクション式・Identifiableモデル・複雑なkey pathには未対応です。
- 条件式は単純な状態値、比較、論理演算、.isEmpty等の一部に限定します。switch、if-let、case pattern等の完全な評価は行いません。
- Navigation、Animation、Grid、SF Symbols、MaterialはWPF上の近似です。UIKitレイアウトやApple純正SwiftUIの描画結果と完全一致しません。
- AsyncImageは現状プレースホルダーです。実ネットワーク画像の取得や任意のSwiftUI View modifierには未対応です。
- エクスポートは元のSwiftファイルを保持しますが、Windows上ではiOSアプリをビルド・署名しません。付属macOS workflowが作るIPAは未署名です。通常のiPhoneへインストールするには有効なApple証明書とProvisioning Profileが必要です。

## Windows版の取得

GitHubの [Actions](https://github.com/Rihiii/SwiftUI-Preview-Studio-Project/actions) を開き、成功した **Windows Build** の実行から以下のArtifactsを取得します。

- SwiftUI-Preview-Studio-Windows-x64
- SwiftUI-Preview-Studio-Screenshot

ZIPを展開し、SwiftUI Preview Studio.exeを起動してください。アプリとswift-tree-sitter-preview.dllは同じフォルダーに配置されます。


## Liquid Glass Optical プレビュー

Canvas右上の **Liquid Glass** を選ぶと、同梱の `Assets/LiquidGlassOptical.html` をWebView2で表示します。v4の光学HTMLをStudio内でそのまま実行するため、SVGフィルター、CSS backdrop-filter、ポインター追従の反射、タブバー操作を保持できます。

**SwiftUI** に戻すと、従来どおりPreviewOSのWPF描画エンジンでSwiftソースをプレビューします。この2つは別のレンダラーです。Liquid GlassモードはSwiftUIコードをHTMLに変換する機能ではなく、光学表現を試すための統合プレビュー画面です。

WebView2 Runtimeが見つからない場合は、アプリ内に案内を表示します。WindowsにMicrosoft Edge WebView2 Runtimeをインストールしてください。壁紙写真は元HTMLのUnsplash URLを使用するため、写真の取得にはインターネット接続が必要です（接続できない場合もグラデーション背景で起動します）。

## 開発環境から起動

- Windows 10 / 11 (x64)
- .NET 10 SDK
- Visual Studio 2026 または .NET CLI

~~~powershell
dotnet restore src/SwiftUIPreviewStudio/SwiftUIPreviewStudio.csproj
dotnet run --project src/SwiftUIPreviewStudio/SwiftUIPreviewStudio.csproj
~~~

## ZIP出力とiOSビルド

アプリ上部のExport ZIPから元のSwiftファイルと対応アセットを保持したXcodeGenプロジェクトを出力します。付属のmacOS GitHub Actions workflowはXcodeGenでプロジェクトを生成し、unsigned IPAを成果物にします。

**未署名IPAは通常のiPhoneにそのままインストールできません。** Appleの署名資格情報を設定する前提の作業はこのプロジェクトでは自動実行しません。

## 開発・検証

- src/SwiftUIPreviewStudio.SmokeTests — Lexer / Parser / State / ViewBuilder / Navigation / ForEach / Export ZIPの自動スモークテスト
- .github/workflows/windows-build.yml — Windows x64ビルド、テスト、EXE発行、ネイティブDLL同梱確認、アプリ起動・スクリーンショット、ZIP成果物
- docs/DEVELOPMENT_PLAN.md — アーキテクチャ、対応範囲、完成判定
- docs/TEST_MATRIX.md — 自動・手動の検証項目

自動テストの成功は、Windows実機での操作性やApple純正SwiftUIとの完全互換を意味しません。実機での最終確認は別の検証段階として扱います。
