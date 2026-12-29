# ロビーの外部ローカルアプリ

利用者向けの接続・登録手順は [ボットロットからの利用](../../User/BotLotConnection.md)、研究運用全体の起点は [ボットロット運用ガイド](../../../../BotLot/README.md) を参照してください。この文書は開発者向けの連携仕様を管理します。

GameOasis.Shared/LocalApplications が local-app.json、登録カタログ、起動要求 JSON の仕様を提供する。
ロビーは登録済みアプリを動的なカードとして表示する。将棋の名前・型・ルール・DLL を本体へ追加しない。

## 登録と起動

ロビーの［ローカルアプリ登録］でパッケージの local-app.json を選ぶ。同じ ID の再登録は配置先を更新する。
カタログは LobbyDataDirectory.Root/local-applications.local.json。別ロビーの設定コピーにも含める。
定義は schemaVersion=1、id、title、caption、パッケージ内の相対 executable を指定する。exe / dll に対応する。
アプリは --game-oasis-launch <request JSON path> を受け付ける。空白を含むパスも ArgumentList で渡し、シェル文字列へ連結しない。

起動要求 LocalApplicationRequest は schemaVersion、requestId、エンジンの登録情報、コンピューターのエントリーとオプションを含む。
ログイン名・パスワード・接続先・アイデンティティは含めない。プロトコル確認履歴は登録の現在の起動設定に有効なものだけ渡す。
エンジンの相対パスはロビーの実行フォルダー基準で絶対化する。アプリ側が対応プロトコルを選別し、起動時に確認する。
JSON は LocalApplications/Sessions/<ロビーID>/<要求ID>.local.json に置く。受信側が読み込んだあと削除できる一時ファイルである。
未消費ファイルは、ロビー内で当該アプリを再起動するとき、または終了済みの子のハンドルを破棄するときに削除する。

同じロビーから同じアプリの重複起動を抑止する。起動したアプリは独立したウィンドウで動き、ロビーを閉じても継続する。
リモート接続の開始・停止や接続状態には影響しない。登録一覧のスナップショットを起動時に渡すため、登録を変えた場合はアプリを開き直す。

## ローカルリーグの思考エンジン更新

研究で採用したビルドは別の場所で完成させ、起動と対象プロトコルの応答を確認する。現行リーグの１〜６番について、保存された予約の実行ファイル、作業フォルダー、エンジンオプションから配布先を特定する。切替ラッパーを使う場合は、固定指定先と実際に起動中の子エンジンを照合する。

配布前に［イベントスケジュール］の実行状態と次回時刻、対象のローカル・リモート対局、関連するプロセスを確認する。同じ実行ファイルを複数のエントリーが共有する場合は、そのどれも使用しておらず、配布完了まで次の起動と競合しない場合に差し替える。安全な空き時間を確認できなければ、検証済みファイルを残して次回に繰り越す。実行中の対局を打ち切らない。

旧版を復元できる状態で、EXE・DLL・ランタイム構成など、そのビルドの配布ファイル一式を更新する。切替は次局から反映する。対局を比較できるよう、差し替えたエントリー番号、反映時刻、旧版と新版の識別情報を記録する。

## ロビーのカード表示

`local-app.json` の任意項目 `lobbyBadge` で、ロビーのカード下部に表示するラベルを宣言できる。たとえば将棋なら `"lobbyBadge": "USI"`、チェスなら `"lobbyBadge": "UCI"` とする。省略時は `localLeague` の通信規約ラベル、従来の `localLeagueGame` の順に表示する。いずれも未指定ならラベルを表示しない。コネクターのカードでは登録済みの `protocol` を表示する。アイコンは、同梱アプリが提供する固有アイコンと共通のアプリアイコンを使用する。

## プレイルームの起動先登録

`local-app.json` の任意項目 `playRoomHosts` で、Game Oasis のプレイルーム起動契約に対応する実行先を宣言できる。

```json
{
  "playRoomHosts": [
    { "gameId": "example.game", "roomTypeId": "match" },
    { "gameId": "example.game", "roomTypeId": "review", "executable": "ReviewHost.exe" }
  ]
}
```

