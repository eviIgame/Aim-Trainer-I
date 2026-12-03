-- Public leaderboard for Tapshot. Run once in the Supabase dashboard: SQL Editor -> New query -> Run.

create table if not exists public.tapshot_scores (
    id            bigint generated always as identity primary key,
    created_at    timestamptz not null default now(),
    player_name   text    not null check (player_name ~ '^[A-Za-z0-9 _.\-]{1,16}$'),
    drill         text    not null check (drill in ('Grid', 'Flick', 'Track', 'JumboCubes')),
    hits          integer not null check (hits between 0 and 1000),
    shots         integer not null check (shots between 0 and 1000),
    accuracy      real    not null check (accuracy between 0 and 100),
    round_seconds integer not null check (round_seconds in (30, 60)),
    target_size   text    not null check (target_size in ('S', 'M', 'L')),
    check (hits <= shots)
);

create index if not exists tapshot_scores_ranking
    on public.tapshot_scores (drill, round_seconds, hits desc, accuracy desc, created_at);

-- Anyone may read scores and add one. Nobody using the publishable key may change or delete them.
alter table public.tapshot_scores enable row level security;

drop policy if exists "read scores" on public.tapshot_scores;
create policy "read scores" on public.tapshot_scores
    for select to anon, authenticated using (true);

drop policy if exists "add score" on public.tapshot_scores;
create policy "add score" on public.tapshot_scores
    for insert to anon, authenticated with check (true);

-- Strip Supabase's default table grants, then allow only reading and inserting the game's own columns
-- (so a client can't choose its own id or timestamp).
revoke all on public.tapshot_scores from anon, authenticated;
grant select on public.tapshot_scores to anon, authenticated;
grant insert (player_name, drill, hits, shots, accuracy, round_seconds, target_size)
    on public.tapshot_scores to anon, authenticated;
