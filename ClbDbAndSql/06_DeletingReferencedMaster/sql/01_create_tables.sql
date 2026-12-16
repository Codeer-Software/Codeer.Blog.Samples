-- 第6回のサンプルのテーブル(既存の DB という想定)。すべて架空データ。
-- 実行例: sqlcmd -S <サーバー名> -E -C -f 65001 -i 01_create_tables.sql
-- 先にデータベースを作っておく: create database [clb_blog_06];

use [clb_blog_06];
go

drop table if exists [dbo].[社員];
drop table if exists [dbo].[部門];
go

-- 部門: マスタ。社員から参照される。
--   廃止日     : 使わなくなった部門に入れる日付。入っていない部門が、いま使っている部門
--   削除フラグ : 画面から消した部門に立てるフラグ。行は残す
create table [dbo].[部門] (
    [ID]         int identity(1,1) not null,
    [部門コード] nvarchar(10)      not null,
    [部門名]     nvarchar(50)      not null,
    [廃止日]     date              null,
    [削除フラグ] bit               not null constraint [DF_部門_削除フラグ] default (0),
    constraint [PK_部門] primary key ([ID]),
    constraint [UX_部門_部門コード] unique ([部門コード])
);
go

-- 社員: 部門を ID で参照する。
create table [dbo].[社員] (
    [ID]       int identity(1,1) not null,
    [社員番号] nvarchar(10)      not null,
    [氏名]     nvarchar(50)      not null,
    [部門ID]   int               not null,
    constraint [PK_社員] primary key ([ID]),
    constraint [UX_社員_社員番号] unique ([社員番号]),
    constraint [FK_社員_部門] foreign key ([部門ID]) references [dbo].[部門] ([ID])
);
go