各ホストは `--launch-request <要求 JSON>` を受け取り、標準出力に要求 ID と準備完了通知を返す共通契約に従う。`executable` を省略した用途はローカルアプリ本体を起動する。登録済みのゲーム ID とプレイルーム種別の組み合わせから起動先を選び、該当する外部登録がなければ同梱側の登録を利用する。OasisGo は囲碁の標準入出力による対局ホストと旧リーグ予約の互換起動先を提供する。リーグ用の `localLeagueGame` は従来通り利用できる。

## ローカルリーグの競技登録

ローカルリーグに対応するアプリは、`local-app.json` の `localLeague` を宣言する。以下は新しい競技を登録する例である。

```json
{
  "schemaVersion": 1,
  "id": "org.example.local-match",
  "title": "Example ローカル対局",
  "caption": "Example の対局サービス",
  "executable": "Example.exe",
  "localLeague": {
    "gameKey": "Example",
    "displayName": "Example",
    "engineProtocol": "example-protocol",
    "providesEngineProtocolCheck": true,
    "firstPlayer": "白",
    "secondPlayer": "黒",
    "hourlyStartMinute": 10,
    "hourlyWindowMinutes": 20
  }
}
```

- `gameKey` は競技・予約・棋譜フォルダーを識別する安定した半角英数字（1〜80文字）。既存の識別子は変更しない。
- `displayName` はリーグ設定画面・イベントスケジュールに表示する競技名。`firstPlayer`、`secondPlayer` は対局順と勝者を表示するときの呼称。
- `engineProtocol` はエンジンの通信規約を識別する小文字の半角英数字とハイフン（1〜80文字）。任意の `protocolLabel` で表示用ラベルを指定できる。`providesEngineProtocolCheck` が `true` のとき、プレイルームが通信規約の確認を担当する。旧パッケージは共有の `gtp`、`usi`、`renju-json-v1`、`uci` の確認処理を利用できる。
- `hourlyStartMinute` は任意の0〜59の整数。指定した場合は毎時その分からの開始枠を選択できる。`hourlyWindowMinutes` は開始分を指定した場合に使える任意の1〜60の整数で、省略時は15分。通常の間隔指定はすべての競技で利用できる。予約には開始分と枠の長さを保存するため、アプリの更新後も作成時の設定を維持できる。

登録したアプリの `executable` は `--game-oasis-league-match <要求JSONの絶対パス>` を受け付ける。共有の `GameOasis.Shared.LocalApplications.LeagueGameRequest`、`LeagueGameResult`、`LocalLeague.RunMatch` が、対局要求、結果の書き出し、停止通知の契約を提供する。`First` と `Second` はマニフェストで宣言した側の順序で渡る。対局のルール、エンジン操作、棋譜出力は各アプリで実装する。ロビーは登録を読み直して競技を一覧に追加する。

既存の `localLeagueGame` だけを持つ旧パッケージと旧予約には互換定義を使用する。互換定義は `GameOasis.Gui.Windows/Compatibility/legacy-local-league-games.json` と同梱プレイルームの登録から読み込む。新しいパッケージは `localLeague` を宣言する。従来の Game Oasis にも対応する場合は `localLeagueGame` に同じ `gameKey` を併記できる。同梱の OasisGo は同じ定義型を使用して登録する。開始枠の長さを持たない旧予約は15分間の枠を使用する。

### 対局ルールの選択

`localLeague.supportsRuleSelection` を `true` と宣言した競技では、ローカルリーグ設定から固定、ランダム、混合を選べる。保存した設定の任意項目 `ruleSelection` に `mode` と `stockMode` を記録する。従来の設定では固定のまま対局する。

対応プレイルームには双方の `LeaguePlayer.Options` に共通の `LeagueRuleMode`（`fixed`、`random`、`mixed`）、`LeagueStockMode`（`integer`、`percentage`、`random`）、`LeagueReverse`（`true`、`false`）を渡す。プレイルームが抽選と検証を行い、エンジンを起動する前にこの３項目を除去して、決定した対局ルールを両者に適用する。先後交換時は同じ組で同じ対局ルールを使い、抽選条件と結果を棋譜に記録する。現在の対応競技はリバーシ。

### エンジンプロトコル確認サービス

`localLeague.providesEngineProtocolCheck` を `true` にすると、ローカルリーグのプロトコル再確認はマニフェストの `executable` に `--game-oasis-check-engine-protocol <要求JSONの絶対パス>` を渡す。要求は `EngineProtocolServiceRequest` のスキーマ1で、`protocol`、`launch`（実行ファイル、作業フォルダー、引数）、任意の `maximumWait` を含む。

