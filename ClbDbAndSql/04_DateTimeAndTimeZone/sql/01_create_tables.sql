-- 第4回のサンプルの テーブル(既存の DB という想定)。すべて架空データ。
-- 実行例: sqlcmd -S <サーバー名> -E -C -f 65001 -i 01_create_tables.sql
-- 先にデータベースを作っておく: create database [clb_blog_04];

use [clb_blog_04];
go

drop table if exists [dbo].[セミナー];
go

-- どの列も、人が予定として決める値。分きざみで入っている。
-- 開催日      : 会場で開催する日。日付だけ
-- 開場時刻    : 会場を開ける時刻。時刻だけ
-- 日時の3列は、足された時期と連携先が違うので持ち方が違う、という想定。
-- 申込締切    : 最初からある列。申し込みを締め切る日時を、日本時間のまま入れている
-- 公開日時    : Web サイト と連携したときに足した列。案内を公開する日時を、UTC で入れている(サイト側 が UTC で扱うため)
-- 録画配信開始: 開催後に録画を配信するようにしたときに足した列。海外の拠点にも配信するので、時差つきで入れている
create table [dbo].[セミナー] (
    [ID]           int identity(1,1) not null,
    [名称]         nvarchar(100)     not null,
    [開催日]       date              not null,
    [開場時刻]     time(0)           not null,
    [申込締切]     datetime2(0)      not null,
    [公開日時]     datetime2(0)      null,
    [録画配信開始] datetimeoffset(0) null,
    constraint [PK_セミナー] primary key ([ID])
);
go
