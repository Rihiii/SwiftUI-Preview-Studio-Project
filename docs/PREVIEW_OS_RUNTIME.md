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
7. **Renderer / System Compositor** — PreviewOSのレイアウト結果とシステム画面を単一のWPF DrawingContextサーフェスへ描画します。アプリ内容、ホーム画面、Control Center、ステータス領域、Dynamic Island、タブバー、ホームインジケーターを同じ論理端末座標上で合成します。WPFはホストウィンドウ、IDE、端末外枠を提供し、端末画面のView単位コントロール生成は行いません。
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
- SwiftUI Viewを単一DrawingContextサーフェスへ描く独自レンダラーの初版（Text / Button / Label / Image placeholder / Shape / Color / Gradient / Material風ガラス / 基本入力表示）
- PreviewOS Canvas上のButtonヒットテストとアクション配送
- 独立したホーム画面（壁紙、日付・時刻、Widget風カード、アプリアイコン、Dock）
- 電波バー・Wi-Fi・バッテリー残量を表示するステータスバー、センサーハイライト付きDynamic Island、ホームインジケーター
- ロック画面の時計・日付・天気／バッテリーのグランスウィジェット・クイックアクション
- 前後のカードを描くApp Switcher初版
- システム画面／状態変更時の短いイーズ付きフェード・スライド遷移
- TabViewのタブバーを独立描画し、入力ルーターから選択状態を更新
- 下端スワイプによるホーム画面への復帰、Previewアイコンからのアプリ再表示
- 右上スワイプによるControl Center表示と、Wi-Fi / Bluetooth / 機内モード / 集中モードの状態切り替え
- 上端左側スワイプによるNotification Center表示、上スワイプまたはタップによる閉じる操作
- Settings簡易System App、Homeアイコン起動、Lock Screen表示とタップ／上スワイプによるロック解除
- 下端の短いスワイプによるHome、長いスワイプによるApp Switcher、カードタップによるPreview復帰
- Control Centerからのスワイプによる前面アプリへの復帰
- 明るさ・音量のプレビュー用システム状態
- IDEのCanvasヘッダーにRuntime状態を表示
- Lifecycle / Layout / Input / State Bridge / System Shellの自動スモークテスト

## まだ実装していない範囲

- 実際のアプリ履歴を持つ複数カードApp Switcher、通知データソース、通知アクション、画面回転、マルチウィンドウ
- 実機と同一の時計・通信・バッテリー状態や、Dynamic IslandのLive Activity連携
- 完全なテキストレイアウト、複雑なGrid / Layout priority / GeometryEffect
- 完全なSwift言語VM、任意のSwift関数実行、Swift ABI互換
- Apple SwiftUI / UIKit / CoreAnimationの完全互換
- PreviewOSの見た目や入力位置はiPhoneプロファイル上の近似であり、iOS実機の正確な描画・全センサー動作を保証しない
- iOSカーネル、SpringBoard、署名、App Store、Appleサービス
- 実端末と同じ全解像度・全Safe Area・Dynamic Island・端末挙動
- マルチタッチ・ピンチ・回転・物理キーボード・アクセシビリティの完全対応
- ネイティブの非同期処理、ネットワーク、カメラ、GPS、音声、センサー

## 次の開発段階

### Stage 1 — Runtime Foundation（今回）
Lifecycle、Device Profile、Layout Engine、Input Router、State Bridge、テストを整える。

### Stage 2 — Independent Renderer（初版実装済み）
UiNode / Layout Snapshotを入力として、SwiftUI Viewを単一DrawingContextサーフェスへ直接描く初版を追加。Text / Button / Shape / Color / Gradient / Image Placeholder / 基本コントロール表示を実装。今後は正確なSwiftUIレイアウト、スクロール、入力欄編集、アクセシビリティを拡張する。

### Stage 3 — System Shell & Compositor（初版実装済み・継続中）
全画面の独立描画面にアプリ、ホーム画面、Dock、Control Center、ステータス表示、Dynamic Island、TabViewタブバー、ホームインジケーターを合成します。下端・上端のシステムジェスチャーとControl Centerの設定状態を実装済みです。通知センター、App Switcher、Lock Screen、System Appの初版を追加しました。次は実データを扱う通知モデル、複数アプリ／ウィンドウのライフサイクル、シート、遷移アニメーションを拡張します。

### Stage 4 — Interaction & Animation
イベント配送、ヒットテスト、スクロール、マルチタッチ、ジェスチャー、状態更新、トランジションとアニメーションのスケジューリングを追加する。

### Stage 5 — SwiftUI Compatibility Expansion
Swift構文の意味解析とView / Modifier / Binding / Environmentの互換サブセットを広げ、再現テストを増やす。

## 参考資料

- [Open-source references and licensing](OPEN_SOURCE_REFERENCES.md)
- [SwiftUI-CrossPreview (MIT)](https://github.com/EhsanAzish80/SwiftUI-CrossPreview)

- [vphone-windows repository](https://github.com/atomsprout/vphone-windows)
- [vphone-windows: How it works](https://github.com/atomsprout/vphone-windows/blob/main/docs/how-it-works.md)
- [vphone-windows: Licensing](https://github.com/atomsprout/vphone-windows/blob/main/docs/LICENSING.md)
- [ゴリミー: WindowsでiOS 27が動く](https://gori.me/microsoft/windows/173709)



## Persistent Home Screen layout
- The active Home Screen page and icon order on both pages are saved in the same PreviewOS-local preference file as connectivity, brightness and volume.
- Reordering an app or changing pages writes the preference snapshot atomically. A restart restores each page independently; transient edit mode and selection are intentionally not persisted.
- Existing settings files remain compatible: when the Home Screen fields are absent or invalid, the built-in default page layouts are retained.

- Control Center brightness and volume hit regions now follow the actual rendered vertical track geometry. The pointer-to-value mapping uses the same top/bottom positions as the drawn thumb, so a tap selects the visible level rather than an unrelated screen-wide percentage band.
