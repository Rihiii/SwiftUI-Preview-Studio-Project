# PreviewOS Runtime

## 目的

PreviewOSは、SwiftUI Preview Studioの中でSwiftUIアプリの画面・状態・入力を試すための、プレビュー専用OSランタイムです。Apple製iOSを起動する仮想マシンではなく、AppleのSwiftUIフレームワークに依存しない独自の実行・描画環境を段階的に構築します。

## 参考にした設計

[vphone-windows](https://github.com/atomsprout/vphone-windows) は、Windows上で実際のiOSを動かすため、CPU命令変換、GPU描画変換、ウィンドウ／入力、仮想端末イメージ、ゲスト制御を分離しています。

PreviewOSでは、その「責務を分離する」という考え方を参考にします。一方で、vphone-windowsのQEMU、Apple仮想研究端末、iOSファームウェア、Metal-to-Vulkan経路は採用しません。これらは本物のiOSを動かすための別の技術領域であり、SwiftUIアプリのプレビュー専用環境には過剰です。vphone-windowsのREADMEが示す実機検証環境も、32GB RAMとRTX 4080 SUPERであり、低負荷なプレビュー環境とは設計条件が異なります。

## ランタイムの構成

1. **Host Adapter** — Windows / WPFとの境界。マウス・タッチ入力をPreviewOSの座標系に変換し、ランタイムの状態をIDEに伝えます。
2. **Device Profile** — 論理画面サイズ、表示倍率、Safe Area、外観モードを定義します。物理端末の完全な複製ではなく、プレビュー用の端末プロファイルです。
3. **Scene Front End** — Tree-sitterによるSwift構文検査と、対応サブセットをUiNodeシーンへ変換する既存パーサーを利用します。任意のSwiftコードを実行しません。
4. **Runtime Lifecycle** — Stopped / Booting / Running / Paused / Faulted の状態と、シーンのロード・停止・再開を管理します。
5. **State Bridge** — 対応している@State / Binding / Buttonアクションだけを安全なルールで評価します。Swift VMや任意コード実行機能ではありません。
6. **Layout Engine** — 論理ポイント単位でシーンをMeasure / Arrangeし、各Viewの矩形とSafe Areaを計算します。
7. **Renderer** — 最終的にはPreviewOSのレイアウト結果を入力として独自描画します。現時点では既存WPFレンダラーが移行期の表示バックエンドとして残っており、独自レイアウト結果は計算・検証されますが、WPFの全コントロール配置を置き換えた状態ではありません。
8. **Input Router** — ホスト座標を0〜1の端末相対座標へ正規化し、タップ・スワイプ・長押しを認識します。

## 現在実装した範囲

- iPhone 17 Pro用のプレビューDevice Profile（論理サイズ、表示倍率、Safe Area、外観）
- シーンのロードとランタイムの起動・一時停止・再開・停止
- ランタイムのRevision番号と最大128件のイベント履歴
- 既存UiNodeから独立したレイアウトスナップショットの生成
- VStack / HStack / ZStackを中心とした基本レイアウト計算とSpacerの余剰領域配分
- ホストのマウス入力を端末相対座標へ変換する入力ルーター
- Tap / Swipe / LongPressの基本認識
- Buttonアクションと対応Binding更新をランタイム経由に接続
- IDEのCanvasヘッダーにRuntime状態を表示
- Lifecycle / Layout / Input / State Bridgeの自動スモークテスト

## まだ実装していない範囲

- 独自GPU / Direct3D / Vulkanベースの描画コンポジター
- WPFコントロールから独立した全View描画
- 完全なSwift言語VM、任意のSwift関数実行、Swift ABI互換
- Apple SwiftUI / UIKit / CoreAnimationの完全互換
- iOSカーネル、SpringBoard、署名、App Store、Appleサービス
- 実端末と同じ全解像度・全Safe Area・Dynamic Island・端末挙動
- マルチタッチ・ピンチ・回転・物理キーボード・アクセシビリティの完全対応
- ネイティブの非同期処理、ネットワーク、カメラ、GPS、音声、センサー

## 次の開発段階

### Stage 1 — Runtime Foundation（今回）
Lifecycle、Device Profile、Layout Engine、Input Router、State Bridge、テストを整える。

### Stage 2 — Independent Renderer
UiNode / Layout Snapshotを入力として、WPF ButtonやTextBoxの自動配置に依存しない独自描画サーフェスを実装する。まずText / Shape / Color / Gradient / Image Placeholder / Stackを対象にする。

### Stage 3 — System Compositor
ステータスバー、Dynamic Island、Safe Area、ホームインジケーター、ウィンドウ／シート、タブバー、ナビゲーション遷移をアプリ描画レイヤーから独立させる。

### Stage 4 — Interaction & Animation
イベント配送、ヒットテスト、スクロール、マルチタッチ、ジェスチャー、状態更新、トランジションとアニメーションのスケジューリングを追加する。

### Stage 5 — SwiftUI Compatibility Expansion
Swift構文の意味解析とView / Modifier / Binding / Environmentの互換サブセットを広げ、再現テストを増やす。

## 参考資料

- [vphone-windows repository](https://github.com/atomsprout/vphone-windows)
- [vphone-windows: How it works](https://github.com/atomsprout/vphone-windows/blob/main/docs/how-it-works.md)
- [vphone-windows: Licensing](https://github.com/atomsprout/vphone-windows/blob/main/docs/LICENSING.md)
- [ゴリミー: WindowsでiOS 27が動く](https://gori.me/microsoft/windows/173709)

