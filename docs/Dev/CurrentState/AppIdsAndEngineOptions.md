# Go AppsのアプリIDとエンジンオプション適用範囲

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

## 目的

Go Appsで共通利用するアプリIDと、エンジンオプションが影響する用途の表し方を定める。

`Go Play`もGo Appsの集合に含まれる一つのアプリとして扱う。ポン抜きゲームは、Go Appsの仕組みを実装する人が参照できる代表的なサンプルとして育てる。

## アプリID

アプリIDは、特定のエンジンや作者ではなく、相互運用するアプリの種類を表す。

- 小文字のkebab-caseを使用する。
- エンジン名や作者名を接頭辞として付けない。
- バージョン番号をアプリIDへ含めない。
- 同じアプリIDを使用する実装は、普及している共通プロトコルとの互換性を守る。
- 既存仕様と互換性のない派生アプリは、別のアプリIDを使用する。

代表的なアプリIDは次のとおりとする。

```text
play
ponnuki
```

例えば、ポン抜きのアプリIDは`ponnuki`とする。`kfw-ponnuki`のようにエンジンまたはプロトコル由来の接頭辞は付けない。`kfw-`はGTP拡張コマンドの名前空間であり、アプリIDの名前空間ではない。

アプリIDが衝突した場合は中央管理によって所有者を決めず、互換性、普及度、実装数、文書の明確さなどによって、広く利用される仕様を事実上の標準とする。この方針により、同じIDを使用する実装同士に標準化と相互運用のための調整が働くことを期待する。

## エンジンの役割

一つのアプリでも、エンジンには異なる役割がある。少なくとも次の役割を区別する。

```text
player
provider
```

- `player`は、盤面を受け取って着手を生成する対局者である。
- `provider`は、初期局面の生成、着手の監視、アプリ固有の終局判定などを提供する。

したがって、エンジンオプションの適用対象はアプリIDだけでなく、アプリIDと役割の組で識別する。

## 用途に関係するエンジンオプションの問い合わせ

GUIが指定用途に関係するエンジンオプションを調べられるよう、次のKFW拡張GTPコマンドを使用する。

```text
kfw-describe-options <app-id> <role>
```

問い合わせ例を示す。

```text
kfw-describe-options play player
kfw-describe-options ponnuki player
kfw-describe-options ponnuki provider
```

成功応答の本文には、そのアプリと役割に関係する型付きオプションスキーマをJSONで返す。

```text
> kfw-describe-options ponnuki provider

= {"version":1,"app":"ponnuki","role":"provider","options":[]}
```

各コマンドの責務は次のように分ける。

- `kfw-describe-options`は、指定されたアプリと役割に関係する定義を返す。
- `kfw-get-options`は、指定用途の現在値を型付きJSONで返す。
- `kfw-patch-options`は、指定項目だけを原子的な差分パッチとして反映する。
- `kfw-invoke-option`は、副作用を持つ`action`をパッチと独立して実行する。

`kfw-patch-options`は全項目の検証に成功した場合だけ全項目を反映し、一項目でも失敗した場合は何も変更せずJSONエラーを返す。

## オプション値の共有

オプション値は、基本的にエンジンプロファイル単位で保持する。同じoption IDが複数のアプリまたは役割に現れた場合、それらは一つの値を共有する。

用途ごとに異なる値が必要な場合は、用途を区別できる別のoption IDを定義する。新しい各コマンドはアプリIDと役割を受け取るが、同じoption IDは基本的に一つのエンジン設定値を共有する。

## 後方互換性

GUIは最初に`known_command kfw-describe-options`で対応状況を確認する。

非対応のエンジンについては、従来の`kfw-options`、`kfw-get-option`、`kfw-set-option`へフォールバックする。これにより、新しいJSONプロトコルへ対応していない既存エンジンも引き続き利用できる。

アプリのプロトコルに互換性のない変更が必要になった場合は、アプリIDへバージョンを埋め込まず、アプリの対応バージョンを問い合わせる別の仕組みで扱う。
