# SwiftUI Preview Studio

Windows 10/11向けのSwiftUI風コードエディター、擬似iPhoneプレビュー、iOSプロジェクトZIP出力ツールです。

> これはApple公式のSwiftUIランタイムやiOS Simulatorではありません。対応する構文を独自パーサーで読み取り、WPFで近似表示します。

## 現在実装済み
- WPFコードエディターと擬似iPhoneフレーム
- Lexer / Parser / UiNodeによる基本構文解析
- TabViewのタブ名・SF Symbols名の読み取りとタブ切り替え
- VStack / HStack / Text / Button / Spacer の基本描画
- プレビュー内Buttonのクリックイベント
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

任意のSwiftコードを実行するものではありません。未対応のView、複雑なmodifier、状態管理、画像、フォーム、ナビゲーションなどはまだ対象外です。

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
- 390 × 844 pt基準の座標レイアウト計算、余白・配置modifier
- パーサーの自動テストと行・列付き診断
- 画像、状態、入力フォーム、ナビゲーション等の追加構文
- 生成ZIPをmacOS runnerで実際にビルドする統合テスト
- Apple署名を行う場合のSecrets設定と署名フロー

## 複数AIレビュー
Gemini / Grok / ChatGPTなどへ同じレビュー用プロンプトとテストケースを渡し、指摘を比較します。AIの指摘はそのまま採用せず、コード確認または再現テストで判断します。記録方法は `docs/DEVELOPMENT_PLAN.md` を参照してください。
