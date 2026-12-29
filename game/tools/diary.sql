-- 匿名過關紀錄的資料表。貼到 Supabase 專案的 SQL Editor 執行一次。
-- App 只能新增，不能讀、不能改、不能刪；要看資料得從 Supabase 後台登入。
create table public.diary (
  row_id bigint generated always as identity primary key,
  at timestamptz not null default now(),
  id text not null check (length(id) = 32),        -- 同一筆可能送到兩次，統計時用 id 去掉重複
  player text not null check (length(player) = 32), -- 手機自己產生的亂數，不是裝置識別碼
  visit text not null check (length(visit) = 32),
  what text not null check (what in ('open','start','again','hit','win','quit','skip','hint','stuck','shop','gift','away')),
  build int not null, level int not null, nr int not null,
  steps int not null check (steps between 0 and 100000),
  secs int not null check (secs between 0 and 1000000),
  count int not null, hints int not null, open boolean not null
);
alter table public.diary enable row level security;
revoke all on public.diary from anon, authenticated;
grant insert (id, player, visit, what, build, level, nr, steps, secs, count, hints, open) on public.diary to anon;
create policy "only add" on public.diary for insert to anon with check (true);
