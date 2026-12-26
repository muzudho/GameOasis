# エンジンオプションの設定ファイル

## エントリー用の設定ファイル

１エントリーに１組の設定を保存し、ローカルリーグとリモート対局で共用する。使い分けるときは［エントリー登録］の［DUPLICATE］で複製し、名前と設定を変える。実行ファイルは同じものを使える。

旧形式の設定は、未指定の側には従来の上書き値を使って、実際に渡す値を比較する。同じ場合は１件にまとめる。異なる場合は、元の ID と接続用アカウントを保つ (Remote) と、新しい ID の (League) に分ける。旧リーグ設定を読み込む際は (League) を選ぶ。新しく保存したリーグ設定は選択した ID をそのまま使う。

思考エンジンのルートに実行ファイルの配備先と設定ファイル用の `engine-options/` を置く。以前の `local-league/` や `remote-match/` などのサブフォルダーからも読み込める。各設定ファイルには `001.json` のような通し番号を付ける。

```json
{
  "schemaVersion": 1,
  "name": "即勝ちと受け",
  "options": {
    "ImmediateWin": "True",
    "ImmediateDefense": "True"
  }
}
```

値はエンジンに渡す文字列で保存する。エントリー編集の `ENGINE OPTIONS` からファイルを選ぶと、番号、名前、値をエントリーに保存する。保存したリーグ予約は、その時点の値と設定名を保持する。内容を変えて比較するときは新しい番号を付ける。

Go Apps のアプリIDや GTP 拡張については [OasisGo の仕様書](https://github.com/muzudho/OasisGo/blob/master/docs/Dev/CurrentState/AppIdsAndEngineOptions.md) を参照してください。