プレイルームは指定されたプロトコルを確認し、`LocalApplicationEngineProtocolService.RunAsync` を利用して `EngineProtocolCheckResult` を要求ファイル名に `.result` を付けたファイルへ保存する。共有の `EngineProtocolCheck.RunAsync` には確認コマンド、応答の判定関数、タイムアウト、終了コマンドを渡せる。ロビーはプロトコルの具体的な通信内容を知る必要がない。子プロセスの終了と確認結果を待ち、キャンセル時にはプロセスツリーを終了する。

### 思考エンジンの起動通知

プレイルームや切替ラッパーは、思考エンジンを起動するときに `GameOasis.Shared.EngineSelector.EngineLaunchNotifications.Start` を利用できる。`ProcessStartInfo` または既存の `Process` と、必要に応じて実際のエンジンのファイルパスを渡す。シェルを経由する場合は `Begin` で起動要求を通知し、エンジンが起動したことを確認して `Started` を呼び出す。

ロビーはセッション固有の通知フォルダーを環境変数 `GAME_OASIS_ENGINE_LAUNCH_NOTICES` で子プロセスへ渡す。起動要求・起動成功・失敗を画面上部のトーストで表示し、約5秒後に自動的に消す。通知には実行ファイルのパスだけを含み、起動引数や認証情報は含めない。通知フォルダーが利用できない場合も、思考エンジンの起動は継続する。

新しいプロトコルについても同じ契約で確認結果を管理できる。ローカルリーグの一括確認がこのサービスを利用し、確認済みのエンジン起動構成は共通の確認履歴に保存される。

### エンジン登録カタログ

共通の `EngineCatalog<TProfile>` は登録の読み込み、保存、識別子の修復結果、初期設定の取り込みを管理する。`IEngineCatalogFormat<TProfile>` がプロファイルの正規化と永続化形式を提供し、競技固有の参加設定は各プレイルーム側の形式で扱える。標準の `EngineRegistrationCatalogFormat` は `EngineRegistration` の起動情報と確認済みプロトコルを保存する。従来の囲碁参加設定とパスワードの移行は OasisGo 側の互換形式が担当する。

ロビーのインターフェースは `IEngineRegistrationCatalog` を利用して `EngineRegistration` の一覧を受け取る。コネクターの登録・ローカルアプリの起動要求もこの共通の登録情報を利用する。ロビー設定を複製するときは、選択した永続化形式が必要な互換データを含めて登録をコピーする。

## 棋譜保存サービス

外部プレイルームは、`local-app.json` または `connector.json` に任意の `gameRecordFolders` を追加すると、［設定］→［SERVICES］→［棋譜保存サービス］に保存場所を表示できる。

```json
{
  "gameRecordFolders": {
    "relativeTo": "lobbyData",
    "file": "ExamplePlayRoom/record-folders.json"
  }
}
```

`relativeTo` はロビーのデータルートを指す `lobbyData` と、マニフェストのフォルダーを指す `manifest`（省略時）の２種類。 `file` はその配下の相対 JSON パスとする。公開用 JSON は次の形式で、プレイルームが設定を確定したときに書き出す。

```json
{
  "schemaVersion": 1,
  "folders": [
    { "id": "default", "label": "ローカル対局", "directory": "D:/Kifu/Example/Local" },
    { "id": "league", "label": "自己対局リーグ", "directory": "D:/Kifu/Example/League" }
  ]
}
```

同じ保存場所の用途には同じ `id` を使う。 `directory` は絶対パス、または公開用 JSON のフォルダーを基準にした相対パス。公開用 JSON は保存場所だけを含め、一時ファイルからの置換で更新する。ロビーは一覧を開くたびに登録済みの定義と公開ファイルを読み直す。コマンドの実行やプレイルームの起動は不要。

`local-app.json` の従来項目 `gameRecordDirectory` も単一の固定パスとして使える。両方が指定されている場合、公開用 JSON を優先する。同じアプリが従来の保存場所を `default` として公開すると、ロビー側の登録済み保存候補を引き継ぐ。

ローカルアプリが用途ごとに保存方法を設定できるよう協力する場合は、`local-app.json` に `gameRecordServices` を宣言できる。各要素を棋譜保存サービスの１行として表示する。

