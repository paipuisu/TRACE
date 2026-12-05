# TRACE

自律移動ユニットの「行動記録」から制御ロジックを推理し、独自ミニ言語でプログラムを復元・再実装する **プログラミングパズルゲーム** です。

> **配布物（Windows 実行ファイル）**  
> 本リポジトリのソースコードとは別に、[Releases（Latest）](https://github.com/paipuisu/TRACE/releases/latest) から最新の配布 ZIP をダウンロードしてすぐにプレイできます。

---

## 遊び方・ダウンロード（Windows）

1. [Releases（Latest）](https://github.com/paipuisu/TRACE/releases/latest) から最新の配布 ZIP をダウンロード
2. 任意のフォルダへ解凍し、`TRACE.exe` を起動

### 動作環境
- OS：Windows 10 / 11（64-bit）
- セーブデータ保存先：`%USERPROFILE%\AppData\LocalLow\paipuisu\TRACE\trace_save.json`

---

## ゲーム概要

- **目的**：お手本を観察し、同じ挙動を再現するプログラムを作成します。
- **公開・未公開テストケース**：公開ケースで動きを推理してコードを組み、未公開ケースを含む全ケースの完全一致でクリアとなります（全 3 フォルダ・全 26 ステージ）。

### 搭載している独自言語仕様

```text
// 例：右折優先の探索と変数・床マーカーの組み合わせ
if floor == none {
    floor = yellow
}
if right != wall {
    turnRight
} else if front == wall {
    turnLeft
}
goStraight
```

- **基本命令**：`goStraight`, `turnLeft`, `turnRight`（末尾まで実行すると先頭へ自動ループ）
- **センサー判定**：壁判定（`front` / `left` / `right` と `== wall` / `!= wall`）、床マーカー判定（`floor == yellow` / `green` / `none`）
- **床マーキング**：`floor = yellow` / `green` / `none`
- **制御構文・変数**：`if` / `else if` / `else`、論理演算（`&&`, `||`, 括弧グループ）、整数変数と四則加減・比較（`=`, `+=`, `-=`, `+`, `-`, `==`, `!=`, `<`, `<=`, `>`, `>=`）

---

## 開発環境・ディレクトリ構成

- **Engine**：Unity `6000.3.16f1`（Universal Render Pipeline 2D `17.3.0`）
- **Packages**：`com.unity.inputsystem` `1.19.0`, `com.unity.ugui` `2.0.0`, `com.unity.test-framework` `1.6.0`

```text
Assets/
├─ Scenes/                  # Title, Desktop, StageSelect, Puzzle, Result, Mail
├─ StreamingAssets/
│  ├─ Docs/                 # ゲーム内から開ける技術仕様書 PDF（Rev.1.0〜6.0 等）
│  └─ THIRD_PARTY_NOTICES.txt
└─ MazePuzzle/
   ├─ Art/                  # UI スプライト・タスクバー Prefab・タイル素材
   ├─ Audio/                # 打鍵音・クリック音・システム通知音
   ├─ Resources/            # MailCatalog 等
   ├─ Stages/               # StageCatalog と Folder01〜03（全 26 ステージ）
   └─ Scripts/
      ├─ Controllers/       # GameFlow, PuzzleController, SceneTransitionController 等
      ├─ Core/              # Maze, PuzzleCompiler, RouteAttempt (Machine)
      ├─ Model/             # StageCatalog, PuzzleStage, GameProgress, MailCatalog 等
      ├─ Services/          # GameSaveStore, InputAudio, MailAttachmentLauncher
      ├─ Views/             # 各シーン View・コードエディタ UI・タスクバー
      ├─ Editor/            # カスタム Inspector・補助メニュー
      └─ Tests/             # EditMode / PlayMode 自動テスト群
```

---

## ライセンス（License）

- **自作のソースコードおよびオリジナル成果物**：[MIT License](LICENSE)
- **使用している外部アセット（フォント・カーソル・スピナー・効果音など）**：各自のライセンスに従います。著作権表示およびライセンス全文は [Assets/StreamingAssets/THIRD_PARTY_NOTICES.txt](Assets/StreamingAssets/THIRD_PARTY_NOTICES.txt) をご確認ください。
