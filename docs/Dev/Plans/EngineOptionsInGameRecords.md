# 棋譜へのエンジンオプション記録計画

2026-12-20 にワラベンチャーのホームページ制作チャットから引き継いだ仕様。ワラベンチャー側の読み取りに合わせ、Game Oasis と各プレイルームの書き出しを実装した。

## 目的と共通方針

- 自己対局分析記事のDATA板で、対局者別の作戦設定と作戦ノートへのリンクを表示する。
- 対局時に確認できた公開用の設定を、対局者ごとに保存する。エンジンが返した実効値（`appliedOptions` 等）があれば優先する。未確認の値は省略し、現在の既定値から過去の対局の設定を補完しない。
- 対局者名は棋譜の既存の名前欄を利用する。オプションは `Key=value` を `; ` で区切る。公開用の真偽値・数値に限定し、実行パス、起動引数、接続先、認証情報などを転記しない。数値であっても公開対象かどうかを確認する。
- Game Oasis の共通部には対局者別の公開用設定を保持する表現と整形処理を置き、棋譜の形式に応じた変換・保存は各プレイルームで行う。対象は OasisGo、OasisShogi、OasisRenju、OasisChess のローカル対局と、対応するリモート対局。
- ワラベンチャーの読み取り処理は識別子 `[A-Za-z][A-Za-z0-9_-]{0,63}`、整数部1〜8桁・小数部1〜6桁の数値、`true` / `false` の表現に対応している。エクスポートはロケール依存のない表記を使う。
- GTP は盤面の初期化後に実際の対局エンジンから返った現在値を使用し、連珠は `hello` への適用済み設定を用いる。USI と UCI の標準通信では現在値の問い合わせがないため、対局開始時にエンジンが申告した公開用の既定値と、`readyok` までに送信した対応オプションの上書き値を使用する。将棋の切替ラッパーは `isready` で選択した実機のオプション定義を通知し、プレビュー時の値を置き換える。リモート対戦相手の設定が分からない場合はその側を省略する。
- 12項目以上または512文字以上の組み合わせは、`engine-options/<SHA-256>.json` に正規化した設定を保存し、`EngineOptionsRef v1 <side>: <relative-path>`（PGNでは `WhiteEngineOptionsRef`、`BlackEngineOptionsRef`）で参照する。同じ組み合わせは同じファイルを再利用する。公開や棋譜単体での移動時にも読み取れるよう、従来のインライン形式も併記する。

## 競技別の形式

### 囲碁・連珠（SGF FF[4]）

対局情報の `GC` に対局者ごとに一行を追加する。既存の `GC` を保持し、SGFのエスケープに従う。連珠では `record.json` の `engineOptions` と `appliedOptions` に既存の記録があるため、対局に適用された値の取得元として調査する。

```sgf
(;FF[4]GM[4]SZ[15]GC[EngineOptions v1 black: DoubleThreat=true; PreemptiveDefense=false
EngineOptions v1 white: DoubleThreat=false; PreemptiveDefense=true];B[hh])
```

### 将棋（CSA）

CSA V3.0 では `$NOTE:` を使う。改行は棋譜ファイル内でリテラルの `\n` とする。V2.2 を維持する場合はアポストロフィーから始まるコメント行に記録する。

```csa
V3.0
$NOTE:EngineOptions v1 sente: ScoreQuietFourfoldRepetition=true\nEngineOptions v1 gote: ScoreQuietFourfoldRepetition=false
PI
+
```

```csa
V2.2
' EngineOptions v1 sente: ScoreQuietFourfoldRepetition=true
' EngineOptions v1 gote: ScoreQuietFourfoldRepetition=false
PI
+
```

### チェス（PGN）

追加タグ `WhiteEngineOptions` と `BlackEngineOptions` を使う。冒頭コメントの `EngineOptions v1 white: ...`、`EngineOptions v1 black: ...` もワラベンチャー側で読み取れる。

```pgn
[WhiteEngineOptions "MaxDepth=8; CaptureQuiescence=false"]
[BlackEngineOptions "MaxDepth=2; CaptureQuiescence=true; ScoreFivefoldRepetition=true"]
```

## 実装時の確認事項

- 各対局の開始時点でエンジン設定を確定し、対局中や保存時の設定ファイル差し替えに左右されないようにする。切替ラッパーを介する場合も実効値を確認できる経路を調査する。
- 素材データから実効値と要求値を区別し、公開用の設定だけを選択する。人間プレイヤーや設定不明の対局者は該当行・タグを省略できるようにする。
- 既存コメントの保持、両対局者の設定の対応、棋譜の再読込、作戦設定のワラベンチャー側での読み取り、秘密を含む設定の除外を競技ごとに検証する。

## 引き継ぎ元

- ワラベンチャーの仕様書 `content/engine-options-in-game-records.md`
- 読み取り実装 `scripts/player-tactics.mjs`
- ローカルリポジトリー `D:/github.com/muzudho/warabenture`

引き継ぎ時点では既存27記事の59リンクへの対応が完了している。ここに記載した書式はワラベンチャーとの連携用の取り決めであり、各棋譜形式の既存のコメント・追加タグを用いる。
