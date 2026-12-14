-- Elios: Gemeinschaft (Diskussionen, Werke, Gefährten) und Beta-Anmeldung.
-- Nach supabase.sql einmal im SQL-Editor ausführen. Kann gefahrlos wiederholt werden.

-- Profile: Name und Bild sehen alle angemeldeten Spieler; "spielt gerade" nur Freunde (siehe my_friends)
alter table public.profiles add column if not exists playing text;
alter table public.profiles add column if not exists playing_since timestamptz;
drop policy if exists "Profil lesen" on public.profiles;
create policy "Profil lesen" on public.profiles for select to authenticated using (true);
revoke select on public.profiles from authenticated;
grant select (id, display_name, avatar_path, updated_at) on public.profiles to authenticated;
grant update (display_name, avatar_path, updated_at, playing, playing_since) on public.profiles to authenticated;

-- Diskussionen: Themen pro Spiel und Antworten
create table if not exists public.threads (
  id bigint generated always as identity primary key,
  game_id text not null check (char_length(game_id) between 1 and 64),
  author uuid not null default auth.uid() references public.profiles(id) on delete cascade,
  title text not null check (char_length(title) between 3 and 120),
  body text not null check (char_length(body) between 1 and 5000),
  created_at timestamptz not null default now(),
  last_activity timestamptz not null default now()
);
create table if not exists public.posts (
  id bigint generated always as identity primary key,
  thread_id bigint not null references public.threads(id) on delete cascade,
  author uuid not null default auth.uid() references public.profiles(id) on delete cascade,
  body text not null check (char_length(body) between 1 and 5000),
  created_at timestamptz not null default now()
);
create index if not exists threads_game on public.threads (game_id, last_activity desc);
create index if not exists posts_thread on public.posts (thread_id, created_at);
alter table public.threads enable row level security;
alter table public.posts enable row level security;
drop policy if exists "Themen lesen" on public.threads;
create policy "Themen lesen" on public.threads for select to authenticated using (true);
drop policy if exists "Thema schreiben" on public.threads;
create policy "Thema schreiben" on public.threads for insert to authenticated with check (author = auth.uid());
drop policy if exists "Thema löschen" on public.threads;
create policy "Thema löschen" on public.threads for delete to authenticated using (author = auth.uid());
drop policy if exists "Antworten lesen" on public.posts;
create policy "Antworten lesen" on public.posts for select to authenticated using (true);
drop policy if exists "Antwort schreiben" on public.posts;
create policy "Antwort schreiben" on public.posts for insert to authenticated with check (author = auth.uid());
drop policy if exists "Antwort löschen" on public.posts;
create policy "Antwort löschen" on public.posts for delete to authenticated using (author = auth.uid());
grant select, insert (game_id, title, body), delete on public.threads to authenticated;
grant select, insert (thread_id, body), delete on public.posts to authenticated;
create or replace function public.touch_thread() returns trigger language plpgsql security definer set search_path = '' as $$
begin update public.threads set last_activity = now() where id = new.thread_id; return new; end $$;
drop trigger if exists on_post_created on public.posts;
create trigger on_post_created after insert on public.posts for each row execute function public.touch_thread();

-- Werke der Spieler: Bilder mit Titel pro Spiel (Bilder öffentlich, höchstens 3 MB)
create table if not exists public.works (
  id bigint generated always as identity primary key,
  game_id text not null check (char_length(game_id) between 1 and 64),
  author uuid not null default auth.uid() references public.profiles(id) on delete cascade,
  title text not null check (char_length(title) between 1 and 80),
  image_path text not null,
  created_at timestamptz not null default now()
);
alter table public.works enable row level security;
drop policy if exists "Werke lesen" on public.works;
create policy "Werke lesen" on public.works for select to authenticated using (true);
drop policy if exists "Werk teilen" on public.works;
create policy "Werk teilen" on public.works for insert to authenticated with check (author = auth.uid() and image_path like auth.uid()::text || '/%');
drop policy if exists "Werk löschen" on public.works;
create policy "Werk löschen" on public.works for delete to authenticated using (author = auth.uid());
grant select, insert (game_id, title, image_path), delete on public.works to authenticated;
insert into storage.buckets (id, name, public, file_size_limit, allowed_mime_types)
values ('works', 'works', true, 3145728, array['image/png', 'image/jpeg'])
on conflict (id) do update set public = true, file_size_limit = 3145728, allowed_mime_types = array['image/png', 'image/jpeg'];
drop policy if exists "Werkbild hochladen" on storage.objects;
create policy "Werkbild hochladen" on storage.objects for insert to authenticated
  with check (bucket_id = 'works' and (storage.foldername(name))[1] = auth.uid()::text);
