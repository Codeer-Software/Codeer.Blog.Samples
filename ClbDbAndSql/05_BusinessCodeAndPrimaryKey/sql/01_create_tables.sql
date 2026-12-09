-- 第5回のサンプルの テーブル(既存の DB という想定)。すべて架空データ。
-- 実行例: sqlcmd -S <サーバー名> -E -C -f 65001 -i 01_create_tables.sql
-- 先にデータベースを作っておく: create database [clb_blog_05];

use [clb_blog_05];
go

drop table if exists [dbo].[受注];
drop table if exists [dbo].[発注];
drop table if exists [dbo].[顧客];
drop table if exists [dbo].[仕入先];
go

-- 顧客: 主キー と 業務コード を分けている。
--   ID         : 主キー。DB が採番する。画面には出さない想定の値
--   顧客コード : 人が見て使う コード。一意。変わることがある
create table [dbo].[顧客] (
    [ID]         int identity(1,1) not null,
    [顧客コード] nvarchar(10)      not null,
    [顧客名]     nvarchar(100)     not null,
    constraint [PK_顧客] primary key ([ID]),
    constraint [UX_顧客_顧客コード] unique ([顧客コード])
);
go

-- 受注: 顧客 を ID で参照する。
create table [dbo].[受注] (
    [ID]       int identity(1,1) not null,
    [受注番号] nvarchar(20)      not null,
    [受注日]   date              not null,
    [顧客ID]   int               not null,
    constraint [PK_受注] primary key ([ID]),
    constraint [UX_受注_受注番号] unique ([受注番号]),
    constraint [FK_受注_顧客] foreign key ([顧客ID]) references [dbo].[顧客] ([ID])
);
go

-- 仕入先: 業務コード がそのまま主キー。
create table [dbo].[仕入先] (
    [仕入先コード] nvarchar(10)  not null,
    [仕入先名]     nvarchar(100) not null,
    constraint [PK_仕入先] primary key ([仕入先コード])
);
go

-- 発注: 仕入先 を 仕入先コード で参照する。
create table [dbo].[発注] (
    [ID]           int identity(1,1) not null,
    [発注番号]     nvarchar(20)      not null,
    [発注日]       date              not null,
    [仕入先コード] nvarchar(10)      not null,
    constraint [PK_発注] primary key ([ID]),
    constraint [UX_発注_発注番号] unique ([発注番号]),
    constraint [FK_発注_仕入先] foreign key ([仕入先コード]) references [dbo].[仕入先] ([仕入先コード])
);
go
