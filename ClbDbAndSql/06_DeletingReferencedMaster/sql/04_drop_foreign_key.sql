-- 外部キー制約が無い場合の動きを確かめるための SQL(記事の「外部キー制約が無いテーブルでは、削除が通る」)。
-- 実行例: sqlcmd -S <サーバー名> -E -C -f 65001 -i 04_drop_foreign_key.sql
-- 元に戻すには、02_seed.sql でデータを入れ直してから、末尾のコメントの alter table を実行する。

use [clb_blog_06];
go

alter table [dbo].[社員] drop constraint [FK_社員_部門];
go

-- 元に戻す(参照先の無い 部門ID が残っていると失敗するので、先に 02_seed.sql を流す)
-- alter table [dbo].[社員] add constraint [FK_社員_部門] foreign key ([部門ID]) references [dbo].[部門] ([ID]);
