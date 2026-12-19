# エンジンオプションの設定ファイル

## エントリー用の設定ファイル

配備先の `pod-rotation/01/` と、設定ファイルを保存する `engine-options/local-league/` および `engine-options/remote-match/` を、同じ思考エンジンのルートに置く。各設定ファイルには `001.json` のような通し番号を付ける。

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

値はエンジンに渡す文字列で保存する。エントリー編集の `LEAGUE OPTIONS` または `REMOTE OPTIONS` からファイルを選ぶと、番号、名前、値をエントリーに保存する。保存したリーグ予約は、その時点の値と設定名を保持する。内容を変えて比較するときは新しい番号を付ける。

Go Apps のアプリIDや GTP 拡張については [OasisGo の仕様書](https://github.com/muzudho/OasisGo/blob/master/docs/Dev/CurrentState/AppIdsAndEngineOptions.md) を参照してください。
