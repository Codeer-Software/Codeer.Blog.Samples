# 05_BusinessCodeAndPrimaryKey

Qiita の記事「[既存 DB の業務コードで顧客・仕入先を選べる画面を作る ― Codeer.LowCode.Blazor (CLB) で2通りの主キーを扱う](https://qiita.com/shinsuke-oda/items/e27569dec8f499783333)」のサンプルです。

主キーと業務コードを分けているマスタ(`顧客`)と、業務コードがそのまま主キーのマスタ(`仕入先`)を CLB に取り込み、それぞれを参照するテーブル(`受注`、`発注`)の外部キーの列をリンクにするサンプルです。コードを画面で変えたときに、2通りのマスタで何が違うかを確かめられます。
取り込んだ直後の画面と、リンクに調整した画面を、1つのアプリのサイドメニューから開けます。

> 筆者は株式会社Codeerの社員で、Codeer.LowCode.Blazor(CLB)の開発元に所属しています。

## 対象の版

確認日: 2026-12-07

| 項目 | 版 |
| --- | --- |
| CLB | Codeer.LowCode.Blazor 1.3.76 / Designer 1.3.76 / Designer.Standard 0.8.34 / DbAccess 0.2.7 |
| 元にしたもの | [Codeer.LowCode.Blazor.Starter](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Starter) の Cookie ホスト(2026-12-04 取得の main)。デザインプロジェクトは「空のプロジェクト」テンプレート |
| .NET SDK | 10.0.403 |
| DB | SQL Server 2025 Developer Edition(記事のテーブル)、SQLite(ログイン用) |
| OS | Windows 11 Pro |

## フォルダ構成

```
05_BusinessCodeAndPrimaryKey/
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
| `01_create_tables.sql` | SQL Server | `顧客`、`受注`、`仕入先`、`発注` のテーブル。記事の「サンプル の DB」の DDL |
| `02_seed.sql` | SQL Server | 架空のデータ(マスタは4行ずつ、`受注` と `発注` は6行ずつ) |

## 動かし方

PowerShell で、同じ画面のまま上から順に実行します(途中で作る変数を、あとの手順でも使います)。
必要なものは、[上の階層の README](../README.md) に書いています。

1. クローンして、このフォルダに移る。

   ```powershell
   git clone https://github.com/Codeer-Software/Codeer.Blog.Samples.git
   cd Codeer.Blog.Samples\ClbDbAndSql\05_BusinessCodeAndPrimaryKey
   ```

2. 自分の SQL Server の名前を変数に入れる。名前付きインスタンスなら `.\SQLEXPRESS` のように書きます。

   ```powershell
   $server = "localhost"
   ```

3. SQL Server にデータベース `clb_blog_05` を作り、テーブルと架空のデータを入れる。

   ```powershell
   sqlcmd -S $server -E -C -Q "create database [clb_blog_05]"
   foreach ($f in "01_create_tables.sql", "02_seed.sql") {
     sqlcmd -S $server -E -C -f 65001 -b -i "sql\$f"
     "$f : 終了コード $LASTEXITCODE"
   }
   ```

   どれも終了コードが 0 なら成功です。`-f 65001` は、日本語のテーブル名と列名を UTF-8 で読ませるための指定です。

4. ログイン用の DB とデザインの保存先を作る。

   ```powershell
   New-Item -ItemType Directory -Force C:\ClbDbAndSql.Local\05\Data, C:\ClbDbAndSql.Local\05\Designs, C:\ClbDbAndSql.Local\05\Storages, C:\ClbDbAndSql.Local\05\Font | Out-Null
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

8. ログイン用の DB を作る。`C:\ClbDbAndSql.Local\05\Data\main.db` ができます。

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
   テーブルがすでにあると失敗するので、やり直すときは `C:\ClbDbAndSql.Local\05\Data\main.db` を消してから流します。

9. デザインをデプロイする。`C:\ClbDbAndSql.Local\05\Designs\App.zip` ができます。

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
| マスタ / 顧客 | `顧客` の一覧と詳細。主キーは `ID`、`顧客コード` は一意制約の付いた列。記事の「コード を画面で変える」で顧客コードを書き換える画面。検索レイアウトに顧客コードと顧客名を置いてある(リンクのダイアログの「検索条件」に出る) |
| マスタ / 仕入先 | `仕入先` の一覧と詳細。`仕入先コード` をシステムフィールドの Id にしてある(「手動入力」が有効)。記事の「コード を画面で変える」で仕入先コードを書き換える画面 |
| 取り込み直後 / 受注 | `受注` を取り込んだままの画面。`顧客ID` は数値のフィールド |
| 取り込み直後 / 発注 | `発注` を取り込んだままの画面。`仕入先コード` はテキストのフィールド |
| リンク に調整 / 受注 | `顧客ID` を `顧客` へのリンクにした画面。一覧に顧客コードと顧客名が出る。詳細と検索欄では、ダイアログから顧客を選ぶ |
| リンク に調整 / 発注 | `仕入先コード` を `仕入先` へのリンクにした画面。一覧に仕入先コードと仕入先名が出る |
| AppUser | ログインするユーザーの管理(CLB Starter のテンプレートのまま) |

- 「取り込み直後」と「リンク に調整」は同じテーブルを見ています。ある画面で保存した値は、ほかの画面にも出ます。
- `仕入先` だけは、取り込んだままの画面を入れていません。Id が無いモジュールはデザインチェックに指摘が出るためです。取り込んだ直後の状態は、記事の「取り込んだ直後の フィールド」に書いています。
- 記事の「画面から コード を変えない運用にするなら、Id の『更新無効』を有効にします」は、このフォルダのデザインでは無効のままです。試すときは、デザイナで `仕入先` の Id の「更新無効」を有効にしてデプロイし直します。
- 画面から保存や削除をすると、データが変わります。最初の状態に戻すときは、`02_seed.sql` を流し直します。

## 片付け

- SQL Server のデータベース: `sqlcmd -S $server -E -C -Q "drop database [clb_blog_05]"`
- ログイン用の DB とデプロイ先: `C:\ClbDbAndSql.Local\05` フォルダを消す
