# ClbEquipmentManagement

Qiita の連載「組み込み機器と業務画面の境界・連携・現場運用」で使う共通サンプルです。
架空の設備管理アプリを、記事ごとに少しずつ育てていきます。

> 筆者は株式会社Codeerの社員で、Codeer.LowCode.Blazor（CLB）の開発元に所属しています。

## このサンプルについて

- 設備・機種・計測値などのデータは、すべて架空のものです。実在の機器や現場とは関係ありません。
- PLC・MQTT・シリアル通信・C++ との連携は、CLB の標準機能ではありません。CLB とは別に作るアダプターとして実装します。
- CLB は管理画面と業務データを担当します。リアルタイム制御には使いません。安全に関わる判断は機器側に残します。
- 学習・評価用のサンプルです。そのまま本番で使うことは想定していません。

## 対象の版

| 項目 | 版 |
| --- | --- |
| Codeer.LowCode.Blazor | 1.3.70（[CLB Starter](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Starter) のコミット 4314eff を元にしている） |
| .NET SDK | 10.0（`global.json` で 10.0 系に固定） |
| DB | SQLite |
| 開発環境 | VS Code（C# Dev Kit） |
| OS | （確認して記入） |

確認日：（最初のコミット時に記入）

## ライセンス

- このフォルダのコードは、リポジトリの [LICENSE](../LICENSE)（MIT）に従います。
- CLB 本体は商用製品で、MIT ではありません。評価目的であれば30日間の無料試用で動かせます。商用で使うにはライセンスが必要です。条件は [CLB製品ページ](https://www.codeer.co.jp/LowCode) で確認してください。

## フォルダ構成

```
ClbEquipmentManagement/
├─ global.json                        .NET 10 に固定
├─ CLAUDE.md、AGENTS.md               AI エージェント向けの説明（CLB Starter から）
├─ AIForDeveloper/                    AI エージェント向けの資料（CLB Starter から）
├─ .claude/                           Claude Code の共通の設定（CLB Starter から）
├─ .vscode/                           VS Code の起動・ビルドの設定
├─ Source/
│  ├─ LowCodeApp.sln
│  ├─ LowCodeApp.Server/              サーバー
│  ├─ LowCodeApp.Client/              ブラウザで動く画面（Blazor WebAssembly）
│  ├─ LowCodeApp.Client.Shared/       Server・Client・Designer で共有する部品
│  ├─ LowCodeApp.Designer/            デザイナ（Windows のアプリ）
│  └─ LowCodeApp.LicenseRegisterCli/  ライセンスを登録するコマンド
├─ DesignProjects/EquipmentManagement/
│  ├─ design/                         デザイン本体（画面とモジュールの定義）
│  ├─ designer.settings.Development.example.json   デザイナの設定の見本
│  └─ Project.md、CLAUDE.md、AGENTS.md            デザインを AI エージェントで作るときの説明
├─ Simulator/
│  └─ EquipmentSimulator/             機器シミュレーター（コンソールアプリ。NAK-06 から）
└─ Database/                          テーブル定義と架空データの SQL
                                      （000_base.sql、001_tables.sql、002_seed.sql、003_measurements.sql、004_received_at.sql、
                                       005_measurement_status.sql、006_conversion_rules.sql、007_offline_threshold.sql、equipment_list.sql）
```

これから足すもの：`Adapters/`（MQTT・シリアル・C++ のアダプター。NAK-07 以降）。記事の進み具合に合わせて追加します。

## 動かし方

デザイナが Windows のアプリなので、Windows で動かします。

### 必要なもの

- Windows（確認は Windows 11）
- .NET 10 SDK（10.0.100 以降の 10.0 系。`global.json` で 10.0 系に固定しています）
- Git
- エディタは VS Code（C# Dev Kit）で確認しています。Visual Studio を使う場合は、Visual Studio 2026（18.0）以降が必要です。このサンプルは `net10.0` を対象にしているので、Visual Studio 2022 では開けません（.NET SDK 10.0.404 の環境では「指定された SDK 'Microsoft.NET.Sdk' は見つかりませんでした」と出ました）
- インターネット接続（最初のビルドで NuGet のパッケージを取得します）
- CLB のライセンスは必要ありません。30日間の無料試用で動きます（画面の右上に「試用版（実運用不可）」と出ます）。試用は最初のビルドで始まります。評価目的に限ります。

### 手順

PowerShell で、同じ画面のまま上から順に実行します（手順5で作る変数を、手順6でも使います）。

1. クローンして、このフォルダに移る。

   ```powershell
   git clone https://github.com/Codeer-Software/Codeer.Blog.Samples.git
   cd Codeer.Blog.Samples\ClbEquipmentManagement
   ```

2. DB とデザインの保存先を作る。

   ```powershell
   New-Item -ItemType Directory -Force C:\ClbEquipmentManagement.Local\Data, C:\ClbEquipmentManagement.Local\Designs, C:\ClbEquipmentManagement.Local\Storages, C:\ClbEquipmentManagement.Local\Font | Out-Null
   ```

3. デザイナの設定ファイルを、見本からコピーする。

   ```powershell
   Copy-Item DesignProjects\EquipmentManagement\designer.settings.Development.example.json DesignProjects\EquipmentManagement\design\designer.settings.Development.json
   ```

4. ビルドする。CLB の試用は、ここで始まります（デザイナのコマンドは、試用が始まっていないと動きません）。

   ```powershell
   dotnet build Source\LowCodeApp.sln
   ```

5. DB を作る（ログイン用のテーブル、設備台帳のテーブル、架空データ、計測値のテーブル、計測値の受信時刻の列、計測値の状態の列、変換ルールのテーブル、計測値の生値と変換ルールの列、設備の「未接続とみなす秒数」の列と、まだつないでいない設備 EQ-0006）。`C:\ClbEquipmentManagement.Local\Data\main.db` ができます。

   ```powershell
   $designer = (Resolve-Path "Source\LowCodeApp.Designer\bin\Debug\net10.0-windows\LowCodeApp.Designer.exe").Path
   $design   = (Resolve-Path "DesignProjects\EquipmentManagement\design").Path
   foreach ($f in "000_base", "001_tables", "002_seed", "003_measurements", "004_received_at", "005_measurement_status", "006_conversion_rules", "007_offline_threshold") {
     $p = Start-Process -FilePath $designer -Wait -PassThru -ArgumentList @(
       "sql", $design, "--datasource", "Main",
       "--file", (Resolve-Path "Database\$f.sql").Path,
       "--out", "$env:TEMP\clb_$f.json")
     "$f : 終了コード $($p.ExitCode)"
   }
   ```

   8つとも終了コードが 0 なら成功です。0 でないときは、`$env:TEMP\clb_<ファイル名>.json` にエラーの内容が書かれています。
   テーブルがすでにあると失敗するので、最初からやり直すときは `C:\ClbEquipmentManagement.Local\Data\main.db` を消してから流します。

6. デザインをデプロイする（`C:\ClbEquipmentManagement.Local\Designs\App.zip` ができます）。

   ```powershell
   $p = Start-Process -FilePath $designer -Wait -PassThru -ArgumentList @("deploy", $design, "--out", "$env:TEMP\clb_deploy.json")
   "deploy : 終了コード $($p.ExitCode)"
   Get-Content "$env:TEMP\clb_deploy.json"
   ```

   `"success": true` なら成功です。

7. サーバーを起動して、ブラウザで開く。

   ```powershell
   dotnet run --project Source\LowCodeApp.Server --launch-profile https
   ```

   `https://localhost:7137` を開き、`admin` / `admin` でログインします。このユーザーは手元で試すためのものです。ほかの人がアクセスできる場所で動かすときは、必ずパスワードを変えてください。
   証明書の警告が出る場合は、`dotnet dev-certs https --trust` を実行して、開発用の証明書を信頼してください（Windows の確認ダイアログが出ます）。
   サーバーは、起動したターミナルで Ctrl+C を押すと止まります。

### VS Code で動かす（初めての方向け）

VS Code でコードを書いたことはあっても、アプリを動かしたことはない、という方向けの手順です。

1. **準備する。** VS Code と、拡張機能「C# Dev Kit」を入れます。このフォルダを開くと、入れることを勧める通知が右下に出ます（`.vscode/extensions.json` で勧めています）。
2. **フォルダを開く。** 「ファイル」→「フォルダーを開く」で、`ClbEquipmentManagement` フォルダを開きます。リポジトリ全体（`Codeer.Blog.Samples`）ではなく、このフォルダを開いてください。サーバーやデザイナを起動する設定（`.vscode/launch.json`）が、このフォルダにあるためです。
3. **準備のコマンドを流す。** 「表示」→「ターミナル」でターミナルを開き、上の「手順」の2〜6を実行します。
4. **サーバーを起動する。** 左の「実行とデバッグ」（下の画像の1）を開き、上のドロップダウンから「Server」を選んで（2）、隣の実行ボタン（▷、3）を押します。ビルドのあとサーバーが起動し、ブラウザが開きます。`admin` / `admin` でログインします。
   ワークスペース（`.code-workspace`）から開いた場合は、画像のように「Server (フォルダ名)」と表示されます。

   ![実行とデバッグで「Server」を選ぶ](docs/images/vscode_01_実行とデバッグ.png)

5. **サーバーを止める。** 実行中に画面の上に出る小さなツールバーの、停止ボタン（■、下の画像の1）を押します。

   ![実行中に出るツールバー](docs/images/vscode_02_実行中のツールバー.png)

6. **デザイナを起動する。** 同じドロップダウンで「Designer」を選び、実行ボタン（▷）を押します。設備台帳のデザインを開いた状態で、デザイナが起動します。
   見るだけのときは、変更や保存をせずに閉じてください。デザイナで保存すると、デザインのファイルが書き換わります。

記事を書いた時点のコードは、タグ（例：`NAK-04`）で見られます。

DB とファイルの保存先は、`C:\ClbEquipmentManagement.Local\` 以下を使います。
CLB Starter の初期設定（`C:\Codeer.LowCode.Blazor.Local\`）とは分けています。

### 計測値を送る（NAK-06）

機器シミュレーターが、架空の設備4台の計測値を、サーバーの受信API（`/api/device/measurements`）に HTTPS で送ります。受け取った計測値は、画面の「計測値」に出ます。
上の「手順」の1〜7が終わり、サーバーが動いている状態から始めます。

1. **機器用のユーザーを作る。** ブラウザで `admin` でログインし、左の「AppUser」→「新規作成」で、次のユーザーを作ります。

   | 項目 | 値 |
   | --- | --- |
   | ユーザー識別名 | `device-gateway` |
   | 表示名 | `機器用（受信API）` |
   | パスワード | 長いランダムな文字列（下の確認の欄にも同じものを入れる） |

   入れたら「Submit」を押して保存します。ユーザー識別名は、`appsettings.json` の `ServiceAccounts` に書いた名前（`device-gateway`）と同じにします。
   受信API は、このユーザーの権限で計測値を保存します。計測値を書けるのは、このユーザーだけです（計測値モジュールの「ユーザー権限（編集）」で決めています）。
   このユーザーで画面にログインすることはないので、パスワードを控えておく必要はありません。パスワードは、たとえば次のコマンドで作れます。

   ```powershell
   [Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
   ```

2. **キーを2つ作る。** 受信API は、`X-Api-Key` ヘッダーのキーで送り手を見分けます。キーの名前と、送ってよい管理番号は `Source\LowCodeApp.Server\appsettings.json` の `DeviceApi:Keys` にあります（`sim-all` はすべての設備、`sim-pump` は EQ-0003 だけ）。キーの値は、.NET のユーザーシークレットに入れます。別のターミナルで、このフォルダから実行します。

   ```powershell
   function New-DeviceKey { [Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32)).TrimEnd('=').Replace('+','-').Replace('/','_') }
   dotnet user-secrets set "DeviceApi:Secrets:sim-all"  (New-DeviceKey) --project Source\LowCodeApp.Server
   dotnet user-secrets set "DeviceApi:Secrets:sim-pump" (New-DeviceKey) --project Source\LowCodeApp.Server
   dotnet user-secrets list --project Source\LowCodeApp.Server | ForEach-Object { ($_ -split ' = ')[0] }
   ```

   `set` は「Successfully saved DeviceApi:Secrets:sim-all to the secret store.」のように出します（キーの値は出ません）。最後の行で、`DeviceApi:Secrets:sim-pump` と `DeviceApi:Secrets:sim-all` の2つが出れば成功です。`dotnet user-secrets list` はそのままだとキーの値も出すので、名前だけを出すようにしています。
   キーの値は、ファイルやチャットに貼らないでください。キーを入れたら、サーバーを起動し直します（Ctrl+C で止めて、手順7のコマンドをもう一度実行します）。

3. **シミュレーターを動かす。** キーを環境変数 `CLB_DEVICE_API_KEY` に入れて動かし、終わったら環境変数を消します。

   ```powershell
   $env:CLB_DEVICE_API_KEY = (((dotnet user-secrets list --project Source\LowCodeApp.Server) | Select-String '^DeviceApi:Secrets:sim-all = ').Line -split ' = ', 2)[1]
   dotnet run --project Simulator\EquipmentSimulator -- --count 5
   Remove-Item Env:CLB_DEVICE_API_KEY
   ```

   4台に1件ずつを5回、合わせて20件を送ります。20行とも `201 Created` と出て、最後に「計測 20 件（正常 20、欠測 0、センサー異常 0）：送った 20 件、断られた 0 件、送れずに捨てた 0 件」と出れば成功です。ブラウザの「計測値」に20行が出ます。計測時刻は、シミュレーターが出した時刻と同じ（日本時間）で出ます。DB には UTC で入っています。
   引数は `--url`（送り先。既定は `https://localhost:7137`）、`--count`（何回送るか。既定は 5）、`--interval`（間の秒数。既定は 1）、`--seed`（乱数の種。既定は 42）です。
   通信断（後送り）と時計のずれを起こす引数（`--outage`・`--skew`）は、下の「受信時刻と遅れを見る（NAK-11）」で使います。欠測・センサー異常・0・跳ねた値を混ぜる引数（`--missing`・`--fault`・`--zero`・`--spike`）は、下の「ゼロ・欠測・センサー異常を分けて保存する（NAK-12）」で、生値で送る引数（`--raw`）は、下の「生値を変換ルールで業務の値に直す（NAK-13）」で、1台だけ止める引数（`--stop`）は、下の「設備一覧で通信の状態を見る（NAK-16）」で使います。

送り先は https でなければなりません。シミュレーターは、`--url` が http だと送らずに止まります（`--url が https ではありません` と出て、終了コード 2）。受信API も、http で届いた要求は https に転送せず、400（「HTTPS で送ってください」）で断ります。

ここで作るキーは、手元で試すためのものです。本番では、別のキーを作って使ってください。使い回さないでください。

試し終わったら、キーを消してください。ユーザーシークレットはこのフォルダの外（`%APPDATA%\Microsoft\UserSecrets\`）にあるので、このフォルダを消しても残ります。このフォルダで次のコマンドを実行すると、このサンプルのサーバーのユーザーシークレットがすべて消えます。

```powershell
dotnet user-secrets clear --project Source\LowCodeApp.Server
```

### 受信時刻と遅れを見る（NAK-11）

計測値には、計測時刻と受信時刻の2つの時刻があります。計測時刻は機器の時計で、機器が送ってきます。受信時刻はサーバーの時計で、受信API が受け取ったときに付けます（機器からは受け取りません）。どちらも DB には UTC で入っています。
上の「計測値を送る（NAK-06）」の1〜2が終わり、サーバーが動いている状態から始めます。

NAK-06 の手順で作った DB をそのまま使う場合は、`Database\004_received_at.sql` を手順5と同じ形で流し（配列を `"004_received_at"` だけにする）、手順6のデプロイをやり直してから、サーバーを起動し直してください。NAK-06 までに入れた計測値は、受信時刻が空のままになります。

1. **通信断を起こして送る。** キーの入れ方と消し方は、「計測値を送る（NAK-06）」の3と同じです。

   ```powershell
   dotnet run --project Simulator\EquipmentSimulator -- --count 12 --interval 5 --outage 4:4
   ```

   4周目から4周の間（4〜7周目）は、計測は続けますが送りません（「[4 周目] 通信断（模擬）：送らずに持ち越し 4 件」のように出ます）。持ち越した16件は、8周目にまとめて送られます。
   1分ほどかかります。最後に「計測 48 件（正常 48、欠測 0、センサー異常 0）：送った 48 件、断られた 0 件、送れずに捨てた 0 件」と出れば成功です。

2. **機器の時計をずらして送る。**

   ```powershell
   dotnet run --project Simulator\EquipmentSimulator -- --count 12 --interval 5 --skew EQ-0002:-20 --skew EQ-0004:300
   ```

   EQ-0002 の時計を 20 秒遅らせ、EQ-0004 の時計を 300 秒進めます。EQ-0004 の計測時刻は、受信時刻より後（未来）になりますが、そのまま保存されます。
   1分ほどかかります。最後に「計測 48 件（正常 48、欠測 0、センサー異常 0）：送った 48 件、断られた 0 件、送れずに捨てた 0 件」と出れば成功です。

   | 引数 | 意味 |
   | --- | --- |
   | `--outage 開始:周数` | 開始の周から、その周数の間、送信だけを止める（周は 1 から数える）。持ち越した値は、送れるようになったときに古い順に送る |
   | `--skew 管理番号:秒` | その設備の時計を、秒数だけずらす（マイナスは遅れ）。何回でも指定できる |

   サーバーを止めている間も、シミュレーターは送れなかった値を持ち越し、サーバーが戻ったあとに送ります。最後の周のあとに残った値は、送らずに捨てます。

3. **画面で見る。**

   | 画面 | 見えるもの |
   | --- | --- |
   | 計測値 | 計測時刻と受信時刻。並びは計測時刻の新しい順 |
   | 受信の遅れ | 受信時刻から計測時刻を引いた秒数（遅れ（秒））。受信時刻がある行だけ |
   | 設備（詳細） | その設備の新しい 60 件の、計測値のグラフと受信の遅れのグラフ。左が古く、右が新しい。受信時刻がある行だけ |

   「受信の遅れ」の秒数は、QueryField の SQL（`DesignProjects\EquipmentManagement\design\Modules\MeasurementDelay.Query.sql`）で計算しています。SQLite 向けの SQL です。ほかの DB では、日時の差の書き方が違います。
   グラフの横軸の時刻は、スクリプト（`Equipment.mod.cs`）で、ブラウザの時刻帯の時刻に直して表示しています。
   一覧を設備で絞り込むときは、検索欄の「設備」の虫めがねのボタンを押し、出てきた一覧から設備を選んで OK を押します。

計測時刻は秒で切り捨てて送るので、すぐ届いた値でも、遅れは 0〜1 秒ほどになります。グラフの縦軸の範囲は、表示している値に合わせて自動で決まります。遅れが小さい値ばかりのときは縦軸が縮むので、目盛りを確かめてください。

### ゼロ・欠測・センサー異常を分けて保存する（NAK-12）

計測値には、値のほかに「状態」があります。状態は機器が報告します。値が取れなかったことやセンサーの故障を、0 や -999 のような数値では表しません。

| 状態（画面 / 値） | 値の列 | 意味 |
| --- | --- | --- |
| 正常 / `ok` | 数値（0 を含む） | 機器が値を取れた。0 も正常な値（流量 0 ＝ポンプ停止など） |
| 欠測 / `missing` | 空 | 機器とは通信できたが、値を取れなかった |
| センサー異常 / `sensor_error` | 空 | 機器がセンサーの故障を見つけた |

値の範囲（高すぎる・低すぎる）は判定しません。機器が「正常」と送った値は、850℃ のような値でもそのまま保存します。
上の「計測値を送る（NAK-06）」の1〜2が終わり、サーバーが動いている状態から始めます。

NAK-11 までの手順で作った DB をそのまま使う場合は、サーバーを止めてから、`C:\ClbEquipmentManagement.Local\Data\main.db` を別の名前でコピーしておき、`Database\005_measurement_status.sql` を手順5と同じ形で流してください（配列を `"005_measurement_status"` だけにする）。SQLite では、すでにある列の NOT NULL を外せないので、この SQL は計測値のテーブルを作り直します。今までの計測値は、すべて「正常」として残ります。そのあと、手順6のデプロイをやり直してから、サーバーを起動し直してください。

1. **4つを混ぜて送る。** キーの入れ方と消し方は、「計測値を送る（NAK-06）」の3と同じです。

   ```powershell
   dotnet run --project Simulator\EquipmentSimulator -- --count 10 --interval 1 --missing EQ-0001:4-6 --fault EQ-0002:5-8 --zero EQ-0003:4-6 --spike EQ-0004:6:850
   ```

   EQ-0001 は4〜6周目が欠測、EQ-0002 は5〜8周目がセンサー異常、EQ-0003 は4〜6周目の値が 0.0、EQ-0004 は6周目の値が 850 になります。欠測とセンサー異常の行は、値に `-` と出ます。
   最後に「計測 40 件（正常 33、欠測 3、センサー異常 4）：送った 40 件、断られた 0 件、送れずに捨てた 0 件」と出れば成功です。

   | 引数 | 意味 |
   | --- | --- |
   | `--missing 管理番号:周` | その周は欠測にする（値を送らない） |
   | `--fault 管理番号:周` | その周はセンサー異常にする（値を送らない） |
   | `--zero 管理番号:周` | その周の値を 0.0 にする（状態は正常） |
   | `--spike 管理番号:周:値` | その周だけ、決めた値を正常として送る |

   周は `4`（1つの周）か `4-6`（4〜6周目）で書きます。どれも何回でも指定できます。同じ設備の同じ周に、2つ以上は指定できません。
   乱数は、指定のない周と同じように引いてから置き換えるので、`--seed` が同じなら、指定した周以外の値は変わりません。

2. **画面で見る。**

   | 画面 | 見えるもの |
   | --- | --- |
   | 計測値 | 状態の列。欠測・センサー異常の行は、値が空欄。検索欄の「状態」でチェックボックスを複数選んで「検索」を押すと、選んだどれかの状態の行が出る |
   | 受信の遅れ | 状態の列。欠測・センサー異常の行も、届いた時刻があるので遅れが出る |
   | 設備（詳細） | 「計測値の集計」に、その設備の全件の、状態ごとの件数と、正常の値の平均・最小・最大。計測値のグラフは正常の行だけ、受信の遅れのグラフは全部の行 |

   NAK-06・NAK-11 の手順で送った計測値も、集計とグラフに入ります。そのため、件数や平均は記事の画面と違います（この README の順に行った場合、EQ-0001 は全 39 件：正常 36 件・欠測 3 件）。
   集計は、設備の詳細のスクリプト（`Equipment.mod.cs`）で、ModuleAggregator を使って DB 側で行っています。平均・最小・最大は、値が空の行を数えません（DB の集計関数の決まりによる）。
   計測値のグラフに正常の行だけを渡しているのは、値が空の行を渡すと、グラフでは 0 の高さに描かれ、本当の 0 と見分けられないためです。そのかわり、欠測の時刻は横軸から抜け、前後の点が線でつながります。

受信API は、`status` がない JSON を 400 で断ります。NAK-11 までのシミュレーターや機器の送り方では送れません。受け取る JSON の決まりは次のとおりです。

| 送ってきたもの | 結果 |
| --- | --- |
| `status` が `ok`、`value` あり（0 を含む） | 201 |
| `status` が `missing` か `sensor_error`、`value` なし（省く、または `null`） | 201。値は空で保存 |
| `status` が `ok`、`value` なし | 400 |
| `status` が `missing` か `sensor_error`、`value` あり | 400 |
| `status` が上の3つ以外（大文字の `OK` を含む）、または `status` がない | 400 |

DB にも同じ決まりの CHECK 制約があります（`Database\005_measurement_status.sql`）。

### 生値を変換ルールで業務の値に直す（NAK-13）

機器の中には、値を整数の**生値**で送るものがあります（例：25.3℃ を `253` と送る）。受信API には、生値を受け取る入口（`/api/device/raw-measurements`）があります。受け取った生値は、受信API が**変換ルール**で業務の値に直してから保存します。画面では値を直しません。

- 式は1つだけです：**業務の値 = 生値 × 倍率 + オフセット**。オフセットは業務の単位で書き、倍率を掛けたあとに足します。取扱説明書の「(生値 − 4000) ÷ 100」のような書き方とは順番が違うので、読み替えて登録します。
- 業務の単位は**項目で決まります**（温度は ℃、流量は L/min）。生値の入口は、機器から単位を受け取りません。
- 変換ルールは、**機種と項目**ごとに持ちます。受信API は、設備の機種と項目の**有効な**ルールを使います。有効なルールがないときは、400 で断ります。
- 計測値には、直した値・単位のほかに、**生値**と**使った変換ルール**を残します。ルールを間違えたときに、影響した行を探して、生値から計算し直せるようにするためです（下の4）。業務の値で届いた行（`/api/device/measurements`）は、生値と変換ルールが空です。

`Database\006_conversion_rules.sql` で入る変換ルール（架空の決まり）：

| 名前 | 機種 | 項目 | 生値の単位 | 倍率 | オフセット | 確認用の生値 → 値 |
| --- | --- | --- | --- | --- | --- | --- |
| TC100 温度 | EX-TC100 | 温度 | 0.1℃（符号付き） | 0.1 | 0 | 253 → 25.3 |
| TC200 温度 | EX-TC200 | 温度 | 0.01℃（-40℃ を 0 とする） | 0.01 | -40 | 16034 → 120.34 |
| PU050 流量 | EX-PU050 | 流量 | mL/min | 0.001 | 0 | 35012 → 35.012 |

上の「計測値を送る（NAK-06）」の1〜2が終わり、サーバーが動いている状態から始めます。

NAK-12 までの手順で作った DB をそのまま使う場合は、サーバーを止めてから、`C:\ClbEquipmentManagement.Local\Data\main.db` を別の名前でコピーしておき、`Database\006_conversion_rules.sql` を手順5と同じ形で流してください（配列を `"006_conversion_rules"` だけにする）。この SQL は、変換ルールのテーブルを作り、計測値のテーブルに生値と変換ルールの列を足します（テーブルは作り直しません）。今までの計測値は、生値と変換ルールが空のまま残ります。そのあと、手順6のデプロイをやり直してから、サーバーを起動し直してください。

1. **生値で送る。** キーの入れ方と消し方は、「計測値を送る（NAK-06）」の3と同じです。

   ```powershell
   dotnet run --project Simulator\EquipmentSimulator -- --raw --count 5
   ```

   `--raw` を付けると、シミュレーターは生値の入口に、生値で送ります。1行に、送った生値と、受信API が直して返した値が出ます（例：`252 → 25.2    ℃`、`16000 → 120.0   ℃`）。
   最後に「計測 20 件（正常 20、欠測 0、センサー異常 0）：送った 20 件、断られた 0 件、送れずに捨てた 0 件」と出れば成功です。
   機器の側の生値の決まり（EQ-0001・0002 は 0.1℃、EQ-0003 は mL/min、EQ-0004 は 0.01℃ で -40℃ を 0）は、シミュレーターの中に、サーバーの変換ルールとは別に書いてあります。`--seed` が同じなら、`--raw` を付けても付けなくても、保存される値（値の列）は同じになります。違うのは、生値と変換ルールの列だけです。
   `--missing`・`--fault`・`--zero`・`--spike` も一緒に使えます。`--spike` の値は、その設備の生値にしたとき整数になる値にしてください（例：EQ-0001 に `850.55` は 8505.5 になるので、送らずに終了コード 2 で止まります）。

2. **画面で見る。**

   | 画面 | 見えるもの |
   | --- | --- |
   | 計測値 | 生値の列。生値で送った行には生値が出て、業務の値で送った行は空欄。検索欄の「変換ルール」で、そのルールで直した行だけを探せる |
   | 計測値（詳細） | 生値と、使った変換ルールの名前 |
   | 変換ルール | ルールの一覧と詳細。有効なルールは、機種と項目の組み合わせで1つだけ |

   値の書式は「0.0##」です。0.01 や 0.001 の細かさの値（120.34、35.012 など）も、丸めずに出ます。
   NAK-06〜NAK-12 の手順で送った計測値も、一覧と集計に入ります。一覧は計測時刻の新しい順なので、README の順に続けて行うと、一番上に NAK-11 の2で時計を5分進めた EQ-0004 の行（生値は空）が並ぶことがあります。生値で送った行は、その下に出ます。検索欄の「変換ルール」でルールを選ぶと、そのルールで直した行だけを出せます。

3. **変換ルールを変えるときは、書き換えずに足す。** 変換ルールの書き込みは、`admin` だけができます（読み取りは制限していません。受信API が `device-gateway` のユーザーでルールを読むためです）。ルールは消さずに、「有効」を外して残します（一覧に削除のボタンはありません）。
   - 機種・項目・倍率・オフセット・確認用の生値・確認用の値は「更新無効」です。画面では打ち込めますが、保存のときにサーバーが止めます（「Scale このフィールドを書き換えることはできません」のように、フィールドの名前で出ます）。DB にも、計測値が使っているルールの機種・項目・倍率・オフセットを変えさせないトリガーがあります。
   - 変えるときは、今のルールの「有効」を外して保存してから、新しいルールを「有効」にして足します（有効なルールは1つだけなので、この順にします。順を逆にすると「同じ値のデータが既にあります。」と出て保存できません）。
   - 外してから足すまでの間に生値の入口に届いた計測値は、欠測・センサー異常の報告も含めて、有効なルールがないので 400 で断られます。シミュレーターは断られた計測値を送り直さないので、その間の計測値は残りません。付け替えは、機器から送られてこない間に行ってください（業務の値の入口は、ルールを使わないので影響を受けません）。
   - 確認用の生値と確認用の値には、取扱説明書の例を入れます。式に合わない組（倍率とオフセットの取り違えなど）は、DB の CHECK 制約で保存できません（画面には「SQLite Error 19: 'CHECK constraint failed: abs(example_raw * scale + …」と出ます）。ただし、取扱説明書を読み違えて、確認用の組まで読み違えたとおりに入れると、式には合うので止まりません。
   - 新規作成の画面の「有効」の初期値はオフです。オフのまま保存すると、無効のルールとして入ります。

4. **ルールを間違えたときは、生値から計算し直す。** 計測値は画面からは書き換えられない（書き込みは `device-gateway` だけ）ので、SQL で直します。
   1. 「計測値」の検索欄の「変換ルール」で、間違ったルールを選んで検索し、影響した行を確かめる。
   2. 間違ったルールの「有効」を外し、備考に理由を書いて保存する。正しいルール（今あるものか、新しく足したもの）を「有効」にする。
   3. 次の SQL の Id を、自分の環境の Id に書き換えて、このフォルダの外（例：`$env:TEMP\recompute.sql`）に UTF-8 で保存し、その下のコマンドで流す。ルールの Id は「変換ルール」の詳細の URL の最後の数字で確かめられます。サーバーは動いたままでかまいません。

   ```sql
   -- 間違ったルール（ここでは Id 4）で変換した計測値を、正しいルール（ここでは Id 2）で計算し直す
   UPDATE measurements
   SET value = CASE WHEN status = 'ok'
                    THEN ROUND(raw_value * (SELECT scale FROM conversion_rules WHERE id = 2)
                               + (SELECT offset_value FROM conversion_rules WHERE id = 2), 6)
                    ELSE NULL END,
       conversion_rule_id = 2
   WHERE conversion_rule_id = 4;
   ```

   ```powershell
   $designer = (Resolve-Path "Source\LowCodeApp.Designer\bin\Debug\net10.0-windows\LowCodeApp.Designer.exe").Path
   $design   = (Resolve-Path "DesignProjects\EquipmentManagement\design").Path
   $p = Start-Process -FilePath $designer -Wait -PassThru -ArgumentList @(
     "sql", $design, "--datasource", "Main",
     "--file", "$env:TEMP\recompute.sql",
     "--out", "$env:TEMP\clb_recompute.json")
   "recompute : 終了コード $($p.ExitCode)"
   Get-Content "$env:TEMP\clb_recompute.json"
   ```

   終了コードが 0 で、`recordsAffected` が1で探した行の数と同じなら成功です。

   SQLite の REAL どうしの計算には誤差が出る（例：16020 × 0.01 − 40 が 120.20000000000002 になる）ので、6 桁で丸めています（倍率は 0.001 まで）。受信API の計算（decimal）の結果と同じ値になります。
   計算し直しは計測値の書き換えです。誰がいつ直したかは、この SQL では残りません。

受信API の生値の入口が受け取る JSON は `{ "assetNo", "measuredAt", "metric", "status", "raw" }` です（`unit` は読みません）。決まりは次のとおりです。

| 送ってきたもの | 結果 |
| --- | --- |
| `status` が `ok`、`raw` あり（整数） | 201。値 = 生値 × 倍率 + オフセット。応答に直した値・単位・変換ルールの Id |
| `status` が `missing` か `sensor_error`、`raw` なし | 201。値と生値は空で保存（変換ルールは残す） |
| `status` が `ok` で `raw` なし、または `missing`・`sensor_error` で `raw` あり | 400 |
| `raw` が小数、または int に入らない数 | 400 |
| 設備の機種と項目に、有効な変換ルールがない | 400 |

有効な変換ルールがないときは、`status` にかかわらず（欠測・センサー異常でも）400 です。そのほかの誤り（`status`・`metric`・計測時刻・管理番号・キー）は、業務の値の入口と同じです。
応答の例：`{"id":"53","value":120.34,"unit":"℃","conversionRuleId":"2"}`（`id` と `conversionRuleId` は文字列。`value` は計算の桁のまま出るので、`0.000` や `120.00` のようになることがあります。欠測・センサー異常のときは `value` の項目がありません）。

DB にも、生値と変換ルールの組み合わせの CHECK 制約があります（`Database\006_conversion_rules.sql`）。

### 設備一覧で通信の状態を見る（NAK-16）

設備一覧には、3つの「状態」を別々の列で出します。最後に届いた値が「正常」でも、今も正常とは限らないためです。

| 列 | 中身 |
| --- | --- |
| 台帳の状態 | 設備の台帳の状態（稼働中・保管中・修理中・廃棄）。人が画面で変える |
| 通信の状態 | 最後に計測値を受信してから、どれだけ経ったか。一覧を開いたときに判定する（下の表） |
| 最後の報告 | 受信時刻のある計測値のうち、計測時刻が一番新しい行の状態（正常・欠測・センサー異常）と値。未接続になっても消さずに出す |

通信の状態は、上から順に当てはめて決めます。

| 通信の状態 | 条件 |
| --- | --- |
| －　対象外 | 台帳の状態が「稼働中」でない、または「未接続とみなす秒数」が空 |
| ？　未受信 | 受信時刻のある計測値が1件もない |
| ×　未接続 | 最終受信から、未接続とみなす秒数より長く経っている（文字は暗めの赤） |
| ●　受信中 | それ以外 |

- **未接続とみなす秒数**は、設備ごとに持ちます（設備の詳細の「未接続とみなす秒数」）。`Database\007_offline_threshold.sql` で、今ある設備はすべて 60 秒になります。60 秒はシミュレーターで試すための値で、本番の目安ではありません。機器の送信の間隔に余裕を足して決めてください。
- **判定は、一覧を読み込んだときに1回だけ**行います。一覧を開いたままにしても変わりません。［検索］を押すと、今の時刻で判定し直します。いつ判定したかは「判定時刻」の列に出ます。
- **経過は秒**で出します。単位をそろえると、ぱっと見て長短を比べやすく、未接続とみなす秒数ともそのまま比べられるためです。
- 「最終受信」は、受信API が保存した計測値の受信時刻です。受信API が断った計測値（NAK-13 の、有効な変換ルールがないときなど）は残らないので、届いていても断られ続けている機器は「未接続」に見えます。

上の「計測値を送る（NAK-06）」の1〜2が終わり、サーバーが動いている状態から始めます。

NAK-13 までの手順で作った DB をそのまま使う場合は、サーバーを止めてから、`C:\ClbEquipmentManagement.Local\Data\main.db` を別の名前でコピーしておき、`Database\007_offline_threshold.sql` を手順5と同じ形で流してください（配列を `"007_offline_threshold"` だけにする）。この SQL は、設備のテーブルに列を足すだけで、テーブルは作り直しません。今ある設備はすべて 60 秒になり、まだつないでいない設備 EQ-0006（第1棟 試験室C）が足されます。そのあと、手順6のデプロイをやり直してから、サーバーを起動し直してください。

NAK-04 の記事どおりに「交換」（EQ-0001 を修理に出し、EQ-0005 を第1棟 試験室A に設置）をしたかどうかで、EQ-0001 と EQ-0005 の通信の状態が変わります。

| 設備 | 交換をしていない | 交換をした |
| --- | --- | --- |
| EQ-0001 | 稼働中。シミュレーターが送ると「● 受信中」 | 修理中なので「－ 対象外」。シミュレーターは送り続けるので、最後の報告には値が出る |
| EQ-0005 | 保管中なので「－ 対象外」 | 稼働中で、シミュレーターは送らないので「？ 未受信」 |

下の手順の説明は、この README の手順だけで作った DB（交換をしていない）の場合です。記事の画面は、交換をした DB で撮っています。

1. **送って、すぐに一覧を見る。** キーの入れ方と消し方は、「計測値を送る（NAK-06）」の3と同じです。

   ```powershell
   $env:CLB_DEVICE_API_KEY = (((dotnet user-secrets list --project Source\LowCodeApp.Server) | Select-String '^DeviceApi:Secrets:sim-all = ').Line -split ' = ', 2)[1]
   dotnet run --project Simulator\EquipmentSimulator -- --count 3 --interval 1
   Remove-Item Env:CLB_DEVICE_API_KEY
   ```

   終わったらすぐに、ブラウザの「設備一覧」を開きます。EQ-0001〜0004 が「● 受信中」で、経過（秒）は 0〜数秒です（受信と判定が同じ秒の中なら 0）。EQ-0005 は「－ 対象外」、EQ-0006 は「？ 未受信」です。

2. **1分あまり待ってから、［検索］を押す。** 待っている間、一覧の表示は変わりません。［検索］を押すと判定し直され、EQ-0001〜0004 が「× 未接続」になります。最後の報告は「正常」と値のままで、判定時刻が進みます。

3. **1台だけ止める。**

   ```powershell
   $env:CLB_DEVICE_API_KEY = (((dotnet user-secrets list --project Source\LowCodeApp.Server) | Select-String '^DeviceApi:Secrets:sim-all = ').Line -split ' = ', 2)[1]
   dotnet run --project Simulator\EquipmentSimulator -- --count 150 --interval 1 --stop EQ-0004:20 --fault EQ-0002:100-150
   Remove-Item Env:CLB_DEVICE_API_KEY
   ```

   EQ-0004 は20周目から、計測も送信もしなくなります（「EQ-0004  （20 周目から止めています。計測も送信もしません）」と1回だけ出ます）。EQ-0002 は100周目からセンサー異常を送ります。
   2分40秒ほどかかります。出力の EQ-0002 の行が「センサー異常」になったら（始めてから1分50秒ほど）、シミュレーターが終わる前に［検索］を押します。EQ-0004 だけが「× 未接続」（経過は 60 秒より長い。最後の報告は「正常」）、EQ-0002 は「● 受信中」で最後の報告が「センサー異常」（値は空）、EQ-0001・0003 は「● 受信中」で「正常」になります。
   最後に「計測 469 件（正常 418、欠測 0、センサー異常 51）：送った 469 件、断られた 0 件、送れずに捨てた 0 件」と出れば成功です。

   | 引数 | 意味 |
   | --- | --- |
   | `--stop 管理番号:周` | その周から、その設備は計測も送信もしない（電源が切れた・線が抜けた、を模す）。止まる前に計測して持ち越した値は送る。同じ設備には1つだけ指定できる |

   止めた設備の、止めた周より後に `--missing` などを指定しても、エラーにはならず、使われません。乱数は止めた周でも引くので、`--seed` が同じなら、ほかの設備の値は変わりません。

4. **判定の基準を外す。** 「設備」で EQ-0004 の詳細を開き、「未接続とみなす秒数」を空にして保存します。設備一覧を開き直すと、EQ-0004 は「－ 対象外」になります（最後の報告と経過は出たままです）。試したら、60 に戻して保存してください。

画面の作りについて：

- 通信の状態と経過は、設備一覧の QueryField の SQL（`DesignProjects\EquipmentManagement\design\Modules\EquipmentList.Query.sql`）で決めています。SQLite 向けの SQL です。時刻は UTC のまま比べています（受信時刻は UTC で保存しているため）。
- 通信の状態は、SQL ではコード値（`online`・`offline`・`never`・`excluded`）で返し、一覧のフィールド（セレクト）の選択肢で「● 受信中」などの表示名にしています。表示名を変えても、判定と色は変わりません。台帳の状態は、NAK-04 から日本語の言葉のまま保存しているので、SQL でも言葉（`'稼働中'`）で比べています。
- 「× 未接続」の文字の色と、「値」の列（例：`39.8 ℃`）は、設備一覧のスクリプト（`EquipmentList.mod.cs`）で作っています。一覧のレイアウトの「レイアウト初期化後イベント」は、一覧の行ごとに呼ばれます。
- 「値」の列のフィールドは、「変更判定から除外」をオンにしています。オフのままだと、スクリプトで値を書いた行が「変更あり」になり、［検索］を押したときに「未保存の変更は失われます。」と確認が出て、読み直されません。
- 検索欄には、検索の条件のフィールドがありません。検索欄にフィールドが1つもないと、［検索］のボタンも出ないので、説明のラベル（「［検索］を押すと、今の時刻で判定し直します」）を1つ置いています。
- 一覧は、自動では読み直しません。
- QueryField には、データによる認可（行の条件）が効きません（CLB のマニュアル）。設備一覧の「最後の報告」は、計測値の画面の権限とは関係なく、一覧を開ける人には見えます。

## 記事との対応

記事ごとにタグを付けています。記事を書いた時点のコードは、タグを選ぶと見られます。

| タグ | 記事 | 内容 |
| --- | --- | --- |
| NAK-04 | [型番と個体を分けて、交換・移設の履歴が消えない設備台帳を作る](https://qiita.com/nakano-kenji/items/b9c5a9ec960ef241c2a6) | 型番と個体を分ける設備台帳 |
| NAK-06 | [機器シミュレーターから計測値を受け取る受信APIを、CLBに足す](https://qiita.com/nakano-kenji/items/700c1f97a8cf3c088686) | 機器シミュレーターから計測値を HTTPS で受け取る受信API |
| NAK-11 | [計測値に、取得時刻と受信時刻の両方を持たせる ― 通信の遅れを値の変化と取り違えない](https://qiita.com/nakano-kenji/items/cfaf4c651c04f4066741) | 計測時刻と受信時刻、受信の遅れの一覧とグラフ、シミュレーターの通信断と時計のずれ |
| NAK-12 | [ゼロ・欠測・異常値を、別の状態として保存する ― 0 で埋めると平均がずれる](https://qiita.com/nakano-kenji/items/ccbb9a6924fe173119db) | 計測値の状態（正常・欠測・センサー異常）、受信API の状態の検証、状態ごとの集計、シミュレーターの欠測・センサー異常・0・跳ねた値 |
| NAK-13 | [単位と倍率を、機器連携の境界でそろえる ― 生値と変換ルールを残し、画面では直さない](https://qiita.com/nakano-kenji/items/35a9bfb23b12bbfed1d7) | 受信API の生値の入口、変換ルール（機種と項目ごと。更新無効・確認用の組・トリガー）、計測値の生値と変換ルール、シミュレーターの生値の送信、間違ったルールの計算し直し |
| NAK-16 | [設備一覧で、正常・異常だけでなく未接続を見せる](https://qiita.com/nakano-kenji/items/f7e0f334fbaa71d3442b) | 設備の「未接続とみなす秒数」、設備一覧の通信の状態（受信中・未接続・未受信・対象外）と経過（秒）、［検索］での判定し直し、シミュレーターの `--stop` |

## 秘密情報について

接続文字列、ライセンスキー、パスワードなどはコミットしていません。
手元で必要な値は、各自の環境で設定してください。
受信API のキー（`DeviceApi:Secrets`）は、.NET のユーザーシークレット（`dotnet user-secrets`）に置きます。ユーザーシークレットは、このフォルダの外（`%APPDATA%\Microsoft\UserSecrets\`）に保存されるので、コミットされません。
