-- Elios: Anmeldung zum Beta-Test mit Formular (System, Rechner, Bemerkung, Einverständnis).
-- Im Supabase SQL-Editor ausführen. Baut auf gemeinschaft.sql auf und darf mehrfach laufen.

alter table public.beta_signups add column if not exists platform text not null default 'windows'
  check (platform in ('windows', 'macos'));
alter table public.beta_signups add column if not exists hardware text not null default ''
  check (char_length(hardware) <= 200);
alter table public.beta_signups add column if not exists note text not null default ''
  check (char_length(note) <= 1000);
alter table public.beta_signups add column if not exists accepted boolean not null default false;
-- Neue Anmeldungen nur mit Einverständnis (ältere Zeilen bleiben unberührt: not valid).
alter table public.beta_signups drop constraint if exists beta_signups_accepted;
alter table public.beta_signups add constraint beta_signups_accepted check (accepted) not valid;

-- Jeder sieht und ändert nur die eigenen Anmeldungen (Richtlinie "Beta eigene" aus gemeinschaft.sql).
revoke insert, update on public.beta_signups from authenticated;
grant insert (game_id, platform, hardware, note, accepted) on public.beta_signups to authenticated;
grant update (platform, hardware, note) on public.beta_signups to authenticated;
