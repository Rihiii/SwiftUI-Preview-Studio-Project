# SwiftUI Preview Studio

Windows 10/11向けのSwiftUI風コードエディター、擬似iPhoneプレビュー、iOSプロジェクトZIP出力ツールです。

> これはApple公式のSwiftUIランタイムやiOS Simulatorではありません。対応する構文を独自パーサーで読み取り、WPFで近似表示します。

## 現在実装済み
- Xcode風の3ペインUI（Project Navigator / Swift Editor / Canvas）
- 実フォルダーを開いてファイルツリーを表示
- Swiftファイルの新規作成・選択・編集・保存・名前変更・削除
- プロジェクト内フォルダーの新規作成・名前変更・削除（右クリックメニュー）
- iPhone 17 Pro相当の大型プレビューキャンバス、Dynamic Island、ステータス領域、タブバー、ホームインジケーター
- ウィンドウの利用可能領域に合わせた端末プレビューの自動拡大縮小
- WPFコードエディターと擬似iPhoneフレーム
- Lexer / Parser / UiNodeによる基本構文解析
- TabViewのタブ名・SF Symbols名の読み取りとタブ切り替え
- VStack / HStack / ZStack / ScrollView / NavigationStack / List / Form / Section / Lazy Stack
- Text / Button / Label / Image(SF Symbols名) / Spacer / Divider / Shapes
- Toggle / TextField / SecureField / Slider / ProgressView / Picker / DatePicker / Stepper / TextEditor
- LinearGradient / RadialGradient / AngularGradient / AsyncImageのプレースホルダー
- `.ultraThinMaterial`等を検出するLiquid Glass風の半透明レイヤー、縁のハイライト、文字の反射風グラデーション
- プレビュー内Buttonのクリックイベント
- `@State` の基本値（文字列・数値・真偽値）を保持するプレビュー状態ストア
- `Toggle` / `TextField` の `$state` Bindingキー読み取り
- Buttonクロージャー内の単純な代入・加算・減算・`toggle()` の限定実行
- `Text("Count: \\(count)")` のような基本的な状態値テキスト展開
- SwiftUIソース、XcodeGen project.yml、README、macOS GitHub Actionsを含むZIP出力
- GitHub ActionsによるWindows x64 self-contained EXEのビルド・成果物アップロード

## 対応する構文
```swift
TabView {
    VStack {
        Text("ホーム")
        Button("タップ") { }
        Spacer()
    }
    .tabItem {
        Label("ホーム", systemImage: "house")
    }
}
```

現在は次の構文を対象にしています。
- `TabView { ... }`
- `VStack { ... }` / `HStack { ... }`
- `Text("...")`
- `Button("...") { ... }`
- `Spacer()`
- `.tabItem { Label("...", systemImage: "...") }`

任意のSwiftコードを実行するものではありません。これはSwiftUIの一部を解釈する独自プレビューエンジンです。状態管理は基本的な `@State` / `$Binding` / Buttonアクションの限定サブセットのみで、Swiftの型システムや任意のクロージャーを実行しません。`ForEach` のコレクション展開、条件分岐の正確な評価、複雑なジェネリクス、任意の式、実画像の取得、全modifierには未対応です。AppleのSwiftUIランタイムと同一の描画ではなく、Liquid Glassの背面ぼかし・屈折・文字反射はWPF上の近似表現です。

## Windows版の取得
GitHubの [Actions](https://github.com/Rihiii/SwiftUI-Preview-Studio-Project/actions) を開き、成功した **Windows Build** の実行を選び、Artifactsから `SwiftUI-Preview-Studio-Windows-x64` をダウンロードしてください。ZIPを展開し、EXEを起動します。

## 開発環境から起動
- Windows 10 / 11 (x64)
- .NET 10 SDK
- Visual Studio 2026 または .NET CLI

```powershell
dotnet restore src/SwiftUIPreviewStudio/SwiftUIPreviewStudio.csproj
dotnet run --project src/SwiftUIPreviewStudio/SwiftUIPreviewStudio.csproj
```

## ZIP出力とiOSビルド
アプリ上部の「ZIPを書き出す」からXcodeGenプロジェクトを出力します。ZIP内のGitHub Actions workflowはmacOS runnerでiOS向けビルドを行い、unsigned IPAを成果物にします。

**重要:** 出力されるIPAは未署名です。通常のiPhoneへインストールするには、有効なApple証明書とProvisioning Profileによる署名・再パッケージが別途必要です。Windows側でIPA生成やApple署名は行いません。

## 未完了・次の開発段階
- 実機Windows上での起動・操作テスト
- iPhone 17 Proの実寸に基づく座標レイアウト計算、余白・配置modifier（継続改善）
- WPFのBackdrop Blur相当を含む、より忠実な背景サンプリング・屈折表現
- Swift構文の拡張（ForEachの実データ展開、条件分岐評価、カスタムView、複雑なBinding）
- `@State` / Buttonアクションの対応範囲拡張（現在は基本式のみ）
- パーサーの自動テストと行・列付き診断
- 画像、状態、入力フォーム、ナビゲーション等の追加構文
- 生成ZIPをmacOS runnerで実際にビルドする統合テスト
- Apple署名を行う場合のSecrets設定と署名フロー

## 複数AIレビュー
Gemini / Grok / ChatGPTなどへ同じレビュー用プロンプトとテストケースを渡し、指摘を比較します。AIの指摘はそのまま採用せず、コード確認または再現テストで判断します。記録方法は `docs/DEVELOPMENT_PLAN.md` を参照してください。
