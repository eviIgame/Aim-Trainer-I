-- The table was first created for "JumboCubes"; allow the Water Clean drill that replaced it.
-- Run once in the Supabase SQL Editor.
alter table public.tapshot_scores drop constraint if exists tapshot_scores_drill_check;
alter table public.tapshot_scores add constraint tapshot_scores_drill_check
    check (drill in ('Grid', 'Flick', 'Track', 'JumboCubes', 'WaterClean'));
