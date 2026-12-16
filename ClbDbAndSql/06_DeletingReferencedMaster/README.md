# 06_DeletingReferencedMaster

Qiita の記事「[使わなくなった部門を、過去のデータを残したまま選べなくする ― Codeer.LowCode.Blazor (CLB) で物理削除・退避・利用停止・論理削除を比べる](https://qiita.com/shinsuke-oda/items/11cc6fcbfb142795879c)」のサンプルです。

社員から参照されている部門のマスタを、物理削除・退避してから削除・利用停止・論理削除の4つの方式で扱うサンプルです。参照されている行を削除したときの外部キー制約の動きと、行を残したまま使わなくする2つの方式を、発行される SQL と一緒に確かめられます。
方式ごとの画面を、1つのアプリのサイドメニューから開けます。

> 筆者は株式会社Codeerの社員で、Codeer.LowCode.Blazor(CLB)の開発元に所属しています。

## 対象の版

確認日: 2026-12-15

| 項目 | 版 |
| --- | --- |
| CLB | Codeer.LowCode.Blazor 1.3.81 / Designer 1.3.78 / Designer.Standard 0.8.35 / DbAccess 0.2.7 |
| 元にしたもの | [Codeer.LowCode.Blazor.Starter](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Starter) の Cookie ホスト(2026-12-10 取得の main)。デザインプロジェクトは「空のプロジェクト」テンプレート |
| .NET SDK | 11.0.101(ソリューションのターゲットは .NET 10) |
| DB | SQL Server 2025 Developer Edition(記事のテーブル)、SQLite(ログイン用) |
| OS | Windows 11 Pro |

## フォルダ構成

```
06_DeletingReferencedMaster/
├─ sql/                          DB を作る SQL(下の表)
└─ LowCodeApp/                   CLB Starter から書き出したアプリ
   ├─ Source/                    ホストのソース(LowCodeApp.sln)
   ├─ DesignProjects/Project/
   │  ├─ design/                 デザイン本体(Modules、PageFrames)
   │  └─ designer.settings.Development.example.json   デザイナの設定の見本
   └─ CLAUDE.md、AGENTS.md、AIForDeveloper/、.vscode/   CLB Starter に付属のもの
```

| SQL | 流す先 | 内容 |
| --- | --- | --- |
| `00_base_sqlite.sql` | SQLite(main.db) | ログイン用のテーブルと、最初の管理者(admin / admin) |
| `01_create_tables.sql` | SQL Server | `部門`、`社員` のテーブル。記事の「サンプルの DB」の DDL |
| `02_seed.sql` | SQL Server | 架空のデータ(`部門` 5行、`社員` 7行)。退避先のテーブルがあれば、空にする |
| `03_create_archive_table.sql` | SQL Server | 退避先のテーブル `部門_削除済み`。記事の「退避してから削除」で提案として足したもの |
| `04_drop_foreign_key.sql` | SQL Server | 外部キー制約 `FK_社員_部門` を外す。記事の「外部キー制約が無いテーブルでは、削除が通る」を試すときだけ流す(動かし方の手順では流さない) |

## 動かし方

PowerShell で、同じ画面のまま上から順に実行します(途中で作る変数を、あとの手順でも使います)。
必要なものは、[上の階層の README](../README.md) に書いています。

1. クローンして、このフォルダに移る。

   ```powershell
   git clone https://github.com/Codeer-Software/Codeer.Blog.Samples.git
   cd Codeer.Blog.Samples\ClbDbAndSql\06_DeletingReferencedMaster
   ```

2. 自分の SQL Server の名前を変数に入れる。名前付きインスタンスなら `.\SQLEXPRESS` のように書きます。

   ```powershell
   $server = "localhost"
   ```

3. SQL Server にデータベース `clb_blog_06` を作り、テーブルと架空のデータを入れる。

   ```powershell
   sqlcmd -S $server -E -C -Q "create database [clb_blog_06]"
   foreach ($f in "01_create_tables.sql", "02_seed.sql", "03_create_archive_table.sql") {
     sqlcmd -S $server -E -C -f 65001 -b -i "sql\$f"
     "$f : 終了コード $LASTEXITCODE"
   }
   ```

   どれも終了コードが 0 なら成功です。`-f 65001` は、日本語のテーブル名と列名を UTF-8 で読ませるための指定です。

4. ログイン用の DB とデザインの保存先を作る。

   ```powershell
   New-Item -ItemType Directory -Force C:\ClbDbAndSql.Local\06\Data, C:\ClbDbAndSql.Local\06\Designs, C:\ClbDbAndSql.Local\06\Storages, C:\ClbDbAndSql.Local\06\Font | Out-Null
   ```

5. デザイナの設定ファイルを、見本からコピーする。

   ```powershell
   cd LowCodeApp
   Copy-Item DesignProjects\Project\designer.settings.Development.example.json DesignProjects\Project\design\designer.settings.Development.json
   ```

6. 手順2で `$server` を `localhost` 以外にした場合は、設定ファイル2つの接続文字列を書き換える。`localhost` のままなら、この手順は要りません。

   ```powershell
   $escaped = $server.Replace("\", "\\")
   foreach ($f in "DesignProjects\Project\design\designer.settings.Development.json", "Source\LowCodeApp.Server\appsettings.Development.json") {
     $text = [System.IO.File]::ReadAllText((Resolve-Path $f))
     [System.IO.File]::WriteAllText((Resolve-Path $f), $text.Replace("Server=localhost;", "Server=$escaped;"))
   }
   ```

7. ビルドする。CLB の試用は、ここで始まります(デザイナのコマンドは、試用が始まっていないと動きません)。

   ```powershell
   dotnet build Source\LowCodeApp.sln
   ```

8. ログイン用の DB を作る。`C:\ClbDbAndSql.Local\06\Data\main.db` ができます。

   ```powershell
   $designer = (Resolve-Path "Source\LowCodeApp.Designer\bin\Debug\net10.0-windows\LowCodeApp.Designer.exe").Path
   $design   = (Resolve-Path "DesignProjects\Project\design").Path
   $p = Start-Process -FilePath $designer -Wait -PassThru -ArgumentList @(
     "sql", $design, "--datasource", "Main",
     "--file", (Resolve-Path "..\sql\00_base_sqlite.sql").Path,
     "--out", "$env:TEMP\clb_base.json")
   "00_base_sqlite : 終了コード $($p.ExitCode)"
   ```

   終了コードが 0 なら成功です。0 でないときは、`$env:TEMP\clb_base.json` にエラーの内容が書かれています。
   テーブルがすでにあると失敗するので、やり直すときは `C:\ClbDbAndSql.Local\06\Data\main.db` を消してから流します。

9. デザインをデプロイする。`C:\ClbDbAndSql.Local\06\Designs\App.zip` ができます。

   ```powershell
   $p = Start-Process -FilePath $designer -Wait -PassThru -ArgumentList @("deploy", $design, "--out", "$env:TEMP\clb_deploy.json")
   "deploy : 終了コード $($p.ExitCode)"
   Get-Content "$env:TEMP\clb_deploy.json"
   ```

   `"success": true` なら成功です。

10. サーバーを起動して、ブラウザで開く。

    ```powershell
    dotnet run --project Source\LowCodeApp.Server --launch-profile https
    ```

    `https://localhost:7137` を開き、`admin` / `admin` でログインします。このユーザーは手元で試すためのものです。ほかの人がアクセスできる場所で動かすときは、必ずパスワードを変えてください。
    証明書の警告が出る場合は、`dotnet dev-certs https --trust` を実行して、開発用の証明書を信頼してください。
    サーバーは、起動したターミナルで Ctrl+C を押すと止まります。

発行された SQL は、サーバーを起動したターミナルに出ます(`appsettings.Development.json` の `SqlLog` を `true` にしてあります)。記事に載せた SQL と見比べられます。

デザイナで設定を見るときは、次のコマンドで開きます。見るだけのときは、保存せずに閉じてください。

```powershell
& $designer $design
```

## 画面と記事の対応

サイドメニューの項目と、記事で扱っている内容の対応です。

| サイドメニュー | 内容 |
| --- | --- |
| 物理削除 / 部門 | `部門` の一覧と詳細。削除のボタンは delete を発行する。社員のいる部門は外部キー制約のメッセージが出る。`廃止日` を入れる画面としても使う |
| 物理削除 / 社員 | `社員` の一覧と詳細。`部門ID` は `部門` へのリンクで、抽出条件は無い |
| 退避してから削除 / 部門 | システムフィールドの `DeleteArchive` を置いた `部門_退避`。削除した行が `部門_削除済み` に入る |
| 利用停止 / 社員 | リンクの抽出条件を「`廃止日` が空、または `基準日`(今日)以上」にした `社員_利用停止`。廃止日を過ぎた部門がダイアログの候補に出ない |
| 利用停止 / 社員(基準日を指定) | `基準日` を詳細画面に置いた `社員_利用停止_日付指定`。今日以外の日付で候補を絞れる |
| 論理削除 / 部門 | システムフィールドの `LogicalDelete` を置き、「DBカラム」を `削除フラグ` にした `部門_論理削除`。削除のボタンは update を発行する |
| 論理削除 / 部門(削除済みを戻す) | `LogicalDelete` を置かない `部門_論理削除_管理`。論理削除した行も出る。`削除フラグ` のチェックを外して保存すると元に戻る。追加と削除はできない |
| 論理削除 / 社員 | リンク先を `部門_論理削除` にした `社員_論理削除` |
| AppUser | ログインするユーザーの管理(CLB Starter のテンプレートのまま) |

- どの画面も、同じ `部門` と `社員` のテーブルを見ています。ある画面で保存や削除をした結果は、ほかの画面にも出ます。
- 「利用停止」を試すときは、先に「物理削除」→「部門」の詳細画面で、部門の `廃止日` を入れます。初期データの `廃止日` はすべて空です。記事の例は、営業部に 2026/11/30、企画室に 2027/03/31 です。
- 「利用停止」の2つのモジュールには、`基準日` に今日の日付を入れるスクリプト(`*.mod.cs`)が1行あります。
- `04_drop_foreign_key.sql` を流したあとで元に戻すには、`02_seed.sql` を流し直してから、ファイルの末尾にコメントで書いてある alter table を実行します。
- ビルドで、NuGet の既知の脆弱性の警告(NU1902、NU1903)が出ます。CLB のパッケージが参照している Microsoft.Extensions.Validation 10.0.15 と、Starter のデザイナのプロジェクトが参照している System.Net.Http.WinHttpHandler 10.0.14 に対するものです。記事を確認した版のまま上げているためで、ビルドは成功します。
- 画面から保存や削除をすると、データが変わります。最初の状態に戻すときは、`02_seed.sql` を流し直します。

## 片付け

- SQL Server のデータベース: `sqlcmd -S $server -E -C -Q "drop database [clb_blog_06]"`
- ログイン用の DB とデプロイ先: `C:\ClbDbAndSql.Local\06` フォルダを消す
