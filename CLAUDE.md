# Passive Filter — repo 現況メモ

VRChat 向け、ギミックが「他人視点で出っぱなし」になるのを防ぐ非破壊 NDMF ツール。
ビルド時に各トグルの初期状態を hidden 側へ倒す。

## Goal

アバターのトグルギミック（オブジェクト / メッシュ / パーティクル / ライト / 音）が、
同期ズレ・デフォルト ON・ローカル専用などの理由で「他人視点で勝手に出っぱなし」に
なるのを防ぐ。ビルド時に各トグルの初期状態を hidden 側へ自動補正する非破壊 NDMF ツール。
ランタイム監視（AFK / タイマー）はしない＝ default 補正のみの軽量実装。

## Current State

- **2026-07-16: 1.1.0 リリース公開済み**（TD-P-T6 実装 → TD-P-T12 検証 → TD-P-T11 公開の完走）。「初期表示リスト」（show 方向 opt-in・除外リストと対の `initialShow`）+ Inspector 冒頭文言の方向明示化。検出器に `ShownValue`/`CanShow`/`OnState` 追加・`ApplySceneEnable`・show スキップ 3 診断（部分一致 / 祖先or自身 inactive / N子）・MA 方式(b) 逆方向（isDefault=true・宣言済み param / 複数 MenuItem 共有は skip）。実機検証 = コア 3 件 + エッジ 3 経路 + NDMF Console 目視 全 PASS（TD-P-T12）。公開面 = tag 1.1.0 + GitHub Release + VPM listing 反映確認済み。残 = VCC 実機確認 + BOOTH ページ更新（メインサムネ = `Documentation~/marketing/thumbnails/`・説明文追記）→ TD-P-T14 追跡。
- **2026-06-22: 1.0.0 初回リリース完了**（tag 1.0.0 / GitHub Release / VPM listing / VCC / BOOTH 全公開・repo public 化）。BOOTH: https://sebanne.booth.pm/items/8530834
  - 実装完了スコープ: 古典2ステート + Simple1D BlendTree（2子 / 多バリアント N子）+ MA リアクティブ（`ModularAvatarObjectToggle`/`MenuItem` 直読・方式b）トグルの検出・分類・非破壊 hide。対象範囲2軸UI（軸1 scope Menu/All × 軸2 base 除外 `BaseToggleHandling{AddedOnly,IncludeBase}`）。NDMF `ErrorReport` コンソール通知（補正不可トグルを1カードに surface）。
  - 検証 MA version = **1.17.1**。verbose ログ = `PassiveFilterSettings.verboseLogging`（既定 OFF）。死にコード所見: `PassiveFilterLog.Warn/Error` 未使用（規約により保持）。
  - 既定挙動: saved フラグは非操作（尊重＝初期値のみ hidden、default-off は no-op で実効は default-ON のみ）。saved=true param は前回値復元で所有者ローカルでは効果が見えにくく、効くのは非saved / 他人視点の初期ロード。反映は scene disable 併用でフレーム0から確実に隠す。
  - 既知の検出範囲外 / 制約: packed multiplexer BlendTree（例 ririka `cloth2` = 1 param が多重切替）は補正不可・検出通知のみ。ParticleSystem を `EmissionModule.rateOverTime` で制御するトグルは hide 対象クラス外（silent skip・非破壊上は安全）。VRCFury 追加分の base/MA 判定は未検証（未導入）。
  - 技術知見（repo 固有・NDMF 昇格候補）: MA analyzer 一式（`ReactiveObjectAnalyzer`/`TargetProp` 等）は internal で別 asmdef から再利用不可 → public Runtime フィールド直読で回避。MA は2プラグイン構成（本体 `nadena.dev.modular-avatar` / `…late-transform-stages` で AvatarTagComponent purge）。`read_console`(Unity MCP) は NDMF 経路の `Debug.LogWarning` を取得不可（→ `notes/technical/unity-ndmf.md` へ昇格済み KN-T50）。
  - 実装史・実機検証ログ・確定設計・dump の詳細は `plans/{001_passive-filter-mvp,002_passive-filter-ma-reactive,005_td-p-t4-multivariant-blendtree,006_td-p-t5-ndmf-console}/`（research/plan・git 外）と knowledge-base `records/sessions/`、`git log` を参照（変動値・経緯は CLAUDE.md に持たない）。

## Current Blocker

なし。

## MVP 設計（凍結版 2026-06-19）

### 動作（非破壊・ビルド時）

1. NDMF パスを MA / VRCFury のベイク後に走らせる
2. その時点の素の FX AnimatorController + VRCExpressionParameters を走査
3. トグルレイヤーを検出し、各トグルが animate してる対象の「無効(0)側」を hidden と判定
4. param / レイヤー初期を hidden へ ＋ 対象コンポーネントを scene 上でも直接 disable（併用）。フレーム 0 から確実に隠す（WriteDefaults / 同期前フレームの隙も塞ぐ）
5. Saved フラグは触らない（＝初期値だけ hidden。意図的な ON 保存は尊重）
6. ルートの除外リストにある対象はスキップ
7. 判定が曖昧なトグル（off clip 無 / 逆トグル / 複数状態 / 1 トグルが複数 obj 制御）はスキップ＋警告
8. 何を hidden にしたかを NDMF コンソールへログ出力

### hide 対象コンポーネント

GameObject active / Renderer 全般（Skinned・Mesh・Line・Trail・Particle 描画＝ `Renderer.enabled`）/
ParticleSystem 本体 / Light / AudioSource（音の出っぱなし・視覚と別軸）。

### 対象範囲

既定 = メニュー由来トグルのみ（安全）。「非メニューも含む（全防ぎ）」は設定で opt-in。

### 混在対応

ベイク後走査なので MA / VRCFury / 素の手組み を一律カバー（基盤分岐コード不要）。

### 設定 UI

アバタールートに設定コンポーネント 1 個（NDMF が検出して発火）。
有効 ON/OFF / 対象範囲スイッチ / 除外リスト（コンポーネント参照）。

### MVP OUT（→ 次フェーズ候補）

int・radial トグル / blendshape・material トグル / show（逆出現）/
AFK・タイマー / 毎回強制 hide（Saved 無効化）。

## Rules

- 非破壊を最優先にし、既存データや既存設定を直接書き換える前に確認手段を用意する
- Editor ファイルの namespace は `Sebanne.PassiveFilter.Editor`、Runtime ファイルの namespace は `Sebanne.PassiveFilter` に統一する

## ファイル構成

- `Runtime/` — 設定コンポーネント（MonoBehaviour, IEditorOnly）。asmdef `Sebanne.PassiveFilter`
- `Editor/` — NDMF プラグイン（BuildPass）+ Inspector。asmdef `Sebanne.PassiveFilter.Editor`
- `package.json` — VPM package 定義（vpmDeps: `com.vrchat.avatars` / `nadena.dev.ndmf`）
- `README.md` / `TOOL_INFO.md` / `CHANGELOG.md` — 公開面
- `BOOTH_PACKAGE/` — BOOTH 同梱テキスト
- `Documentation~/` — notes（technical / guide-source / archive）/ images

## 次フェーズ候補

knowledge-base `records/next-phase/tool-dev.md`「Passive Filter」節（後回しの正本）を参照。旧 Notion 次フェーズ候補 DB は凍結。