```json
{
  "gameRecordServices": [
    {
      "id": "default",
      "title": "ローカル対局",
      "gameRecordFolderKey": "Shogi",
      "gameRecordFolders": { "relativeTo": "lobbyData", "file": "ExamplePlayRoom/local-folders.json" }
    },
    {
      "id": "review",
      "title": "棋譜レビュー",
      "gameRecordFolderKey": "Shogi",
      "gameRecordDirectory": "Records/Review"
    }
  ]
}
```

用途 ID はアプリ内で一意にする。`default` の保存設定 ID は従来の `local-app:<アプリID>` を引き継ぐ。追加用途では `LocalApplicationRecordService.StorageId(アプリID)` で得られる `local-app-record-folder:<URLエスケープしたアプリID>:<用途ID>` を `GameRecordStorage.Read` と使用実績の報告に用いる。`gameRecordFolderKey` を省略すると保存方法を指定しない報告用の行になる。`gameRecordServices` を省略したマニフェストには従来の１行表示を適用する。

公開用 JSON のバージョンは起動要求と独立している。読み手は未知の項目を読み飛ばし、未対応の `schemaVersion` の公開ファイルは一覧から外す。

保存先の指定に対応するアプリやコネクターは、マニフェストの `gameRecordFolderKey` に `Go`、`Shogi`、`Renju` または `Chess` を指定する。独自のゲームを登録する場合も英数字のフォルダー名を使える。対応側は保存時または対局開始時に共有の `GameRecordStorage` から保存方針を読み取る。保存場所を報告するだけのアプリでは、従来のリンクを表示する。

設定ファイルはロビーデータ直下の `record-storage.local.json`。スキーマ 2 の `primaryRoot` の直下にゲーム別フォルダーを使い、`folders` で部屋別に上書きできる。`modes` ではプレイルームに任せる（0）、Game Oasis の保存先だけを使う（1）、Game Oasis の保存先を優先して失敗時はプレイルームに任せる（2）のいずれかを設定する。主保存先が設定されている場合は 2 が既定。旧設定ファイルの部屋別パスは、新設定がなければ設定画面で引き継げる。最後に使用した場所は、対応側が `reports/record-storage` に公開する。

連続対局の保存先はコネクターを開始するときに選び、セッション中は同じ場所を使う。囲碁の自動保存と CSA は棋譜を書き出すたびに保存先を選ぶ。

| 配布物 | 公開レポートのフォルダー（`reports/` 配下） | 更新のタイミング |
| --- | --- | --- |
| Game Oasis の囲碁 | `oasisgo` | ロビー起動時と囲碁側の SGF 設定の変更時 |
| OasisShogi ローカル対局 | `oasisshogi-local` | ローカル対局画面または対局の起動時 |
| CSA コネクター | `oasisshogi-csa` | 対局セッションの開始時 |
| OasisRenju ローカル対局 | `oasisrenju-local` | ローカル対局画面の起動時 |
| 連珠ローカル対局コネクター | `oasisrenju-connector` | GUI モジュールの初期化時と連続対局の開始時 |
| OasisChess ローカル対局 | `oasischess-local` | ローカル対局画面の起動時とファイル保存を伴う対局の開始時 |
| チェスローカル対局コネクター | `oasischess-connector` | GUI モジュールの初期化時と連続対局の開始時 |

各レポートのファイル名は `record-folders.json`。アプリの更新後、ロビーに新しいマニフェストを登録し、対象機能を一度起動すると一覧から参照できる。将棋・連珠・チェスのローカルアプリでは `--report-record-folders`、各コネクターのホストでは `--report-record-folders --config <設定ファイル>` で対局を始めずに出力できる。

## OasisShogi

OasisShogi の local-app.json が［将棋ローカルマッチ］を定義する。
同リポジトリーの scripts/Publish-LocalMatch.ps1 -Register はアプリ配置と利用者カタログへの登録を行う。
受信したエントリーの引数・作業フォルダー・オプションを共通 EngineSelector に投影する。囲碁専用と確認済みのものは選べない。
将棋のトーナメントルール・画面・USI 対局はすべて OasisShogi が所有する。

## 検証

Portability の --local-applications で登録・再登録・削除、ID 別ロビーカード、実子プロセスへの空白入りパス受け渡し、パッケージ外の実行ファイル拒否を検証する。
OasisShogi の --local-checks は登録情報の投影・オプション・プロトコル選別と既存の対局処理を検証する。
