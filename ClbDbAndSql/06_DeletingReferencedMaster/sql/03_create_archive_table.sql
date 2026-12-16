-- 提案: 削除した部門を退避しておくテーブル(既存の DB には無い想定で、今回追加する)
-- CLB の「削除時データ退避」(DeleteArchive)の退避先。元の [部門] と同じ名前の列をすべて持たせ、
-- 退避したときの日時と、削除したユーザーを入れる列を足す。
-- [ID] は元の値をそのまま入れるので identity にしない。
-- [部門コード] は、削除後に同じコードを使い直せるよう、一意制約を付けない。
-- 実行例: sqlcmd -S <サーバー名> -E -C -f 65001 -i 03_create_archive_table.sql

use [clb_blog_06];
go

drop table if exists [dbo].[部門_削除済み];
go

create table [dbo].[部門_削除済み] (
    [ID]         int           not null,
    [部門コード] nvarchar(10)  not null,
    [部門名]     nvarchar(50)  not null,
    [廃止日]     date          null,
    [削除フラグ] bit           not null,
    [削除日時]   datetime2(0)  null,
    [削除者]     nvarchar(50)  null,
    constraint [PK_部門_削除済み] primary key ([ID])
);
go
