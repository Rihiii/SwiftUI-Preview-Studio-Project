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
7. **System Compositor** — アプリ表示面とOSシステム面を分離し、ホーム／ロック／通知センター／コントロールセンター／App Switcher／簡易システムアプリの状態、端末クロームの論理矩形、システム設定値、画面遷移を管理します。
8. **Renderer / Host Adapter** — PreviewOSのレイアウト結果を単一のWPF DrawingContextサーフェスへViewとして描画します。WPFはウィンドウ、IDE、ステータス表示、端末外枠、OSパネルのホスト基盤として残ります。
9. **Input Router** — ホスト座標を0〜1の端末相対座標へ正規化し、タップ・スワイプ・長押しを認識します。端末上端／下端のスワイプはOS側のジェスチャーとして先に評価します。

## 現在実装した範囲

- iPhone 17 Pro用のプレビューDevice Profile（論理サイズ、表示倍率、Safe Area、外観）
- シーンのロードとランタイムの起動・一時停止・再開・停止
- ランタイムのRevision番号と最大128件のイベント履歴
- 既存UiNodeから独立したレイアウトスナップショットの生成
- VStack / HStack / ZStackを中心とした基本レイアウト計算とSpacerの余剰領域配分
- ホストのマウス入力を端末相対座標へ変換する入力ルーター
- Tap / Swipe / LongPressの基本認識
- Buttonアクションと対応Binding更新をランタイム経由に接続
- SwiftUI Viewを単一DrawingContextサーフェスへ描く独自レンダラーの初版（Text / Button / Label / Image placeholder / Shape / Color / Gradient / Material風ガラス / 基本入力表示）
- PreviewOS Canvas上のButtonヒットテストとアクション配送
- IDEのCanvasヘッダーにRuntime状態を表示
- System Compositor初版：App Preview / Home / Lock / Notification Center / Control Center / App Switcher / 簡易System App
- 上端スワイプによる通知センター／右上スワイプによるコントロールセンター
- 下端スワイプによるHome／長い下端スワイプによるApp Switcher
- Control CenterのWi-Fi／Bluetooth／機内モード／集中モード／フラッシュライト／明るさ／音量／バッテリー状態
- Dynamic Island / Status Bar / App Safe Area / Home Indicatorの論理フレーム計算
- System surface遷移と最大96件のOSイベント履歴
- Lifecycle / Layout / Input / State Bridge / System Compositorの自動スモークテスト

## まだ実装していない範囲

- Status Bar / Dynamic Island / Home Indicator / Tab Bar / App Viewを単一の完全独立描画パスへ統合すること（現在は座標モデルとOSオーバーレイ初版。既存WPFクローム要素が一部残る）
- 完全なテキストレイアウト、複雑なGrid / Layout priority / GeometryEffect
- 完全なSwift言語VM、任意のSwift関数実行、Swift ABI互換
- Apple SwiftUI / UIKit / CoreAnimationの完全互換
- iOSカーネル、SpringBoard、署名、App Store、Appleサービス
- 実端末と同じ全解像度・全Safe Area・Dynamic Island・端末挙動
- マルチタッチ・ピンチ・回転・物理キーボード・アクセシビリティの完全対応
- ネイティブの非同期処理、ネットワーク、カメラ、GPS、音声、センサー

## 次の開発段階

### Stage 1 — Runtime Foundation（今回）
Lifecycle、Device Profile、Layout Engine、Input Router、State Bridge、テストを整える。

### Stage 2 — Independent Renderer（初版実装済み）
UiNode / Layout Snapshotを入力として、SwiftUI Viewを単一DrawingContextサーフェスへ直接描く初版を追加。Text / Button / Shape / Color / Gradient / Image Placeholder / 基本コントロール表示を実装。今後は正確なSwiftUIレイアウト、スクロール、入力欄編集、アクセシビリティを拡張する。

### Stage 3 — System Compositor（初版実装済み）
OS surface state、Home / Lock / Notification Center / Control Center / App Switcher、端末クロームの論理矩形、端末端からのジェスチャー、基本システム設定を追加。次はステータスバー／Dynamic Island／ホームインジケーター／Tab Barを完全に独立した描画レイヤーへ移し、実際の遷移アニメーションを描画へ接続する。

### Stage 4 — Interaction & Animation（進行中）
端末端ジェスチャーとOS操作を接続。次はScrollViewオフセット、TextField編集フォーカス、複数ポインター、スクロール慣性、ピンチ、アニメーションスケジューリングを追加する。

### Stage 5 — SwiftUI Compatibility Expansion
Swift構文の意味解析とView / Modifier / Binding / Environmentの互換サブセットを広げ、再現テストを増やす。

## 参考資料

- [vphone-windows repository](https://github.com/atomsprout/vphone-windows)
- [vphone-windows: How it works](https://github.com/atomsprout/vphone-windows/blob/main/docs/how-it-works.md)
- [vphone-windows: Licensing](https://github.com/atomsprout/vphone-windows/blob/main/docs/LICENSING.md)
- [ゴリミー: WindowsでiOS 27が動く](https://gori.me/microsoft/windows/173709)