drop policy if exists "Werkbild löschen" on storage.objects;
create policy "Werkbild löschen" on storage.objects for delete to authenticated
  using (bucket_id = 'works' and (storage.foldername(name))[1] = auth.uid()::text);
drop policy if exists "Werkbild lesen" on storage.objects;
create policy "Werkbild lesen" on storage.objects for select to authenticated
  using (bucket_id = 'works' and (storage.foldername(name))[1] = auth.uid()::text);

-- Gefährten: Freundschaftsanfragen
create table if not exists public.friendships (
  requester uuid not null default auth.uid() references public.profiles(id) on delete cascade,
  addressee uuid not null references public.profiles(id) on delete cascade,
  status text not null default 'pending' check (status in ('pending', 'accepted')),
  created_at timestamptz not null default now(),
  primary key (requester, addressee),
  check (requester <> addressee)
);
alter table public.friendships enable row level security;
drop policy if exists "Freundschaft sehen" on public.friendships;
create policy "Freundschaft sehen" on public.friendships for select to authenticated using (auth.uid() in (requester, addressee));
drop policy if exists "Freundschaft anfragen" on public.friendships;
create policy "Freundschaft anfragen" on public.friendships for insert to authenticated with check (requester = auth.uid() and status = 'pending');
drop policy if exists "Freundschaft annehmen" on public.friendships;
create policy "Freundschaft annehmen" on public.friendships for update to authenticated using (addressee = auth.uid()) with check (addressee = auth.uid() and status = 'accepted');
drop policy if exists "Freundschaft beenden" on public.friendships;
create policy "Freundschaft beenden" on public.friendships for delete to authenticated using (auth.uid() in (requester, addressee));
grant select, insert (addressee), update (status), delete on public.friendships to authenticated;

-- Meine Gefährten samt "spielt gerade" (nur bei angenommener Freundschaft)
create or replace function public.my_friends()
returns table (id uuid, display_name text, avatar_path text, state text, playing text, playing_since timestamptz)
language sql security definer set search_path = '' as $$
  select p.id, p.display_name, p.avatar_path,
         case when f.status = 'accepted' then 'friend' when f.requester = auth.uid() then 'sent' else 'received' end,
         case when f.status = 'accepted' then p.playing end,
         case when f.status = 'accepted' then p.playing_since end
  from public.friendships f
  join public.profiles p on p.id = case when f.requester = auth.uid() then f.addressee else f.requester end
  where auth.uid() in (f.requester, f.addressee)
  order by f.status, p.display_name
$$;
revoke all on function public.my_friends() from public, anon;
grant execute on function public.my_friends() to authenticated;

-- Beta-Test (vorbereitet, in Elios noch nicht freigeschaltet)
create table if not exists public.beta_signups (
  user_id uuid not null default auth.uid() references public.profiles(id) on delete cascade,
  game_id text not null check (char_length(game_id) between 1 and 64),
  created_at timestamptz not null default now(),
  primary key (user_id, game_id)
);
alter table public.beta_signups enable row level security;
drop policy if exists "Beta eigene" on public.beta_signups;
create policy "Beta eigene" on public.beta_signups for all to authenticated using (user_id = auth.uid()) with check (user_id = auth.uid());
grant select, insert (game_id), delete on public.beta_signups to authenticated;
