# SwiftUI Preview Studio

Windows向けのSwiftUI風コードエディター・擬似iPhoneプレビュー・GitHub Actions用ZIP出力ツールです。

> Apple公式のSwiftUIランタイムやiOS Simulatorではありません。対応するSwiftUI風構文を独自パーサーで解析し、WPFでプレビューします。

## 開発環境
- Windows 10 / 11 (x64)
- .NET 10 SDK
- Visual Studio 2026 または .NET CLI

## 起動
```powershell
dotnet restore src/SwiftUIPreviewStudio/SwiftUIPreviewStudio.csproj
dotnet run --project src/SwiftUIPreviewStudio/SwiftUIPreviewStudio.csproj
```

## 開発ロードマップ
1. WPFデスクトップ画面と仮想iPhoneフレーム
2. Lexer / Parser / UiNodeによる構文解析
3. VStack / HStack / Text / Spacer / Button / TabView
4. レイアウト計算・クリック判定・状態更新
5. Swiftソース・XcodeGen設定・README・Actionsを含むZIP出力
6. Windows向けEXE発行と回帰テスト

## 制約
- Windows上でAppleのSwiftUI/UIKitバイナリを直接実行しません。
- WindowsローカルでIPA生成・Apple署名は行いません。
- IPA生成を行う場合は、Appleの署名要件を満たすmacOS GitHub Actionsランナーを利用します.
