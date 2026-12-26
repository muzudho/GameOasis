# 思考エンジンのプロフィール：engine.oasis.json

## 目的と所有者

`engine.oasis.json` は、思考エンジンがゲームオアシスへ渡す説明書です。
エンジンの作者が、エンジンオプション定義の取得方法を指定します。
ゲームオアシスが独自にオプションの項目を決めるためのファイルではありません。

次の３つを区別します。

| 文書 | 内容 | 所有者 |
| --- | --- | --- |
| `engine.oasis.json` | 定義をどこから・どう取得するか | 思考エンジン |
| オプション定義 | 項目名、型、既定値、範囲、選択肢など | 思考エンジン |
| [プリセット](AppIdsAndEngineOptions.md) | 利用者が選んだ設定値 | エントリー・利用者 |

ゲームオアシスの登録一覧に保存する実行ファイル・引数・作業フォルダーは、引き続き登録情報です。
このプロフィールは、登録した実行ファイルを別のプログラムへ差し替えません。

## ファイル名・配置・文字コード

- ファイル名は `engine.oasis.json` です。
- 登録するEXEまたはDLLと同じフォルダーに配置します。
- UTF-8のJSONです。UTF-8 BOM付きも読み込めます。
- フォルダーを上へたどって探しません。１つのエンジン配布フォルダーに１つ置きます。
- コメントや末尾カンマは使いません。プロフィールの未定義項目はエラーです。
- `schemaVersion` は整数の `1` です。

JSON Schemaは [engine.oasis.schema.json](../../Schemas/engine.oasis.schema.json) にあります。

## 取得方式

### 定義ファイルから読む

```json
{
  "schemaVersion": 1,
  "engineOptions": {
    "source": "file",
    "format": "universal-forms",
    "path": "options.oasis.json"
  }
}
```

ゲームオアシスはエンジンを起動せずに定義ファイルを読み込みます。
`path` はプロフィールがあるフォルダーを基準とする相対パスです。
絶対パス、親フォルダーへ移動する `..`、URLは使用できません。
配布物内の通常ファイルとして用意してください。

`options.oasis.json` の例：

```json
{
  "schemaVersion": 1,
  "id": "sample-engine-options",
  "fields": [
    {
      "id": "random-move",
      "label": "ランダム着手",
      "type": "boolean",
      "defaultValue": "false",
      "required": true
    },
    {
      "id": "MaxDepth",
      "label": "探索の深さ",
      "type": "integer",
      "defaultValue": "3",
      "minimum": 1,
      "maximum": 8,
      "required": true
    }
  ]
}
```

定義は [UniversalForms](UniversalForms.md) の `FormDefinition` を使います。
型は `boolean`、`integer`、`enum`、`string`、`file`、`action` です。
`defaultValue` はエンジンへ渡す文字列で保存し、真偽値も `"true"` / `"false"` とします。
`readOnly: true` の項目は表示だけに使い、エントリーの設定値としてエンジンへ送信しません。
`action` は実行操作なので、値を保存するプリセット編集では除外します。

### 起動して標準入力・標準出力で問い合わせる

USIの例：

```json
{
  "schemaVersion": 1,
  "engineOptions": {
    "source": "stdio",
    "format": "usi",
    "command": "usi",
    "timeoutMilliseconds": 10000
  }
}
```

登録済みの実行ファイル・引数・作業フォルダーを使って、定義取得専用のプロセスを起動します。
DLLの場合は `dotnet` から起動します。
`command` は起動引数やシェルコマンドではなく、起動後の標準入力へ送る１行です。
改行や制御文字を含めることはできません。

| `format` | 標準入力の例 | 応答の終わり | 定義の取り出し方 |
| --- | --- | --- | --- |
| `usi` | `usi` | `usiok` | `option name ... type ...` の各行 |
| `uci` | `uci` | `uciok` | `option name ... type ...` の各行 |
| `gtp` | `kfw-options` または `get_options` | GTP応答の空行 | 成功応答 `=` のJSON本文 |

USI/UCIの `check`、`spin`、`combo`、`string`、`filename`、`button` を共通のフォーム定義へ変換します。
`min` / `max`、`var`、空白を含む項目名・選択肢を扱い、既定値の `<empty>` は空文字列に変換します。
オプション定義のない応答は、項目数０の定義になります。

GTPの場合は `definitionFormat` も指定します。

```json
{
  "schemaVersion": 1,
  "engineOptions": {
    "source": "stdio",
    "format": "gtp",
    "command": "kfw-options",
    "definitionFormat": "gtp-options"
  }
}
```

- `gtp-options`：`version: 1` と `options` を持つ既存のKFW形式です。`externallyManaged` と現在値を表示へ反映します。
- `universal-forms`：成功応答の本文が、そのまま `FormDefinition` です。

`timeoutMilliseconds` は省略時10000、範囲は100〜120000です。
プロセスの起動完了後から、定義応答を受け取るまでの待ち時間を指定します。OS自体の起動処理の時間は含みません。
取得後は専用プロセスへ `quit` を送り、終了しない場合はその子プロセス群を終了させます。
対局中のプロセスを定義取得に流用しません。

## 起動前の確認と互換性

共有のエンジン起動経路は、プロセスを作る前にプロフィールを読み、形式を検証します。
定義の取得は、オプション編集を明示的に開いたときに行います。

- プロフィールがない既存エンジンは、従来どおり起動できます。エントリー登録のJSONプリセット読み込みも残します。
- プロフィールがあるのに不正な場合は、黙って従来方式へ戻らずエラーにします。
- 定義ファイルの欠落や不正な定義、タイムアウトは編集画面に表示し、エントリーの既存値を変更しません。
- 共通の起動前確認は、更新された `GameOasis.Shared` の起動ヘルパーを使用する経路で有効です。独立アプリへの反映には、そのアプリも共有ライブラリーを更新して配布します。

プロフィールは最大64KiB、定義ファイルは最大1MiBです。
起動して取得する場合の応答も、１行65536文字・全体1048576文字・4096行を上限とします。
フォーム定義は既存のUniversalFormsの上限に従い、プリセット編集画面は管理用２項目を含め256項目まで扱います。

## エントリー登録での編集

プロフィールを持つエンジンを選んだエントリーでは、`LEAGUE OPTIONS` / `REMOTE OPTIONS` がフォーム編集を開きます。
チェック、数値、選択肢などをエンジンの定義に従って編集し、プリセット番号と名前を指定します。
読み取り専用項目は変更できず、定義のない項目は追加しません。

- `APPLY`：編集中のエントリーへ設定を反映します。エントリー自体の保存操作で永続化します。
- `IMPORT JSON`：既存の番号付きJSONをフォームへ取り込みます。
- `SAVE JSON`：番号と一致する名前のJSONへ書き出します。エントリーの保存とは独立した操作です。
- `CANCEL`：フォームの変更を破棄します。

定義の取得中もキャンセルできます。
JSONの外部変更を自動監視する方式ではなく、取り込み時点の値を保持します。
画面はUniversalFormsで構成し、USIやGTPの解釈は定義取得処理に分離します。
