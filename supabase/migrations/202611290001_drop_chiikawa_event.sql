begin;

-- The Chiikawa event closed on 2026-12-01 00:00 KST and its client code is gone.
-- Its own table and functions go with it. Apply this only after that deadline:
-- clients up to v1.6.0 still call these functions while the event runs.
--
-- The points it paid stay: member_point_awards rows with source 'chiikawa-2026'
-- are part of each member's point total and are not touched here.

drop function if exists public.reset_chiikawa_event();
drop function if exists public.chiikawa_event_claimed_rewards();
drop function if exists public.claim_chiikawa_event_reward(integer, integer);
drop function if exists public.set_chiikawa_event_round(integer, integer);
drop function if exists public.chiikawa_event_ends_at();
drop table if exists public.chiikawa_event_rounds;

commit;
