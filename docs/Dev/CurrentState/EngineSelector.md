# 共通のエンジン選択画面

`GameOasis.Shared/EngineSelector` はエンジン選択のデータ契約と状態、`GameOasis.Shared.Gui/EngineSelector` は MonoGame の共通画面・入力判定を提供します。囲碁・将棋のドメイン、GTP・USI・CGOS・CSA、ホスト GUI に依存しません。

## ホストからの利用

ホストは既存の登録データを `EngineSelectorEntry` に変換します。ID・表示名・互換性メッセージ・選択可否、UniversalForms の定義と値を渡します。ゲーム固有項目を共通画面内で分岐する必要はありません。

```csharp
var properties = EngineSelectorForms.Properties([
    new FormField("hash", "HASH", "integer", Minimum: 1, Maximum: 65536),
    new FormField("ponder", "PONDER", "boolean")
]);
var session = new EngineSelectorSession();
session.Synchronize(entries, selectedIndex: -1, page: 0);
var controller = new EngineSelectorController(session);
controller.Accepted += engine => AssignEngineById(engine.Id);
controller.Closed += ReturnToLobby;
controller.CommandRequested += command => OpenHostEditorOrConfirm(command);
// ホストの Begin/End の内側で Draw。座標はいずれも 1920×1080 の仮想座標。
EngineSelectorScreen.Draw(drawing, session, virtualMouse);
controller.Click(virtualMouse);
```

この例の `entries` の各項目に `properties` と対応する値を指定します。登録の基本４項目の定義 JSON は `GameOasis.Shared/EngineSelector/Forms/engine-registration.json` にあり、EmbeddedResource から読み込みます。

`EngineSelectorSession` は一覧６件・プロパティ６項目のページ切替、選択、読み込み中の操作禁止を管理します。互換性がない行を調べる場合は `InspectUnavailable` を有効にします。調べることと USE による確定は別で、確定には `CanSelect` が必要です。管理モードでは USE を表示しません。`Synchronize` は同じ ID のプロパティページを保持し、一覧縮小時はページを範囲内へ戻します。

ADD / EDIT / DUPLICATE / DELETE / ORDER / MATCH SETTINGS はホストへ通知します。既存の保存・削除確認・並べ替え・ゲーム固有検証をここに接続してください。画面ライブラリー自身は保存、プロセス起動、互換性確認、通信を実行しません。

## プロパティと登録編集

プロパティのラベル・並び・型・伏字表示は UniversalForms の定義で決まります。囲碁ホストは APP の互換性表示を追加します。将棋ホストは別の項目定義を渡せます。secret は共通の `FormFields.Display` で伏字になります。

登録編集には `EngineSelectorScreen.DrawEditor` と `HitEditorField` を使います。同じ定義・配置から描画と入力判定を行い、６項目を超えるフォームは `page` を指定してホストで切り替えます。編集中の不完全な値は `FormDraft` に保持し、保存前に `Validate` で検証します。テキスト・IME、選択肢編集、ファイル選択、保存・破棄はホストが処理します。action の実行はホストが `FormSession.Invoke` などで明示的に処理します。

## 既存アプリへの組み込み

ゲームオアシスの既存エンジン選択経路は `GoAppSession.GetEngineSelector` をアダプターとして共通画面へ接続しています。CGOS の選択、共通のエンジン登録管理、将棋エントリーへの USI エンジン割り当てで同じ画面を使います。既存 ID・保存形式・保存先と、囲碁の参加設定・オプション編集は引き続きホストが所有します。パスの説明ポップアップも既存ホストの追加描画です。

隣接リポジトリの独立した `OasisShogi` 盤アプリには、この変更では参照を追加していません。別の MonoGame ホストから使う場合も、上記２プロジェクトを参照し同じデータ契約に接続できます。

## 検査

```powershell
dotnet run --project GameOasis.Tests.Gui.Portability -- --engine-selector
dotnet run --project GameOasis.Tests.Gui.Portability -- --engine-registration
dotnet run --project GameOasis.Tests.Gui.Portability -- --common-forms
```

EngineSelectorChecks は異なる囲碁・将棋フォーム、ページ切替、選択不可、管理モード、読み込み中の操作制限、ホストへの通知、フォーム検証と既存エントリー経路を検査します。GPU による描画と OS のダイアログはこの検査の対象外です。

## CSA コネクターの接続画面

CSA 接続画面の SELECT ENGINE... は同じ EngineSelectorScreen / EngineSelectorController を開きます。CsaEngineSelector が登録済みエントリーを共通一覧へ投影し、エンジンの登録情報とエントリー名を UniversalForms のプロパティとして渡します。同じエンジンを使う複数エントリーも別の候補として表示し、選んだエントリーの USI オプションとログイン情報の対応を保持します。

一覧の参照だけでは選択を変更せず、USE で確定し、CANCEL / Escape で戻ります。JSON から取り込んだエンジンも独立した選択肢として残します。実行ファイルがない候補は確認のみで USE できません。接続・対局中は選択画面を開きません。選択操作ではプロセス起動や USI 通信を行わず、既存の対局開始経路へ選択IDだけを返します。

検証は ConnectorModuleChecks に追加し、取り込みのみの接続先、参照時の非確定、エントリーのオプション維持、不明・欠落EXE、認証情報を表示しないこと、接続中の選択禁止を確認しています。

CSA の実装・テストの所在は OasisShogi リポジトリーへ移動しました。ゲームオアシスは外部 GUI の共通契約だけを持ちます。詳細は [外部コネクター GUI の境界](ConnectorGuiModules.md) を参照してください。
