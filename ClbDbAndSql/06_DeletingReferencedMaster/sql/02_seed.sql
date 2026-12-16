-- 第6回のサンプルのデータ。すべて架空。
-- 実行例: sqlcmd -S <サーバー名> -E -C -f 65001 -i 02_seed.sql
-- 部門 5 行・社員 7 行。
-- 社員がいる部門は D001(2 人)、D002(3 人)、D003(2 人)。D004 と D005 には社員がいない。
-- 廃止日と削除フラグは、どの部門も初期値(NULL と 0)。
-- ID は、流し直しても同じ値になるよう、明示して入れている。

use [clb_blog_06];
go

delete from [dbo].[社員];
delete from [dbo].[部門];
-- 退避先(03_create_archive_table.sql で作る)があれば、空にする
if object_id(N'[dbo].[部門_削除済み]') is not null
    delete from [dbo].[部門_削除済み];
go

set identity_insert [dbo].[部門] on;
insert into [dbo].[部門] ([ID], [部門コード], [部門名], [廃止日], [削除フラグ]) values
    (1, N'D001', N'総務部', null, 0),
    (2, N'D002', N'営業部', null, 0),
    (3, N'D003', N'開発部', null, 0),
    (4, N'D004', N'企画室', null, 0),
    (5, N'D005', N'準備室', null, 0);
set identity_insert [dbo].[部門] off;
go

set identity_insert [dbo].[社員] on;
insert into [dbo].[社員] ([ID], [社員番号], [氏名], [部門ID]) values
    (1, N'E1001', N'青木 一郎', 1),
    (2, N'E1002', N'石田 春香', 1),
    (3, N'E1003', N'上野 健',   2),
    (4, N'E1004', N'江口 美咲', 2),
    (5, N'E1005', N'大川 翔',   2),
    (6, N'E1006', N'加藤 由紀', 3),
    (7, N'E1007', N'木下 修',   3);
set identity_insert [dbo].[社員] off;
go
